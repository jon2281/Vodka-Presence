using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;

// Bounded snapshots from the local Vice Air mod. Retain the v4 reader until the game restarts.
internal sealed class Signal : IDisposable {
    [DllImport("kernel32.dll")] internal static extern ulong GetTickCount64();
    readonly int pid;
    readonly LiveAudio fallback;
    readonly Channel primary, prior, extension, motion;
    internal bool HasMotion { get; private set; }
    internal ActivityData Extra;
    internal bool HasExtension { get; private set; }
    internal bool Fresh { get; private set; }
    internal int Actor,Mode,Menu;
    internal AudioInfo Audio=new AudioInfo();
    internal bool SeenBridge,Current;
    internal bool Waiting {get {return !SeenBridge && fallback.Startup;}}
    internal static string PlayingAs(int actor,int mode) {
        string name=actor==1?"Jason":actor==2?"Lucia":actor==3?"Jason & Lucia":"";
        string act=mode==1?"Free-Roaming":mode==2?"On a Mission":"";
        return name==""?act:act==""?name:name+" • "+act;
    }
    sealed class Channel:IDisposable {
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor reader;
        readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
        internal readonly byte[] bytes;
        internal Channel(int version,int size,int pid){
            bytes=new byte[size];
            try {
                map=MemoryMappedFile.CreateOrOpen(@"Local\ViceAirPresence"+version+"-"+pid,size,MemoryMappedFileAccess.ReadWrite);
                reader=map.CreateViewAccessor(0,size,MemoryMappedFileAccess.Read);
            }catch{}
        }
        // Peek only the committed v5 sequence while waiting. A real read still
        // verifies identity, seqlock, menu, actor, freshness and all three ticks.
        internal bool HasNewFrame(){
            try{
                if(reader==null)return false;
                int seq=reader.ReadInt32(0);
                return seq!=0 && (seq&1)==0 && seq!=Number(0);
            }catch{return false;}
        }
        internal string Decode(int at,int size){
            int end=Array.IndexOf<byte>(bytes,0,at,size);
            if(end<=at)return "";
            try{return utf8.GetString(bytes,at,end-at);}catch(DecoderFallbackException){return "";}
        }
        internal int Number(int offset){return BitConverter.ToInt32(bytes,offset);}
        // On a restart in an open menu the overlay is already ticking, but no
        // game frame exists until play resumes. Only accept the generic menu pulse.
        internal bool InitialMenu(){
            if(reader==null || bytes.Length!=912 || reader.ReadInt32(0)!=0)return false;
            ulong pulse=reader.ReadUInt64(904), now=GetTickCount64();
            return pulse!=0 && pulse<=now && now-pulse<=2800 && reader.ReadInt32(0)==0;
        }
        internal bool Read(int expected,int pid) {
            if(reader==null)return false;
            for(int i=0;i<3;i++){
                int seq=reader.ReadInt32(0);
                if(seq==0 || (seq&1)!=0)continue;
                Thread.MemoryBarrier();
                if(reader.ReadArray(0,bytes,0,bytes.Length)!=bytes.Length)continue;
                Thread.MemoryBarrier();
                if(reader.ReadInt32(0)!=seq || Number(0)!=seq)continue;
                return Number(4)==pid && Number(16)==expected;
            }
            return false;
        }
        public void Dispose(){if(reader!=null)reader.Dispose();if(map!=null)map.Dispose();}
    }
    internal Signal(int game,string folder,DateTime start) {
        pid=game; fallback=new LiveAudio(folder,start);
        motion=new Channel(7,32,pid);
        extension=new Channel(6,48,pid);
        primary=new Channel(5,912,pid); prior=new Channel(4,392,pid);
    }
    internal bool MotionChanged {get{return primary.HasNewFrame();}}
    internal bool InVehicle {get{return HasMotion && Extra!=null && Extra.Transport>=2;}}
    internal void Update(Options options){
        Actor=Mode=Menu=0; Audio=new AudioInfo(); Extra=null;Fresh=false;
        try{
            Channel c=primary;
            if(primary.Read(0x35534156,pid))Current=true;
            else if(primary.InitialMenu()){Current=SeenBridge=true;Menu=1;return;}
            else if(!Current && prior.Read(0x34534156,pid))c=prior;
            else {
                if(!SeenBridge)Audio=fallback.Read(options);
                return;
            }
            SeenBridge=true;
            ulong now=GetTickCount64(), stamp=BitConverter.ToUInt64(c.bytes,8);
            if(Current) {
                ulong pulse=BitConverter.ToUInt64(c.bytes,904);
                if(pulse>stamp && pulse<=now && now-pulse<=2800){Menu=1;return;}
            }
            if(stamp>now || now-stamp>6500)return;
            int character=c.Number(20), mode=c.Number(24), phase=c.Number(28), source=c.Number(32), menu=Current?c.Number(900):0;
            if(character<0 || character>(Current?3:2) || mode<0 || mode>2 || phase<0 || phase>2 || source<0 || source>5 || menu<0 || menu>2)return;
            Actor=character;Mode=mode;Menu=menu;Fresh=true;
            if(Current && menu==0 && character!=0 && extension.Read(0x36534156,pid)) {
                Extra=ActivityData.Decode(extension.bytes,stamp,character);
                if(Extra!=null){
                    HasExtension=true;
                    if(motion.Read(0x37534156,pid) && Extra.ReadMotion(motion.bytes,stamp))
                        HasMotion=true;
                }
            }
            if((source==1 && !options.YouTube) || !(options.Track||options.Artist||options.Station))return;
            if(phase==0){Audio.Off=Current && character!=0 && menu==0;return;}
            if(phase==1){Audio=new AudioInfo(1,source);return;}
            string station=options.Station?c.Decode(36,96):"";
            string artist=c.Decode(132,256);
            string track=Current && options.Track?c.Decode(388,512):"";
            if(!Current && options.Track && (source==1||source==2) && artist.Length>0) {
                AudioInfo held=fallback.PlayerInfo(source);
                if(held.Phase==1){Audio=held;return;}
                // Never combine an old bridge artist with a new, unrelated player's title.
                if(held.Phase==2 && held.Artist.Trim().Equals(artist.Trim(),StringComparison.OrdinalIgnoreCase))track=held.Track;
            }
            Audio=new AudioInfo(2,source,station,artist,track);
        }catch{Audio=new AudioInfo();}
    }
    public void Dispose(){motion.Dispose();extension.Dispose();primary.Dispose();prior.Dispose();fallback.Dispose();}
}
