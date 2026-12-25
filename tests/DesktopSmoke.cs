namespace Orpheus;
public partial class MainWindow
{

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessageW(nint hwnd,uint msg,nint wp,nint lp);
    async partial void TestDesktop(){
        var output=Environment.GetEnvironmentVariable("ORPHEUS_CHECK");
        var samples=Environment.GetEnvironmentVariable("ORPHEUS_SAMPLES");
        if(output==null||samples==null||Environment.GetEnvironmentVariable("ORPHEUS_PROFILE")==null)return;
        void Log(string text)=>File.AppendAllText(Path.Combine(output,"result.txt"),text+Environment.NewLine);
        void CheckVideoBackground(){
            // Rendering the WPF root excludes VLC's native surface and its separate overlay window.
            Root.UpdateLayout();
            int width=(int)Root.ActualWidth, height=(int)Root.ActualHeight;
            var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(Root);
            var pixels=new int[width*height];
            bitmap.CopyPixels(pixels,width*4,0);
            if(!Video.IsVisible || pixels.Any(pixel=>pixel!=unchecked((int)0xFF000000)))
                throw new InvalidOperationException("Video must have a solid black background across the entire window.");
        }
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
                if(attempt==0){
                    var hwnd=new System.Windows.Interop.WindowInteropHelper(videoLayer!).Handle;
                    void KeyPress(int code){PostMessageW(hwnd,0x100,code,1);PostMessageW(hwnd,0x101,code,1);}
                    KeyPress(32);await Task.Delay(550);Log($"Space paused {player?.Read().Paused}");
                    pause.Focus();Reveal();await Task.Delay(5350);Log($"5s hidden {!Chrome.IsVisible} idle={Environment.TickCount64-lastMove}ms capture={Overlay.IsMouseCaptureWithin}");
                    KeyPress(32);for(int wait=0;wait<24&&player?.Read().Playing!=true;wait++)await Task.Delay(100);Log($"Space resumed {player?.Read().Playing}");
                    PlayerKey(Key.T,ModifierKeys.Control,false);JumpTime.Text="00:00:13";PlayerKey(Key.Return,ModifierKeys.None,false);
                    await Task.Delay(700);Log("Jump clock "+player?.Read().Time);
                    var previous = WindowState;
                    WindowState = WindowState.Maximized;
                    await Task.Delay(450);
                    var host = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                    GetWindowRect(host, out var maximized);
                    bool restoredDuringToggle = false;
                    void CheckState(object? sender, EventArgs args) => restoredDuringToggle |= WindowState == WindowState.Normal;
                    StateChanged += CheckState;
                    try
                    {
                        KeyPress(70); await Task.Delay(550);
                        GetWindowRect(host, out var screen);
                        GetWindowRect(hwnd, out var controls);
                        if (!full || screen.Right - screen.Left != screenWidth || screen.Bottom - screen.Top != screenHeight ||
                            !screen.Equals(controls)) throw new InvalidOperationException("Fullscreen video and overlay must cover the same monitor.");
                        KeyPress(27); await Task.Delay(450);
                        GetWindowRect(host, out var restored);
                        if (full || restoredDuringToggle || !maximized.Equals(restored))
                            throw new InvalidOperationException("Fullscreen must preserve the maximized window without a restore step.");
                    }
                    finally { StateChanged -= CheckState; WindowState = previous; }
                    Log("Fullscreen preserved maximized bounds");
                }
                ((Button)TopBar.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(350);
                Log($"Back layer hidden {videoLayer?.IsVisible==false}, overlay hit disabled {!Overlay.IsHitTestVisible}, Home enabled {Browse.IsEnabled}, Close enabled {Commands.Children[2].IsEnabled}");
                ((Button)Routes.Children[6]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Log("Settings after Back "+Modal.IsVisible);Dismiss();
            }
            await Capture(library.Count==0?"startup":"restart");
            Log("Restart history "+history.Values.MaxBy(p=>p.Position));
            Import(samples);await Capture("import");Dismiss();
            await Rescan(new(samples,"Demo",Kind.Mixed));
            var x=library.First(a=>a.Type==Kind.Series);
            Select(x);await Capture("home");
            Select(x with{Info=x.Info with{Alias="A very long title spanning several lines • A journey through the streets of Manhattan and the extraordinary people who live there"}},false);
            await Capture("long");Select(x);Details(x);await Capture("episodes");Dismiss();
            foreach(var (name,kind) in new[]{("Suits",Kind.Series),("The Matrix",Kind.Movies)}){
                var fixture=x with{Info=new Identity(Alias:name),Type=kind};
                Studio(fixture);
                for(int n=0;n<120&&Panel.Children.OfType<TextBlock>().Any(t=>t.Text.Contains("Searching"));n++)await Task.Delay(250);
                Log(name+" "+string.Join(", ",Panel.Children.OfType<TextBlock>().Select(t=>t.Text)));
                await Capture(kind==Kind.Series?"shows":"films");Dismiss();
            }
            Studio(x);await Task.Delay(2300);await Capture("studio");
            foreach(var option in Panel.Children.OfType<WrapPanel>().SelectMany(p=>p.Children.OfType<Button>()))
                if(option.Background is ImageBrush { ImageSource: BitmapSource image } && image.PixelWidth*9!=image.PixelHeight*16)
                    throw new InvalidOperationException("Artwork Studio preview is not 16:9.");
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
                var wideInfo=new FileInfo(wide);Start([Names.Parse(wide,Kind.Mixed,wideInfo.Length,wideInfo.LastWriteTimeUtc.Ticks)],0,true);await Task.Delay(1800);
                CheckVideoBackground();
                Fullscreen();await Task.Delay(550);
                CheckVideoBackground();
                Log($"Wide {engine.Result.Width}×{engine.Result.Height} crop {engine.Result.Crop} {player!.Read()}");
                CycleFraming();await Task.Delay(2100);Log("Zoom playing "+player!.Read());
                GoBack();await Task.Delay(400);Log($"Restored {ActualWidth}×{ActualHeight} crop {engine.Result.Crop}");Stop();
            }
            Log("Done");
        }catch(Exception ex){Log(ex.ToString());}
        ((Button)Commands.Children[2]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
