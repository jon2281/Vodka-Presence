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
    readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
    internal int RefreshMilliseconds { get { return (int)timer.Interval.TotalMilliseconds; } }
    Display lastPainted;
    static readonly string[] extended = { "Wanted", "Specific", "Chapter", "Health", "Hangout", "Vehicle", "Speed", "TimeOfDay", "Weather" };
    static readonly string[] descriptions = {
        "Only a confirmed pursuit gets a chase label. Otherwise show the exact star count.",
        "Generic activities only, with no names, locations or targets.",
        "An optional number can reveal your progress. Turn it off to keep progress private.",
        "Health below 25% changes the indicator when the active character is confirmed.",
        "Requires a confirmed hangout. Being together alone never implies one.",
        "Show a confirmed type of vehicle or travel on foot.",
        "Show recent vehicle speed. Switch off to keep speed private. Discord may cache updates.",
        "Use the in-game time of day when confirmed.",
        "Use confirmed in-game weather."
    };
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
            if(field.FieldType!=typeof(bool) || field.Name=="Metric")continue;
            var box=Get<CheckBox>(field.Name);
            box.IsChecked=(bool)field.GetValue(preferences);
            string key=field.Name;
            box.Click+=delegate{if(!loading && box.IsEnabled)Change(key,box.IsChecked==true);};
        }
        var units=Get<ComboBox>("Metric");
        units.Items.Add("mph");
        units.Items.Add("km/h");
        units.SelectedIndex=preferences.Metric?1:0;
        units.SelectionChanged+=delegate{
            if(!loading && units.IsEnabled && units.SelectedIndex>=0)
                Change("Metric",units.SelectedIndex==1);
        };
        var localRate=RefreshSelector("LocalRefresh",preferences.LocalRefresh,"Fast","Normal");
        var discordRate=RefreshSelector("DiscordRefresh",preferences.DiscordRefresh,"5s","10s","15s");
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
        var scenario=Get<ComboBox>("Scenario");
        scenario.Items.Add("Live game");
        for(int i=1;i<Preview.Names.Length;i++)scenario.Items.Add("Sample  ·  "+Preview.Names[i]);
        scenario.SelectionChanged+=delegate{
            if(scenario.SelectedIndex<0)return;
            example=scenario.SelectedIndex;
            Refresh();
        };
        scenario.SelectedIndex=0;
        Get<Button>("Next").Click+=delegate{scenario.SelectedIndex=example+1<scenario.Items.Count?example+1:1;};
        Get<Button>("UseLive").Click+=delegate{scenario.SelectedIndex=0;};
        Get<Button>("Quit").Click+=delegate{Forms.Application.Exit();};
        Get<Expander>("Advanced").Expanded+=delegate(object sender,RoutedEventArgs e){
            if(e.OriginalSource==sender)Form.Dispatcher.BeginInvoke(new Action(delegate{Get<Expander>("XboxInfo").BringIntoView();}),DispatcherPriority.Loaded);
        };
        Get<Button>("Choose").Click+=delegate{ChooseBuild();};
        Get<Button>("Done").Click+=delegate{Form.Close();};
        Form.PreviewKeyDown+=delegate(object sender,System.Windows.Input.KeyEventArgs e){
            if(e.Key==System.Windows.Input.Key.Escape && !scenario.IsDropDownOpen && !units.IsDropDownOpen &&
               !localRate.IsDropDownOpen && !discordRate.IsDropDownOpen)Form.Close();
        };
        Get<Expander>("Extras").Expanded+=delegate{Form.Dispatcher.BeginInvoke(new Action(delegate{Get<TextBox>("Marts").BringIntoView();}),DispatcherPriority.Loaded);};
        Get<Expander>("XboxInfo").Expanded+=delegate{Form.Dispatcher.BeginInvoke(new Action(delegate{Get<Button>("XboxHelp").BringIntoView();}),DispatcherPriority.Loaded);};
        Get<Button>("XboxHelp").Click+=delegate{
            try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://support.discord.com/hc/en-us/articles/360003953831-Discord-and-Xbox-Connection-FAQ"){UseShellExecute=true});}
            catch{Message("Couldn’t open the guide. Search Discord Support for Discord and Xbox.",true);}
        };
        // Only repaint a changed live card on the fast path. Stop while minimized.
        int ticks=0;
        timer.Tick+=delegate{
            if(example!=0){Status();return;}
            if(RefreshMilliseconds==250 && ++ticks<3){
                var card=Preview.Card(0,preferences);
                if(card!=null && !ReferenceEquals(card,lastPainted))Paint(card);
            }else{
                ticks=0; Refresh();
            }
        };
        Form.Activated+=delegate{Refresh();};
        Form.StateChanged+=delegate{
            if(Form.WindowState==WindowState.Minimized)timer.Stop();
            else{Refresh();if(Form.IsLoaded)timer.Start();}
        };
        Form.Loaded+=delegate{Refresh();if(Form.WindowState!=WindowState.Minimized)timer.Start();};
        Form.Closed+=delegate{timer.Stop();};
        Refresh();
    }
    ComboBox RefreshSelector(string key,string saved,params string[] values){
        var box=Get<ComboBox>(key);
        box.ItemsSource=values;
        box.SelectedItem=saved;
        box.SelectionChanged+=delegate{
            if(!loading && box.IsEnabled && box.SelectedItem!=null)Change(key,(string)box.SelectedItem);
        };
        return box;
    }
    void Message(string text,bool warning) {
        var label=Get<TextBlock>("Saved");
        label.Foreground=new SolidColorBrush(warning?Color.FromRgb(255,185,130):Color.FromRgb(169,221,203));
        label.Text=text;
    }
    internal void Change(string name,object value){
        if(name=="Enabled" && (bool)value && example!=0){
            Get<CheckBox>("Enabled").IsChecked=preferences.Enabled;
            Status();return;
        }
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
                Options accepted=after.Copy();save(accepted);preferences=accepted.Copy();
                Message(example==0?"Saved on this PC. Changes apply automatically.":"Saved on this PC. Sample cards stay private.",false);
            }
        }catch(Exception){
            if(!after.Enabled)preferences.Enabled=false;
            Message(after.Enabled?"Couldn’t save settings. Check access to your local app folder.":"Sharing is off for now. Couldn’t save this choice for restart.",true);
        }
        loading=true;
        foreach(var field in typeof(Options).GetFields(BindingFlags.Public|BindingFlags.Instance))
            if(field.FieldType==typeof(bool) && field.Name!="Metric")Get<CheckBox>(field.Name).IsChecked=(bool)field.GetValue(preferences);
        Get<ComboBox>("Metric").SelectedIndex=preferences.Metric?1:0;
        Get<ComboBox>("LocalRefresh").SelectedItem=preferences.LocalRefresh;
        Get<ComboBox>("DiscordRefresh").SelectedItem=preferences.DiscordRefresh;
        loading=false;Refresh();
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
        var share=Get<CheckBox>("Enabled");
        share.IsEnabled=preferences.Enabled || example==0;
        var status=Get<TextBlock>("Status");
        if(preferences.Enabled)status.Text=Presence.StatusLine+(example==0?"":"  ·  Only live data is shared.");
        else status.Text=example==0?"Sharing is off. Only live activity can be shared.":"Sharing is off. Choose Live game to enable Discord.";
        share.ToolTip=share.IsEnabled?"Remember this choice across restarts. Only live gameplay is shared. Sample cards stay private.":status.Text;
        var label=Get<TextBlock>("Folder");
        label.Text=preferences.AutoBuild?(Presence.ActiveFolder==""?"Follows GTA VI in Vodka and Vodka Continued.": "Current folder  ·  "+Presence.ActiveFolder):"Selected build  ·  "+preferences.Folder;
        label.ToolTip=label.Text;
    }
    void Refresh(){
        Status();
        var p=preferences;
        var d=Preview.Card(example,p.Copy()) ?? new Display();
        bool sample=example!=0;
        bool speedVisible=p.Vehicle && p.Speed && !p.Minimal;
        int interval=!sample && p.QuickPreview?250:650;
        if(RefreshMilliseconds!=interval)timer.Interval=TimeSpan.FromMilliseconds(interval);
        string info=p.Minimal && sample?"Local preview only. Minimal mode hides the sample activity and stats.":Preview.Info(example);
        for(int i=0;i<extended.Length;i++){
            var box=Get<CheckBox>(extended[i]);
            // Let users hide individual readings before they start the game.
            bool available=sample || Preview.Supported(extended[i]);
            box.IsEnabled=sample || box.Tag==null;
            box.ToolTip=available?descriptions[i]:box.Tag!=null?"Sample only. Choose a sample card to try this feature.":descriptions[i]+" Requires a compatible Vice Air signal.";
        }
        var speed=Get<CheckBox>("Speed");
        var units=Get<ComboBox>("Metric");
        if(!p.Vehicle){
            speed.IsEnabled=false;
            speed.ToolTip="Turn on Vehicle or on foot to show vehicle speed.";
        }
        units.IsEnabled=speed.IsEnabled && p.Speed;
        units.ToolTip=!speed.IsEnabled?speed.ToolTip:!p.Speed?"Turn on Vehicle speed to change the units.":"Use mph or km/h for vehicle speed.";
        var localRate=Get<ComboBox>("LocalRefresh");
        var discordRate=Get<ComboBox>("DiscordRefresh");
        localRate.IsEnabled=discordRate.IsEnabled=speedVisible && speed.IsEnabled;
        string reason=p.Minimal?"Minimal mode hides vehicle speed.":!speed.IsEnabled?
            speed.ToolTip.ToString():"Turn on vehicle speed to adjust refresh rates.";
        localRate.ToolTip=localRate.IsEnabled?
            "Fast checks every 250 ms for a new reading. Normal checks every 1.5 s. The game supplies fresh readings roughly every 1.5 s.":reason;
        discordRate.ToolTip=discordRate.IsEnabled?
            "Target interval for changing speeds only. Discord may cache the last card. Other stats update on the normal 15 s schedule.":reason;
        Get<TextBlock>("SpeedNote").Text=!localRate.IsEnabled?reason:
            (p.LocalRefresh=="Fast"?"Fast follows new readings (about 1.5 s). ":"Normal polls every 1.5 s. ")+
            "Discord targets "+(p.SpeedInterval/1000)+" s for speed changes and 15 s for other stats. Cached cards may lag.";
        Get<TextBlock>("PrivacyHint").Text=p.Minimal?
            "Only character and music can appear. Your other choices are saved.":
            "Hide activity and stats. Keep only your chosen character and music.";
        Get<TextBlock>("Info").Text=info;
        Get<TextBlock>("Scene").Text=sample?"SAMPLE ONLY":"LIVE DATA";
        Get<Button>("UseLive").IsEnabled=sample;
        Paint(d);
    }
    void Paint(Display d){
        lastPainted=d;
        var p=preferences;
        bool sample=example!=0;
        bool card=!String.IsNullOrEmpty(d.Details);
        Get<TextBlock>("GameName").Text=card?"Grand Theft Auto VI":"Waiting for gameplay";
        Get<TextBlock>("PreviewDetails").Text=card?d.Details:"Launch GTA VI to inspect live activity.";
        Get<TextBlock>("PreviewState").Text=d.State;
        Get<TextBlock>("PreviewTime").Text=card && sample && p.Elapsed && !p.Minimal?"00:18:42 elapsed":"";
        var cover=Get<Border>("CoverBox");
        cover.Visibility=card && p.Artwork && !p.Minimal?Visibility.Visible:Visibility.Collapsed;
        cover.ToolTip=(d.Hover+Environment.NewLine+d.Badge).Trim();
        bool tips=p.Artwork && card && (!String.IsNullOrEmpty(d.Hover) || !String.IsNullOrEmpty(d.Badge));
        var hover=Get<StackPanel>("HoverPanel");
        hover.Visibility=Get<Border>("HoverRule").Visibility=tips?Visibility.Visible:Visibility.Collapsed;
        Grid.SetColumnSpan(Get<StackPanel>("PreviewLines"),tips?1:3);
        Get<TextBlock>("HoverText").Text=String.IsNullOrEmpty(d.Hover)?"—":d.Hover;
        Get<TextBlock>("BadgeText").Text=String.IsNullOrEmpty(d.Badge)?"—":d.Badge;
        Get<Expander>("Extras").IsEnabled=p.Artwork && p.Character && !p.Minimal;
    }
}
