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
        int w=710,h=838;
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
            Options live=new Options();int commits=0;
            var settings=new Settings(live,delegate(Options p){p.Save(file);live=Options.Load(file);commits++;});
            Draw(settings,"SettingsPreview.png");
            Test(settings.Get<TextBlock>("PreviewState").Text.Contains("Midnight Coast"));
            Test(settings.Get<TextBlock>("PreviewDetails").Text=="🌴 Jason & Lucia • Free-Roaming");
            foreach(var item in typeof(Options).GetFields()) {
                if(item.FieldType!=typeof(bool) || item.Name=="AutoBuild")continue;
                bool a=(bool)item.GetValue(live);
                var box=settings.Get<CheckBox>(item.Name);
                box.IsChecked=!a;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Test((bool)item.GetValue(live)!=a);
                box.IsChecked=a;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Test((bool)item.GetValue(live)==a);
            }
            settings.Change("YouTube",false);
            Test(!settings.Get<TextBlock>("PreviewState").Text.Contains("Midnight Coast"));
            settings.Change("Enabled",false);
            Test(settings.Get<TextBlock>("PreviewState").Text=="" && !Options.Load(file).Enabled);
            settings.Change("Enabled",true);
            File.WriteAllText(Path.Combine(folder,"vodka.exe"),"");
            settings.SetFolder(folder);Test(!live.AutoBuild && live.Matches(folder));
            settings.Change("AutoBuild",true);Test(live.AutoBuild);
            settings.Get<TextBox>("Marts").Text="123456789012345678";Test(live.Marts=="123456789012345678");
            settings.Get<TextBox>("Oraspong").Text="123456789012345679";Test(live.Oraspong=="123456789012345679");
            settings.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Test(settings.Get<TextBlock>("PreviewDetails").Text.Contains("Lucia"));
            Test(settings.Get<TextBlock>("PreviewState").Text=="📻 Summer Sun — Signal Blue • Wave 103");
            Test(settings.Get<Expander>("XboxInfo")!=null);
            for(int i=0;i<5;i++)settings.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Test(settings.Get<TextBlock>("PreviewDetails").Text.StartsWith("💤"));
            settings.Change("ShowAfk",false);
            Test(!settings.Get<TextBlock>("PreviewDetails").Text.StartsWith("💤") && !Options.Load(file).ShowAfk);
            settings.Form.ShowInTaskbar=false;
            settings.Form.ShowActivated=false;
            settings.Form.Opacity=0;
            System.Windows.Forms.Integration.ElementHost.EnableModelessKeyboardInterop(settings.Form);
            settings.Form.Show();
            System.Windows.Forms.Application.DoEvents();
            Test(settings.Form.IsLoaded);
            settings.Form.Close();
            System.Windows.Forms.Application.DoEvents();
            Console.WriteLine("PASS "+count+" settings window checks, "+commits+" synthetic saves");
            return 0;
        }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
        finally{File.Delete(file);File.Delete(Path.Combine(folder,"vodka.exe"));Directory.Delete(folder);}
    }
}
