using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

internal sealed class Settings {
    static Settings current;
    internal readonly Window Form;
    readonly Action<Options> save;
    Options preferences;
    bool loading;
    int example;
    internal T Get<T>(string name) where T:class { return (T)Form.FindName(name); }
    internal static void Open(){
        if(current==null){
            current=new Settings(Presence.Preferences,Presence.Apply);
            current.Form.Closed+=delegate{current=null;};
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(current.Form);
            current.Form.Show();
        } else if(current.Form.WindowState==WindowState.Minimized)current.Form.WindowState=WindowState.Normal;
        current.Form.Activate();
    }
    internal static void Close(){if(current!=null)current.Form.Close();}
    internal Settings(Options initial,Action<Options> persist){
        preferences=initial.Copy();save=persist;
        var assembly=Assembly.GetExecutingAssembly();
        using(var stream=assembly.GetManifestResourceStream("Settings.xaml"))Form=(Window)XamlReader.Load(stream);
        Form.Height=Math.Min(Form.Height,SystemParameters.WorkArea.Height-28);
        Form.Width=Math.Min(Form.Width,SystemParameters.WorkArea.Width-28);
        using(var stream=assembly.GetManifestResourceStream("Presence.ico")){
            var frames=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
            var image=frames[0];
            foreach(var frame in frames)if(frame.PixelWidth>image.PixelWidth)image=frame;
            Form.Icon=image;
            Get<Border>("CoverBox").Background=new ImageBrush(image){Stretch=Stretch.UniformToFill};
        }
        loading=true;
        foreach(var field in typeof(Options).GetFields(BindingFlags.Public|BindingFlags.Instance)){
            if(field.FieldType!=typeof(bool))continue;
            var box=Get<CheckBox>(field.Name);
            box.IsChecked=(bool)field.GetValue(preferences);
            string key=field.Name;
            box.Click+=delegate{if(!loading)Change(key,box.IsChecked==true);};
        }
        foreach(var name in new[]{"Marts","Oraspong"}){
            var box=Get<TextBox>(name);
            string key=name;
            box.Text=(string)typeof(Options).GetField(name).GetValue(preferences);
            box.TextChanged+=delegate{
                if(loading)return;
                string id=box.Text.Trim();
                if(id!="" && !Regex.IsMatch(id,@"^[0-9]{17,20}$")) {Message("Use 17–20 digits for a badge, or leave it blank.",true);return;}
                Change(key,id);
            };
            box.LostFocus+=delegate{
                if(box.Text.Trim()!="" && !Regex.IsMatch(box.Text.Trim(),@"^[0-9]{17,20}$")){
                    loading=true;box.Text=(string)typeof(Options).GetField(key).GetValue(preferences);loading=false;
                    Message("Invalid badge ID ignored. The last saved value is still in use.",true);
                }
            };
        }
        loading=false;
        Get<Button>("Next").Click+=delegate{example=(example+1)%7;Preview();};
        Get<Button>("Choose").Click+=delegate{ChooseBuild();};
        Get<Button>("Done").Click+=delegate{Form.Close();};
        Form.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape)Form.Close();
        };
        Get<Expander>("Extras").Expanded+=delegate{Form.Dispatcher.BeginInvoke(new Action(delegate{Get<TextBox>("Marts").BringIntoView();}),DispatcherPriority.Loaded);};
        Get<Expander>("XboxInfo").Expanded+=delegate{Form.Dispatcher.BeginInvoke(new Action(delegate{Get<Button>("XboxHelp").BringIntoView();}),DispatcherPriority.Loaded);};
        Get<Button>("XboxHelp").Click+=delegate{
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://support.discord.com/hc/en-us/articles/360003953831-Discord-and-Xbox-Connection-FAQ"){UseShellExecute=true});}
            catch{Message("Couldn’t open the guide. Search Discord Support for Discord and Xbox.",true);}
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
        timer.Tick+=delegate{Status();};
        Form.Loaded+=delegate{timer.Start();};
        Form.Closed+=delegate{timer.Stop();};
        Preview();Status();
    }
    void Message(string text,bool warning) {
        var label=Get<TextBlock>("Saved");
        label.Foreground=new SolidColorBrush(warning?Color.FromRgb(255,185,130):Color.FromRgb(169,221,203));
        label.Text=text;
    }
    internal void Change(string name,object value){
        if(name=="AutoBuild" && !(bool)value && Options.ResolveFolder(preferences.Folder)==""){
            Get<CheckBox>("AutoBuild").IsChecked=true;
            ChooseBuild();return;
        }
        Options after=preferences.Copy();
        typeof(Options).GetField(name).SetValue(after,value);
        Commit(after);
    }
    void Commit(Options after){
        try{
            if(after.Enabled && !after.AutoBuild && Options.ResolveFolder(after.Folder)==""){
                Message("Choose a valid Vodka build or switch on automatic detection.",true);
            } else {
                save(after.Copy());preferences=after;
                Message("Saved on this PC. Changes apply automatically.",false);
            }
        }catch(Exception){Message("Couldn’t save settings. Check access to your local app folder.",true);}
        loading=true;
        foreach(var field in typeof(Options).GetFields(BindingFlags.Public|BindingFlags.Instance))
            if(field.FieldType==typeof(bool))Get<CheckBox>(field.Name).IsChecked=(bool)field.GetValue(preferences);
        loading=false;Preview();Status();
    }
    void ChooseBuild(){
        {
            var browser=new Microsoft.Win32.OpenFileDialog();
            browser.Title="Choose the runner or launcher for Vodka or Vodka Continued";
            browser.Filter="Vodka programs (vodka*.exe)|vodka*.exe|Applications (*.exe)|*.exe";
            browser.CheckFileExists=true;
            browser.Multiselect=false;
            string initial=preferences.Folder==""?Presence.ActiveFolder:preferences.Folder;
            if(Directory.Exists(initial))browser.InitialDirectory=initial;
            if(browser.ShowDialog(Form)!=true)return;
            string validated=Options.ResolveFolder(browser.FileName);
            if(validated==""){Message("Choose a Vodka executable from a folder with a game runner.",true);return;}
            SetFolder(validated);
        }
    }
    internal void SetFolder(string validated){
        Options after=preferences.Copy(); after.Folder=validated;after.AutoBuild=false;
        Commit(after);
    }
    void Status(){
        var status=Get<TextBlock>("Status");
        status.Text=!preferences.Enabled?"Sharing is off":Presence.StatusLine;
        var label=Get<TextBlock>("Folder");
        label.Text=preferences.AutoBuild?(Presence.ActiveFolder==""?"Follows GTA VI in Vodka and Vodka Continued.": "Current folder  ·  "+Presence.ActiveFolder):"Only share from  ·  "+preferences.Folder;
        label.ToolTip=label.Text;
    }
    void Preview(){
        var p=preferences;
        var music=example==0?new AudioInfo(2,1,"Custom","Harbor Lights","Midnight Coast"):
             example==1?new AudioInfo(2,0,"Wave 103","Signal Blue","Summer Sun"):
             example==2?new AudioInfo(1,0):example==5?new AudioInfo{Off=true}:new AudioInfo();
        bool loadingGame=example==4;
        var d=Display.Render(p,loadingGame?0:example==0?3:example==2?1:2,loadingGame?0:example==1?2:1,
            example==3?1:0,music,loadingGame?"Starting GTA VI":"In game","Vodka Continued 1.1.2 • 4K","Xbox Series X",
            loadingGame?"":" • 60 FPS (≈120 FG)",false,example==6);
        Get<TextBlock>("Scene").Text="Example "+(example+1)+" / 7";
        Get<TextBlock>("GameName").Text=p.Enabled?"Grand Theft Auto VI":"Sharing is off";
        Get<TextBlock>("PreviewDetails").Text=p.Enabled?d.Details:"Your game activity is hidden by this helper.";
        Get<TextBlock>("PreviewState").Text=d.State;
        string time=p.Enabled && p.Elapsed?"00:18:42 elapsed":"";
        if(p.Enabled && d.Station!="" && p.Artwork)time+=(time==""?"":"   ·   ")+"On hover  "+d.Station;
        if(p.Enabled && p.Artwork && p.Performance && example==3)time="Badge  ·  60 FPS (≈120 FG)";
        Get<TextBlock>("PreviewTime").Text=time;
        Get<Border>("CoverBox").Visibility=p.Artwork && p.Enabled?Visibility.Visible:Visibility.Collapsed;
        Get<Border>("CoverBox").ToolTip=d.Hover+Environment.NewLine+d.Badge;
        Get<Expander>("Extras").IsEnabled=p.Artwork && p.Character;
        Get<Button>("Next").IsEnabled=p.Enabled;
    }
}
