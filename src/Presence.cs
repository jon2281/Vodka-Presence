using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;

[assembly: AssemblyTitle("Vodka Presence")]
[assembly: AssemblyDescription("Local GTA VI activity for Vodka")]
[assembly: AssemblyVersion("3.5.2.0")]

internal static class Presence
{
    const string title = "Vodka Presence";
    const string key = @"Local\VodkaPresence_4DBB4427_";
    const string cover = "https://raw.githubusercontent.com/jon2281/Vodka-Presence/main/docs/mark.png";
    const string badge = "https://raw.githubusercontent.com/jon2281/Vodka-Presence/main/docs/badge.png";
    const string profile = "https://github.com/jon2281/Vodka-Presence";
    internal static string Emoji(int actor, string[] ids) {
        if (actor!=1 && actor!=2) return badge;
        string wanted=actor==1?"marts=":"oraspong=";
        foreach(string line in ids) {
            if (!line.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)) continue;
            string id=line.Substring(wanted.Length).Trim();
            if(System.Text.RegularExpressions.Regex.IsMatch(id,@"^[0-9]{17,20}$"))
                return "https://cdn.discordapp.com/emojis/"+id+".png?size=96";
        }
        return badge;
    }
    static readonly string prefsPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Settings.json");
    internal static volatile Options Preferences=new Options { Enabled=false };
    internal static volatile string ActiveFolder="";
    internal static string StatusLine {get{return status;}}
    static readonly AutoResetEvent changed=new AutoResetEvent(false);
    static void Startup(bool enabled) {
        const string name="VodkaDiscordPresence";
        using(var keyRun=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
            if(enabled)keyRun.SetValue(name,"\""+Application.ExecutablePath+"\" --quiet");
            else keyRun.DeleteValue(name,false);
        }
    }
    internal static void Apply(Options next) {
        var before=Preferences;
        bool start=before.StartWithWindows!=next.StartWithWindows;
        if(start)Startup(next.StartWithWindows);
        try {next.Save(prefsPath);} catch {
            if(start)Startup(before.StartWithWindows);
            if(!next.Enabled){Preferences=next;Preview.Clear();changed.Set();}
            throw;
        }
        Preferences=next;Preview.Clear();changed.Set();
    }
    static readonly string log = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Presence.log");
    static readonly ManualResetEvent stopping = new ManualResetEvent(false);
    static readonly AutoResetEvent reconnect = new AutoResetEvent(false);
    static volatile string status = "Looking for a running game";
    static volatile string detail = "Waiting for GTA VI in Vodka";
    static volatile string extra = "Watching for a game";
    static DateTime lastLog;
    static string previous = "";
    static void Log(string message)
    {
        try {
            DateTime now = DateTime.Now;
            if (previous == message && (now - lastLog).TotalSeconds < 120) return;
            previous = message; lastLog = now;
            FileInfo file = new FileInfo(log);
            if (file.Exists && file.Length > 128 * 1024) File.WriteAllText(log, "", Encoding.UTF8);
            File.AppendAllText(log, now.ToString("yyyy-MM-dd HH:mm:ss") + "   " + message + Environment.NewLine, Encoding.UTF8);
        } catch { }
    }
    internal static object Activity(Display view, long epoch, int level, Options p)
    {
        if(!p.Enabled || view==null || view.IsSimulation || string.IsNullOrWhiteSpace(view.Details))return null;
        var data = new Dictionary<string,object> {{"type",0},{"details",view.Details},{"instance",false}};
        if(view.State!="") data["state"]=view.State;
        if(p.Elapsed && !p.Minimal)data["timestamps"]=new { start=epoch };
        if(p.Artwork && !p.Minimal && level<2){
            var assets=new Dictionary<string,string>();
            assets["large_image"]=cover;
            if(view.Hover!="")assets["large_text"]=view.Hover;
            if(level==0){
                assets["large_url"]=profile;
                assets["small_image"]=Emoji(view.Actor,new[]{"marts="+p.Marts,"oraspong="+p.Oraspong});
                if(view.Badge!="")assets["small_text"]=view.Badge;
            }
            data["assets"]=assets;
        }
        return data;
    }
    static Rpc Connect()
    {
        string[] pipes = null;
        try { pipes = Directory.GetFiles(@"\\.\pipe\"); } catch { }
        for (int i = 0; i < 10 && !stopping.WaitOne(0); i++) {
            string candidate = "discord-ipc-" + i;
            if (pipes != null && Array.IndexOf(pipes, @"\\.\pipe\" + candidate) == -1) continue;
            try { return new Rpc(candidate); }
            catch (Exception problem) { Log("Handshake unavailable on " + candidate + " (" + problem.GetType().Name + ")."); }
        }
        return null;
    }
    static void Release(ref Rpc rpc, Session game, bool clear)
    {
        if (rpc == null) return;
        if (clear && game != null) {
            try { Log(rpc.Set(game.Pid, null)); }
            catch { Log("Connection ended while clearing activity."); }
        }
        try { rpc.Dispose(); } catch { }
        rpc = null;
    }
    internal static int WaitForReading(WaitHandle[] signals,int delay,Func<bool> fresh) {
        if(fresh==null)return WaitHandle.WaitAny(signals,delay);
        var timer=Stopwatch.StartNew();
        for(;;) {
            int remaining=delay-(int)timer.ElapsedMilliseconds;
            if(remaining<=0)return WaitHandle.WaitTimeout;
            int result=WaitHandle.WaitAny(signals,Math.Min(250,remaining));
            if(result!=WaitHandle.WaitTimeout || fresh())return result;
        }
    }
    static void Watch()
    {
        Session game = null;
        Rpc rpc = null;
        var clock = Stopwatch.StartNew();
        var gate=new PublicationGate();
        var signals = new WaitHandle[] { stopping, reconnect, changed };
        long scan = 0, connect = 0, lastSent = -100000, nextFull = 0;
        string sent = null;
        int backoff = 2, level = 0, updates = 0;
        bool refresh = false;
        Options active=null;
        Log("Watcher started. Waiting for a Vodka game session.");
        try {
            while (!stopping.WaitOne(0)) {
                long tick = clock.ElapsedMilliseconds;
                int interval=(int)PublicationGate.Interval;
                bool publishing=false;
                try {
                    var p=Preferences;
                    // An interval change alone needs no Discord clear or new connection.
                    if(active!=p && !refresh && p.SameDisclosure(active))active=p;
                    if (active!=p || refresh) {
                        Preview.Clear();
                        // Clear the prior connection before applying a new privacy policy.
                        Release(ref rpc,game,true);
                        if(game!=null && !p.Matches(game.Folder)) {game.Dispose();game=null;ActiveFolder="";}
                        active=p;level=0;sent=null;connect=0;scan=0;refresh=false;
                        detail="Applying settings";extra="";status="Updating presence";
                    }
                    // Keep the live inspector available locally, without any Discord IPC.

                    if (game != null && game.Exited) {
                        Release(ref rpc, game, true);
                        game.Dispose(); game = null;Preview.Clear();
                        scan = 0;
                        Log("Game ended. Watching for the next build.");
                    }
                    if (tick >= scan) {
                        scan = tick + 5000;
                        Session next = Session.Find(game,p);
                        if (next != game) {
                            Release(ref rpc, game, true);
                            if (game != null) game.Dispose();
                            game = next;ActiveFolder=next.Folder;
                            sent = null; level = 0; updates = 0; connect = 0; backoff = 2;
                            Log("Game detected.");
                        }
                    }
                    if (game == null) {
                        Preview.Clear();ActiveFolder="";status = !p.Enabled?"Sharing off · waiting for game":p.AutoBuild?"Waiting for GTA VI":"Waiting for selected build"; detail = p.AutoBuild?"Start any Vodka build to connect":"Start GTA VI in your selected folder"; extra = "Watching for a game";
                    } else {
                        Display view=game.Sample(DateTime.UtcNow,p);
                        Preview.Update(view,game.DiagnosticsFor(p),game.Extended,p,game.Motion);
                        if(!p.Enabled || Preferences!=p) {
                            status="Local preview · sharing off";detail=view.Details;extra=game.Diagnostics;
                        } else {
                            if (rpc == null && tick >= connect) {
                                status = "Connecting to Discord";
                                rpc = Connect();
                                if (rpc == null) {
                                    connect = tick + backoff * 1000;
                                    backoff = Math.Min(15, backoff * 2);
                                    Log("Waiting for local Discord.");
                                } else {
                                    sent = null;
                                    Log("Discord READY.");
                                }
                            }
                            if (rpc == null) {
                                status = "Waiting for Discord"; detail = view.Details; extra = "Retrying automatically";
                            } else {
                                rpc.Poll();
                                // A handshake or reconnect can take seconds. Re-read rather
                                // than publishing the card sampled before the connection.
                                if(sent==null || clock.ElapsedMilliseconds-tick>500){
                                    view=game.Sample(DateTime.UtcNow,p);
                                    Preview.Update(view,game.DiagnosticsFor(p),game.Extended,p,game.Motion);
                                }
                                string state=view.State;
                                string keyNow = view.Actor+"|"+view.Details+"|"+view.Badge+"|"+view.Hover+"|"+state;
                                if (level > 0 && tick >= nextFull) { level = 0; sent = null; }
                                long age = tick - lastSent;
                                string speed=view.VisibleSpeed(level);
                                interval=gate.Target(clock.ElapsedMilliseconds,speed,p,sent!=null);
                                if (!view.IsSimulation && Preferences==p && !game.Exited && gate.Ready(clock.ElapsedMilliseconds,interval) &&
                                    (sent == null || keyNow!=sent || age>=60000)) {
                                    gate.Mark(clock.ElapsedMilliseconds);
                                    publishing=true;
                                    string response = rpc.Set(game.Pid, Activity(view, game.Epoch, level, p));
                                    publishing=false;
                                    gate.Accepted(clock.ElapsedMilliseconds,speed);
                                    interval=(int)PublicationGate.Interval;
                                    if (sent == null || updates < 3 || updates % 60 == 0) {
                                        string kind = sent == null ? "Connected" : sent == keyNow ? "Refresh" : "Updated";
                                        Log(kind + " #" + (updates + 1) + " | " + response);
                                    }
                                    updates++; lastSent = clock.ElapsedMilliseconds; sent = keyNow; backoff = 2;
                                    status = "Connected to Discord";
                                    detail = view.Details + (state==""?"":Environment.NewLine+state);
                                    extra = game.Channel + (rpc.BadgeTooltipConfirmed && game.Performance!=""?" | "+game.Performance:"") + (!p.Artwork?"":rpc.ImageConfirmed?" | Artwork":" | Image unconfirmed");
                                }
                            }
                        }
                    }
                } catch (Exception problem) {
                    Preview.Clear();
                    Rpc.Rejected rejection = problem as Rpc.Rejected;
                    if(publishing || rejection!=null)gate.Failed(clock.ElapsedMilliseconds);
                    if (rejection != null) {
                        Log("Discord rejected activity (" + rejection.Code + ").");
                        if (level < 2 && (rejection.Code == 4000 || rejection.Code == 50035 || rejection.Code == 4002)) {
                            level++; nextFull = tick + 300000;
                        }
                    } else Log("Reconnecting after " + problem.GetType().Name + ".");
                    Release(ref rpc, game, false);
                    status = "Retrying Discord"; extra = "Automatic reconnect";
                    connect = clock.ElapsedMilliseconds + backoff * 1000;
                    backoff = Math.Min(15, backoff * 2);
                }
                Func<bool> fresh=null;
                if(game!=null && active!=null && active.QuickPreview && game.InVehicle)
                    fresh=()=>game.MotionChanged;
                int signal = WaitForReading(signals,gate.SleepMs(clock.ElapsedMilliseconds,interval),fresh);
                if (signal == 0) break;
                refresh = signal == 1;
            }
        } finally {
            Release(ref rpc, game, true);
            if (game != null) game.Dispose();
            Preview.Clear();
            Log("Watcher stopped.");
        }
    }
    [STAThread]
    static void Main(string[] args)
    {
        bool owner;
        using (var gate = new Mutex(true, key + "Instance", out owner))
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, key + "Status"))
        using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, key + "Stop"))
        using (var retry = new EventWaitHandle(false, EventResetMode.AutoReset, key + "Retry")) {
            if (!owner) {
                if (args.Length == 1 && args[0] == "--stop") quit.Set();
                else if (args.Length == 1 && args[0] == "--reconnect") retry.Set();
                else show.Set();
                return;
            }
            if (args.Length > 0 && args[0] == "--stop") return;
            Preferences=Options.Load(prefsPath);
            if(!File.Exists(prefsPath))try{Preferences.Save(prefsPath);}catch{Log("Unable to initialize settings.");}
            Application.EnableVisualStyles();
            using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var tray = new NotifyIcon())
            using (var menu = new ContextMenuStrip())
            using (var timer = new System.Windows.Forms.Timer()) {
                tray.Icon = icon; tray.Text = title;
                var heading = menu.Items.Add(title);
                heading.Enabled = false;
                var state = menu.Items.Add(detail);
                state.Enabled = false;
                var image = menu.Items.Add(extra);
                image.Enabled = false;
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Settings…",null,delegate{show.Set();});
                menu.Items.Add("Reconnect to Discord", null, delegate { reconnect.Set(); });
                menu.Items.Add("Exit and clear presence", null, delegate { Application.Exit(); });
                tray.ContextMenuStrip = menu;
                Action showStatus=delegate {try{Settings.Open();}catch(Exception problem){Log("Settings window error "+problem.GetType().Name);tray.ShowBalloonTip(4000,title,"Could not open Settings.",ToolTipIcon.Warning);}};
                tray.DoubleClick += delegate { showStatus(); };
                tray.Visible = true;
                Thread thread = new Thread(Watch) { IsBackground = true, Name = "Discord activity" };
                timer.Interval = 500;
                timer.Tick += delegate {
                    if (quit.WaitOne(0) || !thread.IsAlive) { Application.Exit(); return; }
                    if (show.WaitOne(0)) showStatus();
                    if (retry.WaitOne(0)) reconnect.Set();
                    string tooltip = "Vodka Presence  •  " + status;
                    if(tooltip.Length>63)tooltip=tooltip.Substring(0,63);
                    if (tray.Text != tooltip) tray.Text = tooltip;
                    heading.Text = status; state.Text = detail; image.Text = extra;
                };
                thread.Start(); timer.Start();
                if(args.Length==0 || args[0]=="--settings")show.Set();
                try { Application.Run(); }
                finally {
                    timer.Stop(); Settings.Close(); tray.Visible = false; stopping.Set();
                    thread.Join(6000);
                }
            }
            gate.ReleaseMutex();
        }
    }
}
