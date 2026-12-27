using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
internal class SettingsTest {
    static int count;
    static void Test(bool valid){count++;if(!valid)throw new Exception("UI check "+count);}
    static void Draw(Settings ui,string path) {
        var view=(FrameworkElement)ui.Form.Content;
        int w=780,h=948;
        view.Measure(new Size(w,h));view.Arrange(new Rect(0,0,w,h));view.UpdateLayout();
        var pixels=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        var bg=new DrawingVisual();
        using(var dc=bg.RenderOpen()){dc.DrawRectangle(ui.Form.Background,null,new Rect(0,0,w,h));}
        pixels.Render(bg);pixels.Render(view);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));
        using(var f=File.Create(path))png.Save(f);
    }
    [STAThread] static int Main(){
        string folder=Path.Combine(Path.GetTempPath(),"VodkaOptionsCheck"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);string file=Path.Combine(folder,"test.json");
        try{
            Options live=new Options{Enabled=false};int commits=0;
            var settings=new Settings(live,delegate(Options p){p.Save(file);live=Options.Load(file);commits++;});
            var source=settings.Get<ComboBox>("Scenario");
            int driving=Array.IndexOf(Preview.Names,"Driving");
            Test(driving>0 && source.SelectedIndex==0 && settings.Get<TextBlock>("Scene").Text=="LIVE DATA");
            Test(settings.Get<CheckBox>("Enabled").IsEnabled && !live.Enabled);
            Test(settings.Get<CheckBox>("StartWithWindows").IsEnabled);
            source.SelectedIndex=driving;
            Test(settings.Get<TextBlock>("Scene").Text=="SAMPLE ONLY");
            Test(!settings.Get<CheckBox>("Enabled").IsEnabled && !live.Enabled);
            var speed=settings.Get<CheckBox>("Speed");
            var units=settings.Get<ComboBox>("Metric");
            var local=settings.Get<ComboBox>("LocalRefresh");
            var discord=settings.Get<ComboBox>("DiscordRefresh");
            Test(settings.Form.Title.Contains("3.5.2"));
            Test(local.Items.Count==2 && (string)local.SelectedItem=="Fast");
            Test(discord.Items.Count==3 && (string)discord.SelectedItem=="5s");
            Test(settings.RefreshMilliseconds==650 && local.IsEnabled && discord.IsEnabled);
            Test(units.Items.Count==2 && (string)units.Items[0]=="mph" && (string)units.Items[1]=="km/h");
            Test(units.SelectedIndex==0 && speed.IsEnabled && units.IsEnabled==live.Speed);
            Test(settings.Get<TextBlock>("SpeedNote").Text.Contains("15 s"));
            Test(settings.Get<CheckBox>("Hangout").IsChecked==false);
            Test(settings.Get<CheckBox>("Chapter").Tag!=null && settings.Get<CheckBox>("Specific").Tag!=null);
            Test(!String.IsNullOrWhiteSpace(settings.Get<TextBlock>("PreviewDetails").Text));
            Test(settings.Get<CheckBox>("Wanted").IsEnabled);
            Test(settings.Get<TextBlock>("PreviewDetails").Text.Contains("65 mph"));
            Draw(settings,"SettingsPreview.png");
            Test(settings.Get<Button>("Quit")!=null);
            for(int i=1;i<source.Items.Count;i++){
                source.SelectedIndex=i;
                Display expected=Preview.Card(i,live.Copy());
                Test(settings.Get<TextBlock>("PreviewDetails").Text==expected.Details);
                Test(settings.Get<TextBlock>("PreviewState").Text==expected.State);
                Test(settings.Get<TextBlock>("Scene").Text=="SAMPLE ONLY");
                Test(!live.Enabled);
                if(i==2)Draw(settings,"SettingsMusic.png");
            }
            settings.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Test(source.SelectedIndex==1 && commits==0);
            settings.Get<Button>("UseLive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Test(source.SelectedIndex==0 && settings.Get<TextBlock>("Scene").Text=="LIVE DATA");
            Test(settings.Get<CheckBox>("Enabled").IsEnabled);
            foreach(string key in new[]{"Wanted","Specific","Chapter","Health","Hangout","Vehicle","Speed","TimeOfDay","Weather"}){
                var flag=settings.Get<CheckBox>(key);
                Test(flag.IsEnabled==(flag.Tag==null));
                Test(flag.ToolTip!=null);
            }
            Test(units.IsEnabled==(live.Vehicle && live.Speed));
            Test(settings.RefreshMilliseconds==250);
            Test(local.IsEnabled==units.IsEnabled && discord.IsEnabled==units.IsEnabled);
            Draw(settings,"SettingsLive.png");
            source.SelectedIndex=1;
            settings.Change("Enabled",true);
            Test(commits==0 && !live.Enabled);
            foreach(var item in typeof(Options).GetFields()) {
                if(item.FieldType!=typeof(bool) || item.Name=="AutoBuild" || item.Name=="Enabled" || item.Name=="StartWithWindows" || item.Name=="Metric")continue;
                bool a=(bool)item.GetValue(live);
                var box=settings.Get<CheckBox>(item.Name);
                Test(box.IsEnabled);
                box.IsChecked=!a;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Test((bool)item.GetValue(live)!=a);
                box.IsChecked=a;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Test((bool)item.GetValue(live)==a);
            }
            source.SelectedIndex=driving;
            settings.Change("Speed",true);
            local.SelectedItem="Normal";
            discord.SelectedItem="10s";
            Test(Options.Load(file).LocalRefresh=="Normal" && Options.Load(file).DiscordRefresh=="10s");
            Test(settings.Get<TextBlock>("SpeedNote").Text.Contains("10 s"));
            source.SelectedIndex=0;
            Test(settings.RefreshMilliseconds==650);
            source.SelectedIndex=driving;
            discord.SelectedItem="15s";
            Test(live.DiscordRefresh=="15s");
            local.SelectedItem="Fast";
            Test(settings.RefreshMilliseconds==650);
            source.SelectedIndex=0;
            Test(settings.RefreshMilliseconds==250);
            source.SelectedIndex=driving;
            Test(units.IsEnabled);
            units.SelectedIndex=1;
            Test(live.Metric && Options.Load(file).Metric);
            Test(settings.Get<TextBlock>("PreviewDetails").Text==Preview.Card(driving,live.Copy()).Details);
            Test(settings.Get<TextBlock>("PreviewDetails").Text.Contains("105 km/h"));
            Draw(settings,"SettingsMetric.png");
            settings.Change("Vehicle",false);
            Test(!speed.IsEnabled && !units.IsEnabled && live.Speed && live.Metric);
            Test(!local.IsEnabled && !discord.IsEnabled && live.DiscordRefresh=="15s");
            source.SelectedIndex=0;
            Test(settings.RefreshMilliseconds==650);
            source.SelectedIndex=driving;
            Test(!settings.Get<TextBlock>("PreviewDetails").Text.Contains("km/h"));
            Test(speed.ToolTip.ToString().Contains("Vehicle"));
            settings.Change("Vehicle",true);
            Test(speed.IsEnabled && units.IsEnabled && units.SelectedIndex==1);
            Test(local.IsEnabled && discord.IsEnabled && (string)discord.SelectedItem=="15s");
            discord.SelectedItem="5s";
            settings.Change("Speed",false);
            Test(!units.IsEnabled && live.Metric);
            Test(!local.IsEnabled && !discord.IsEnabled);
            source.SelectedIndex=0;
            Test(settings.RefreshMilliseconds==650);
            source.SelectedIndex=driving;
            Test(!settings.Get<TextBlock>("PreviewDetails").Text.Contains("km/h"));
            settings.Change("Speed",true);
            units.SelectedIndex=0;
            Test(!live.Metric && !Options.Load(file).Metric);
            source.SelectedIndex=1;
            settings.Change("Minimal",true);
            Test(Options.Load(file).Minimal);
            Test(!local.IsEnabled && !discord.IsEnabled);
            source.SelectedIndex=0;
            Test(settings.RefreshMilliseconds==650);
            source.SelectedIndex=1;
            Test(settings.Get<TextBlock>("PreviewDetails").Text==Preview.Card(1,live.Copy()).Details);
            Test(!settings.Get<TextBlock>("PreviewDetails").Text.Contains("⭐"));
            Test(settings.Get<Border>("CoverBox").Visibility==Visibility.Collapsed);
            Test(settings.Get<TextBlock>("PreviewTime").Text=="" && !settings.Get<TextBlock>("Info").Text.Contains("stars"));
            settings.Change("Minimal",false);
            Test(local.IsEnabled && discord.IsEnabled);
            Test(live.LocalRefresh=="Fast" && live.DiscordRefresh=="5s");
            settings.Change("Artwork",false);
            Test(settings.Get<Border>("CoverBox").Visibility==Visibility.Collapsed);
            Test(settings.Get<StackPanel>("HoverPanel").Visibility==Visibility.Collapsed);
            settings.Change("Artwork",true);
            File.WriteAllText(Path.Combine(folder,"vodka.exe"),"");
            settings.SetFolder(folder);Test(!live.AutoBuild && live.Matches(folder));
            settings.Change("AutoBuild",true);Test(live.AutoBuild);
            settings.Get<TextBox>("Marts").Text="123456789012345678";Test(live.Marts=="123456789012345678");
            settings.Get<TextBox>("Oraspong").Text="123456789012345679";Test(live.Oraspong=="123456789012345679");
            Test(settings.Get<Expander>("XboxInfo")!=null && !Options.Load(file).Enabled);
            // Validate the loaded visual tree offscreen without opening a window or taking focus.
            Test(settings.Form.Content is FrameworkElement && !settings.Form.IsVisible);
            Test(PresentationSource.FromVisual(settings.Form)==null);
            settings.Form.Close();
            // Reopen a saved opt-in without a live game or a Discord connection.
            live.Enabled=true;
            live.StartWithWindows=true;live.Save(file);
            var restored=new Settings(Options.Load(file),delegate(Options p){p.Save(file);});
            Test(restored.Get<ComboBox>("Scenario").SelectedIndex==0);
            var share=restored.Get<CheckBox>("Enabled");
            Test(share.IsChecked==true && share.IsEnabled);
            Test(share.ToolTip.ToString().Contains("Remember"));
            share.IsChecked=false;share.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Test(!Options.Load(file).Enabled && Options.Load(file).StartWithWindows);
            Test(restored.Get<CheckBox>("StartWithWindows").IsChecked==true);
            restored.Change("StartWithWindows",false);
            Test(!Options.Load(file).StartWithWindows);
            restored.Form.Close();
            Console.WriteLine("PASS "+count+" settings window checks, "+commits+" synthetic saves");
            return 0;
        }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
        finally{File.Delete(file);File.Delete(Path.Combine(folder,"vodka.exe"));Directory.Delete(folder);}
    }
}
