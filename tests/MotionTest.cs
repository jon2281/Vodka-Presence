using System;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;

internal static class MotionTest {
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
    static byte[] Frame(int speed,int kind,int actor) {
        var b=new byte[32];
        BitConverter.GetBytes(123UL).CopyTo(b,8);
        BitConverter.GetBytes(speed).CopyTo(b,20);
        BitConverter.GetBytes(kind).CopyTo(b,24);
        BitConverter.GetBytes(actor).CopyTo(b,28);
        return b;
    }
    static void Motion(){
        var a=new ActivityData{ActiveActor=2,Transport=6};
        Check(a.ReadMotion(Frame(2513,8,2),123) && a.Transport==8 && a.SpeedCms==2513,"helicopter");
        a.Transport=6;
        Check(!a.ReadMotion(Frame(2513,8,1),123) && a.SpeedCms==-1,"actor mismatch");
        Check(!a.ReadMotion(Frame(2513,7,2),122),"different tick");
        Check(!a.ReadMotion(Frame(2513,3,2),123),"different vehicle family");
        Check(!a.ReadMotion(Frame(2513,9,2),123),"unknown vehicle type");
        Check(!a.ReadMotion(Frame(-2,7,2),123) && !a.ReadMotion(Frame(50001,7,2),123),"invalid speed");
        Check(a.ReadMotion(Frame(-1,7,2),123) && a.SpeedCms==-1 && a.Transport==7,"type without speed");
        a.Transport=1;
        Check(!a.ReadMotion(Frame(0,1,2),123),"no speed on foot");
        a.Transport=3;a.SpeedCms=2906;
        var f=new ActivityFilter();
        Check(f.Observe(a,10,false).SpeedCms==-1,"wait for stable travel");
        Check(f.Observe(a,3010,false).SpeedCms==2906,"stable car");
        a.SpeedCms=0;
        Check(f.Observe(a,3100,false).SpeedCms==0,"stationary");
        a.Transport=1;a.SpeedCms=-1;
        Check(f.Observe(a,3200,false).SpeedCms==-1,"exit clears speed");
        a.Transport=8;a.SpeedCms=2513;
        Check(f.Observe(a,3300,false).SpeedCms==-1 && f.Observe(a,6300,false).SpeedCms==2513,"new vehicle");
        a.ActiveActor=1;
        Check(f.Observe(a,6500,false).SpeedCms==-1 && f.Observe(a,9500,false).SpeedCms==2513,"new actor");
        Check(f.Observe(a,9700,true).SpeedCms==-1,"suspended");
        Check(f.Observe(null,9800,false).SpeedCms==-1,"missing");
    }
    static string Text(Display d){return d.Details+" "+d.State+" "+d.Hover+" "+d.Badge;}
    static void Cards(){
        var p=new Options();
        var car=Preview.Card(19,p);
        Check(car.Details=="🚗 Car · 65 mph",car.Details);
        Check(Preview.Card(20,p).Details=="✈️ Plane · 215 mph",Preview.Card(20,p).Details);
        Check(Preview.Card(21,p).Details=="🚁 Helicopter · 108 mph",Preview.Card(21,p).Details);
        var mission=Preview.Card(22,p);
        Check(mission.Details=="🎯 On a Mission" && mission.Hover.Contains("Car · 65 mph"),Text(mission));
        Check(Preview.Card(24,p).Details.Contains(" · 0 mph"),"confirmed zero");
        Check(!Text(Preview.Card(25,p)).Contains("mph"),"no made up zero");
        Check(Preview.Card(23,p).Details.Contains("Bike · 42 mph"),"bike");
        Check(Preview.Card(7,p).Details.Contains("Boat · 35 mph"),"boat");
        p.Metric=true;
        Check(Preview.Card(19,p).Details=="🚗 Car · 105 km/h","metric");
        p.Speed=false;
        Check(Preview.Card(19,p).Details=="🚗 Car" && !Text(Preview.Card(22,p)).Contains("km/h"),"speed disabled");
        p.Speed=true;p.Vehicle=false;
        Check(!Text(Preview.Card(21,p)).Contains("Helicopter") && !Text(Preview.Card(21,p)).Contains("km/h"),"vehicle disabled");
        p.Vehicle=true;p.Minimal=true;
        Check(!Text(Preview.Card(21,p)).Contains("km/h"),"minimal");
        p.Minimal=false;p.Artwork=false;
        Check(Preview.Card(20,p).Details.StartsWith("✈️ ") && Preview.Card(20,p).Details.Contains("346 km/h"),"no art");
        var a=new ActivityData{ActiveActor=2,Transport=8,SpeedCms=4828,Stars=4,Pursuit=true};
        p.Artwork=true;
        Func<int,bool,Display> card=(menu,idle)=>Display.Render(p,2,1,menu,null,"In game","","","",false,idle,a);
        var chase=card(0,false);
        Check(chase.Details.Contains("Police Chase") && chase.Hover.Contains("Helicopter · 174 km/h"),Text(chase));
        Check(!Text(card(1,false)).Contains("km/h") && !Text(card(0,true)).Contains("km/h"),"menu and AFK");
        foreach(bool art in new[]{true,false})foreach(bool icons in new[]{true,false}){
            p.Artwork=art;p.Emojis=icons;
            for(int i=0;i<=6;i++){
                a.Stars=i;a.SpeedCms=50000;
                var d=card(0,false);
                Check(Display.Units(d.Details)<=32 && Display.Units(d.State)<=38 && Display.Units(d.Hover)<=64 && Display.Units(d.Badge)<=64,"width "+i);
            }
        }
    }
    static void Files(){
        string root=Path.Combine(Environment.CurrentDirectory,"motion-fixture-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(root,"prefs.json");
        Directory.CreateDirectory(root);
        try {
            var p=new Options{Enabled=true,Speed=false,Metric=true};
            p.Save(file);
            var read=Options.Load(file);
            Check(read.Enabled && !read.Speed && read.Metric,"persist");
            var json=new JavaScriptSerializer();
            var settings=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
            settings.Remove("Metric");
            File.WriteAllText(file,json.Serialize(settings));
            Check(!Options.Load(file).Enabled,"partial settings fail closed");
            settings.Remove("Speed");
            File.WriteAllText(file,json.Serialize(settings));
            read=Options.Load(file);
            Check(read.Enabled && !read.Speed && !read.Metric,"complete legacy settings");
        }finally{File.Delete(file);Directory.Delete(root);}
    }
    static int Main(){
        try{Motion();Cards();Files();Console.WriteLine("Motion and profile checks passed = "+checks);return 0;}
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
