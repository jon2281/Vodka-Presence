using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

// One instance per verified game process. Neither hooks nor a GPU polling service are needed.
internal sealed class FrameRates {
    const int Tail=96*1024;
    const double Window=15.0;
    static readonly Regex TitleFps=new Regex(@"\b(\d{1,4}(?:\.\d+)?)\s+fps\b",RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Stamp=new Regex(@"^(?:\[stderr\] )?(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(?:\.\d{1,7})?Z)\s+(?:INFO|WARN|ERROR)\s+larp_gpu::(host|dlssfg): (.*)$",RegexOptions.CultureInvariant);
    static readonly Regex HostFps=new Regex(@"^(\d{1,4}(?:\.\d+)?) fps, [0-9.]+ ms/frame\b");
    static readonly Regex Presented=new Regex(@"^DLSS frame generation: running status=0x0+\s+presented_each=([1-9])(?:\s|$)");
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    internal static bool Foreground(int pid) {
        uint current;
        return GetWindowThreadProcessId(GetForegroundWindow(),out current)!=0 && current==(uint)pid;
    }
    struct Point { internal DateTime When; internal double Base,Output; }
    readonly Queue<Point> samples=new Queue<Point>();
    readonly string file;
    readonly DateTime started;
    long offset=-1;
    DateTime lastHost, lastEvent, lastSample, lastBackground, created, lastPoll;
    double host;
    int factor;
    bool wrongRun;
    internal FrameRates(string folder,DateTime start) {
        file=Path.Combine(folder,"logs","launcher.log");started=start;
    }
    internal void Reset() {
        offset=-1;created=DateTime.MinValue;lastSample=DateTime.MinValue;
        lastPoll=lastBackground=DateTime.MinValue; ResetFile(); samples.Clear();
    }
    void ResetFile(){
        factor=0;lastEvent=lastHost=DateTime.MinValue;host=0;wrongRun=false;
    }
    static double Rate(Match match) {
        double result;
        return match.Success && double.TryParse(match.Groups[1].Value,NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out result) && result>=1 && result<=1000 ? result:0;
    }
    void Observe(string line, DateTime now) {
        if(line.Length>8192)return;
        if(line.StartsWith("[launcher] Play finished",StringComparison.Ordinal)) {ResetFile();wrongRun=true;return;}
        if(line.IndexOf("build version=",StringComparison.OrdinalIgnoreCase)>=0 && LaunchInfo.LogMarker.IsMatch(line)){
            int at=line.IndexOf('Z');
            DateTimeOffset stamp;
            if(at>18 && at<48 && DateTimeOffset.TryParse(line.Substring(0,at+1).Replace("[stderr] ",""),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out stamp)){
                ResetFile();wrongRun=Math.Abs((stamp.UtcDateTime-started).TotalSeconds)>8;
            }
            return;
        }
        if(wrongRun || (!line.Contains("larp_gpu::dlssfg:") && !line.Contains(" fps, ")))return;
        var parts=Stamp.Match(line);
        DateTimeOffset utc;
        if(!parts.Success || !DateTimeOffset.TryParse(parts.Groups[1].Value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out utc))return;
        DateTime time=utc.UtcDateTime;
        if(time<started || time>now.AddMilliseconds(250) || (now-time).TotalSeconds>Window)return;
        string message=parts.Groups[3].Value;
        if(parts.Groups[2].Value=="host"){
            if(time>lastHost){lastHost=time;host=Rate(HostFps.Match(message));}
            return;
        }
        if(time<lastEvent)return;
        // The configured count and hardware maximum do not say what was actually presented.
        Match observed=Presented.Match(message);
        int next=observed.Success?observed.Groups[1].Value[0]-'0':0;
        if(next!=factor || (time-lastEvent).TotalSeconds>Window)DropOutput();
        lastEvent=time;factor=next;
    }
    void DropOutput(){
        // Keep base samples on focus changes but start a new average for actual FG.
        int n=samples.Count;
        while(n-->0){Point p=samples.Dequeue();p.Output=0;samples.Enqueue(p);}
    }
    void Poll(DateTime now){
        try {
            var info=new FileInfo(file);
            if(!info.Exists){offset=-1;ResetFile();return;}
            long length=info.Length;
            if(offset>=0 && length==offset && created==info.CreationTimeUtc)return;
            if(offset<0 || length<offset || created!=info.CreationTimeUtc || length-offset>Tail) {
                ResetFile();DropOutput();created=info.CreationTimeUtc;offset=Math.Max(0,length-Tail);
            }
            if(length<=offset)return;
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                stream.Position=offset;
                byte[] data=new byte[(int)(length-offset)];
                int n=0;
                while(n<data.Length){int read=stream.Read(data,n,data.Length-n);if(read==0)break;n+=read;}
                int from=0;
                for(int i=0;i<n;i++)if(data[i]==10){
                    if(i-from<=8192)Observe(Encoding.UTF8.GetString(data,from,i-from).TrimEnd('\r'),now);
                    from=i+1;
                }
                // Leave the last partial line for the next tick.
                offset+=from;
            }
        }catch(IOException){ResetFile();offset=-1;}catch(UnauthorizedAccessException){ResetFile();offset=-1;}
    }
    internal string Sample(DateTime now,string title,bool focused,bool verifiedLog) {
        if(now<lastPoll || (now-lastPoll).TotalSeconds>Window)Reset();
        lastPoll=now;
        if(verifiedLog)Poll(now); else {ResetFile();offset=-1;}
        if(!focused)lastBackground=now;
        bool fg=focused && factor>1 && lastEvent>lastBackground && (now-lastEvent).TotalSeconds<=Window;
        double rate=Rate(TitleFps.Match(title??""));
        if(rate==0 && (now-lastHost).TotalSeconds<=8)rate=host;
        if(rate<=0){samples.Clear();return "";}
        while(samples.Count>0 && (now-samples.Peek().When).TotalSeconds>=Window)samples.Dequeue();
        if(samples.Count==0 || (now-lastSample).TotalMilliseconds>=500){
            lastSample=now;
            samples.Enqueue(new Point{When=now,Base=rate,Output=fg?rate*factor:0});
        }
        double total=0,output=0; int generatedCount=0;
        foreach(var p in samples){
            total+=p.Base;
            if(p.Output>0 && p.When>lastBackground){output+=p.Output;generatedCount++;}
        }
        string label=Math.Round(total/samples.Count,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)+" FPS";
        if(fg && generatedCount>0){
            double generated=output/generatedCount;
            if(generated>total/samples.Count)label+=" (≈"+Math.Round(generated,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)+" FG)";
        }
        return label;
    }
}

