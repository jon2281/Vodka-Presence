using System;
class FormatTest{
    static int checks;
    static void Test(bool ok,string what){
        if(!ok)throw new Exception(what);checks++;
    }
    static int Main(){
      try{
        var p=new Options();
        var a=new AudioInfo(2,0,"Wave 103","Signal   Blue","Summer Sun (Official Audio) [Remastered]");
        Func<Display> read=()=>Display.Render(p,2,1,0,a,"In game","Vodka 0.9.2 • 4K","Xbox Series X"," • 60 FPS (≈120 FG)",false);
        Test(read().State=="📻 Summer Sun — Signal Blue • Wave 103",read().State);
        Test(read().Details=="🌴 Lucia • Free-Roaming","free roam");
        Test(read().Badge.EndsWith("60 FPS (≈120 FG)") && !read().Badge.Contains("🌴"),"badge");
        a=new AudioInfo(2,1,"Custom","Pearl - Topic","Coast (Explicit) (Lyric Video) [Official Video] 🎵❤️👨‍🚀");
        Test(read().State=="🎵 Coast — Pearl • YouTube Music",read().State);
        a=new AudioInfo(2,0,"Long Station Name","Band","Long summer afternoon at the sea");
        Test(read().State=="📻 Long summer… — Band" && read().Hover=="Long Station Name",read().State);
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
        a=new AudioInfo{Off=true};Test(read().State=="🔇 Vice Air off","off");
        a=new AudioInfo();Test(!read().State.Contains("off"),"unknown");
        a=new AudioInfo(1);Test(read().State=="⏸️ Paused • Vice Air","paused");
        Test(Display.Render(p,0,0,0,null,"Waiting for gameplay","","","",false).Details=="⏳ Loading…","loading");
        Test(Display.Render(p,0,0,0,null,"secret location","","","",false).Details=="🎮 In game","allowlisted screen");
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
