using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Diagnostics;
using System.Text;
class SignalTest {
    static int checks;
    static void Check(bool condition, string label){
        checks++;
        if(!condition)throw new Exception(label);
    }
    static int Main(){
        var opt=new Options();
        var audio=new AudioInfo(2,1,"Custom","Test Artist","Test Track");
        Func<Display> demo=()=>Display.Render(opt,1,1,0,audio,"In game","Vodka 0.9.2 • 4K","Xbox Series X"," • 28 FPS",false);
        Check(demo().Details=="🌴 Free-Roaming" && demo().Hover=="Jason" && demo().State=="🎵 Test Track — Test Artist","compact music");
        Check(demo().Badge.Contains("YouTube Music"),"station tooltip");
        opt.Track=false;Check(demo().State=="🎵 Test Artist • YouTube Music","hide title");
        opt.Track=true;opt.Artist=false;Check(demo().State=="🎵 Test Track • YouTube Music","hide artist");
        opt.Station=false;Check(!demo().Hover.Contains("YouTube Music") && !demo().Badge.Contains("YouTube Music"),"hide station");
        opt.Character=false;Check(demo().Details=="🌴 Free-Roaming" && demo().Actor==0,"hidden actor and image");
        opt.Mode=false;Check(demo().Details=="🎮 In game","hidden game state");
        opt.YouTube=false;Check(demo().State=="Vodka 0.9.2 • 4K" && !demo().Hover.Contains("YouTube"),"hidden YouTube");
        opt=new Options{Artwork=false};
        Check(demo().Hover=="" && demo().State=="🎵 Test Track — Test Artist","compact without artwork");
        opt=new Options{Emojis=false};
        Check(demo().Details=="Free-Roaming" && demo().Hover=="Jason" && demo().State=="Test Track — Test Artist","emoji toggle");
        audio.Phase=1;Check(demo().State=="Jason" && !demo().Hover.Contains("Custom"),"stats when paused");
        opt.Character=false;Check(demo().State=="Paused • YouTube Music","paused fallback without stats");
        audio.Phase=0;Check(demo().State=="Vodka 0.9.2 • 4K","off");
        opt=new Options();audio=new AudioInfo(2,0,"Night Radio");
        Check(demo().State=="📻 Night Radio","station only");
        audio=new AudioInfo(2,0,"Night Radio","Artist B","");Check(demo().State=="📻 Artist B • Night Radio","artist fallback");
        audio.Track="Artist B - Tune";Check(demo().State=="📻 Tune — Artist B • Night Radio","dedupe artist");
        audio=new AudioInfo(2,0,"Next","Unknown Artist","C:\\local\\private.mp3");
        Check(demo().State=="📻 Next","file and placeholder");
        audio=new AudioInfo(2,0,"Night Radio","https://example.test","Mission: private");Check(demo().State=="📻 Night Radio","spoiler filters");
        audio=new AudioInfo(2,1,"Custom","Hello\nSpoiler","Objective");Check(demo().State=="🎵 YouTube Music","newline");
        audio=new AudioInfo(2,1,new string('z',100),new string('x',255),new string('y',510));
        Check(demo().State.Length<=38 && demo().State.Contains("… — ") && demo().Hover.Length<=64,"long forms");
        Check(Display.Clip("東京デザインテスト",9).Length<=5,"wide text");
        Check(!Display.Clip("e\u0301abcdefg",4).EndsWith("\ud800"),"unicode");
        audio=new AudioInfo(2,1,"Custom","SingerX","TuneX");
        for(int bits=0;bits<512;bits++){
            opt=new Options{Character=(bits&1)!=0,Mode=(bits&2)!=0,Track=(bits&4)!=0,Artist=(bits&8)!=0,Station=(bits&16)!=0,YouTube=(bits&32)!=0,Artwork=(bits&64)!=0,Build=(bits&128)!=0,Elapsed=(bits&256)!=0};
            var payload=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(Presence.Activity(demo(),1234,0,opt));
            Check(payload.Contains("TuneX")== (opt.Track && opt.YouTube) &&
                  payload.Contains("SingerX")== (opt.Artist && opt.YouTube) &&
                  payload.Contains("YouTube Music")== (opt.Station && opt.YouTube) &&
                  payload.Contains("Jason")==opt.Character && payload.Contains("Free-Roaming")==opt.Mode &&
                  payload.Contains("timestamps")==opt.Elapsed && payload.Contains("large_image")==opt.Artwork &&
                  (opt.Build || !payload.Contains("0.9.2")),"setting matrix "+bits);
        }
        opt=new Options{Enabled=false};Check(Presence.Activity(demo(),1,0,opt)==null,"off stops activity");
        opt=new Options();
        Check(Signal.PlayingAs(0,0)=="" && Signal.PlayingAs(33,42)=="","unknown");
        Check(Signal.PlayingAs(1,0)=="Jason" && Signal.PlayingAs(0,2)=="On a Mission","partial flags");
        Check(Signal.PlayingAs(2,1)=="Lucia • Free-Roaming","mode gate");
        Check(Signal.PlayingAs(1,2)=="Jason • On a Mission","character gate");
        string[] icons={"marts=123456789012345678","oraspong=234567890123456789"};
        Check(Presence.Emoji(1,icons).Contains("123456789012345678.png") && Presence.Emoji(2,icons).Contains("234567890123456789.png"),"image mapping");
        Check(Presence.Emoji(2,new[]{"oraspong=https://example.test"})==Presence.Emoji(0,icons),"no arbitrary links");
        using(var a=new LiveAudio(".",DateTime.UtcNow)) {
            foreach(string line in new[]{"loaded profile build='fake' executable='game_scarlett_master.exe'","radio-web: desktop player YouTube Music","custom-radio: music runs (car 1)","media: Spotify: using the player 'Chrome.music.youtube.com_/.MusicProfile.Default'","media: Spotify reports playing, song 'ignored'"} ) a.Observe("[INFO] "+line,DateTime.UtcNow);
            Check(!a.Routed,"no unselected player");
            a.Observe("[INFO] custom-radio: game radio station F60CF1EA = Custom",DateTime.UtcNow);
            Check(a.Routed,"selected");
            a.Observe("[INFO] media: Spotify: using the player 'browser.exe'",DateTime.UtcNow);
            Check(!a.Routed,"no other browser");
        }
        string go=@"Local\VodkaProbeTest-"+Guid.NewGuid().ToString("N");
        var pi=new ProcessStartInfo(Path.GetFullPath("BridgeProbe.exe"),go){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
        using(var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,go))
        using(var worker=Process.Start(pi))
        using(var sig=new Signal(worker.Id,".",DateTime.UtcNow))
        using(var file=MemoryMappedFile.OpenExisting(@"Local\ViceAirPresence5-"+worker.Id))
        using(var f=file.CreateViewAccessor()){
            // Signal only once the cross-process mapping exists. No console encoding dependency.
            ready.Set();
            Check(worker.WaitForExit(12000),"synthetic bridge publisher timeout");
            Check(worker.ExitCode==0,"synthetic bridge publisher exit code "+worker.ExitCode);
            sig.Update(opt);
            Func<Display> live=()=>Display.Render(opt,sig.Actor,sig.Mode,sig.Menu,sig.Audio,"In game","Vodka 0.9.2","","",false);
            Check(sig.SeenBridge && live().Details=="🌴 Free-Roaming" && live().Hover=="Jason","valid character and mode");
            Check(live().State=="🎵 Test Track — Test Artist" && live().Badge.Contains("YouTube Music"),"playing + attribution");
            f.Write(20,3);sig.Update(opt);
            Check(live().Details=="🌴 Free-Roaming" && live().Hover=="Jason & Lucia" && live().Details.Length<=32,"together free-roam");
            f.Write(24,2);sig.Update(opt);Check(live().Details=="🎯 On a Mission" && live().Hover=="Jason & Lucia" && live().Details.Length<=32,"together on mission");
            opt.Character=false;Check(live().Details=="🎯 On a Mission" && live().Actor==0,"hide both");
            opt.Character=true;opt.Mode=false;Check(live().Details=="🎮 In game" && live().Hover=="Jason & Lucia","duo no mode");
            opt.Mode=true;Check(Presence.Emoji(live().Actor,icons)==Presence.Emoji(0,icons),"no incorrect badge for duo");
            f.Write(20,4);sig.Update(opt);Check(sig.Actor==0 && sig.Mode==0 && sig.Audio.Phase==0,"unknown character");
            f.Write(20,2);f.Write(24,2);f.Write(28,1);sig.Update(opt);
            Check(live().Details=="🎯 On a Mission" && live().State=="Lucia" && sig.Audio.Phase==1,"switch character and pause");
            f.Write(24,0);f.Write(28,0);sig.Update(opt);
            Check(live().Details=="🎮 In game" && live().State=="Lucia" && sig.Audio.Phase==0,"unknown not free roam");
            f.Write(900,1);sig.Update(opt);Check(live().Details=="⚙️ In menus","menu");
            f.Write(900,2);sig.Update(opt);Check(live().Details=="⏸️ Game paused","game paused");
            f.Write(900,0);f.Write(8,(long)Signal.GetTickCount64()-8000);f.Write(904,(long)Signal.GetTickCount64());sig.Update(opt);
            Check(live().Details=="⚙️ In menus" && sig.Audio.Phase==0,"overlay during suspended tick");
            f.Write(904,0L);f.Write(0,3);sig.Update(opt);Check(sig.Actor==0 && sig.Audio.Phase==0,"torn");
            f.Write(0,0);f.Write(904,(long)Signal.GetTickCount64());sig.Update(opt);
            Check(live().Details=="⚙️ In menus" && sig.Audio.Phase==0 && sig.Actor==0,"restart with a fresh menu pulse and no script tick");
            f.Write(904,(long)Signal.GetTickCount64()-3900);sig.Update(opt);
            Check(sig.Menu==0 && sig.Actor==0 && sig.Audio.Phase==0,"expired initial pulse");
            f.Write(904,0L);f.Write(0,4);f.Write(8,(long)Signal.GetTickCount64()-7500);sig.Update(opt);Check(sig.Actor==0 && sig.Audio.Phase==0,"stale");
            f.Write(8,(long)Signal.GetTickCount64());f.Write(4,worker.Id+1);sig.Update(opt);Check(sig.Actor==0 && sig.Audio.Phase==0,"wrong process");
            f.Write(4,worker.Id);f.Write(16,0x33524756);sig.Update(opt);Check(sig.Actor==0 && sig.Audio.Phase==0,"legacy block rejected");
        }
        Console.WriteLine("PASS: "+checks+" audio, spoiler, emoji and cross-process checks");
        return 0;
    }
}
