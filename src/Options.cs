using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

internal sealed class Options
{
    public bool Enabled = true, Track = true, Artist = true, Station = true, YouTube = true;
    public bool Character = true, Mode = true, Emojis = true, Artwork = true;
    public bool Performance = true, Elapsed = true, Build = true, AutoBuild = true;
    public bool Wanted=true, Specific=true, Chapter=true, Health=true, Hangout=false, Minimal=false;
    public bool Vehicle=true, TimeOfDay=true, Weather=true;
    public bool Speed=true, Metric=false;
    public string LocalRefresh="Fast", DiscordRefresh="5s";
    internal bool QuickPreview { get{return LocalRefresh=="Fast" && Vehicle && Speed && !Minimal;} }
    internal int SpeedInterval {get{return DiscordRefresh=="5s"?5000:DiscordRefresh=="10s"?10000:15000;}}
    bool RefreshValid() {
        return (LocalRefresh=="Fast" || LocalRefresh=="Normal") &&
               (DiscordRefresh=="5s" || DiscordRefresh=="10s" || DiscordRefresh=="15s");
    }
    public bool StartWithWindows = false, ShowAfk = true;
    public string Folder = "", Marts = "", Oraspong = "";

    const int SizeLimit = 65536;
    static readonly object Gate = new object();
    static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    static readonly FieldInfo[] Fields = typeof(Options).GetFields(BindingFlags.Instance | BindingFlags.Public);
    // JavaScriptSerializer otherwise accepts duplicate keys and coerces strings to booleans.
    const string Pair = @"""[a-zA-Z]+""\s*:\s*(?:true|false|""(?:[^""\\\x00-\x1f]|\\(?:[""\\/bfnrt]|u[0-9a-fA-F]{4}))*"")";
    static readonly Regex Document = new Regex(@"\A\s*\{\s*(?<pair>" + Pair +
        @")(?:\s*,\s*(?<pair>" + Pair + @"))*\s*\}\s*\z", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    internal Options Copy() { return (Options)MemberwiseClone(); }
    internal bool SameDisclosure(Options other){
        if(other==null)return false;
        foreach(var field in Fields) {
            if(field.Name=="LocalRefresh" || field.Name=="DiscordRefresh")continue;
            if(!object.Equals(field.GetValue(this),field.GetValue(other)))return false;
        }
        return true;
    }

    static string Emoji(string value)
    {
        string id = (value ?? "").Trim();
        return Regex.IsMatch(id, @"\A[0-9]{17,20}\z") ? id : "";
    }

    static string Absolute(string input)
    {
        string value = (input ?? "").Trim();
        if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            value = value.Substring(1, value.Length - 2);
        if (!Regex.IsMatch(value, @"\A[a-zA-Z]:[\\/]") || value.IndexOf(':', 2) >= 0) return "";
        string path = Path.GetFullPath(value);
        return path.Length > 3 ? path.TrimEnd('\\', '/') : path;
    }

    static bool HasRunner(string folder)
    {
        if (File.Exists(Path.Combine(folder, "vodka.exe")) || File.Exists(Path.Combine(folder, "vodka-continued.exe"))) return true;
        if (Directory.Exists(folder))
            foreach (string exe in Directory.EnumerateFiles(folder, "vodka*.exe", SearchOption.TopDirectoryOnly))
                if (VodkaBuild.Executable.IsMatch(Path.GetFileName(exe))) return true;
        return false;
    }

    internal static string ResolveFolder(string input)
    {
        try {
            string path = Absolute(input);
            if (path == "") return "";
            if (File.Exists(path)) {
                string name = Path.GetFileName(path);
                if (VodkaBuild.Executable.IsMatch(name)) return Path.GetDirectoryName(path);
                if (!VodkaBuild.Launcher.IsMatch(name)) return "";
                path = Path.GetDirectoryName(path);
            }
            if (HasRunner(path)) return path;
            string runtime = Path.Combine(path, "runtime");
            if (HasRunner(runtime)) return runtime;
        } catch (Exception) { /* Unavailable drive, invalid path or inaccessible folder. */ }
        return "";
    }

    internal bool Matches(string runtimeFolder)
    {
        if (AutoBuild) return true;
        try {
            string folder = ResolveFolder(Folder);
            return folder != "" && String.Equals(folder, Absolute(runtimeFolder), StringComparison.OrdinalIgnoreCase);
        } catch (Exception) { return false; }
    }

    void Normalize()
    {
        Marts = Emoji(Marts);
        Oraspong = Emoji(Oraspong);
        string validated = ResolveFolder(Folder);
        if (validated != "") { Folder = validated; return; }
        // Retain a disconnected drive's path for the picker. Never fall back to all builds.
        try { Folder = Absolute(Folder); } catch (Exception) { Folder = ""; }
        if (!AutoBuild) Enabled = false;
    }

    static string Read(string file)
    {
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) {
            if (stream.Length == 0 || stream.Length > SizeLimit) throw new InvalidDataException();
            using (var input = new StreamReader(stream, Utf8, false))
                return input.ReadToEnd().TrimStart('\uFEFF');
        }
    }

    static Options FirstRun(string directory)
    {
        var result = new Options { Enabled = false };
        try {
            string legacy = Read(Path.Combine(directory, "Emoji.txt"));
            foreach (string line in legacy.Split('\n')) {
                int split = line.IndexOf('=');
                if (split < 0) continue;
                string key = line.Substring(0, split).Trim();
                string id = Emoji(line.Substring(split + 1));
                if (key.Equals("marts", StringComparison.OrdinalIgnoreCase)) result.Marts = id;
                if (key.Equals("oraspong", StringComparison.OrdinalIgnoreCase)) result.Oraspong = id;
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (DecoderFallbackException) { }
        return result;
    }

    static Options Disabled() { return new Options { Enabled = false, AutoBuild = false }; }

    internal static Options Load(string file)
    {
        lock (Gate) {
            try {
                string path = Path.GetFullPath(file);
                string text;
                try { text = Read(path); }
                catch (FileNotFoundException) { return FirstRun(Path.GetDirectoryName(path)); }
                catch (DirectoryNotFoundException) { return FirstRun(Path.GetDirectoryName(path)); }
                Match shape = Document.Match(text);
                if (!shape.Success) return Disabled();
                var json = new JavaScriptSerializer { MaxJsonLength = SizeLimit, RecursionLimit = 3 };
                var values = json.DeserializeObject(text) as Dictionary<string, object>;
                if (values == null || values.Count != shape.Groups["pair"].Captures.Count) return Disabled();
                // Upgrade only complete older schemas. Missing a single privacy key in a
                // new settings file must never silently restore sharing.
                string[] additions={"Wanted","Specific","Chapter","Health","Hangout","Minimal","Vehicle","TimeOfDay","Weather"};
                bool legacy=!Array.Exists(additions,key=>values.ContainsKey(key));
                if(legacy && (values.ContainsKey("Speed") || values.ContainsKey("Metric") ||
                    values.ContainsKey("LocalRefresh") || values.ContainsKey("DiscordRefresh")))return Disabled();
                if(!values.ContainsKey("LocalRefresh") && !values.ContainsKey("DiscordRefresh")){
                    values.Add("LocalRefresh","Fast");values.Add("DiscordRefresh","5s");
                }
                if(!values.ContainsKey("Speed") && !values.ContainsKey("Metric")){
                    // A full 3.5 file is valid. A partial speed pair fails closed below.
                    values.Add("Speed",false);values.Add("Metric",false);
                }
                // Older users never chose to publish health, wanted level or
                // movement. Preserve their original choices without revealing more.
                if(legacy)foreach(string key in additions)values.Add(key,false);
                if (values.Count == Fields.Length-1 && !values.ContainsKey("ShowAfk")) values.Add("ShowAfk", true);
                if (values.Count != Fields.Length) return Disabled();
                var result = new Options();
                foreach (FieldInfo field in Fields) {
                    object value;
                    if (!values.TryGetValue(field.Name, out value) || !field.FieldType.IsInstanceOfType(value))
                        return Disabled();
                    field.SetValue(result, value);
                }
                if (!result.RefreshValid() || Emoji(result.Marts) != result.Marts || Emoji(result.Oraspong) != result.Oraspong ||
                    (result.Folder != "" && Absolute(result.Folder) == "")) return Disabled();
                result.Normalize();
                return result;
            } catch (Exception) { return Disabled(); }
        }
    }

    internal void Save(string file)
    {
        lock (Gate) {
            Options snapshot = Copy();
            if(!snapshot.RefreshValid())throw new InvalidDataException("Unsupported refresh interval.");
            snapshot.Normalize();
            byte[] data = Utf8.GetBytes(new JavaScriptSerializer().Serialize(snapshot));
            if (data.Length > SizeLimit) throw new InvalidDataException();
            string path = Path.GetFullPath(file), directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, "." + Guid.NewGuid().ToString("N") + ".tmp");
            bool created = false;
            try {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    created = true;
                    output.Write(data, 0, data.Length);
                    output.Flush(true);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                created = false;
            } finally {
                if (created) File.Delete(temp);
            }
        }
    }
}
