using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Effects;
namespace Orpheus;

public partial class MainWindow
{
    BitmapSource? frosted;
    readonly DispatcherTimer glassTimer = new() { Interval = TimeSpan.FromMilliseconds(90) };
    void SetupGlass()
    {
        glassTimer.Tick += (_, _) =>
        {
            glassTimer.Stop();
            if (Wall.Source == null || ActualWidth < 1 || ActualHeight < 1) return;
            int w = 360, h = Math.Max(1, (int)(360 * ActualHeight / ActualWidth));
            var sample = new Image { Source = Wall.Source, Width = w, Height = h, Stretch = Stretch.Fill, Effect = new BlurEffect { Radius = 8 } };
            sample.Measure(new Size(w, h)); sample.Arrange(new Rect(0, 0, w, h));
            var buffer = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); buffer.Render(sample); buffer.Freeze(); frosted = buffer;
            GlassAt(Rail); GlassAt(Capsule);
            if (route == 3) Diffuse.Source = frosted;
        };
        Capsule.SizeChanged += (_, _) => GlassAt(Capsule);
    }
    void RefreshGlass() { glassTimer.Stop(); glassTimer.Start(); }
    void GlassAt(Border target)
    {
        if (frosted == null || target.ActualWidth <= 0 || target.ActualHeight <= 0 || !target.IsVisible) return;
        var point = target.TranslatePoint(new(), Root);
        var region = new Rect(point.X / ActualWidth, point.Y / ActualHeight, target.ActualWidth / ActualWidth, target.ActualHeight / ActualHeight);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            var rect = new Rect(0, 0, 1, 1);
            dc.DrawRectangle(new ImageBrush(frosted) { Viewbox = region, Stretch = Stretch.Fill }, null, rect);
            dc.DrawRectangle((Brush)FindResource("Tint"), null, rect);
            dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(17, 255, 255, 255), Color.FromArgb(45, 0, 0, 0), 85), null, rect);
        }
        target.Background = new DrawingBrush(group);
    }
    readonly SemaphoreSlim extraction = new(2);
    readonly Dictionary<string, BitmapSource> frames = [];
    CancellationTokenSource tilesWork = new();
    async void LoadTile(Shelf shelf, Border surface, CancellationToken token)
    {
        var item = shelf.Items[0];
        if (item.Audio || item.Cover != null || shelf.Info.Art != null) return;
        if (!frames.TryGetValue(item.Key, out var image))
        {
            try
            {
                await extraction.WaitAsync(token);
                try
                {
                    image = await Task.Run(() => ShellPicture.Read(item.Path), token);
                    if (image == null || token.IsCancellationRequested) return;
                    if (frames.Count >= 40) frames.Remove(frames.Keys.First());
                    frames[item.Key] = image;
                }
                finally { extraction.Release(); }
            }
            catch (OperationCanceledException) { return; }
        }
        if (!token.IsCancellationRequested) surface.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
    }
}
// Request a thumbnail only. Do not substitute the registered application's icon.
static class ShellPicture
{
    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IImageFactory
    {
        [PreserveSig] int GetImage(System.Drawing.Size size, uint flags, out IntPtr bitmap);
    }
    [DllImport("shell32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, out IImageFactory item);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr obj);
    public static BitmapSource? Read(string path)
    {
        var iid = typeof(IImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) < 0) return null;
        try
        {
            if (item.GetImage(new(400, 225), 8, out var handle) < 0 || handle == IntPtr.Zero) return null;
            try
            {
                var image = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze(); return image;
            }
            finally { DeleteObject(handle); }
        }
        catch (Exception) { return null; }
        finally { Marshal.ReleaseComObject(item); }
    }
}
