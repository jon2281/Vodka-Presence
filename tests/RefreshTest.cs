using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Diagnostics;
using System.Web.Script.Serialization;

internal class RefreshTest {
    static int count;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
    static void Rates(){
        var p=new Options();
        var gate=new PublicationGate();
        Check(gate.Ready(0) && p.QuickPreview && p.SpeedInterval==5000,"first sample");
        gate.Accepted(100,"42 mph");
        Check(gate.Target(101,"42 mph",p,true)==15000,"same speed");
        Check(gate.Target(101,"43 mph",p,false)==15000,"reconnect");
        foreach(var interval in new[]{5000,10000,15000}){
            p.DiscordRefresh=(interval/1000)+"s";
            int actual=gate.Target(110,"43 mph",p,true);
            Check(actual==interval,"interval");
            Check(gate.SleepMs(interval+99,actual)==1 && !gate.Ready(interval+99,actual) && gate.Ready(interval+100,actual),"boundary");
            Check(gate.Target(120,"",p,true)==interval,"remove stale speed");
        }
        p.DiscordRefresh="5s";
        Check(!gate.Ready(120,1),"no custom interval bypass");
        gate.Failed(5100);
        Check(!gate.Ready(20099,5000) && gate.Ready(20100,5000),"pause after rejection");
        gate.Failed(20100);
        Check(!gate.Ready(50099,5000) && gate.Ready(50100,5000),"backoff");
        gate.Accepted(50100,"20 mph");
        Check(gate.Target(80000,"22 mph",p,true)==15000 && gate.Target(340000,"22 mph",p,true)==5000,"recover after quiet period");
        foreach(string name in new[]{"Speed","Vehicle","Minimal","Enabled"}){
            var next=p.Copy();typeof(Options).GetField(name).SetValue(next,name=="Minimal");
            Check(gate.Target(350000,"24 mph",next,true)==15000 && !p.SameDisclosure(next),"privacy "+name);
        }
        gate=new PublicationGate();
        int sent=0;
        for(int i=0;i<60000;i+=250){
            string next=(i/1500)+" mph";
            if(!gate.Ready(i,gate.Target(i,next,p,sent!=0)))continue;
            gate.Accepted(i,next);sent++;
        }
        Check(sent==12,"bounded sustained acceleration");
    }
    static void LiveFields(){
        var p=new Options();
        var a=new ActivityData{Transport=3,SpeedCms=2906,ActiveActor=1};
        Func<int,int,Display> render=(mode,menu)=>Display.Render(p,1,mode,menu,null,"In game","","","",false,false,a);
        Check(render(1,0).VisibleSpeed(2)=="65 mph","details");
        var hover=render(2,0);
        Check(hover.VisibleSpeed(1)=="65 mph" && hover.VisibleSpeed(2)=="","art fallback");
        Check(render(1,1).VisibleSpeed(0)=="","in menu");
        Check(Preview.Card(19,p).VisibleSpeed(0)=="","examples are local only");
        a.SpeedCms=2907;
        Check(render(1,0).VisibleSpeed(0)=="65 mph","rounded speed");
        a.SpeedCms=0;
        Check(render(1,0).VisibleSpeed(0)=="0 mph","stopped");
        p.Metric=true;
        Check(render(1,0).VisibleSpeed(0)=="0 km/h","unit preference");
        p.Speed=false;
        Check(render(1,0).VisibleSpeed(0)=="","disabled");
    }
    static void Read(){
        var wait=new AutoResetEvent(false);
        using(wait){
            int wake=0;
            var signals=new WaitHandle[]{wait};
            Check(Presence.WaitForReading(signals,1000,()=>{wake++;return true;})==WaitHandle.WaitTimeout && wake==1,"fresh frame");
            wait.Set();
            Check(Presence.WaitForReading(signals,1000,()=>{wake++;return false;})==0 && wake==1,"settings interrupt");
        }
        int pid=Process.GetCurrentProcess().Id;
        using(var s=new Signal(pid,Environment.CurrentDirectory,DateTime.UtcNow))
        using(var m=MemoryMappedFile.OpenExisting(@"Local\ViceAirPresence5-"+pid))
        using(var w=m.CreateViewAccessor(0,912)){
            Check(!s.MotionChanged,"empty");
            w.Write(0,1);Check(!s.MotionChanged,"writing");
            w.Write(4,pid);w.Write(8,Signal.GetTickCount64());w.Write(16,0x35534156);w.Write(20,1);w.Write(24,1);w.Write(0,2);
            Check(s.MotionChanged,"committed");
            s.Update(new Options());
            Check(!s.MotionChanged && s.Fresh,"consumed");
            w.Write(0,4);Check(s.MotionChanged,"next");
        }
    }
    static void Preferences(){
        var p=new Options();
        var old=p.Copy();old.LocalRefresh="Normal";old.DiscordRefresh="10s";
        Check(p.SameDisclosure(old) && !old.QuickPreview,"timing keeps existing RPC");
        string fn=Path.Combine(Path.GetTempPath(),"VP-Rates-"+Guid.NewGuid().ToString("N")+".json");
        try{
            old.Save(fn);var loaded=Options.Load(fn);
            Check(loaded.DiscordRefresh=="10s" && loaded.LocalRefresh=="Normal","persisted");
            var j=new JavaScriptSerializer();
            var data=j.Deserialize<Dictionary<string,object>>(File.ReadAllText(fn));
            data["DiscordRefresh"]="1s";File.WriteAllText(fn,j.Serialize(data));
            Check(!Options.Load(fn).Enabled,"unknown rate");
            data.Remove("DiscordRefresh"); File.WriteAllText(fn,j.Serialize(data));
            Check(!Options.Load(fn).Enabled,"half pair");
            data.Remove("LocalRefresh");data["Track"]=false;File.WriteAllText(fn,j.Serialize(data));
            loaded=Options.Load(fn);
            Check(loaded.Enabled && !loaded.Track && loaded.LocalRefresh=="Fast" && loaded.DiscordRefresh=="5s","3.5.1 settings");
        }finally{File.Delete(fn);}
    }
    static int Main(){
        try{Rates();LiveFields();Preferences();Read();Console.WriteLine("PASS "+count+" speed cadence, privacy, backoff and settings checks");return 0;}
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
