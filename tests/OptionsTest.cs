using System;
using System.IO;
using System.Text;

internal static class OptionsTest
{
    static int checks;
    static void Check(bool ok, string name)
    {
        checks++;
        if (!ok) throw new InvalidOperationException(name);
    }
    static void Damaged(string file, string json, string name)
    {
        File.WriteAllText(file, json);
        var options = Options.Load(file);
        Check(!options.Enabled && !options.StartWithWindows && !options.AutoBuild, name);
    }
    static void Exercise(string root)
    {
        string file = Path.Combine(root, "Settings.json");
        string emoji = Path.Combine(root, "Emoji.txt");
        const string marts = "123456789012345678", oraspong = "234567890123456789";
        var options = Options.Load(file);
        Check(!options.Enabled && options.Track && options.Artist && options.Station && options.YouTube &&
              options.Character && options.Mode && options.Emojis && options.Artwork && options.Performance &&
              options.Elapsed && options.Build && options.AutoBuild && !options.StartWithWindows, "initial defaults");
        Check(options.Marts == "" && options.Oraspong == "" && options.Folder == "", "empty optional strings");
        Check(options.Matches("anything"), "automatic selection");
        var copy = options.Copy();
        copy.Enabled = true;
        Check(!options.Enabled && copy.Enabled, "independent copy");
        File.WriteAllText(emoji, "marts=bad\r\noraspong=①②③\r\n");
        options = Options.Load(file);
        Check(options.Marts == "" && options.Oraspong == "", "unsafe legacy IDs ignored");
        File.WriteAllText(emoji, "Marts = " + marts + "\r\noraspong=" + oraspong + "\r\n", Encoding.UTF8);
        options = Options.Load(file);
        Check(options.Marts == marts && options.Oraspong == oraspong, "legacy migration");
        options.Marts = "";
        options.Save(file);
        Check(Options.Load(file).Marts == "", "no repeated migration");

        string build = Path.Combine(root, "Édition & 1.0");
        string runner = Path.Combine(build, "runtime");
        string game = Path.Combine(runner, "vodka.exe");
        string launcher = Path.Combine(runner, "vodka-launcher.exe");
        string fake = Path.Combine(runner, "vodka-updater.exe");
        Directory.CreateDirectory(runner);
        File.WriteAllText(launcher, "");
        File.WriteAllText(fake, "");
        Check(Options.ResolveFolder(build) == "" && Options.ResolveFolder(launcher) == "", "launcher alone");
        File.WriteAllText(game, "");
        Check(Options.ResolveFolder(build) == runner, "parent");
        Check(Options.ResolveFolder(launcher) == runner, "launcher");
        Check(Options.ResolveFolder(game) == runner, "runner");
        Check(Options.ResolveFolder("\"" + runner + "\\\"") == runner, "quoted folder");
        Check(Options.ResolveFolder(fake) == "", "unrelated executable");
        Check(Options.ResolveFolder(null) == "" && Options.ResolveFolder(".") == "" &&
              Options.ResolveFolder("bad\0path") == "" && Options.ResolveFolder("C:foo") == "", "invalid paths");
        options.Enabled = true;
        options.AutoBuild = false;
        options.Folder = build;
        options.Track = options.Station = options.Mode = options.Emojis = options.Elapsed = false;
        options.StartWithWindows = true;
        options.Save(file);
        var restored = Options.Load(file);
        Check(restored.Folder == runner && !restored.AutoBuild && restored.Enabled, "manual selection retained");
        Check(!restored.Track && !restored.Station && !restored.Mode && !restored.Emojis && !restored.Elapsed &&
              restored.Artist && restored.Character && restored.Performance && restored.Build && restored.StartWithWindows,
              "settings round trip");
        Check(restored.Matches(runner.ToUpperInvariant() + "\\") && !restored.Matches(build), "manual exact path");
        string continued=Path.Combine(root,"Vodka Continued");
        Directory.CreateDirectory(continued);
        string forkLauncher=Path.Combine(continued, "vodka-continued-launcher.exe");
        string forkRunner=Path.Combine(continued, "vodka-continued.exe");
        File.WriteAllText(forkLauncher, "");
        Check(Options.ResolveFolder(forkLauncher)=="","launcher alone is not a runnable Continued build");
        File.WriteAllText(forkRunner, "");
        Check(Options.ResolveFolder(forkLauncher)==continued && Options.ResolveFolder(forkRunner)==continued &&
              Options.ResolveFolder(continued)==continued, "choose Continued launcher, runner or folder");
        var custom=new Options { Enabled=true, AutoBuild=false, Folder=forkLauncher };
        string forkPath=Path.Combine(continued,"manual.json");
        custom.Save(forkPath);
        var fork=Options.Load(forkPath);
        Check(fork.Enabled && !fork.AutoBuild && fork.Folder==continued && fork.Matches(continued) && !fork.Matches(runner),"manual Continued persisted");
        Check(new Options().Matches(continued) && new Options().Matches(runner),"auto accepts both builds");
        string other = Path.Combine(root, "other");
        Directory.CreateDirectory(other);
        string versioned = Path.Combine(other, "Vodka-v0.9.4-beta.1.exe");
        File.WriteAllText(versioned, "");
        Check(Options.ResolveFolder(versioned) == other && Options.ResolveFolder(other) == other, "versioned runner");
        Check(!restored.Matches(other), "no fallback to another valid runtime");
        File.Delete(game);
        restored = Options.Load(file);
        Check(!restored.Enabled && !restored.AutoBuild && restored.Folder == runner && !restored.Matches(runner), "unavailable path retained");
        File.WriteAllText(game, "");
        Check(restored.Matches(runner) && !restored.Enabled, "path revalidated without enabling");
        options.Folder = "";
        options.Save(file);
        Check(!Options.Load(file).Enabled && !Options.Load(file).AutoBuild, "missing manual path is not automatic");

        var standard = new Options { Marts = "bad.example", Oraspong = "1234" };
        standard.Save(file);
        var normalized = Options.Load(file);
        Check(normalized.Marts == "" && normalized.Oraspong == "" && normalized.Enabled, "invalid ID normalization");
        string json = File.ReadAllText(file);
        string legacy=json.Replace("\"ShowAfk\":true,","").Replace(",\"ShowAfk\":true","");
        File.WriteAllText(file,legacy.Replace("\"Track\":true","\"Track\":false"));
        var upgraded=Options.Load(file);
        Check(json!=legacy && upgraded.Enabled && !upgraded.Track && upgraded.ShowAfk,"3.1 preferences preserved");
        Damaged(file,legacy.Replace("\"Track\":true,",""),"missing legacy property");
        Damaged(file, "", "empty");
        Damaged(file, "{}", "no fields");
        Damaged(file, "{\"Enabled\":true}", "missing fields");
        Damaged(file, json.Substring(0, json.Length - 1), "truncated");
        Damaged(file, json.Replace("\"Enabled\":true", "\"Enabled\":\"true\""), "coercion");
        Damaged(file, json.Replace("\"Marts\":\"\"", "\"Marts\":\"bad\""), "malformed ID");
        Damaged(file, json.Replace("\"Folder\":\"\"", "\"Folder\":\"..\""), "relative folder");
        Damaged(file, json.Insert(1, "\"Enabled\":false,"), "duplicate key");
        Damaged(file, json.Insert(1, "\"Unexpected\":false,"), "unknown key");
        Damaged(file, json.Insert(json.Length - 1, ","), "trailing comma");
        Damaged(file, new string(' ', 70000) + json, "too large");
        File.WriteAllBytes(file, new byte[] { 0xFF, 0xFF });
        Check(!Options.Load(file).Enabled, "invalid encoding");
        standard.Enabled = false;
        standard.Save(file);
        string previous = File.ReadAllText(file);
        bool rejected = false;
        using (var locked = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read)) {
            try { new Options().Save(file); }
            catch (IOException) { rejected = true; }
            catch (UnauthorizedAccessException) { rejected = true; }
        }
        Check(rejected && File.ReadAllText(file) == previous && !Options.Load(file).Enabled, "failed replacement retains previous settings");
        Check(Directory.GetFiles(root, "*.tmp").Length == 0, "temporary file cleanup");
        for (int i = 0; i < 20; i++) {
            standard.Enabled = i % 2 == 0;
            standard.Save(file);
            Check(Options.Load(file).Enabled == standard.Enabled, "repeated save " + i);
        }
    }

    public static int Main()
    {
        string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\') + "\\";
        string folder = Path.GetFullPath(Path.Combine(temp, "VodkaPresence-Options-" + Guid.NewGuid().ToString("N")));
        if (!folder.StartsWith(temp, StringComparison.OrdinalIgnoreCase) || Directory.Exists(folder)) return 2;
        Directory.CreateDirectory(folder);
        try {
            Exercise(folder);
            Console.WriteLine("Options: {0} checks passed", checks);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("Options test failed: " + ex.Message);
            return 1;
        } finally {
            if (Path.GetDirectoryName(folder) + "\\" == temp && Path.GetFileName(folder).StartsWith("VodkaPresence-Options-"))
                Directory.Delete(folder, true);
        }
    }
}
