using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// Keep discovery and the build picker on the same allowlist. A launcher, updater,
// shader worker or native renderer cannot start a Discord game session.
internal static class VodkaBuild
{
    const string Pattern = @"vodka(?:-continued)?(?:[-_. ]v?\d+(?:\.\d+)*(?:[-_.][a-z\d]+)*)?";
    const RegexOptions CI = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    internal static readonly Regex ProcessName = new Regex(@"\A" + Pattern + @"\z", CI);
    internal static readonly Regex Executable = new Regex(@"\A" + Pattern + @"\.exe\z", CI);
    internal static readonly Regex Launcher = new Regex(@"\Avodka(?:-continued)?-launcher\.exe\z", CI);
    internal static bool Continued(string name) { return name.StartsWith("vodka-continued", StringComparison.OrdinalIgnoreCase); }
    internal static string Label(bool continued,string version) {
        return (continued ? "Vodka Continued" : "Vodka") + (version=="" ? "" : " "+version);
    }
    internal static string DetectVersion(string runner, bool continued) {
        string version = LaunchInfo.FileVersion(runner);
        return version != "" ? version : LaunchInfo.FileVersion(Path.Combine(Path.GetDirectoryName(runner),
            continued ? "vodka-continued-launcher.exe" : "vodka-launcher.exe"));
    }
}

