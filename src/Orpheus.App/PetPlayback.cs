using System.Diagnostics;

namespace Orpheus;

public partial class MainWindow
{
    static readonly string[] Pets = ["Off", "Miso the cat", "Pip the puppy", "Clover the bunny", AdaSprite.Name, LeonSprite.Name];
    string Pet => prefs.GetValueOrDefault("pet") ?? Pets[0];
    CancellationTokenSource? petWork;
    long petPosition, petLast;
    bool petPaused;
    Reaction requestedReaction;
    long reactionUntil;

    void PetSettings()
    {
        ShowSheet("Video pets");
        Panel.Children.Add(Text("Pick a companion for the lower-right corner. Pets follow movement and react to cuts and lighting. Local video analysis uses extra CPU while enabled."));
        Check("React to English subtitles and sound cues", prefs.GetValueOrDefault("petCaptions") != "off",
            enabled => Save("petCaptions", enabled ? "on" : "off"));
        Panel.Children.Add(Text("Pets can use matching subtitles even when captions are hidden. All analysis stays on this device.", 13));
        var choices = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        foreach (var name in Pets)
        {
            var choice = Btn(name == Pet ? "✓  " + name : name, () => { Save("pet", name); PetSettings(); });
            if (name == Pets[0]) Panel.Children.Add(choice);
            else
            {
                var portrait = new ScenePet { Species = name, Width = 62, Height = 70, Margin = new(0, 0, 4, 0) };
                var option = new DockPanel { Margin = new(0, 3, 6, 3) };
                option.Children.Add(portrait);
                option.Children.Add(choice);
                choices.Children.Add(option);
            }
        }
        Panel.Children.Add(choices);
        Footer.Children.Add(Btn("Settings", Settings));
    }

    void PetMenu()
    {
        var menu = new ContextMenu { PlacementTarget = TopBar };
        foreach (string name in Pets)
        {
            var item = new MenuItem { Header = name, IsChecked = Pet == name };
            if (name != Pets[0]) item.Icon = new ScenePet { Species = name, Width = 22, Height = 22 };
            item.Click += (_, _) => { StopPet(); Save("pet", name); };
            menu.Items.Add(item);
        }
        menu.Items.Add(new Separator());
        void ReactionItem(string label, Reaction reaction)
        {
            var option = new MenuItem { Header = label, IsEnabled = Pet != Pets[0] };
            option.Click += (_, _) =>
            {
                requestedReaction = reaction;
                reactionUntil = Environment.TickCount64 + 2300;
                Companion.React(reaction, 0, !Reduced);
            };
            menu.Items.Add(option);
        }
        ReactionItem("Blow a kiss", Reaction.Kiss);
        ReactionItem("Cute blush", Reaction.Cute);
        var captions = new MenuItem
        {
            Header = "React to English subtitles",
            IsCheckable = true,
            IsChecked = prefs.GetValueOrDefault("petCaptions") != "off"
        };
        captions.Click += (_, _) =>
        {
            Save("petCaptions", captions.IsChecked ? "on" : "off");
            StopCaptions();
        };
        menu.Items.Add(captions);
        ShowPicker(menu);
    }

    void StopPet()
    {
        reactionUntil = 0;
        StopCaptions();
        visualMood = (Reaction.Watching, 0);
        petWork?.Cancel();
        petWork?.Dispose();
        petWork = null;
        Companion.Visibility = Collapsed;
    }

    void UpdatePet(Track track, Frame frame)
    {
        if (Pet == Pets[0] || !shown || opening || !frame.Ready || WindowState == WindowState.Minimized)
        {
            if (petWork != null) StopPet();
            return;
        }
        Companion.Species = Pet;
        bool pixelArt = PixelSprite.Supports(Pet);
        Companion.Height = pixelArt ? Math.Clamp(Overlay.ActualHeight * .19, 112, 192) : 98;
        Companion.Width = pixelArt ? Companion.Height * PixelSprite.Width / PixelSprite.Height : 98;
        Companion.Visibility = Visible;
        if (frame.Paused || !frame.Playing)
        {
            if (petWork != null)
            {
                StopPet();
                Companion.Visibility = Visible;
            }
            petPaused = true;
            if (reactionUntil > Environment.TickCount64) Companion.React(requestedReaction, 0, !Reduced);
            else Companion.React(Reaction.Sleepy, 0, false);
            return;
        }
        if (frame.Time < petLast - 450 || frame.Time > petLast + 1600)
        {
            StopPet();
            Companion.Visibility = Visible;
        }
        petPaused = false;
        petLast = frame.Time;
        Interlocked.Exchange(ref petPosition, frame.Time);
        ReactToCaptions(track.Path, frame.Time);
        if (petWork != null) return;
        petWork = new();
        var token = petWork.Token;
        _ = Task.Run(() => FollowVideo(track.Path, frame.Time, token), token);
    }

    // Sample the local file into a bounded pipe. Never capture the screen or write video frames.
    async Task FollowVideo(string path, long start, CancellationToken token)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        var options = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var arg in new[] { "-nostdin", "-loglevel", "quiet", "-protocol_whitelist", "file",
            "-ss", start + "ms", "-threads", "1", "-skip_frame", "noref", "-i", path,
            "-an", "-sn", "-filter_threads", "1", "-vf", $"fps=4,scale={SceneMeter.Width}:{SceneMeter.Height}:flags=fast_bilinear",
            "-pix_fmt", "gray", "-f", "rawvideo", "pipe:1" })
            options.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = options };
        try
        {
            token.ThrowIfCancellationRequested();
            process.Start();
            try
            {
                var meter = new SceneMeter();
                var bytes = new byte[SceneMeter.Width * SceneMeter.Height];
                var stream = process.StandardOutput.BaseStream;
                for (long at = start; ; at += 250)
                {
                    await stream.ReadExactlyAsync(bytes, token);
                    while (at > Interlocked.Read(ref petPosition)) await Task.Delay(50, token);
                    var reaction = meter.Measure(bytes);
                    if (Interlocked.Read(ref petPosition) - at > 500) continue;
                    await Dispatcher.InvokeAsync(() =>
                    {
                        if (!token.IsCancellationRequested && !petPaused)
                            visualMood = reaction;
                    }, DispatcherPriority.Background, token);
                }
            }
            finally
            {
                if (!process.HasExited) process.Kill();
                await process.WaitForExitAsync();
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Unsupported codecs and end of stream leave a seated companion.
        }
    }
}
