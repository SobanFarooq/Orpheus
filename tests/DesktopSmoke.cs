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
            await Capture("startup");
            Import(samples);await Capture("import");Dismiss();
            await Rescan(new(samples,"Demo",Kind.Mixed));
            var x=library.First(a=>a.Type==Kind.Series);
            Select(x);await Capture("home");Details(x);await Capture("episodes");Dismiss();
            Studio(x);await Capture("studio");Dismiss();Identify(x,false);await Capture("identify");Dismiss();
            Settings();await Capture("settings");Dismiss();
            Navigate(3);await Capture("music");Start(current!.Items);await Task.Delay(2000);
            await engine;await Task.Delay(1400);Log("FLAC "+player?.Read());await Capture("queue");
            Navigate(0);Select(x);PlayShelf(x,x.Items[0]);
            for(int i=0;i<70&&!shown;i++)await Task.Delay(200);
            await Task.Delay(1200);Log("MP4 "+player?.Read()+" "+decoder+" shown="+shown);
            Toggle();await Capture("overlay",Overlay);
            Fullscreen();await Task.Delay(550);Log("Fullscreen "+WindowState+" "+Overlay.ActualWidth);
            GoBack();player?.Seek(21500);await Task.Delay(900);Log("Seek "+player?.Read());GoBack();
            Width=960;Height=600;await Capture("resume");Log("Resume "+history.GetValueOrDefault(x.Items[0].Key));
            foreach(var t in new[]{x.Items[1],library.First(a=>a.Type==Kind.Movies).Items[0]}){
                Start([t]);await Task.Delay(1650);Log(Path.GetExtension(t.Path)+" "+player?.Read());Stop();
            }
            Log("Done");
        }catch(Exception ex){Log(ex.ToString());}
        Close();
    }
}
