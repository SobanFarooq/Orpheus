namespace Orpheus;
public partial class MainWindow
{

    async partial void TestDesktop(){
        var output=Environment.GetEnvironmentVariable("ORPHEUS_CHECK");
        var samples=Environment.GetEnvironmentVariable("ORPHEUS_SAMPLES");
        if(output==null||samples==null||Environment.GetEnvironmentVariable("ORPHEUS_PROFILE")==null)return;
        void Log(string text)=>File.AppendAllText(Path.Combine(output,"result.txt"),text+Environment.NewLine);
        async Task Capture(string name, FrameworkElement? view=null){
            await Task.Delay(850);
            view??=Root;view.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
            bmp.Render(view);
            using var stream=File.Create(Path.Combine(output,name+".png"));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));encoder.Save(stream);
            Log(name+"   "+bmp.PixelWidth+" × "+bmp.PixelHeight);
        }
        try{
            Log("Run "+DateTime.UtcNow.ToString("O"));
            if(library.Count==0)await Rescan(new(samples,"Demo",Kind.Mixed));
            var series=library.First(a=>a.Type==Kind.Series);
            var episode=series.Items[0];
            history[episode.Key]=new(21500,60000,false,DateTime.UtcNow.Ticks);
            Navigate(0);Select(series);await Task.Delay(2100);Log($"Menu at Home {menu.Position.TotalSeconds} gain {menu.Volume}");
            for(int attempt=0;attempt<3;attempt++){
                var resume=(Button)Actions.Children[0];
                Log("Home "+AutomationProperties.GetName(resume));
                resume.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for(int j=0;j<50&&!shown;j++)await Task.Delay(180);
                await Task.Delay(950);
                Log("Home opened "+player?.Read()+" menu gain "+menu.Volume);
                GoBack();await Task.Delay(300);
            }
            await Capture(library.Count==0?"startup":"restart");
            Log("Restart history "+history.Values.MaxBy(p=>p.Position));
            Import(samples);await Capture("import");Dismiss();
            await Rescan(new(samples,"Demo",Kind.Mixed));
            var x=library.First(a=>a.Type==Kind.Series);
            Select(x);await Capture("home");Details(x);await Capture("episodes");Dismiss();
            Studio(x);await Task.Delay(2300);await Capture("studio");
            Log("Catalog "+string.Join(",",Panel.Children.OfType<WrapPanel>().Select(w=>w.Children.Count)));
            Modal.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonDownEvent});
            Log("Dismissed outside "+!Modal.IsVisible);Dismiss();
            var sampleArt=Path.Combine(samples,"test.png");
            if(File.Exists(sampleArt)){
                Studio(x,sampleArt);await Task.Delay(800);
                var apply=Footer.Children.OfType<Button>().Single(b=>b.Content.ToString()=="Apply");
                apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                x=new Repository(db.Folder).Library().Single(a=>a.Id==x.Id);
                Log("Saved art "+(File.Exists(x.Info.Art)&&Decode(x.Info.Art!,320).PixelWidth==320));
                Studio(x);Dismiss();
            }
            
            Settings();await Capture("settings");Dismiss();
            Navigate(3);await Capture("music");Start(library.SelectMany(a=>a.Items).Where(t=>t.Path.EndsWith(".flac",StringComparison.OrdinalIgnoreCase)));await Task.Delay(2000);
            await engine;await Task.Delay(1400);Log("FLAC "+player?.Read());await Capture("queue");
            Navigate(0);Select(x);PlayShelf(x,x.Items[0]);
            for(int i=0;i<70&&!shown;i++)await Task.Delay(200);
            await Task.Delay(1200);Log("MP4 "+player?.Read()+" "+decoder+" shown="+shown);
            Toggle();await Capture("overlay",Overlay);Log("Paused menu gain "+menu.Volume);
            Fullscreen();await Task.Delay(550);GetWindowRect(new System.Windows.Interop.WindowInteropHelper(this).Handle,out var bounds);
            Log($"Fullscreen {bounds.Right-bounds.Left}×{bounds.Bottom-bounds.Top} vs {screenWidth}×{screenHeight} overlay {Overlay.ActualWidth}×{Overlay.ActualHeight} crop {engine.Result.Crop}");
            GoBack();player?.Seek(21500);await Task.Delay(900);Log("Seek "+player?.Read());GoBack();
            Width=960;Height=600;await Capture("resume");Log("Resume "+history.GetValueOrDefault(x.Items[0].Key));
            foreach(var t in new[]{x.Items[1],library.First(a=>a.Type==Kind.Movies).Items[0]}){
                Start([t],0,true);await Task.Delay(1650);Log(Path.GetExtension(t.Path)+" "+player?.Read());Stop();
            }
            foreach(var audio in library.SelectMany(a=>a.Items).Where(t=>t.Audio&&!t.Path.EndsWith(".flac"))){
                Start([audio]);await Task.Delay(1600);Log(Path.GetExtension(audio.Path)+" "+player?.Read());Stop();
            }
            var shortMovie=library.First(a=>a.Type==Kind.Movies).Items[0];
            Start([shortMovie,x.Items[1]],0,true);await Task.Delay(4900);
            Log("Natural advance "+(player?.Current==x.Items[1]&&history[shortMovie.Key].Watched));
            Stop();await Task.Delay(1650);
            Log($"Menu restored {menu.Position.TotalSeconds} gain {menu.Volume}");
            var wide=Path.Combine(Path.GetDirectoryName(samples)!,"wide.mp4");
            if(File.Exists(wide)){
                await OpenPaths([wide]);await Task.Delay(1800);
                Fullscreen();await Task.Delay(550);
                Log($"Wide {engine.Result.Width}×{engine.Result.Height} crop {engine.Result.Crop} {player!.Read()}");
                CycleFraming();await Task.Delay(2100);Log("Zoom playing "+player!.Read());
                GoBack();await Task.Delay(400);Log($"Restored {ActualWidth}×{ActualHeight} crop {engine.Result.Crop}");Stop();
            }
            Log("Done");
        }catch(Exception ex){Log(ex.ToString());}
        Close();
    }
}
