using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

// An unparseable product tag exercises fallback to this executable's file version.
[assembly: AssemblyInformationalVersion("development")]
[assembly: AssemblyFileVersion("5.4.3.2")]

internal static class SessionTest
{
    static int checks, failures;
    static readonly DateTime Start = DateTime.UtcNow.AddMinutes(-5);
    static readonly Encoding Utf8 = new UTF8Encoding(false);
    const string Cmd = "\"E:\\Test Builds\\vodka.exe\" run \"E:\\Test Game\\game_scarlett_master.exe\" --execute";
    const string Title = "Americas | VODKA | 60 FPS";
    const string Game = "[stdout] title 7952987A, storage private\r\n";
    const string Screen = "[stdout] console Xbox Series X\r\n[stdout] resolution output: 3840x2160\r\n";

    static void Check(bool ok, string label)
    {
        checks++;
        if (!ok) { failures++; Console.Error.WriteLine("FAIL: " + label); }
    }

    static string Build(int delta, string version)
    {
        return Start.AddSeconds(delta).ToString("o", CultureInfo.InvariantCulture)
            + " INFO vodka: vodka build version=\"" + version + "\"\r\n";
    }

    static LaunchInfo Read(string path, string text)
    {
        File.WriteAllText(path, text, Utf8);
        return LaunchInfo.ReadLog(path, Start);
    }

    static void Logs(string path)
    {
        Check(!LaunchInfo.ReadLog(path, Start).TitleMatched, "missing launcher log");
        string fresh = Build(1, "v2.8.4-beta.2") + Game + Screen;
        string stale = Build(-120, "1.5.1") + Game + Screen;
        var old = Read(path, stale);
        Check(!old.TitleMatched && !old.ConflictingTitle && old.Version == "" && old.Display == "", "stale launch");
        Check(!Read(path, Build(30, "2.0") + Game).TitleMatched, "unrelated later launch");
        var latest = Read(path, stale + "[launcher] Play\r\n" + fresh);
        Check(latest.TitleMatched && latest.Version == "2.8.4-beta.2", "latest timely GTA launch");
        Check(latest.ConsoleMode == "Xbox Series X" && latest.Display == "4K", "console and resolution");
        Check(Read(path, Build(0, "2.0") + Game + "ui layout output 2560x1440\r\n").Display == "1440p",
              "layout resolution fallback");
        Check(!Read(path, Build(0, "2.0") + "[launcher] Play\r\n" + Game).TitleMatched, "no title across Play boundary");
        Check(!Read(path, fresh + Build(0, "2.9.0")).TitleMatched, "incomplete new launch does not reuse title");
        var wrong = Read(path, Build(0, "2.0") + Game.Replace("7952987A", "DEADBEEF") + Screen);
        Check(wrong.ConflictingTitle && !wrong.TitleMatched && wrong.Version == "", "other game");
        Check(!Session.Confirm(Cmd, wrong, Title), "title conflict overrides command");
        Check(Session.Confirm(null, latest, Title), "window plus log fallback");
        Check(!Session.Confirm(null, latest, "Other application") && !Session.Confirm(null, old, Title),
              "fallback needs both signals");
        Check(!Session.Confirm("vodka.exe prepare", latest, Title), "non-run command veto");
        Check(Session.Confirm(Cmd, old, ""), "valid command when log is stale");
        foreach(string module in new[]{"vodka_continued", "vodka-continued", "vodka"}) {
            var fork = Read(path, stale + fresh.Replace("vodka: vodka build", module+": vodka build"));
            Check(fork.TitleMatched && fork.Display=="4K" && fork.Version=="2.8.4-beta.2", "continued "+module+" launcher log");
        }
        Check(Read(path,fresh.Replace("vodka: vodka build","vodka_continued: Vodka Continued build")).TitleMatched,
              "continued label");
        Check(!Read(path, fresh+Build(1,"1.1.2").Replace("vodka:", "vodka_continued:")).TitleMatched, "fork does not leak old session");
        var compact = Read(path, Build(-120, "1.0") + Game + fresh);
        Check(compact.TitleMatched && compact.Version == "2.8.4-beta.2", "adjacent short launches use newest build");
        var retry = Read(path, Build(-120, "1.0") + fresh);
        Check(retry.TitleMatched && retry.Version == "2.8.4-beta.2", "ignore immediately preceding abandoned build");
        int suffix = Utf8.GetByteCount(fresh.Substring(fresh.IndexOf("vodka build", StringComparison.Ordinal)));
        var split = Read(path, "☀\r\n" + fresh + new string('x', 262144 - suffix + 7));
        Check(split.TitleMatched && split.Version == "2.8.4-beta.2", "marker split across 256 KiB boundary");
        var unsafeVersion = Read(path, Build(0, @"E:\private\build") + Game);
        Check(unsafeVersion.TitleMatched && unsafeVersion.Version == "", "path never becomes build label");
    }

