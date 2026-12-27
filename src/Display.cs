using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class AudioInfo {
    internal int Phase, Service;
    internal bool Off;
    internal string Station="",Artist="",Track="";
    internal AudioInfo(int phase=0,int service=0,string station="",string artist="",string track=""){
        Phase=phase;Service=service;Station=station??"";Artist=artist??"";Track=track??"";
    }
}

// The two text lines, artwork and tooltip all pass through the same visibility rules.
internal sealed class Display {
    // Only speed actually visible on the outbound card can trigger a quicker send.
    // Never infer speed by parsing arbitrary track titles or station names.
    string speedText="";
    int speedLevel=-1;
    internal string VisibleSpeed(int level) {
        return !IsSimulation && level<=speedLevel ? speedText : "";
    }
    internal string Details="",State="",Hover="",Badge="",Station="",Fields="";
    internal int Actor;
    internal bool IsSimulation=false;
    static readonly System.Collections.Generic.Dictionary<string,string> Icons=ReadMap();
    static System.Collections.Generic.Dictionary<string,string> ReadMap(){
        var result=new System.Collections.Generic.Dictionary<string,string>();
        using(var reader=new System.IO.StreamReader(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Emojis.json"))){
            var root=(System.Collections.Generic.Dictionary<string,object>)new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
            var sets=(System.Collections.Generic.Dictionary<string,object>)root["emojis"];
            foreach(var group in sets.Values)
                foreach(var pair in (System.Collections.Generic.Dictionary<string,object>)group)
                    result.Add(pair.Key,(string)pair.Value);
        }
        return result;
    }
    static string Glyph(Options p,string key){return !p.Emojis?"":Icons[key]+" ";}
    // Count wide characters conservatively. Never consume half of a text element.
    static int Width(string cluster){
        int c=char.ConvertToUtf32(cluster,0);
        bool wide=c>=0x1100 && (c<=0x115f || (c>=0x2e80 && c<=0xa4cf) ||
            (c>=0xac00 && c<=0xd7af) || (c>=0xf900 && c<=0xfaff) ||
            (c>=0xff01 && c<=0xff60) || c>=0x1f000);
        return Math.Max(cluster.Length,wide?2:1);
    }
    internal static int Units(string s){
        int n=0;
        var it=StringInfo.GetTextElementEnumerator(s);
        while(it.MoveNext())n+=Width(it.GetTextElement());
        return n;
    }
    internal static string Clip(string s,int limit){
        limit=Math.Min(128,limit);
        if(string.IsNullOrWhiteSpace(s) || limit<2)return "";
        s=s.Trim();
        if(s.Length<2)return "";
        if(Units(s)<=limit)return s;
        var it=StringInfo.GetTextElementEnumerator(s);
        int used=0,end=0,lastBreak=-1,previous=-1,regional=0,start=0;
        while(it.MoveNext()){
            string c=it.GetTextElement();
            // .NET Framework StringInfo predates ZWJ emoji, modifiers and flag pairs.
            int code=char.ConvertToUtf32(c,0);
            bool flag=code>=0x1f1e6 && code<=0x1f1ff;
            bool continuation=code==0x200d || previous==0x200d || code==0xfe0f ||
                (code>=0x1f3fb && code<=0x1f3ff) || (flag && regional%2==1);
            if(!continuation)start=it.ElementIndex;
            regional=flag?regional+1:0;
            previous=code;
            if(char.IsWhiteSpace(c,0))lastBreak=it.ElementIndex;
            used+=Width(c);
            if(used>limit-1){end=start;break;}
            end=it.ElementIndex+c.Length;
        }
        if(lastBreak>0)end=lastBreak;
        string part=Regex.Replace(s.Substring(0,end),@"[\s\p{P}•]+$","");
        return part==""?"":part+"…";
    }
    const RegexOptions CI=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly Regex Noise=new Regex(@"[\[(]\s*(?:official (?:music )?(?:video|audio|lyrics? video)|lyrics? video|explicit|(?:\d{4} )?remastered(?: \d{4})?)\s*[\])]",CI);
    static readonly Regex Pictures=new Regex(@"[0-9*#]\uFE0F?\u20E3|[\uD83C-\uD83E][\uDC00-\uDFFF]|[\u2190-\u21FF\u2300-\u23FF\u25A0-\u27FF\u2B00-\u2BFF\uFE0F\u200D\u20E3\u00A9\u00AE\u203C\u2049\u2122\u2139\u2934\u2935\u3030\u303D\u3297\u3299]");
    internal static string Clean(string s){
        if(string.IsNullOrWhiteSpace(s) || s.Length>1024)return "";
        try{s=Regex.Replace(Pictures.Replace(s.Normalize(),""),@"\p{Zs}+"," ").Trim(' ');}
        catch(ArgumentException){return "";}
        s=Regex.Replace(Noise.Replace(s," ")," +"," ").Trim(' ');
        if(Regex.IsMatch(s,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}<>@\\|]|://|[a-z]:/|^/|\b(?:mission|objective|spoiler|chapter|location|waypoint|quest|cutscene|checkpoint|coordinates)\b|\.(?:mp3|ogg|wma|flac|m4a|wav|opus|mp4|webm|m3u8?)\b",CI))return "";
        if(Regex.IsMatch(s,@"^(?:unknown(?: (?:artist|song|title|track))?|n/a|none|null|undefined|loading[.]*|artist|various artists|[-?]+)$",CI))return "";
        return s;
    }
    static string Song(string title,string artist) {
        if(artist.Length==0)return title;
        foreach(string sep in new[]{" - "," — "," – "," • "}) {
            if(title.StartsWith(artist+sep,StringComparison.OrdinalIgnoreCase))return title.Substring(artist.Length+sep.Length).Trim();
            if(title.EndsWith(sep+artist,StringComparison.OrdinalIgnoreCase))return title.Substring(0,title.Length-artist.Length-sep.Length).Trim();
        }
        return title;
    }
    static string Join(string a,string b,string sep){return a==""?b:b==""?a:a+sep+b;}
    static string AudioLine(string prefix,string title,string artist,string station){
        int room=38-Units(prefix);
        string full=Join(Join(title,artist," — "),station," • ");
        if(full=="")return "";
        if(Units(full)<=room)return prefix+full;
        string withoutStation=Join(title,artist," — ");
        if(withoutStation!="" && Units(withoutStation)<=room)return prefix+withoutStation;
        if(title=="" || artist==""){
            string one=title!=""?title:artist!=""?artist:station;
            return prefix+Clip(one,Math.Min(36,room));
        }
        string left=Clip(title,20);
        string right=Clip(artist,Math.Min(14,room-3-Units(left)));
        return prefix+Join(left,right," — ");
    }
    static string Add(string line,string token,int max) {
        string candidate=Join(line,token," · ");
        return Units(candidate)<=max?candidate:line;
    }
    static string VehicleName(Options p,ActivityData d) {
        if(!p.Vehicle || p.Minimal)return "";
        switch(d.Transport){
            case 2:return "Vehicle";
            case 3:return "Car";
            case 4:return "Bike";
            case 5:return "Boat";
            case 6:return "Aircraft";
            case 7:return "Plane";
            case 8:return "Helicopter";
            default:return "";
        }
    }
    internal static string SpeedLabel(Options p,ActivityData d) {
        if(!p.Speed || VehicleName(p,d)=="" || d.SpeedCms<0 || d.SpeedCms>50000)return "";
        // 1 mph = 44.704 cm/s. Round the most recent vehicle sample, never
        // calculate a position delta or reuse the preceding vehicle's speed.
        decimal speed=p.Metric ? d.SpeedCms*0.036m : d.SpeedCms/44.704m;
        return Math.Round(speed,MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)
            + (p.Metric?" km/h":" mph");
    }
    static string ActionLabel(Options p,ActivityData d,int mode,string screen,bool compact,string name,out string context) {
        string vehicle=VehicleName(p,d),speed=SpeedLabel(p,d);
        context=Join(vehicle,speed," · ");
        int stars=p.Wanted && d.Stars>=1 && d.Stars<=6?d.Stars:0;
        bool chase=stars>0 && d.Pursuit;
        string icon="game",label="In game";
        if(chase && stars>=3){icon="chase";label="Police Chase";}
        else if(p.Mode && p.Specific && d.Heist){icon="heist";label="On a Heist";}
        else if(chase){icon="pursuit";label="Evading Cops";}
        else if(p.Mode && mode==2){icon="mission";label="On a Mission";}
        else if(p.Specific && d.Wardrobe){icon="wardrobe";label="Changing Outfit";}
        else if(p.Specific && d.Store){icon="store";label="At a Store";}
        else if(p.Hangout && d.Hangout){icon="hangout";label="Hanging Out";}
        else if(p.Vehicle && d.Transport==1){icon="foot";label="On Foot";}
        else if(vehicle!=""){
            icon=new[]{"","","car","car","bike","boat","aircraft","plane","helicopter"}[d.Transport];
            label=d.Transport==2 && (speed=="" || d.SpeedCms>0)?"Cruising":vehicle;
            context=speed;
        }else if(p.Mode && mode==1){icon="free_roam";label="Free-Roaming";}
        else if(p.YouTube && (p.Track || p.Artist || p.Station) &&
            (screen=="Vice Air phone" || screen=="Radio wheel")){
            icon="vice_air";label=screen;
        }
        if(stars>0){
            if(p.Emojis){
                label+=chase && icon!="heist"?" ":" · ";
                for(int i=0;i<stars;i++)label+=Icons["star"];
            }else label+=" · "+stars+(stars==1?" star":" stars");
        }
        string line=Glyph(p,icon)+label;
        // Keep a whole star count. Put overflow on hover, or use remaining
        // text space when artwork is off and no tooltip can be displayed.
        if(context!="" && (context==speed || !p.Artwork)){
            string appended=Add(line,context,32);
            if(appended==line && !p.Artwork && speed!="")appended=Add(line,speed,32);
            if(appended!=line){line=appended;context="";}
        }
        // Without the hover surface, preserve the actor on music cards if it fits.
        if(compact && name!=""){
            string prefix=Glyph(p,icon);
            string withName=prefix+name+" • "+line.Substring(prefix.Length);
            if(Units(withName)<=32)line=withName;
        }
        return line;
    }
    static string Stats(Options p,ActivityData d,int actor,bool full){
        int width=full?64:38;
        string line=Signal.PlayingAs(actor,0);
        // Duo alone does not tell us whose health this is. Reject conflicting identities.
        bool known=actor==3?(d.ActiveActor==1 || d.ActiveActor==2):
            actor!=0 && (d.ActiveActor==0 || d.ActiveActor==actor);
        if(p.Health && known && d.Health>=0 && d.Health<=100){
            bool low=d.Health<25;
            string unit=p.Emojis?Glyph(p,low?"low":"health"):low?"Low HP ":"HP ";
            string owner=actor==3?Signal.PlayingAs(d.ActiveActor,0)+" ":"";
            line=Add(line,owner+unit+d.Health+"%",width);
        }
        if(p.Chapter && d.Chapter>0 && d.Chapter<=999){
            string token=Glyph(p,"chapter")+(full?"Chapter ":"Ch. ")+d.Chapter;
            line=Add(line,token,width);
        }
        return line;
    }
    static string Conditions(Options p,ActivityData d){
        bool hour=p.TimeOfDay && d.Hour>=0 && d.Hour<24;
        string label="",icon="";
        if(hour){
            if(d.Hour<5 || d.Hour>=21){label="Night";icon="night";}
            else if(d.Hour<8){label="Dawn";icon="sunrise";}
            else if(d.Hour<12){label="Morning";icon="day";}
            else if(d.Hour<18){label="Afternoon";icon="day";}
            else {label="Evening";icon="evening";}
        }
        int w=p.Weather?d.Weather:0;
        if(w>=1 && w<=6){
            string weather=new[]{"","Clear","Cloudy","Rainy","Stormy","Foggy","Snowy"}[w];
            if(w!=1 || !hour)icon=new[]{"","day","cloudy","rain","storm","fog","snow"}[w];
            label=Join(weather,label.ToLowerInvariant()," ");
        }
        return label==""?"":Glyph(p,icon)+label;
    }
    // Only known playback sources are eligible. A disabled music provider cannot
    // leave an attribution or a hidden title behind in another field.
    static void Music(Display v,Options p,AudioInfo audio){
        if(audio==null || !(p.Track || p.Artist || p.Station) || audio.Service<0 || audio.Service>5)return;
        bool yt=audio.Service==1;
        string station=Clean(audio.Station);
        if(!p.YouTube && (yt || station.IndexOf("YouTube Music",StringComparison.OrdinalIgnoreCase)>=0))return;
        string src=new[]{"Vice Air","YouTube Music","Spotify","Apple Music","TIDAL","YouTube"}[audio.Service];
        if(audio.Phase==1){
            if(!p.Minimal)v.State=Glyph(p,"paused")+"Paused"+(p.Station?" • "+src:"");
        }else if(audio.Phase==0 && audio.Off && p.Station && !p.Minimal){
            v.State=Glyph(p,"off")+"Vice Air off";
        }else if(audio.Phase==2){
            string rawArtist=Clean(Regex.Replace(Clean(audio.Artist),@"\s+-\s+Topic$", "",CI));
            string title=p.Track?Song(Clean(audio.Track),rawArtist):"";
            string artist=p.Artist?rawArtist:"";
            if(title.Length<2)title="";
            if(artist.Length<2 || title.Equals(artist,StringComparison.OrdinalIgnoreCase))artist="";
            string inline="";
            if(p.Station){
                if(station.Length<2 || station.Equals("Custom",StringComparison.OrdinalIgnoreCase))station=src;
                inline=yt?src:station;
                string hover=audio.Service==0 || src.Equals(station,StringComparison.OrdinalIgnoreCase)?station:src+" • "+station;
                v.Station=Clip(hover,64);
            }
            v.State=Clip(AudioLine(Glyph(p,yt?"youtube_music":"vice_air"),title,artist,inline),38);
            v.Fields=(title!=""?" + track":"")+(artist!=""?" + artist":"")+(v.Station!=""?" + station":"");
        }
    }
    static string StationOverflow(Display v){
        if(v.Station=="" || v.State.EndsWith(" "+v.Station,StringComparison.OrdinalIgnoreCase) ||
            v.State.Equals(v.Station,StringComparison.OrdinalIgnoreCase))return "";
        return v.Station;
    }
    // Only the formatted outputs of Session and FrameRates belong here. Raw window
    // captions, log messages and paths should never enter either hover surface.
    static readonly Regex BuildLabel=new Regex(@"\AVodka(?: Continued)?(?: [0-9]{1,5}(?:\.[0-9]{1,5}){1,3}(?:[-+][A-Za-z0-9._-]{1,24})?)?(?: • (?:4K|1440p|1080p|720p|[0-9]{3,5}x[0-9]{3,5}))?\z");
    static readonly Regex Rates=new Regex(@"\A[1-9][0-9]{0,3} FPS(?: \(≈?[1-9][0-9]{0,4} FG\))?\z");
    internal static Display Render(Options p,int actor,int mode,int menu,AudioInfo audio,string screen,string summary,string console,string fps,bool minimized,bool idle=false,ActivityData live=null){
        // Both the local preview and the publishing path format the exact same values.
        // Presence.Activity controls whether a real display may be sent to Discord.
        var v=new Display();
        ActivityData d=live??new ActivityData();
        bool away=idle && p.ShowAfk;
        bool loading=d.Loading || screen=="Starting GTA VI" || screen=="Waiting for gameplay";
        bool active=!away && !minimized && menu==0 && !loading;
        v.Actor=active && p.Character && actor>=1 && actor<=3?actor:0;
        string name=Signal.PlayingAs(v.Actor,0),vehicleContext="";
        if(active)Music(v,p,audio);
        if(p.Minimal){
            v.Details=name==""?"Playing Vodka":name;
            return v;
        }
        if(away)v.Details=Glyph(p,"afk")+"AFK • Away from Keyboard";
        else if(minimized)v.Details=Glyph(p,"paused")+"Minimized";
        else if(menu!=0)v.Details=menu==2?Glyph(p,"paused")+"Game paused":Glyph(p,"menu")+"In menus";
        else if(loading)v.Details=Glyph(p,"loading")+"Loading…";
        else{
            bool playing=audio!=null && audio.Phase==2 && v.State!="";
            if(!playing){
                string stats=Stats(p,d,v.Actor,false);
                if(stats!="")v.State=stats;
            }
            v.Details=ActionLabel(p,d,mode,screen,playing && !p.Artwork,name,out vehicleContext);
        }
        v.Details=Clip(v.Details,32);
        if(!p.Build || !BuildLabel.IsMatch(summary??""))summary="";
        if(console!="Xbox Series X" && console!="Xbox Series S")console="";
        bool fallback=v.State=="" && p.Build;
        if(fallback)v.State=Clip(summary,38);
        string perf=p.Performance?(fps??"").TrimStart(' ','•'):"";
        if(!Rates.IsMatch(perf))perf="";
        if(p.Artwork){
            if(active){
                v.Hover=Stats(p,d,v.Actor,true);
                if(vehicleContext!=""){
                    string more=Add(v.Hover,vehicleContext,64);
                    if(more==v.Hover)v.Badge=vehicleContext;
                    v.Hover=more;
                }
                v.Hover=Add(v.Hover,Conditions(p,d),64);
            }
            string station=StationOverflow(v);
            v.Badge=Add(Clip(perf,64),v.Badge,64);
            if(station!=""){
                int room=64-Units(v.Badge)-(v.Badge==""?0:3);
                v.Badge=Join(v.Badge,Clip(station,room)," · ");
            }
            if(p.Build && !fallback && !string.IsNullOrWhiteSpace(summary)){
                string original=v.Badge;
                v.Badge=Add(v.Badge,summary,64);
                if(v.Badge==original)v.Hover=Add(v.Hover,summary,64);
                else if(!string.IsNullOrWhiteSpace(console))v.Badge=Add(v.Badge,console,64);
            }
        }else if(perf!=""){
            if(fallback || v.State=="")v.State=Join(Clip(v.State,38-3-Units(perf)),perf," • ");
            else if(Units(v.Details+" • "+perf)<=32)v.Details+=" • "+perf;
            else if(Units(v.State+" • "+perf)<=38)v.State+=" • "+perf;
        }
        v.State=Clip(v.State,38);
        if(active){
            v.speedText=SpeedLabel(p,d);
            if(v.speedText!=""){
                if(v.Details.Contains(v.speedText))v.speedLevel=2;
                else if(p.Artwork && v.Hover.Contains(v.speedText))v.speedLevel=1;
                else if(p.Artwork && vehicleContext!="" && vehicleContext.Contains(v.speedText) &&
                    v.Badge.Contains(vehicleContext))v.speedLevel=0;
            }
        }
        return v;
    }
}
