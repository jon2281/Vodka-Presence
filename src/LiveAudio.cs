using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Media.Control;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Player=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// Compatibility for a session launched with the original R5.2 plugin.
// Require both a matching radio route and a unique designated media session.
internal sealed class LiveAudio : IDisposable
{
    const string webId="Chrome.music.youtube.com_/.MusicProfile.Default";
    readonly string path;
    readonly DateTime start;
    long offset;
    bool running, portable, held, custom, playing, report, recognized;
    int source, binding;
    bool boot, started;
    internal bool Startup {get {return recognized && boot && !started;}}
    DateTime verified;
    Manager manager;
    internal LiveAudio(string directory,DateTime utc) {path=Path.Combine(directory,"vise.log"); start=utc;}
    static int App(string id) {
        if(String.Equals(id, webId, StringComparison.OrdinalIgnoreCase))return 1;
        if(String.Equals(id, "Spotify.exe", StringComparison.OrdinalIgnoreCase) ||
           String.Equals(id, "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",StringComparison.OrdinalIgnoreCase)) return 2;
        return 0;
    }
    void Reset() {
        running=portable=held=custom=playing=report=recognized=boot=started=false;source=binding=0;
        verified=DateTime.MinValue;
    }
    internal void Observe(string line,DateTime now) {
        if(!line.StartsWith("[INFO] ",StringComparison.Ordinal))return;
        string text=line.Substring(7);
        if(text.StartsWith("vise_core bootstrap started"))Reset();
        if(text.StartsWith("radio-web: desktop player ") || text.StartsWith("radio-web: switched to ") || text.StartsWith("vice-air: wheel selected ") || text.StartsWith("radio-web: waiting for ")) {
            int next=text.EndsWith("YouTube Music")?1:text.EndsWith("Spotify")?2:0;
            if(next!=source){report=playing=false;binding=0;}
            source=next;
        } else if(text.StartsWith("media: Spotify: using the player '") && text.EndsWith("'")) {
            binding=App(text.Substring(34,text.Length-35));
            report=false;
        } else if(text.StartsWith("custom-radio: music runs (")) {
            running=true;held=false;
        } else if(text.StartsWith("custom-radio: music stops (")) {
            running=false;held=false;
        } else if(text.StartsWith("custom-radio: playback held by ") || text.StartsWith("custom-radio: paused")) {
            held=true;
        } else if(text.StartsWith("custom-radio: playing")) {
            held=false;
        } else if(text.StartsWith("vice-phone: portable audio ")) {
            portable=text.EndsWith(" on");
        } else if(text.StartsWith("custom-radio: game radio station ")) {
            custom=text.StartsWith("custom-radio: game radio station F60CF1EA ");
        } else if(text.StartsWith("custom-radio: car radio off") || text.StartsWith("custom-radio: out of the car")){
            custom=false;
        } else if(text.StartsWith("media: Spotify reports playing,") || text.StartsWith("media: Spotify reports paused,")) {
            report=true;playing=text.StartsWith("media: Spotify reports playing,");
        } else if(text.StartsWith("media: Spotify: lost") || text.StartsWith("media: Spotify: no player") ||
                  text.StartsWith("media: Apple Music reports") || text.StartsWith("media: TIDAL reports")) {
            binding=0;report=false;
        }
        if(text.StartsWith("custom-radio: ready."))boot=true;
        if(text.StartsWith("script ticks: ") || text.StartsWith("overlay: game picture") || text.StartsWith("custom-radio: music runs"))started=true;
        if(text.StartsWith("loaded profile ") && text.Contains("game_scarlett_master.exe"))recognized=true;
        if(text.StartsWith("script ticks: ") || text.StartsWith("native radio: ") ||
            text.StartsWith("custom-radio: ") || text.StartsWith("media: Spotify reports ") ||
            text.StartsWith("vice-phone: "))verified=now;
    }
    internal bool Routed { get { return recognized && (custom || portable) && (running || held) && report && source!=0 && binding==source; } }
    bool Refresh() {
        var file=new FileInfo(path);
        if(!file.Exists || file.LastWriteTimeUtc<start.AddSeconds(-1))return false;
        if(file.Length<offset){Reset();offset=0;}
        if(file.Length-offset>4*1024*1024)return false;
        if(file.Length>offset){
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                f.Position=offset;
                byte[] data=new byte[(int)(file.Length-offset)];
                int n=0;
                while(n<data.Length){int r=f.Read(data,n,data.Length-n);if(r<1)break;n+=r;}
                int from=0;
                for(int i=0;i<n;i++)if(data[i]==10){
                    if(i-from<4096)Observe(Encoding.UTF8.GetString(data,from,i-from).TrimEnd('\r'),file.LastWriteTimeUtc);
                    from=i+1;
                }
                offset+=from;
            }
        }
        return Routed && (DateTime.UtcNow-verified).TotalSeconds<45;
    }
    internal AudioInfo Read(Options options) {
        try {
            if(!Refresh() || (!options.YouTube && source==1) || !(options.Track||options.Artist||options.Station))return new AudioInfo();
            if(held || !playing)return new AudioInfo(1,source);
            return PlayerInfo(source);
        }catch{return new AudioInfo();}
    }
    internal AudioInfo PlayerInfo(int source) {
        try {
            if(manager==null){
                var request=Manager.RequestAsync().AsTask();
                if(!request.Wait(500))return new AudioInfo();
                manager=request.Result;
            }
            Player player=null;
            foreach(var candidate in manager.GetSessions()){
                if(App(candidate.SourceAppUserModelId)!=source)continue;
                if(player!=null)return new AudioInfo();
                player=candidate;
            }
            if(player==null)return new AudioInfo();
            var status=player.GetPlaybackInfo().PlaybackStatus;
            if(status==Status.Paused)return new AudioInfo(1,source);
            if(status!=Status.Playing)return new AudioInfo();
            var task=player.TryGetMediaPropertiesAsync().AsTask();
            var media=task.Wait(450)?task.Result:null;
            if(player.GetPlaybackInfo().PlaybackStatus!=Status.Playing)return new AudioInfo();
            return new AudioInfo(2,source,"Custom",media==null?"":media.Artist,media==null?"":media.Title);
        } catch { manager=null;return new AudioInfo(); }
    }
    public void Dispose(){manager=null;}
}