    static void Versions(string folder)
    {
        foreach (string value in new[] { null, "", "0.0.0.0", "private", "123456.2", "1.2/path", "1.2@account", "123" })
            Check(LaunchInfo.CleanVersion(value) == "", "reject invalid version " + value);
        Check(LaunchInfo.CleanVersion(" v2.3.4+build.5 (local path)") == "2.3.4+build.5", "remove private metadata");
        Check(LaunchInfo.FileVersion(Path.Combine(folder, "absent.exe")) == "", "missing executable");
        Check(LaunchInfo.FileVersion(Assembly.GetExecutingAssembly().Location) == "5.4.3.2", "file version fallback");
        // Only attach to this synthetic test process, never enumerate desktop processes.
        var constructor = typeof(Session).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
            new Type[] { typeof(Process), typeof(DateTime), typeof(string), typeof(LaunchInfo) }, null);
        using (var current = Process.GetCurrentProcess())
        using (var session = (Session)constructor.Invoke(new object[] {
            current, Start, folder, new LaunchInfo { TitleMatched = true } }))
        {
            Check(session.Build == "Vodka 5.4.3.2", "missing log version falls back to runner");
            Check(!session.FromLog, "runner version does not claim log provenance");
        }
    }

    static void Commands()
    {
        foreach (string runner in new[] { "vodka", "Vodka-v1.2.3", "vodka_5.12.1-beta", "VODKA 1.0" })
            Check(Session.Runner(runner), "runner " + runner);
        foreach (string other in new[] { "vodka-launcher", "vodka-updater", "vodka.exe", "vodka-presence", "other-vodka", "vodka-1.0 helper" })
            Check(!Session.Runner(other), "exclude " + other);
        foreach(string fork in new[]{"vodka-continued", "VODKA-CONTINUED", "vodka-continued-1.1.2", "vodka-continued-v1.1.2-beta"}){
            Check(Session.Runner(fork) && VodkaBuild.Continued(fork),"continued runner "+fork);
            Check(LaunchInfo.IsGtaCommand(Cmd.Replace("vodka.exe",fork+".exe")), "continued run "+fork);
        }
        foreach(string other in new[]{"vodka-native", "vodka-continued-launcher", "vodka-continued-updater", "vodka-continued.exe", "vodka-continued-plugin", "vodka-continued-beta", "other-vodka-continued"})
            Check(!Session.Runner(other), "exclude "+other);
        Check(!Session.Confirm("\"E:\\Test Builds\\vodka-continued-launcher.exe\" --play",
            new LaunchInfo{TitleMatched=true}, Title), "launcher play alone is not gameplay");
        Check(VodkaBuild.Label(true,"1.1.2")=="Vodka Continued 1.1.2" && VodkaBuild.Label(false,"0.9.2")=="Vodka 0.9.2","runtime names");
        Check(LaunchInfo.IsGtaCommand(Cmd), "quoted paths with spaces");
        Check(LaunchInfo.IsGtaCommand("vodka.exe RUN GAME_SCARLETT_MASTER.EXE --EXECUTE -- foo"), "case and game arguments");
        Check(!LaunchInfo.IsGtaCommand(Cmd.Replace("--execute", "--label \"text --execute text\"")),
              "quoted argument text isn't the execute flag");
        foreach (string bad in new[] { null, "", Cmd.Replace(" run ", " compile "), Cmd.Replace("--execute", "--prepare"),
            Cmd.Replace("--execute", "-- --execute"), Cmd.Replace("--execute", "--execute-later"),
            Cmd.Replace("game_scarlett", "other_game_scarlett"), Cmd.Replace(".exe\"", ".exe.bak\"") })
            Check(!LaunchInfo.IsGtaCommand(bad), "reject unrelated or non-executing command " + bad);
    }

    static void Radio(string path)
    {
        DateTime now = DateTime.UtcNow;
        const string secret = "private track, artist, account and playlist";
        const string open = "[INFO] vice-phone: opened (vehicle, " + secret + ")\r\n";
        File.WriteAllText(path, open, Utf8);
        var ui = new RadioUi(path, Start);
        Check(ui.Update(now) == "", "ignore historical radio events");
        File.AppendAllText(path, "[INFO] now playing: " + secret + "\r\n", Utf8);
        Check(ui.Update(now) == "", "song and account metadata ignored");
        File.AppendAllText(path, open, Utf8);
        Check(ui.Update(now) == "Vice Air in car", "vehicle label only");
        Check(ui.Update(now.AddSeconds(39)) == "Vice Air in car" && ui.Update(now.AddSeconds(40)) == "", "phone timeout");
        File.AppendAllText(path, open.Replace("vehicle", "on foot"), Utf8);
        Check(ui.Update(now.AddSeconds(41)) == "Vice Air on foot", "pedestrian label only");
        File.AppendAllText(path, "[INFO] vice-phone: closed\r\n", Utf8);
        Check(ui.Update(now.AddSeconds(42)) == "", "close clears phone");
        File.AppendAllText(path, "[INFO] radio HUD fit: car wheel " + secret + "\r\n", Utf8);
        Check(ui.Update(now.AddSeconds(43)) == "Radio wheel" && ui.Update(now.AddSeconds(55)) == "", "radio wheel and timeout");
        File.WriteAllText(path, "[INFO] vice-phone: opened " + secret + "\r\n", Utf8);
        Check(ui.Update(now.AddSeconds(56)) == "Vice Air phone", "rotated log and unknown context");
        File.AppendAllText(path, "[INFO] custom-radio: out of the car\r\n", Utf8);
        Check(ui.Update(now.AddSeconds(57)) == "", "vehicle exit clears context");
        File.AppendAllText(path, open + "[INFO] custom-radio: car radio off\r\n", Utf8);
        Check(ui.Update(now.AddSeconds(58)) == "", "latest event wins");
    }

    public static int Main()
    {
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "session-test-" + Guid.NewGuid().ToString("N"));
        string launcher = Path.Combine(folder, "launcher.log"), radio = Path.Combine(folder, "vise.log");
        Directory.CreateDirectory(folder);
        try
        {
            // Read a second copy of this test assembly to exercise runner metadata
            // without relying on an installed launcher or an external download.
            string runner=Path.Combine(folder,"vodka-continued.exe");
            string forkLauncher=Path.Combine(folder,"vodka-continued-launcher.exe");
            try {
                File.Copy(Assembly.GetExecutingAssembly().Location, forkLauncher);
                Check(VodkaBuild.DetectVersion(runner,true)=="5.4.3.2","missing runner uses synthetic launcher metadata");
                File.Copy(Assembly.GetExecutingAssembly().Location, runner);
                Check(VodkaBuild.DetectVersion(runner,true)=="5.4.3.2","synthetic runner version");
                Check(Options.ResolveFolder(forkLauncher)==folder && Options.ResolveFolder(runner)==folder,"select synthetic Continued package");
            } finally {
                File.Delete(runner);
                File.Delete(forkLauncher);
            }
            Commands();
            Logs(launcher);
            Versions(folder);
            Radio(radio);
            Console.WriteLine("{0} checks, {1} failures", checks, failures);
            return failures == 0 ? 0 : 1;
        }
        finally
        {
            File.Delete(launcher);
            File.Delete(radio);
            Directory.Delete(folder);
        }
    }
}
