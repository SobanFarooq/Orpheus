namespace Orpheus;

public partial class MainWindow
{
    CancellationTokenSource synopsisWork = new();
    readonly Dictionary<(string Key, string Name, string Year, Kind Type, bool Online), string> summaries = new();
    bool OnlinePlots => !privacy && prefs.GetValueOrDefault("plots") == "on";

    async void Describe(Shelf? shelf, Track? track, TextBlock target)
    {
        synopsisWork.Cancel();
        synopsisWork.Dispose();
        synopsisWork = new();
        var token = synopsisWork.Token;
        if (shelf == null || track == null) return;
        string fallback = Descriptions.Fallback(shelf, track);
        void Show(string text)
        {
            target.Text = text;
            target.ToolTip = text.Length > 130 ? new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 440 } : null;
            target.Visibility = text.Length > 0 ? Visible : Collapsed;
        }
        if (track.Season < 0 && !string.IsNullOrWhiteSpace(shelf.Info.Plot)) { Show(shelf.Info.Plot); return; }
        if (track.Season >= 0 && shelf.Info.Plot.Length > 0) fallback = shelf.Info.Plot;
        string title = shelf.Info.Name.Length > 0 ? shelf.Info.Name : shelf.Name;
        string year = shelf.Info.Year.Length > 0 ? shelf.Info.Year : track.Year;
        bool online = OnlinePlots && shelf.Type is Kind.Movies or Kind.Series;
        var key = (track.Key, title, year, shelf.Type, online);
        if (summaries.TryGetValue(key, out var cached)) { Show(cached.Length > 0 ? cached : fallback); return; }
        Show(fallback);
        try
        {
            var plot = await Task.Run(() => Descriptions.Local(track, shelf.Type), token);
            if (online && OnlinePlots && plot.Length == 0)
            {
                await Task.Delay(350, token);
                var info = await ListingFor(shelf).WaitAsync(token);
                var entry = info.Episodes.GetValueOrDefault((track.Season, track.Episode));
                plot = entry?.Plot is { Length: > 0 } specific ? specific : shelf.Info.Plot.Length > 0 ? shelf.Info.Plot : info.Plot;
            }
            if (token.IsCancellationRequested || online && !OnlinePlots) return;
            summaries[key] = plot;
            if (plot.Length > 0)
            {
                Show(plot);
                if (target != Summary && shelf == current && selected == track && route != 3)
                {
                    Summary.Text = plot;
                    Summary.ToolTip = target.ToolTip;
                    Summary.Visibility = Visible;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Missing tags, unsupported files and unavailable providers leave the local caption intact.
            System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
        }
    }
}