// A single gate covers every non-clear RPC, even over settings or game changes.
// Only a change in a visible, rounded speed qualifies for the shorter interval.
internal sealed class PublicationGate {
    internal const long Interval=15000;
    long last=-Interval, slowUntil, retryAt;
    string publishedSpeed="";
    int failures;
    long Due(int interval){
        if(interval!=5000 && interval!=10000)interval=(int)Interval;
        return Math.Max(retryAt,last+interval);
    }
    internal int Target(long now,string current,Options options,bool connected) {
        if(!connected || options==null || !options.Enabled || !options.Vehicle || !options.Speed ||
           options.Minimal || now<slowUntil || current==publishedSpeed)return (int)Interval;
        // One last speed-aware update can clear a stale vehicle after getting out.
        return options.SpeedInterval;
    }
    internal bool Ready(long now,int interval=15000){return now>=Due(interval);}
    internal void Mark(long now){last=now;}
    internal void Accepted(long now,string speed){
        last=now;publishedSpeed=speed??"";failures=0;
    }
    internal void Failed(long now) {
        // On any failed send, keep the normal cadence for at least five minutes.
        // Repeated failures also give the client a longer quiet period.
        failures=Math.Min(failures+1,4);
        slowUntil=now+300000;
        retryAt=now+Interval*(1<<(failures-1));
    }
    internal int SleepMs(long now,int interval=15000){
        long delay=Due(interval)-now;
        return delay>0 && delay<1500?(int)delay:1500;
    }
}
