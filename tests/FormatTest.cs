using System;
class FormatTest{
    static int checks;
    static void Test(bool ok,string what){
        if(!ok)throw new Exception(what);checks++;
    }
    static void Activity(){
        var p=new Options{Enabled=false};
        var d=new ActivityData{Stars=4,Pursuit=true,Health=64,ActiveActor=1,Chapter=2};
        int mode=1,actor=1,menu=0;
        bool minimized=false,away=false;
        AudioInfo music=null;
        Func<Display> read=()=>Display.Render(p,actor,mode,menu,music,"In game","Vodka 1.1.2","","60 FPS (120 FG)",minimized,away,d);
        Func<string> text=()=>{var v=read();return v.Details+"|"+v.State+"|"+v.Hover+"|"+v.Badge;};
        Test(read().Details=="🚨 Police Chase ⭐⭐⭐⭐" && read().State=="Jason · ❤️ 64% · 📖 Ch. 2","offline chase");
        d.Heist=true;d.Pursuit=false;mode=2;
        Test(read().Details=="💰 On a Heist · ⭐⭐⭐⭐","wanted alone does not prove pursuit");
        d.Pursuit=true;Test(read().Details=="🚨 Police Chase ⭐⭐⭐⭐","chase before heist");
        actor=d.ActiveActor=2;d.Stars=2;d.Health=19;d.Chapter=3;
        music=new AudioInfo(2,1,"Custom","Silver Breakers - Topic","Glass Horizon (Official Audio)");
        Test(read().Details=="💰 On a Heist · ⭐⭐" && read().State=="🎵 Glass Horizon — Silver Breakers" &&
            read().Hover=="Lucia · 🩹 19% · 📖 Chapter 3" && read().Badge.Contains("YouTube Music"),"heist over minor, music over stats");
        p.Specific=false;Test(read().Details=="🚔 Evading Cops ⭐⭐","pursuit before mission");
        p.Wanted=false;Test(read().Details=="🎯 On a Mission" && !text().Contains("⭐"),"wanted hidden");
        p.Mode=false;p.Specific=true;Test(read().Details=="🎮 In game","disable mission and heist");
        p.Mode=p.Wanted=true;d.Heist=false;d.Pursuit=false;d.Store=d.Wardrobe=true;
        Test(read().Details=="🎯 On a Mission · ⭐⭐","mission before activity");
        mode=1;d.Stars=0;Test(read().Details=="👕 Changing Outfit","wardrobe before store");
        d.Wardrobe=false;Test(read().Details=="🛍️ At a Store","store");
        d.Store=false;actor=3;d.Hangout=true;
        Test(read().Details=="🌴 Free-Roaming" && read().Hover.Contains("Jason & Lucia · Lucia 🩹 19%"),"opt in, correct health owner");
        p.Hangout=true;Test(read().Details=="💕 Hanging Out","opt-in confirmed hangout");
        d.Hangout=false;Test(!text().Contains("Hanging Out"),"duo cannot imply hangout");
        d.ActiveActor=0;Test(!text().Contains("19%"),"duo unconfirmed health");
        d.ActiveActor=1;actor=2;Test(!text().Contains("19%"),"discard contradictory health");
        d.ActiveActor=actor;music.Phase=1;d.Health=24;
        Test(read().State=="Lucia · 🩹 24% · 📖 Ch. 3" && read().Hover.Contains("🩹 24%"),"24 percent");
        d.Health=25;Test(read().State.Contains("❤️ 25%") && !text().Contains("🩹"),"25 percent");
        d.Health=101;Test(!text().Contains("%"),"invalid health");
        d.Health=24;d.Stars=6;d.Pursuit=true;
        Test(read().Details=="🚨 Police Chase ⭐⭐⭐⭐⭐⭐","maximum supported stars");
        d.Weather=4;d.Hour=23;d.Transport=5;
        Test(read().Hover.Contains("⛈️ Stormy night"),"weather and hour");
        p.Emojis=false;Test(read().Details=="Police Chase · 6 stars" && read().State=="Lucia · Low HP 24% · Ch. 3" &&
            !text().Contains("⛈️"),"text-only");
        d.Stars=7;Test(read().Details=="Boat","ignore out-of-range stars");
        d.Stars=-1;d.Pursuit=false;d.Hour=24;d.Weather=7;
        Test(read().Hover=="Lucia · Low HP 24% · Chapter 3","no invented weather");
        foreach(string s in new[]{"Free-Roaming","On Foot","Cruising","Car","Bike","Boat","Aircraft"}){
            if(s=="Free-Roaming")d.Transport=0;
            Test(read().Details==s,"transport "+s);d.Transport++;
        }
        d.Transport=6;p.Vehicle=false;Test(read().Details=="Free-Roaming","transport hidden");
        p.Emojis=true;d.Stars=3;d.Pursuit=true;music.Phase=2;
        menu=2;Test(read().Details=="⏸️ Game paused" && !text().Contains("⭐") && !text().Contains("24%") && !text().Contains("Horizon"),"pause beats chase");
        menu=1;Test(read().Details=="⚙️ In menus" && read().Actor==0,"menu beats chase");
        menu=0;d.Loading=true;Test(read().Details=="⏳ Loading…" && read().Actor==0,"loading beats chase");
        d.Loading=false;minimized=true;Test(read().Details=="⏸️ Minimized","minimized beats chase");
        minimized=false;away=true;Test(read().Details=="💤 AFK • Away from Keyboard","idle beats chase");
        away=false;p.Minimal=true;
        Test(text()=="Lucia|🎵 Glass Horizon — Silver Breakers||","minimal character plus music");
        p.Character=p.YouTube=false;Test(text()=="Playing Vodka|||" && read().Actor==0,"minimal privacy");
        p.Minimal=false;p.Chapter=false;Test(!text().Contains("Lucia") && !text().Contains("%") && !text().Contains("Ch."),"no indirect actor or health");
        d.Weather=4;d.Hour=23;
        p.Weather=false;Test(read().Hover=="🌙 Night","only time");
        p.TimeOfDay=false;Test(read().Hover=="","neither weather nor time");
        d.Stars=1;p.Emojis=false;Test(read().Details=="Evading Cops · 1 star","singular star");
        p.Enabled=true;p.Character=true;p.Health=false;
        Test(!text().Contains("24%"),"health hidden from state and hover");
        Test(Display.Clip("A👩‍🔧abcdef",5)=="A…" && Display.Clip("a🇨🇦test",4)=="a…" &&
             Display.Clip("A👍🏽abc",4)=="A…","no broken emoji sequence");
    }
    static int Main(){
      try{
        Activity();
        var p=new Options();
        var a=new AudioInfo(2,0,"Wave 103","Signal   Blue","Summer Sun (Official Audio) [Remastered]");
        Func<Display> read=()=>Display.Render(p,2,1,0,a,"In game","Vodka 0.9.2 • 4K","Xbox Series X"," • 60 FPS (≈120 FG)",false);
        Test(read().State=="📻 Summer Sun — Signal Blue • Wave 103",read().State);
        Test(read().Details=="🌴 Free-Roaming" && read().Hover=="Lucia","free roam");
        Test(read().Badge.StartsWith("60 FPS (≈120 FG)") && !read().Badge.Contains("🌴"),"badge");
        a=new AudioInfo(2,1,"Custom","Pearl - Topic","Coast (Explicit) (Lyric Video) [Official Video] 🎵❤️👨‍🚀");
        Test(read().State=="🎵 Coast — Pearl • YouTube Music",read().State);
        a=new AudioInfo(2,0,"Long Station Name","Band","Long summer afternoon at the sea");
        Test(read().State=="📻 Long summer… — Band" && read().Badge.Contains("Long Station Name"),read().State);
        Test(Display.Clip("Blue, (lively again",9)=="Blue…","clean boundary");
        Test(Display.Clip("Blue evening",5)=="Blue…","exact boundary");
        Test(Display.Clip("ABCDEFGHIJKLMNO",9)=="ABCDEFGH…","single word");
        Test(Display.Clip("e\u0301abcdefg",4)=="e\u0301a…","text element");
        Test(Display.Clip(new string('a',300),200).Length==128,"hard cap");
        Test(Display.Clean("Title [2021 Remastered] (Official Music Video)")=="Title","metadata");
        Test(Display.Clean("⚡Mission: private")=="","safe");
        a=new AudioInfo(2,0,"Station","X","A");
        Test(read().State=="📻 Station","one-character labels");
        a=new AudioInfo(2,0,"","",new string('a',50));
        Test(read().State.Length==38 && read().State.EndsWith("…"),"single field");
        a=new AudioInfo{Off=true};Test(read().State=="Lucia","character when radio is off");
        p.Character=false;Test(read().State=="🔇 Vice Air off","off");
        a=new AudioInfo();Test(!read().State.Contains("off"),"unknown");
        a=new AudioInfo(1);Test(read().State=="⏸️ Paused • Vice Air","paused");p.Character=true;
        Test(Display.Render(p,0,0,0,null,"Waiting for gameplay","","","",false).Details=="⏳ Loading…","loading");
        Test(Display.Render(p,0,0,0,null,"secret location","","","",false).Details=="🎮 In game","allowlisted screen");
        var raw=Display.Render(p,0,0,0,null,"unknown","Mission: private","not a console","60 FPS • spoiler",false);
        Test(raw.Details=="🎮 In game" && raw.State+raw.Hover+raw.Badge=="","reject raw strings in technical fields");
        raw=Display.Render(p,1,1,0,null,"In game","Vodka Continued 1.1.2 • 3840x2160","secret"," • 66 FPS (≈132 FG)",false);
        Test(raw.Badge=="66 FPS (≈132 FG) · Vodka Continued 1.1.2 • 3840x2160","verified build and performance only");
        var away=Display.Render(p,1,1,0,a,"In game","","","",false,true);
        Test(away.Actor==0 && away.Details=="💤 AFK • Away from Keyboard" && away.State=="","away hides actor / music");
        var idle=new Idle();ulong t=Signal.GetTickCount64();
        Test(!idle.Observe(t,850000,true) && !idle.Observe(t+299999,850000,false) && idle.Observe(t+300000,850000,false),"idle threshold");
        Test(!idle.Observe(t+310000,100,false) && !idle.Observe(t+320000,900000,true) && !idle.Observe(t+520000,900000,false),"mouse / pad return");
        Test(!idle.Check(false) && !idle.Check(true),"live idle initialization");
        string[] names={"","α","𠮷","East","Sailing with 🎧 ⭐ 🌴 a very long name","वर्षा तारे","A\u0301bcdefghi","日本語の非常に長い名前の音楽放送局",new string('A',200)};
        foreach(string title in names)foreach(string artist in names)foreach(string station in names)
          for(int k=0;k<8;k++){
            p=new Options{Emojis=(k&1)==1,Artwork=(k&2)==2};
            a=new AudioInfo(2,k>>2,station,artist,title);
            var v=read();
            Test(Display.Units(v.Details)<=32 && Display.Units(v.State)<=38 && Display.Units(v.Badge)<=64 && Display.Units(v.Hover)<=64,"budget "+v.State);
            foreach(string field in new[]{v.Details,v.State,v.Hover,v.Badge})
                Test(field.Length!=1 && field.Length<=128 && !field.Contains("🎧") && field==field.Trim(),"field "+field);
          }
        Console.WriteLine("PASS "+checks+" layout, Unicode, idle and sanitation checks");
        return 0;
      }catch(Exception e){Console.WriteLine("Formatting failure "+e.Message);return 1;}
    }
}
