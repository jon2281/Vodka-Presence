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
    internal string Details="",State="",Hover="",Badge="",Station="",Fields="";
    internal int Actor;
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
    static string Glyph(Options p,string key){return !p.Emojis?"":(key=="game"?"🎮":Icons[key])+" ";}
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
        int used=0,end=0,lastBreak=-1;
        while(it.MoveNext()){
            string c=it.GetTextElement();
            if(char.IsWhiteSpace(c,0))lastBreak=it.ElementIndex;
            used+=Width(c);
            if(used>limit-1)break;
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
        if(title=="" || artist==""){
            string one=title!=""?title:artist!=""?artist:station;
            return prefix+Clip(one,Math.Min(36,room));
        }
        string left=Clip(title,20);
        string right=Clip(artist,Math.Min(14,room-3-Units(left)));
        return prefix+Join(left,right," — ");
    }
    internal static Display Render(Options p,int actor,int mode,int menu,AudioInfo audio,string screen,string summary,string console,string fps,bool minimized,bool idle=false){
        var v=new Display();
        if(!p.Enabled)return v;
        bool away=idle && p.ShowAfk;
        if(!p.Character || minimized || menu!=0 || away)actor=0;
        if(!p.Mode || minimized || menu!=0 || away)mode=0;
        v.Actor=actor;
        string label=Signal.PlayingAs(actor,mode);
        string icon=mode==1?"free_roam":mode==2?"mission":"game";
        if(away){label="AFK • Away from Keyboard";icon="afk";}
        else if(minimized){label="Minimized";icon="paused";}
        else if(menu==1){label="In menus";icon="menu";}
        else if(menu==2){label="Game paused";icon="paused";}
        else if(label==""){
            label="In game";
            if(screen=="Starting GTA VI" || screen=="Waiting for gameplay"){label="Loading…";icon="loading";}
            else if(p.YouTube && (p.Track || p.Artist || p.Station) &&
                (screen=="Vice Air in car" || screen=="Vice Air on foot" || screen=="Vice Air phone" || screen=="Radio wheel")){
                label=screen;icon="vice_air";
            }
        }
        v.Details=Clip(Glyph(p,icon)+label,32);
        bool allowed=audio!=null && !minimized && !away && (p.Track || p.Artist || p.Station) &&
            audio.Service>=0 && audio.Service<=5 && (p.YouTube || audio.Service!=1);
        if(allowed){
            bool yt=audio.Service==1;
            string src=new[]{"Vice Air","YouTube Music","Spotify","Apple Music","TIDAL","YouTube"}[audio.Service];
            if(audio.Phase==1)v.State=Glyph(p,"paused")+"Paused"+(p.Station?" • "+src:"");
            else if(audio.Phase==0 && audio.Off && menu==0 && p.Station)v.State=Glyph(p,"off")+"Vice Air off";
            else if(audio.Phase==2){
                string station=Clean(audio.Station);
                if(!p.YouTube && station.IndexOf("YouTube Music",StringComparison.OrdinalIgnoreCase)>=0)return Finish(v,p,summary,console,fps);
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
        return Finish(v,p,summary,console,fps);
    }
    static Display Finish(Display v,Options p,string summary,string console,string fps){
        bool fallback=v.State=="" && p.Build;
        if(fallback)v.State=Clip(summary,38);
        string perf=p.Performance?fps.TrimStart(' ','•'):"";
        if(p.Artwork){
            v.Hover=v.Station==""?"Vodka Presence":v.Station;
            string badge=p.Build?Join(summary,console," • "):"Grand Theft Auto VI";
            if(perf!="")badge=Join(Clip(badge,64-3-Units(perf)),perf," • ");
            v.Badge=Clip(badge,64);
        }else if(perf!=""){
            if(fallback || v.State=="")v.State=Join(Clip(v.State,38-3-Units(perf)),perf," • ");
            else if(Units(v.Details+" • "+perf)<=32)v.Details+=" • "+perf;
            else if(Units(v.State+" • "+perf)<=38)v.State+=" • "+perf;
        }
        return v;
    }
}
