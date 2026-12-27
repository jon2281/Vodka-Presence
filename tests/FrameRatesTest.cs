using System;
using System.Text;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;
internal class FrameRatesTest {
    static int completed;
    static readonly DateTime start=new DateTime(2026,12,25,12,0,0,DateTimeKind.Utc);
    static string Title(double fps){return "Americas | VODKA "+fps.ToString(CultureInfo.InvariantCulture)+" fps 16 ms/frame";}
    static string Line(double when,string message) {
        return "[stderr] "+start.AddSeconds(when).ToString("yyyy-MM-ddTHH:mm:ss.ffffffZ",CultureInfo.InvariantCulture)+"  INFO larp_gpu::"+message+"\r\n";
    }
    static string Status(double when,int count) {
        return Line(when,"dlssfg: DLSS frame generation: running status=0x0 presented_each="+count+" most_generated=5 hudless=true");
    }
    static void Assert(bool ok,string what){if(!ok)throw new Exception(what);completed++;}
    static int Main(){
        string root=Path.Combine(Path.GetTempPath(),"VodkaFpsTest"+Guid.NewGuid().ToString("N"));
        string dir=Path.Combine(root,"logs"), file=Path.Combine(dir,"launcher.log");
        Directory.CreateDirectory(dir);
        try {
            var r=new FrameRates(root,start);
            Func<double,string> read=at=>r.Sample(start.AddSeconds(at),Title(60),true,true);
            Assert(read(0)=="60 FPS","title alone");
            Assert(r.Sample(start.AddSeconds(1),"",true,true)=="","no data");
            File.WriteAllText(file,Status(-2,4)+Line(1,"dlssfg: DLSS frame generation: on, 3 generated to each frame of the title (4x); generated_each=3"));
            Assert(read(2)=="60 FPS","ignore stale and requested generation");
            File.AppendAllText(file,Status(3,2));
            Assert(read(3)=="60 FPS (≈120 FG)","two frames");
            File.AppendAllText(file,Status(4,4));
            Assert(read(4)=="60 FPS (≈240 FG)","four frames");
            File.AppendAllText(file,Status(5,1));
            Assert(read(5)=="60 FPS","disabled");
            File.AppendAllText(file,Status(6,4).Replace("status=0x0","status=0x8"));
            Assert(read(6)=="60 FPS","no status error");
            File.AppendAllText(file,Status(7,4));
            Assert(read(7).Contains("240 FG"),"reenabled");
            File.AppendAllText(file,Line(8,"dlssfg: DLSS frame generation: paused for frame reason=\"no_inputs\""));
            Assert(read(8)=="60 FPS","paused");
            File.AppendAllText(file,Status(9,4));
            Assert(r.Sample(start.AddSeconds(9),Title(60),false,true)=="60 FPS","focus loss");
            Assert(read(10)=="60 FPS","no stale FG on refocus");
            File.AppendAllText(file,Status(11,4));
            Assert(read(11).Contains("240 FG"),"fresh on refocus");
            Assert(read(19).Contains("240 FG") && read(27)=="60 FPS","drop stale status");
            File.WriteAllText(file,Status(28,3));
            Assert(read(28)=="60 FPS (≈180 FG)","log rollover");
            File.WriteAllText(file,"");
            Assert(read(29)=="60 FPS","empty log");
            var text=Status(30,4);
            File.AppendAllText(file,text.Substring(0,90));
            Assert(read(30)=="60 FPS","split line");
            File.AppendAllText(file,text.Substring(90));
            Assert(read(31)=="60 FPS (≈240 FG)","complete line");
            Assert(r.Sample(start.AddSeconds(32),Title(60),true,false)=="60 FPS","unverified log");
            File.AppendAllText(file,Line(33,"host: 18.6 fps, 53.8 ms/frame (2.4 ms preparing)"));
            r.Reset();
            Assert(r.Sample(start.AddSeconds(33),"",true,true)=="19 FPS (≈74 FG)","host fallback and unrounded math");
            Assert(r.Sample(start.AddSeconds(42),"",true,true)=="","no old host data");
            r.Reset();
            File.WriteAllText(file,Status(50,2));
            for(int i=0;i<10;i++)r.Sample(start.AddSeconds(50+i*1.5),Title(i<5?30:60),true,true);
            Assert(r.Sample(start.AddSeconds(63.6),Title(100),true,true)=="45 FPS (≈90 FG)","15-second rolling average and duplicate wakeup");
            File.AppendAllText(file,Status(65,2));
            Assert(r.Sample(start.AddSeconds(65),Title(60),true,true)=="48 FPS (≈96 FG)","sliding expiration");
            File.AppendAllText(file,Line(66,"dlssfg: DLSS frame generation: window focus regained; DLSS-G re-enable scheduled generated_each=3"));
            Assert(!read(66).Contains("FG"),"re-enable pending");
            File.AppendAllText(file,"[launcher] Play finished\r\n"+Status(67,4));
            Assert(!read(67).Contains("FG"),"closed session");
            File.WriteAllText(file,Status(78,2));r.Reset();
            Assert(!read(68).Contains("FG"),"future timestamps");
            r.Reset();
            File.WriteAllText(file,new string('p',240000)+"\r\n"+Status(70,4));
            Assert(read(70)=="60 FPS (≈240 FG)","tail only");
            r.Reset();
            string build="[stderr] "+start.ToString("o",CultureInfo.InvariantCulture)+"  INFO vodka_continued: vodka build version=\"1.1.2\"\r\n";
            File.WriteAllText(file,build+Status(71,3));
            Assert(r.Sample(start.AddSeconds(71),"Americas | Vodka Continued 40 fps",true,true)=="40 FPS (≈120 FG)","Continued frame rates");
            File.AppendAllText(file,build.Replace(start.ToString("o"),start.AddSeconds(72).ToString("o"))+Status(72,4));
            Assert(!read(72).Contains("FG"),"future Continued build does not leak frame generation");
            var gate=new PublicationGate();Assert(gate.Ready(0),"first update");
            gate.Mark(500);
            Assert(!gate.Ready(15499) && gate.SleepMs(15499)==1,"strict cooldown");
            Assert(gate.Ready(15500),"15 seconds");
            gate.Mark(15508);Assert(!gate.Ready(30507),"settings and retries share gate");
            var prefs=new Options();
            Func<Display> show=()=>Display.Render(prefs,1,2,0,new AudioInfo(2,1,"Custom","Test artist","Test track"),"In game","Vodka 0.9.2 • 4K","Xbox Series X"," • 60 FPS (≈120 FG)",false);
            var enabled=show();var json=new JavaScriptSerializer();
            Assert(enabled.Badge.StartsWith("60 FPS (≈120 FG)") && !enabled.State.Contains("FPS") && !enabled.Details.Contains("FPS"),"badge only");
            Assert(json.Serialize(Presence.Activity(enabled,1,0,prefs)).Contains("120 FG"),"activity payload");
            prefs.Performance=false;
            Assert(!json.Serialize(Presence.Activity(show(),1,0,prefs)).Contains("FPS"),"toggle hides both");
            prefs.Artwork=false; prefs.Performance=true;
            Assert(show().Details.Contains("Jason • On a Mission") && show().State.Contains("Test track") && show().Details.Length<=32,"badge-free fallback preserves gameplay and track");
            prefs.Character=false;prefs.Mode=false;
            Assert(show().Details.EndsWith("60 FPS (≈120 FG)") && show().State.Contains("Test track"),"badge-free FPS when space permits");
            Console.WriteLine("PASS "+completed+" FPS, telemetry freshness, privacy and cadence checks");
            return 0;
        } catch(Exception e){Console.WriteLine(e.Message);return 1;}
        finally{File.Delete(file);Directory.Delete(dir);Directory.Delete(root);}
    }
}
