using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Web.Script.Serialization;

internal static class ActivityTest {
    static int count;
    static void Check(bool ok,string label){
        if(!ok)throw new Exception(label);
        count++;
    }
    static void Filters() {
        var filter=new ActivityFilter();
        var a=new ActivityData{Transport=3,Health=25,ActiveActor=1,Store=true};
        var v=filter.Observe(a,100,false);
        Check(!v.Store && v.Transport==0 && v.Health==25,"delay only unstable labels");
        a.Health=20;
        Check(filter.Observe(a,500,false).Health==-1,"low entry deferred");
        a.Health=57;a.Store=false;
        v=filter.Observe(a,2900,false);
        Check(!v.Store && v.Health==57,"short dip and shop suppressed");
        a.Pursuit=true;a.Stars=2;a.Health=24;
        v=filter.Observe(a,3100,false);
        Check(!v.Pursuit && v.Stars==2 && v.Transport==3,"wanted with no premature pursuit");
        a.Stars=3;
        v=filter.Observe(a,3400,false);
        Check(v.Pursuit && v.Health==-1,"major pursuit preempts");
        a.Stars=2;
        v=filter.Observe(a,6100,false);
        Check(v.Pursuit && v.Health==24,"sustained low and minor pursuit");
        a.ActiveActor=2;
        Check(filter.Observe(a,6200,false).Health==-1,"reset on switch");
        v=filter.Observe(a,6300,true);
        Check(v.Health==-1 && v.Stars==-1 && !v.Pursuit && v.Transport==0,"pause drops all fields");
        Check(!filter.Observe(a,9900,false).Pursuit,"fresh dwell after pause");
        Check(filter.Observe(a,12900,false).Pursuit,"minor pursuit sustained");
        Check(filter.Observe(null,13100,false).Stars==-1,"missing frame");
        Check(!filter.Observe(a,19100,false).Pursuit,"no stale reentry");
        a.Pursuit=false;a.Stars=0;
        Check(!filter.Observe(a,22100,false).Pursuit,"lost pursuit on next send");
        Check(!filter.Observe(a,27000,false).Store && filter.Observe(a,27001,false).Health==-1,"poll gap");
    }
    static void Bridges(){
        int pid=Process.GetCurrentProcess().Id;
        using(var s=new Signal(pid,Environment.CurrentDirectory,DateTime.UtcNow))
        using(var f=MemoryMappedFile.OpenExisting(@"Local\ViceAirPresence5-"+pid))
        using(var e=MemoryMappedFile.OpenExisting(@"Local\ViceAirPresence6-"+pid))
        using(var a=f.CreateViewAccessor(0,912))
        using(var b=e.CreateViewAccessor(0,48)){
            var p=new Options();
            ulong t=Signal.GetTickCount64();
            a.Write(0,2);a.Write(4,pid);a.Write(8,t);a.Write(16,0x35534156);a.Write(20,1);a.Write(24,1);
            s.Update(p);Check(s.Current && s.Actor==1 && s.Extra==null,"v5 by itself");
            b.Write(0,2);b.Write(4,pid);b.Write(8,t);b.Write(16,0x36534156);b.Write(20,4);b.Write(24,1);b.Write(28,40);
            b.Write(32,5);b.Write(36,17);b.Write(40,3);b.Write(44,1);
            s.Update(p);Check(s.Extra!=null && s.Extra.Health==40 && s.Extra.Pursuit && s.Extra.Weather==3 && s.Extra.Transport==5 && s.Extra.Hour==17,"matching snapshot");
            b.Write(8,t-1);s.Update(p);Check(s.Extra==null && s.Actor==1,"tick mismatch");
            b.Write(8,t);b.Write(4,pid+1);s.Update(p);Check(s.Extra==null,"foreign pid");
            b.Write(4,pid);b.Write(16,1);s.Update(p);Check(s.Extra==null,"marker");
            b.Write(16,0x36534156);b.Write(0,3);s.Update(p);Check(s.Extra==null,"torn supplement");
            b.Write(0,4);b.Write(44,2);s.Update(p);Check(s.Extra==null,"conflicting actor");
            a.Write(20,3);s.Update(p);Check(s.Extra.ActiveActor==2,"active duo identity");
            b.Write(44,0);s.Update(p);Check(s.Extra.Health<0,"missing active actor hides health");
            b.Write(44,2);b.Write(20,0);s.Update(p);Check(!s.Extra.Pursuit,"cannot chase at zero stars");
            b.Write(20,7);s.Update(p);Check(s.Extra==null,"out-of-range wanted");
            b.Write(20,4);b.Write(36,24);s.Update(p);Check(s.Extra==null,"invalid hour");
            b.Write(36,12);b.Write(28,101);s.Update(p);Check(s.Extra==null,"invalid health");
            b.Write(28,49);a.Write(900,2);s.Update(p);Check(s.Extra==null && s.Menu==2,"paused");
            a.Write(900,0);a.Write(8,t-7500);b.Write(8,t-7500);s.Update(p);Check(!s.Fresh && s.Extra==null && s.Actor==0,"stale pair");
        }
    }
    static void Privacy(){
        var p=new Options{Enabled=true};
        for(int i=1;i<Preview.Names.Length;i++){
            var sample=Preview.Card(i,p);
            Check(sample.IsSimulation && Presence.Activity(sample,1,0,p)==null,"sample blocked "+i);
            bool blocked=false;
            try{Preview.Update(sample,"",true,p);}catch(ArgumentException){blocked=true;}
            Check(blocked,"sample not accepted as live");
            Console.WriteLine("{0}: {1} | {2} | {3} | {4}",i,sample.Details,sample.State,sample.Hover,sample.Badge);
        }
        var view=new Display{Details="Playing Vodka"};
        var json=new JavaScriptSerializer();
        p.Minimal=true;string body=json.Serialize(Presence.Activity(view,1,0,p));
        Check(!body.Contains("assets") && !body.Contains("timestamps"),"minimal has no artwork or timestamps");
        p.Minimal=false;body=json.Serialize(Presence.Activity(view,1,0,p));
        Check(!body.Contains("small_text") && !body.Contains("large_text"),"no empty hovers");
        Preview.Update(view,"OK",true,p);
        Check(Preview.Supported("Health") && !Preview.Supported("Hangout") && Preview.Card(0,p.Copy())==view,"live view");
        var hidden=p.Copy();hidden.Character=false;
        Check(Preview.Card(0,hidden)!=view,"settings changes invalidate previous card");
        Preview.Clear();Check(!Preview.Supported("Health"),"no extension");
        p.Enabled=false;Check(Presence.Activity(view,1,0,p)==null,"sharing off");
    }
    static void Profile() {
        string file=Path.Combine(Path.GetTempPath(),"Presence-"+Guid.NewGuid().ToString("N")+".json");
        try{
            var old=new Options{Enabled=true,Track=false,Emojis=false,StartWithWindows=true};
            var j=new JavaScriptSerializer();
            var dict=j.Deserialize<System.Collections.Generic.Dictionary<string,object>>(j.Serialize(old));
            foreach(string field in "Wanted Specific Chapter Health Hangout Minimal Vehicle TimeOfDay Weather Speed Metric LocalRefresh DiscordRefresh".Split(' '))dict.Remove(field);
            File.WriteAllText(file,j.Serialize(dict));
            var before=File.ReadAllText(file);
            var local=Options.Load(file);
            Check(local.Enabled && local.StartWithWindows && !local.Emojis && !local.Track && local.AutoBuild,"3.4.1 migration");
            Check(!local.Wanted && !local.Specific && !local.Health && !local.Chapter && !local.Hangout &&
                  !local.Minimal && !local.Speed && !local.Vehicle && !local.Weather && !local.TimeOfDay,"preserve privacy");
            Check(before==File.ReadAllText(file),"migration does not overwrite original");
            local.Minimal=local.Hangout=true;local.Enabled=false;local.Save(file);
            var back=Options.Load(file);
            Check(!back.Enabled && back.StartWithWindows && back.Minimal && back.Hangout && !back.Wanted,"persist opt-out");
            back.Enabled=true;back.Save(file);
            Check(Options.Load(file).Enabled,"persist opt-in");
            File.Delete(file);
            Check(!Options.Load(file).Enabled,"fresh profile starts private");
            File.WriteAllText(file,"{");
            Check(!Options.Load(file).Enabled,"damaged profile starts private");
            dict["Wanted"]=true;File.WriteAllText(file,j.Serialize(dict));
            Check(!Options.Load(file).AutoBuild && !Options.Load(file).Enabled,"partial upgrade fails closed");
        }finally{File.Delete(file);}
    }
    static int Main(){
        Console.OutputEncoding=new UTF8Encoding(false);
        Filters(); Bridges(); Privacy(); Profile();
        Console.WriteLine("PASS "+count+" activity, sample isolation, bridge and restart checks");
        return 0;
    }
}
