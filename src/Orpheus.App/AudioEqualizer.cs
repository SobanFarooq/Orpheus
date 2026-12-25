namespace Orpheus;

public partial class MainWindow
{
    static readonly string[] Bands = ["60 Hz", "170 Hz", "310 Hz", "600 Hz", "1 kHz", "3 kHz", "6 kHz", "12 kHz", "14 kHz", "16 kHz"];
    static readonly Dictionary<string, int[]> Presets = new()
    {
        ["Flat"] = new int[10],
        ["Cinema"] = [4, 2, -1, -2, 1, 3, 2, 1, 1, 0],
        ["Dialogue"] = [-5, -3, -2, 0, 2, 4, 2, 0, -1, -2],
        ["Bass"] = [5, 4, 2, 0, -1, 0, 0, 1, 1, 0],
        ["Acoustic"] = [1, 1, 0, -1, 1, 2, 2, 3, 2, 1]
    };

    string EqualizerMode => prefs.GetValueOrDefault("eqMode", "Off");
    int[]? CurrentBands()
    {
        if (Presets.TryGetValue(EqualizerMode, out var preset)) return preset;
        if (EqualizerMode != "Custom") return null;
        var values = prefs.GetValueOrDefault("eqCustom", "").Split(',');
        return values.Length == Bands.Length
            ? values.Select(x => int.TryParse(x, out var n) ? Math.Clamp(n, -12, 12) : 0).ToArray()
            : new int[Bands.Length];
    }

    async void ChangeEqualizer(string mode, int[]? custom = null)
    {
        if (custom != null) Save("eqCustom", string.Join(",", custom));
        if (mode != EqualizerMode) Save("eqMode", mode);
        var native = await engine;
        if (ready) native.SetEqualizer(CurrentBands());
    }

    static IEnumerable<string> Modes => Presets.Keys.Prepend("Off").Append("Custom");
    MenuItem EqualizerMenu()
    {
        var menu = new MenuItem { Header = "Equalizer" };
        foreach (string mode in Modes)
        {
            var item = new MenuItem { Header = mode, IsChecked = mode == EqualizerMode };
            item.Click += (_, _) => ChangeEqualizer(mode);
            menu.Items.Add(item);
        }
        return menu;
    }

    void EqualizerSheet()
    {
        ShowSheet("Audio equalizer");
        Panel.Children.Add(Text("Applies to music and video. Adjusting a band saves your custom mix. Boosts automatically reduce the input gain.", 14));
        var modes = new WrapPanel();
        Panel.Children.Add(modes);
        var controls = new List<Slider>();
        var status = Text("", 16);
        Panel.Children.Add(status);
        bool loading = false;
        void Display()
        {
            loading = true;
            var gains = CurrentBands() ?? Presets["Flat"];
            for (int i = 0; i < controls.Count; i++) controls[i].Value = gains[i];
            status.Text = EqualizerMode;
            loading = false;
        }
        foreach (string mode in Modes)
            modes.Children.Add(Btn(mode, () => { ChangeEqualizer(mode); Display(); }));
        foreach (string name in Bands)
        {
            var label = Text(name, 14); label.Width = 58;
            var value = Text("0 dB", 14); value.Width = 58;
            var slider = new Slider { Minimum = -12, Maximum = 12, TickFrequency = 1, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true };
            AutomationProperties.SetName(slider, name);
            controls.Add(slider);
            var row = new DockPanel();
            DockPanel.SetDock(value, Dock.Right);
            row.Children.Add(label); row.Children.Add(value); row.Children.Add(slider);
            Panel.Children.Add(row);
            slider.ValueChanged += (_, _) =>
            {
                value.Text = $"{slider.Value:+0;-0;0} dB";
                if (loading) return;
                ChangeEqualizer("Custom", controls.Select(s => (int)s.Value).ToArray());
                status.Text = "Custom";
            };
        }
        Display();
        Footer.Children.Add(Btn("Done", () => Dismiss(), "Primary"));
    }
}
