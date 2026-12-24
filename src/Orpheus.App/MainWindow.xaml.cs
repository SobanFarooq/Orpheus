using System.Windows;
using System.Windows.Input;
using LibVLCSharp.Shared;
namespace Orpheus;
public partial class MainWindow : Window
{
    readonly LibVLC lib = new("--no-video-title-show");
    readonly MediaPlayer player;
    public MainWindow(){
        InitializeComponent();
        player = new(lib){EnableHardwareDecoding=true};
        Video.MediaPlayer=player;
        Loaded+=(_,_)=>{if(Environment.GetCommandLineArgs().Length>1) Play(Environment.GetCommandLineArgs()[1]);};
        Closed+=(_,_)=>{player.Stop(); Video.MediaPlayer=null;player.Dispose();lib.Dispose();};
        new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(300), System.Windows.Threading.DispatcherPriority.Background,(_,_)=>Stats.Text=$"{player.Time} ms   vout {player.VoutCount}",Dispatcher).Start();
    }
    void Play(string path){
        Video.Visibility=Visibility.Visible;
        using Media media=new(lib,path,FromType.FromPath);
        player.Play(media);
    }
    void Open(object sender,RoutedEventArgs e){var d=new Microsoft.Win32.OpenFileDialog();if(d.ShowDialog()==true) Play(d.FileName);}
    void Back(object sender,RoutedEventArgs e){player.Stop();Video.Visibility=Visibility.Collapsed;}
    void Pause(object sender,RoutedEventArgs e)=>player.Pause();
    void Full(object sender,RoutedEventArgs e){
        WindowStyle=WindowStyle==WindowStyle.None?WindowStyle.SingleBorderWindow:WindowStyle.None;
        WindowState=WindowStyle==WindowStyle.None?WindowState.Maximized:WindowState.Normal;
    }
    void Keys(object sender,KeyEventArgs e){if(e.Key==Key.Escape) Back(sender,e);}
}
