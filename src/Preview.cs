using System;

// The watcher publishes a one-way read-only view to the UI. Fixtures never flow back.
internal static class Preview {
    internal static readonly string[] Names={"Live game","Four-star chase","Heist · low health","Wardrobe",
        "Together","Game paused","No signals","Boat at sunset","Rainy morning","Wanted only",
        "Store","Hangout","On foot","Mission · radio","Minor pursuit","Loading","AFK","In menus","Aircraft",
        "Driving","Plane","Helicopter","Mission in a car","Bike","Stopped","Unknown speed"};
    sealed class Snapshot {
        internal Display Card;
        internal string Info;
        internal bool Extended, Motion;
        internal Options Settings;
        internal ulong Stamp;
    }
    static volatile Snapshot last;
    internal static void Clear(){last=null;}
    internal static void Update(Display view,string status,bool extended,Options p,bool motion=false){
        if(view==null || view.IsSimulation)throw new ArgumentException("Live game data only.");
        last=new Snapshot {Card=view, Info=status, Extended=extended,Motion=motion,Settings=p,Stamp=Signal.GetTickCount64()};
    }
    static Snapshot Current() {
        var sample=last;
        return sample!=null && Signal.GetTickCount64()-sample.Stamp<=6500 ? sample:null;
    }
    internal static bool Supported(string key) {
        switch(key){
            case "Chapter":case "Hangout":case "Specific":return false;
            case "Speed":case "Metric":
                var live=Current();return live!=null && live.Motion;
            case "Weather":case "Vehicle":case "TimeOfDay":case "Wanted":case "Health":
                var sample=Current();return sample!=null && sample.Extended;
            default:return true;
        }
    }
    internal static string Info(int index) {
        if(index==0) {
            var sample=Current();
            return sample==null?"Set your preferences now or choose Next to try a sample. Live stats need a compatible Vice Air signal.":sample.Info;
        }
        switch(index){
            case 1:return "Active pursuit · 4 stars · Jason at 64% health · radio off";
            case 2:return "Heist and chapter are samples only · 2 stars · Lucia at 19% · music playing";
            case 3:return "Wardrobe is a sample only · YouTube Music playing";
            case 4:return "Two characters together · no relationship inferred · Jason is active";
            case 5:return "Pause takes priority over a previous pursuit.";
            case 6:return "No reliable signals. Only the safe fallback can appear.";
            case 7:return "Boat · clear weather · 18:00 in game";
            case 8:return "Car · rain · 07:00 in game";
            case 9:return "Wanted level 3 · no confirmed pursuit";
            case 10:return "Shopping is a sample only.";
            case 11:return "Sample only. Turn on Hangout to try this optional label.";
            case 12:return "On foot · 25% health · music paused";
            case 13:return "Generic mission · long track and station · no story details";
            case 14:return "2 stars with confirmed pursuit";
            case 15:return "Loading · no old gameplay";
            case 16:return "Idle · AFK enabled by default";
            case 17:return "Menu takes priority over active gameplay.";
            case 18:return "Aircraft · type unknown · fog · 11:00 in game";
            case 19:return "Car · change speed units under Gameplay";
            case 20:return "Plane · YouTube Music is playing";
            case 21:return "Helicopter · watch the speed change units";
            case 22:return "A mission keeps priority. Check the artwork hover for the vehicle.";
            case 23:return "Bike · radio playing";
            case 24:return "A confirmed stop displays zero.";
            case 25:return "Car · no reliable speed reading";
            default:return "Offline sample";
        }
    }
    internal static Display Card(int index,Options p) {
        if(index==0){
            var sample=Current();
            if(sample==null)return new Display {Details="Waiting for GTA VI",State="No live readings yet"};
            // Invalidate a card immediately while the watcher applies stricter preferences.
            foreach(var f in typeof(Options).GetFields())
                if(!object.Equals(f.GetValue(p),f.GetValue(sample.Settings)))
                    return new Display {Details="Updating preview…"};
            return sample.Card;
        }
        int actor=1,mode=1,menu=0;
        var a=new ActivityData {Health=85,ActiveActor=1};
        var music=new AudioInfo();
        string fps="60 FPS (120 FG)";
        switch(index){
            case 1: a.Stars=4;a.Pursuit=true;a.Health=64;break;
            case 2: actor=a.ActiveActor=2;a.Stars=2;a.Pursuit=true;a.Heist=true;a.Health=19;a.Chapter=3;
                music=new AudioInfo(2,1,"YouTube Music","Neon Arcade","Coast to Coast");break;
            case 3: a.Wardrobe=true;music=new AudioInfo(2,1,"YouTube Music","Blue Hour - Topic","Afterglow (Official Audio)");break;
            case 4: actor=3;break;
            case 5: a.Stars=4;a.Pursuit=true;menu=2;break;
            case 6: actor=mode=0;fps="";a=new ActivityData();break;
            case 7: a.Transport=5;a.SpeedCms=1565;a.Hour=18;a.Weather=1;break;
            case 8: a.Transport=3;a.SpeedCms=2146;a.Hour=7;a.Weather=3;break;
            case 9: a.Stars=3;break;
            case 10:a.Store=true;break;
            case 11:a.Hangout=true;break;
            case 12:a.Transport=1;a.Health=25;music=new AudioInfo(1);break;
            case 13:mode=2;music=new AudioInfo(2,0,"Vice Air After Hours","The Midnight Drive","Cruising Past the Last Streetlight");break;
            case 14:a.Stars=2;a.Pursuit=true;break;
            case 15:a.Loading=true;break;
            case 16:break;
            case 17:menu=1;break;
            case 18:a.Transport=6;a.Hour=11;a.Weather=5;break;
            case 19:a.Transport=3;a.SpeedCms=2906;break;
            case 20:a.Transport=7;a.SpeedCms=9611;a.Hour=17;
                music=new AudioInfo(2,1,"YouTube Music","Neon Arcade","Coast to Coast");break;
            case 21:actor=a.ActiveActor=2;a.Transport=8;a.SpeedCms=4828;a.Hour=20;break;
            case 22:actor=a.ActiveActor=2;mode=2;a.Transport=3;a.SpeedCms=2906;
                music=new AudioInfo(2,0,"Vice Air","Blue Hour","Afterglow");break;
            case 23:a.Transport=4;a.SpeedCms=1878;music=new AudioInfo(2,0,"Vice Air","Blue Hour","Afterglow");break;
            case 24:a.Transport=3;a.SpeedCms=0;break;
            case 25:a.Transport=3;break;
            default:throw new ArgumentOutOfRangeException("index");
        }
        var card=Display.Render(p,actor,mode,menu,music,a.Loading?"Starting GTA VI":"In game",
            "Vodka Continued 1.1.2","",fps,false,index==16,a);
        card.IsSimulation=true;
        return card;
    }
}
