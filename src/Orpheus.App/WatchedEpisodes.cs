using Microsoft.VisualBasic.FileIO;

namespace Orpheus;

public partial class MainWindow
{
    static string FileSpace(long bytes) => bytes >= 1073741824
        ? $"{bytes / 1073741824d:N2} GiB" : $"{bytes / 1048576d:N1} MiB";

    void WatchedEpisodes(Shelf show)
    {
        ShowSheet("Delete watched episodes");
        Panel.Children.Add(Text(show.Title, 19));
        var tracks = EpisodeCleanup.Candidates(show, history);
        if (tracks.Length == 0)
        {
            Panel.Children.Add(Text("No episodes are marked watched. You can mark finished episodes in the Episodes list."));
            Footer.Children.Add(Btn("Episodes", () => Details(show)));
            return;
        }
        Panel.Children.Add(Text("Select watched video files to remove from disk. Subtitles, artwork and viewing history stay in place.", 14));
        var choices = new List<(Track Track, CheckBox Check)>();
        Track[] Selected() => choices.Where(x => x.Check.IsChecked == true).Select(x => x.Track).ToArray();
        var remove = Btn("Delete selected…", () => ConfirmCleanup(show, Selected()));
        var summary = Text("", 14);
        void UpdateCount()
        {
            var files = Selected();
            remove.IsEnabled = files.Length > 0;
            summary.Text = $"{files.Length} selected   ·   {FileSpace(files.Sum(t => t.Size))}";
        }
        foreach (var season in tracks.GroupBy(t => t.Season))
        {
            var rows = new List<CheckBox>();
            var title = season.Key switch { < 0 => "Episodes", 0 => "Specials", _ => "Season " + season.Key };
            var all = Check($"{title}   ·   All watched ({season.Count()})", false);
            all.FontWeight = FontWeights.Bold;
            all.Click += (_, _) =>
            {
                foreach (var row in rows) row.IsChecked = all.IsChecked == true;
                UpdateCount();
            };
            foreach (var track in season)
            {
                var check = Check(track.Caption, false);
                check.Content = new TextBlock
                {
                    Text = $"{track.Caption}   ·   {FileSpace(track.Size)}\n{track.Path}",
                    TextWrapping = TextWrapping.Wrap, MaxWidth = 416, FontSize = 13
                };
                check.Margin = new(24, 5, 0, 5);
                rows.Add(check);
                choices.Add((track, check));
                check.Click += (_, _) =>
                {
                    all.IsChecked = rows.All(c => c.IsChecked == true) ? true :
                        rows.Any(c => c.IsChecked == true) ? null : false;
                    UpdateCount();
                };
            }
        }
        UpdateCount();
        Footer.Children.Add(Row(remove, Btn("Cancel", () => Dismiss()), summary));
    }

    async void ConfirmCleanup(Shelf show, Track[] selectedFiles)
    {
        if (selectedFiles.Length == 0) return;
        if (scan != null) { Notify("Wait for the library scan to finish."); return; }
        var prompt = $"Delete {selectedFiles.Length} watched video file(s) from {show.Title} ({FileSpace(selectedFiles.Sum(t => t.Size))})?\n\n" +
            "Orpheus will ask Windows to use the Recycle Bin. If Windows offers permanent deletion, cancel to keep the file. To free disk space, empty the Recycle Bin after checking your files.";
        if (MessageBox.Show(this, prompt, "Delete watched episodes", MessageBoxButton.YesNo,
            MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        var removed = new List<string>();
        foreach (var track in selectedFiles)
        {
            try
            {
                if (history.GetValueOrDefault(track.Key)?.Watched != true ||
                    player?.Current?.Key == track.Key || !EpisodeCleanup.Unchanged(track)) continue;
                FileSystem.DeleteFile(track.Path, UIOption.AllDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
                if (!File.Exists(track.Path)) removed.Add(track.Key);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception
                or System.Runtime.InteropServices.COMException or ArgumentException or NotSupportedException)
            { /* Keep failed files in the library and include them in the result. */ }
        }
        Dismiss();
        try
        {
            if (removed.Count > 0)
            {
                db.UnlinkFiles(removed);
                await Reload(show.Id);
            }
            Notify($"Removed {removed.Count} of {selectedFiles.Length} watched files." +
                (removed.Count < selectedFiles.Length ? " Some files were skipped or canceled. Rescan if files changed." : ""));
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            Notify($"Removed {removed.Count} files. Rescan the folder to refresh the library.");
        }
    }
}
