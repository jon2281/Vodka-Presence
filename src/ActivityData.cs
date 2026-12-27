using System;

// Closed set of game values. No untrusted game strings can enter the card.
internal sealed class ActivityData {
    internal int Stars=-1, Health=-1, Hour=-1, Weather, ActiveActor, Transport, Chapter;
    internal bool Pursuit, Heist, Wardrobe, Store, Hangout, Loading;
    internal int SpeedCms=-1;

    // The v7 packet is only an optional refinement of a validated v6 observation.
    // The channel has already checked the version, PID and stable sequence.
    internal bool ReadMotion(byte[] data,ulong tick) {
        SpeedCms=-1;
        if(data==null || data.Length!=32 || tick==0 || BitConverter.ToUInt64(data,8)!=tick)return false;
        int speed=BitConverter.ToInt32(data,20),kind=BitConverter.ToInt32(data,24),lead=BitConverter.ToInt32(data,28);
        if(lead!=ActiveActor || lead<1 || lead>2 || kind<0 || kind>8)return false;
        if(Transport!=(kind==7 || kind==8?6:kind))return false;
        if(speed < -1 || speed>50000 || (kind<2 && speed!=-1))return false;
        Transport=kind;SpeedCms=speed;
        return true;
    }
    internal ActivityData Copy(){return (ActivityData)MemberwiseClone();}

    // v6 is an independent optional supplement, never a substitute for a fresh v5 frame.
    internal static ActivityData Decode(byte[] packet,ulong tick,int actor) {
        if(packet==null || packet.Length!=48 || tick==0 || BitConverter.ToUInt64(packet,8)!=tick ||
           actor<1 || actor>3)return null;
        int stars=BitConverter.ToInt32(packet,20), pursuit=BitConverter.ToInt32(packet,24);
        int health=BitConverter.ToInt32(packet,28), transport=BitConverter.ToInt32(packet,32);
        int hour=BitConverter.ToInt32(packet,36), weather=BitConverter.ToInt32(packet,40), active=BitConverter.ToInt32(packet,44);
        if(stars < -1 || stars>6 || pursuit < -1 || pursuit>1 || health < -1 || health>100 ||
           transport<0 || transport>6 || hour < -1 || hour>23 || weather<0 || weather>6 ||
           active<0 || active>2 || (active!=0 && actor!=3 && active!=actor))return null;
        return new ActivityData {
            Stars=stars, Pursuit=stars>0 && pursuit==1, ActiveActor=active,
            Health=active==0?-1:health, Transport=transport, Hour=hour, Weather=weather
        };
    }
}

// Use monotonic time. Enter short-lived activities only after sustained observations.
// Never hold a label after its input is lost or after changing actor or session.
internal sealed class ActivityFilter {
    sealed class Stable {
        int candidate; long since;
        internal bool Accept(int value,long now) {
            if(value!=candidate) {candidate=value;since=now;}
            return value!=0 && now-since>=3000;
        }
        internal void Clear(){candidate=0;since=0;}
    }
    readonly Stable travel=new Stable(), special=new Stable(), low=new Stable(), pursuit=new Stable();
    int actor; long last=-1;
    internal void Reset(){
        actor=0;last=-1;travel.Clear();special.Clear();low.Clear();pursuit.Clear();
    }
    internal ActivityData Observe(ActivityData source,long now,bool suspend) {
        if(suspend || source==null){Reset();return new ActivityData();}
        if(actor!=source.ActiveActor || last<0 || now<last || now-last>4500)Reset();
        last=now;actor=source.ActiveActor;
        var result=source.Copy();
        int kind=source.Wardrobe?1:source.Store?2:source.Hangout?3:0;
        if(!special.Accept(kind,now))result.Wardrobe=result.Store=result.Hangout=false;
        if(!travel.Accept(source.Transport,now)){result.Transport=0;result.SpeedCms=-1;}
        if(!low.Accept(source.Health>=0 && source.Health<25?1:0,now) && source.Health<25)
            result.Health=-1;
        // A confirmed major pursuit can preempt the ordinary dwell immediately.
        bool confirmed=pursuit.Accept(source.Pursuit?1:0,now);
        result.Pursuit=source.Pursuit && source.Stars>0 && (confirmed || source.Stars>=3);
        return result;
    }
}