internal sealed class LaunchInfo
{
    internal const string BuildPrefix = @"vodka(?:[-_ ]continued)?:\s+vodka(?:[-_ ]continued)? build version=";
    internal static readonly Regex LogMarker = new Regex(BuildPrefix, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.RightToLeft);
    internal string Version = "", ConsoleMode = "", Resolution = "";
    internal bool TitleMatched, ConflictingTitle;
    [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern IntPtr CommandLineToArgvW(string command, out int argc);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr ptr);
    internal static bool IsGtaCommand(string text)
    {
        if (String.IsNullOrEmpty(text)) return false;
        // Only the game execution verb. Never claim shader preparation as play.
        int count;
        IntPtr argv = CommandLineToArgvW(text.TrimStart(), out count);
        if (argv == IntPtr.Zero) return false;
        try {
            if (count < 4) return false;
            Func<int,string> arg = i => Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size));
            if (!arg(1).Equals("run", StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(arg(2), @"(?:^|[\\/])game_scarlett_master\.exe$", RegexOptions.IgnoreCase)) return false;
            for (int i = 3; i < count; i++) {
                string flag = arg(i);
                if (flag == "--") break;
                if (flag.Equals("--execute", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        } finally { LocalFree(argv); }
    }
    internal static string Command(int pid)
    {
        try {
            using (var search = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid)) {
                search.Options.Timeout = TimeSpan.FromSeconds(2);
                using (var results = search.Get()) foreach (ManagementObject obj in results) {
                    using (obj) return obj["CommandLine"] as string;
                }
            }
        } catch { }
        return null;
    }
    internal static string CleanVersion(string version)
    {
        Match match = Regex.Match(version ?? "", @"^\s*[vV]?(\d{1,5}(?:\.\d{1,5}){1,3}(?:[-+][A-Za-z0-9._-]{1,24})?)(?:\s|$)");
        return match.Success && !Regex.IsMatch(match.Groups[1].Value, @"^0(?:\.0)+$") ? match.Groups[1].Value : "";
    }
    internal static string FileVersion(string path)
    {
        try {
            var info = FileVersionInfo.GetVersionInfo(path);
            string version = CleanVersion(info.ProductVersion);
            if (version == "") version = CleanVersion(info.FileVersion);
            return version;
        } catch { return ""; }
    }
    static string ReadPart(FileStream f, long offset, int count)
    {
        byte[] chunk = new byte[count];
        f.Position = offset;
        int n = 0;
        while (n < count) {
            int read = f.Read(chunk, n, count - n);
            if (read == 0) break;
            n += read;
        }
        return Encoding.UTF8.GetString(chunk, 0, n);
    }
    // Search backwards, once per attachment. Never follow a stale folder label.
    internal static LaunchInfo ReadLog(string file, DateTime start)
    {
        try {
            using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                long end = f.Length;
                long bound = Math.Max(0, end - 128L * 1024 * 1024);
                const string marker = "build version=";
                for (long right = end; right > bound; right -= 262144) {
                    long left = Math.Max(0, right - 262144);
                    string block = ReadPart(f, left, (int)(Math.Min(right + 64, end) - left));
                    if (block.IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Match found = LogMarker.Match(block);
                    if (!found.Success) continue;
                    int pos = found.Index;
                    long begin = Math.Max(0, left + Encoding.UTF8.GetByteCount(block.Substring(0, pos)) - 120);
                    string segment = ReadPart(f, begin, (int)Math.Min(end - begin, 262144));
                    return Parse(segment, start);
                }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return new LaunchInfo();
    }
    internal static LaunchInfo Parse(string segment, DateTime start)
    {
        var info = new LaunchInfo();
        Match build = Regex.Match(segment, @"(?im)(\d{4}-\d\d-\d\dT[\d:.]+Z)\s+[\w ]+\s+" + BuildPrefix + @"""([^""]+)""", RegexOptions.RightToLeft);
        DateTimeOffset stamp;
        if (!build.Success || !DateTimeOffset.TryParse(build.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out stamp)
            || Math.Abs((stamp.UtcDateTime - start.ToUniversalTime()).TotalSeconds) > 8) return info;
        string current = Regex.Split(segment.Substring(build.Index + build.Length), @"(?im)^\[launcher\] Play\b|" + BuildPrefix)[0];
        Match title = Regex.Match(current, @"(?im)^(?:\[stdout\]\s*)?title\s+([A-F0-9]{8}),\s+storage\b");
        if (!title.Success) return info;
        info.TitleMatched = title.Groups[1].Value.Equals("7952987A", StringComparison.OrdinalIgnoreCase);
        info.ConflictingTitle = !info.TitleMatched;
        if (!info.TitleMatched) return info;
        info.Version = CleanVersion(build.Groups[2].Value);
        info.ConsoleMode = Regex.Match(current, @"(?m)^(?:\[stdout\]\s*)?console\s+(Xbox Series [SX])\b").Groups[1].Value;
        info.Resolution = Regex.Match(current, @"(?m)^(?:\[stdout\]\s*)?(?:resolution\s+[^:\r\n]+:\s+|ui layout\s+output\s+)(\d{3,5}x\d{3,5})\b").Groups[1].Value;
        return info;
    }
    internal string Display
    {
        get {
            switch (Resolution) {
                case "3840x2160": return "4K";
                case "2560x1440": return "1440p";
                case "1920x1080": return "1080p";
                case "1280x720": return "720p";
                default: return Resolution;
            }
        }
    }
}

// Observe only fresh UI open/close signals. No song, artist, account or playlist fields.
internal sealed class RadioUi
{
    readonly string path;
    readonly DateTime started;
    long offset = -1;
    string context = "";
    DateTime expires;
    internal RadioUi(string file, DateTime start)
    {
        path = file; started = start;
        try { offset = new FileInfo(path).Length; } catch { }
    }
    internal string Update(DateTime now)
    {
        try {
            FileInfo info = new FileInfo(path);
            if (info.Exists && info.LastWriteTimeUtc >= started && info.Length != offset) {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                    if (offset < 0 || offset > f.Length) { offset = 0; context = ""; }
                    f.Position = Math.Max(offset, f.Length - 32768);
                    using (var r = new StreamReader(f)) {
                        string line;
                        while ((line = r.ReadLine()) != null) {
                            if (line.StartsWith("[INFO] vice-phone: opened")) {
                                context = line.Contains("(vehicle,") ? "Vice Air in car" : line.Contains("(on foot,") ? "Vice Air on foot" : "Vice Air phone";
                                expires = now.AddSeconds(40);
                            } else if (line.StartsWith("[INFO] radio HUD fit: car wheel")) {
                                context = "Radio wheel"; expires = now.AddSeconds(12);
                            } else if (line.StartsWith("[INFO] vice-phone: closed") || line.StartsWith("[INFO] custom-radio: car radio off")
                                    || line.StartsWith("[INFO] custom-radio: out of the car")) context = "";
                        }
                        offset = f.Position;
                    }
                }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return now < expires ? context : "";
    }
}

internal sealed class Session : IDisposable
{
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    static readonly int desktop = Process.GetCurrentProcess().SessionId;
    readonly bool continued;
    static readonly Dictionary<long, DateTime> ignored = new Dictionary<long, DateTime>();
    readonly Process game;
    readonly DateTime started;
    readonly string folder;
    readonly RadioUi radio;
    readonly Signal live;
    readonly ActivityFilter filter=new ActivityFilter();
    internal bool Extended {get{return live.HasExtension;}}
    internal bool Motion {get{return live.HasMotion;}}
    internal bool MotionChanged {get{return live.MotionChanged;}}
    internal bool InVehicle {get{return live.InVehicle;}}
    internal string DiagnosticsFor(Options p){
        if(p.Minimal || live.Extra==null || live.Menu!=0)return Diagnostics;
        var data=live.Extra;
        if(data.ActiveActor==0)return "Vice Air v6  ·  Waiting for active gameplay";
        var labels=new List<string>{live.HasMotion?"Vice Air v7":"Vice Air v6"};
        if(p.Wanted && data.Stars>=0){
            labels.Add(data.Stars+" wanted "+(data.Stars==1?"star":"stars"));
            if(data.Pursuit)labels.Add("pursuit confirmed");
        }
        if(p.Character && p.Health && data.Health>=0)labels.Add("HP "+data.Health+"%");
        if(p.TimeOfDay && data.Hour>=0)labels.Add(data.Hour.ToString("00")+":00 in game");
        return string.Join("  ·  ",labels);
    }
    internal string Diagnostics {
        get {
            if(live.Menu!=0)return "Menu detected. Gameplay readings are hidden.";
            if(live.Extra!=null)return "Vice Air v5 + v6  ·  Fresh gameplay readings";
            if(!live.Fresh && live.SeenBridge)return "Waiting for a fresh game frame. Old readings are hidden.";
            if(live.HasExtension)return "Vice Air v5  ·  Waiting for a matching v6 frame";
            if(live.Current)return "Vice Air v5  ·  Extra readings need the optional v6 radio build.";
            return live.SeenBridge?"Vice Air v4  ·  Compatibility mode":"Waiting for Vice Air  ·  No gameplay readings yet";
        }
    }
    readonly Idle idle = new Idle();
    internal string Performance {get; private set;}
    internal Display View=new Display();
    internal string Channel {get {return live.Current?"Vice Air":live.SeenBridge?"Vice Air • compatibility":live.Waiting?"Waiting for gameplay":"Media fallback";}}
    internal string Folder {get{return folder;}}
    LaunchInfo info;
    readonly FrameRates rates;
    DateTime retry;
    int attempts;
    internal string Build { get { return VodkaBuild.Label(continued, info.Version); } }
    internal string Summary { get { return Build + (info.Display == "" ? "" : " • " + info.Display); } }
    internal bool FromLog { get; private set; }
    internal int Pid { get { return game.Id; } }
    internal long Epoch { get { return (long)(started - new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalSeconds; } }
    internal bool Exited { get { try { return game.HasExited; } catch { return true; } } }
    internal static bool Runner(string processName) { return !String.IsNullOrEmpty(processName) && VodkaBuild.ProcessName.IsMatch(processName); }
    internal static bool Confirm(string cmd, LaunchInfo evidence, string title)
    {
        if (evidence.ConflictingTitle) return false;
        if (!String.IsNullOrWhiteSpace(cmd)) return LaunchInfo.IsGtaCommand(cmd);
        return evidence.TitleMatched && Regex.IsMatch(title ?? "", @"^\s*Americas\s*\|\s*VODKA\b", RegexOptions.IgnoreCase);
    }
    Session(Process p, DateTime start, string dir, LaunchInfo evidence)
    {
        game = p; started = start; folder = dir; info = evidence;
        continued = VodkaBuild.Continued(p.ProcessName);
        radio = new RadioUi(Path.Combine(dir, "vise.log"), start);
        live = new Signal(p.Id,dir,start);
        rates = new FrameRates(dir,start);

        FromLog = info.TitleMatched && info.Version != "";
        if (info.Version == "") info.Version = VodkaBuild.DetectVersion(p.MainModule.FileName,continued);
        retry = DateTime.UtcNow.AddSeconds(5);
    }
    internal static Session Find(Session current,Options options)
    {
        var now = DateTime.UtcNow;
        if (ignored.Count > 64) ignored.Clear();
        Session best = current;
        foreach (Process p in Process.GetProcesses()) {
            bool keep = false;
            try {
                if (!Runner(p.ProcessName) || p.SessionId != desktop || (current != null && current.Pid == p.Id)) continue;
                DateTime start = p.StartTime.ToUniversalTime();
                if (best != null && start <= best.started) continue;
                DateTime until;
                long key = start.Ticks ^ p.Id;
                if (ignored.TryGetValue(key, out until) && now < until) continue;
                string cmd = LaunchInfo.Command(p.Id);
                if (!String.IsNullOrWhiteSpace(cmd) && !LaunchInfo.IsGtaCommand(cmd)) { ignored[key] = now.AddMinutes(5); continue; }
                string dir = Path.GetDirectoryName(p.MainModule.FileName);
                if(!options.Matches(dir))continue;
                LaunchInfo info = LaunchInfo.ReadLog(Path.Combine(dir, "logs", "launcher.log"), start);
                if (!Confirm(cmd, info, p.MainWindowTitle) || p.HasExited) { ignored[key] = now.AddSeconds(10); continue; }
                Session found = new Session(p, start, dir, info);
                if (best != null && best != current) best.Dispose();
                best = found; keep = true;
            } catch (Exception) { /* A runner may close during enumeration. */ }
            finally { if (!keep) p.Dispose(); }
        }
        return best;
    }
    internal Display Sample(DateTime now,Options options)
    {
        if (now >= retry && attempts < 3 && (!FromLog || info.Resolution == "")) {
            attempts++; retry = now.AddSeconds(10 * attempts);
            var next = LaunchInfo.ReadLog(Path.Combine(folder, "logs", "launcher.log"), started);
            if (next.TitleMatched) {
                if (next.Version == "") next.Version = info.Version;
                else FromLog = true;
                info = next;
            }
        }
        game.Refresh();
        IntPtr window = game.MainWindowHandle;
        string screen = radio.Update(now);
        bool minimized=window!=IntPtr.Zero && IsIconic(window);
        live.Update(options);
        Performance="";
        if(minimized || !options.Performance)rates.Reset();
        else Performance=rates.Sample(now,game.MainWindowTitle,FrameRates.Foreground(game.Id),info.TitleMatched);
        if (screen == "") screen = (window == IntPtr.Zero && (now - started).TotalSeconds < 100) ? "Starting GTA VI" : "In game";
        if(live.Waiting)screen="Waiting for gameplay";
        bool away=idle.Check(options.ShowAfk);
        bool loading=screen=="Waiting for gameplay" || screen=="Starting GTA VI";
        var activity=filter.Observe(live.Extra,(long)Signal.GetTickCount64(),away || minimized || loading || live.Menu!=0);
        activity.Loading=loading;
        View=Display.Render(options,live.Actor,live.Mode,live.Menu,live.Audio,screen,Summary,info.ConsoleMode,Performance==""?"":" • "+Performance,minimized,away,activity);
        return View;
    }
    public void Dispose() { live.Dispose(); game.Dispose(); }
}
