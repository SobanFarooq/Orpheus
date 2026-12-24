namespace Orpheus;

public partial class MainWindow
{
    CancellationTokenSource? scan;
    readonly List<FileSystemWatcher> watchers = [];
    readonly Dictionary<string, DispatcherTimer> debounce = [];
    void OpenFile()
    {
        var d = new OpenFileDialog { Multiselect = true, Title = "Open media" };
        if (d.ShowDialog(this) == true) _ = OpenPaths(d.FileNames);
    }
    async void DropMedia(object s, DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files) await OpenPaths(files);
    }
    async Task OpenPaths(string[] files)
    {
        if (files.Length == 0) return;
        if (Directory.Exists(files[0])) { if (Video.IsVisible) Stop(); Import(files[0]); return; }
        if (Video.IsVisible && new[] { ".ass", ".srt", ".vtt", ".ssa" }.Contains(Path.GetExtension(files[0]).ToLowerInvariant())) { player?.Subtitle(files[0]); return; }
        try
        {
            var tracks = await Task.Run(() => files.Where(File.Exists).OrderBy(Names.Natural).Select(p =>
            {
                var f = new FileInfo(p); return Names.Parse(f.FullName, Kind.Mixed, f.Length, f.LastWriteTimeUtc.Ticks);
            }).ToArray());
            if (tracks.Length > 0) Start(tracks); else Notify("No readable files found.");
        }
        catch (IOException) { Notify("Could not read that file."); }
    }
    void PickFolder()
    {
        var picker = new OpenFolderDialog { Title = "Choose a media folder" };
        if (picker.ShowDialog(this) == true) Import(picker.FolderName);
    }
    void Import(string root)
    {
        ShowSheet("Add folder");
        var name = Field("Library name", new DirectoryInfo(root).Name);
        Panel.Children.Add(Text(root, 13));
        var kinds = new ListBox { ItemsSource = Enum.GetValues<Kind>(), SelectedIndex = 0, Style = (Style)FindResource("TypePicker") };
        AutomationProperties.SetName(kinds, "Folder type"); Panel.Children.Add(kinds);
        var recursive = Check("Include subfolders", true);
        var watch = Check("Watch for changes", false);
        var status = Text("Scanning…"); Panel.Children.Add(status);
        Panel.Children.Add(Text("Files stay in place. Scans are local. Use Identify later for online artwork. Playlist follows the folder. Save a manual copy in Details to reorder it.", 14));
        Source Form() => new(root, name.Text.Trim(), (Kind)kinds.SelectedItem, recursive.IsChecked == true, watch.IsChecked == true);
        CancellationTokenSource? preview = null; bool inferred = false;
        async void Preview()
        {
            preview?.Cancel(); preview = CancellationTokenSource.CreateLinkedTokenSource(sheetWork.Token);
            var token = preview.Token; var s = Form(); status.Text = "Scanning…";
            try
            {
                var result = await Task.Run(() =>
                {
                    var paths = LibraryIndexer.Paths(s, token).Take(10001).ToArray();
                    return (paths.Length, paths.Length > 0 && paths.All(Names.Audio) ? Kind.Music : paths.Length > 0 && paths.Take(100).All(p => Names.Parse(p, Kind.Mixed).Episode >= 0) ? Kind.Series : Kind.Mixed);
                }, token);
                if (token.IsCancellationRequested) return;
                status.Text = result.Length > 10000 ? "10,000+ files" : $"{result.Length} playable files found";
                if (!inferred && s.Type == Kind.Mixed && kinds.SelectedIndex == 0) { inferred = true; kinds.SelectedItem = result.Item2; }
            }
            catch (OperationCanceledException) { }
            catch (Exception) { if (!token.IsCancellationRequested) status.Text = "Unable to scan the entire folder. Check access."; }
        }
        kinds.SelectionChanged += (_, _) => Preview(); recursive.Click += (_, _) => Preview(); Preview();
        Footer.Children.Add(Btn("Import", () => { var s = Form(); if (s.Name.Length == 0) return; Dismiss(); route = s.Type == Kind.Music ? 3 : 0; Search.Clear(); _ = Rescan(s); }, "Primary"));
        Footer.Children.Add(Btn("Cancel", () => Dismiss()));
    }
    async Task Rescan(Source s, bool background = false)
    {
        if (scan != null) { if (!background) Notify("A scan is already in progress."); return; }
        scan = new(); var token = scan.Token;
        var indicator = Text("Scanning…"); var cancel = Btn("Cancel", () => scan?.Cancel());
        var progress = Row(indicator, cancel);
        progress.HorizontalAlignment = HorizontalAlignment.Center; progress.VerticalAlignment = VerticalAlignment.Top; progress.Margin = new(0, 52, 0, 0);
        Root.Children.Add(progress);
        try
        {
            await Task.Run(() => Directory.Exists(s.Root) ? Task.CompletedTask : Task.FromException(new IOException()), token);
            var report = new Progress<int>(n => { indicator.Text = $"Scanned {n}"; if (n == 1 || n % 512 == 1) _ = Reload(); });
            await Task.Run(() => LibraryIndexer.Scan(s, db, report, token), token);
            if (!background) { Notify("Scan complete"); WatchSources(false); }
        }
        catch (OperationCanceledException) { Notify("Scan cancelled. Existing files retained."); }
        catch (Exception) { Notify("Scan incomplete. Reconnect the folder or check permissions. Previous entries retained."); }
        finally { Root.Children.Remove(progress); scan.Dispose(); scan = null; await Reload(); }
    }
    void WatchSources(bool reconcile)
    {
        foreach (var w in watchers) w.Dispose(); watchers.Clear();
        foreach (var timer in debounce.Values) timer.Stop(); debounce.Clear();
        foreach (var source in db.Sources().Where(s => s.Watch))
        {
            try
            {
                var w = new FileSystemWatcher(source.Root) { IncludeSubdirectories = source.Recursive };
                var delay = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                debounce[source.Root] = delay;
                delay.Tick += async (_, _) => { if (scan != null) return; delay.Stop(); await Rescan(source, true); };
                void Changed() => Dispatcher.InvokeAsync(() => { delay.Stop(); delay.Start(); });
                w.Created += (_, _) => Changed(); w.Renamed += (_, _) => Changed(); w.Deleted += (_, _) => Changed(); w.Changed += (_, _) => Changed(); w.Error += (_, _) => Changed();
                watchers.Add(w); w.EnableRaisingEvents = true;
                if (reconcile) Changed();
            }
            catch (Exception) { Notify("A watched folder is offline. Reconnect and rescan."); }
        }

    }
    void Sources()
    {
        ShowSheet("Library");
        Footer.Children.Add(Btn("Add folder", PickFolder, "Primary")); Footer.Children.Add(Btn("Open file", OpenFile));
        foreach (var s in db.Sources())
        {
            Panel.Children.Add(Text(s.Name + "    ·    " + s.Type, 18)); Panel.Children.Add(Text(s.Root, 13));
            Panel.Children.Add(Row(Btn("Rescan", () => { Dismiss(); _ = Rescan(s); }), Btn("Remove", async () =>
            {
                if (scan != null) { Notify("Wait for the scan to finish."); return; }
                if (MessageBox.Show(this, "Detach this source? Media on disk will stay in place.", "Remove from library", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    db.Remove(s.Root); WatchSources(false); await Reload(); Sources();
                }
            })));
        }
        Panel.Children.Add(Text("Titles and playlists", 19));
        foreach (var x in visible.OrderBy(x => x.Title))
        {
            var b = Btn(x.Title, () => { Dismiss(); Select(x); }); b.ContextMenu = MenuFor(x); Panel.Children.Add(b);
        }
    }
    ContextMenu MenuFor(Shelf x)
    {
        var menu = new ContextMenu();
        void Add(string title, Action a) { var entry = new MenuItem { Header = title }; entry.Click += (_, _) => a(); menu.Items.Add(entry); }
        Add("Play or resume", () => PlayShelf(x, x.Continue(history))); Add("Details", () => Details(x)); Add("Favourite", () => Favourite(x));
        Add("Identify", () => { Select(x); Identify(x, false); }); Add("Customize artwork", () => { Select(x); Studio(x); }); Add("More", () => More(x));
        return menu;
    }
    void Update(Shelf x, Identity info)
    {
        db.Set("identity", x.Id, info);
        int i = library.FindIndex(t => t.Id == x.Id); if (i >= 0) library[i] = x with { Info = info };
        Refresh(x.Id);
    }
    void Favourite(Shelf x) { Dismiss(); Update(x, x.Info with { Favourite = !x.Info.Favourite }); }
    void More(Shelf x)
    {
        Dismiss(); Select(x); ShowSheet(x.Title);
        Panel.Children.Add(Btn("Identify or fix match", () => Identify(x, false)));
        Panel.Children.Add(Btn("Customize artwork", () => Studio(x)));
        Panel.Children.Add(Btn("Find artwork without matching", () => Identify(x, true)));
        Panel.Children.Add(Btn("Save as manual playlist", () => ManualEditor(x.Items, x.Title)));
        Panel.Children.Add(Btn("Open file location", () => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + x.Items[0].Path + "\"") { UseShellExecute = true })));
        if (x.Info.Provider != null) Panel.Children.Add(Btn("Unmatch", () => { Dismiss(); Update(x, x.Info with { Name = "", Plot = "", Year = "", Provider = null }); }));
        var name = Field("Custom title", x.Info.Alias);
        Panel.Children.Add(Btn("Save title", () => { Dismiss(); Update(x, x.Info with { Alias = name.Text.Trim() }); }));
        if (x.Id.StartsWith("manual:")) Panel.Children.Add(Btn("Remove playlist", async () =>
        {
            if (MessageBox.Show(this, "Remove this playlist? Files stay on disk.", "Orpheus", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                db.Delete("manual", x.Id); Dismiss(); await Reload();
            }
        }));
    }
    void ManualEditor(Track[] items, string initial, string? key = null)
    {
        ShowSheet("Manual playlist"); var name = Field("Name", initial);
        var list = items.ToList(); var rows = new StackPanel(); Panel.Children.Add(rows);
        void Draw()
        {
            rows.Children.Clear();
            for (int n = 0; n < list.Count; n++)
            {
                int i = n;
                var title = Text(list[i].Label); title.Width = 245;
                void Swap(int j) { if (j < 0 || j >= list.Count) return; (list[i], list[j]) = (list[j], list[i]); Draw(); }
                rows.Children.Add(Row(title, GlyphButton("\uE70E", "Move up", () => Swap(i - 1)), GlyphButton("\uE70D", "Move down", () => Swap(i + 1)), GlyphButton("\uE711", "Remove entry", () => { list.RemoveAt(i); Draw(); })));
            }
        }
        Draw(); Footer.Children.Add(Btn("Add files", () =>
        {
            var d = new OpenFileDialog { Multiselect = true }; if (d.ShowDialog() != true) return;
            foreach (var p in d.FileNames.Where(p => Names.Video(p) || Names.Audio(p))) { var f = new FileInfo(p); list.Add(Names.Parse(p, Kind.Mixed, f.Length, f.LastWriteTimeUtc.Ticks)); }
            Draw();
        }));
        Footer.Children.Add(Btn("Save", async () =>
        {
            if (list.Count == 0 || name.Text.Trim() == "") return;
            string id = key ?? "manual:" + Guid.NewGuid(); db.Set("manual", id, new Manual(name.Text.Trim(), list.ToArray()));
            Dismiss(); route = 4; Search.Clear(); await Reload(id);
        }, "Primary"));
    }
    void Details(Shelf x)
    {
        ShowSheet(x.Title);
        if (x.Info.Plot != "") Panel.Children.Add(Text(x.Info.Plot));
        if (x.Id.StartsWith("manual:")) Footer.Children.Add(Btn("Edit order", () => ManualEditor(x.Items, x.Name, x.Id)));
        else Footer.Children.Add(Btn("Save playlist", () => ManualEditor(x.Items, x.Title)));
        Footer.Children.Add(Btn("More", () => More(x)));
        int season = -2;
        var known = new Dictionary<int, Dictionary<int, string>>();
        for (int i = 0; i < x.Items.Length; i++)
        {
            int index = i; var t = x.Items[i];
            if (t.Season != season && t.Season >= 0)
            {
                season = t.Season; Panel.Children.Add(Text(season == 0 ? "Specials" : "Season " + season, 20));
                if (x.Info.Provider is string key && key.StartsWith("tv/"))
                {
                    string cache = key + "/" + season + "/" + prefs.GetValueOrDefault("language", "en-US");
                    var labels = db.All<Dictionary<int, string>>("season").GetValueOrDefault(cache);
                    if (labels != null) known[season] = labels;
                    else if (prefs.GetValueOrDefault("online") != "off")
                    {
                        var token = sheetWork.Token;
                        Panel.Children.Add(Btn("Load episode titles from TMDB", async () =>
                        {
                            try
                            {
                                var data = await Provider().Season(key, t.Season, prefs.GetValueOrDefault("language", "en-US"), token);
                                if (!token.IsCancellationRequested) { db.Set("season", cache, data); Details(x); }
                            }
                            catch (Exception ex) { if (!token.IsCancellationRequested) Notify(Explain(ex)); }
                        }));
                    }
                }
            }
            var p = history.GetValueOrDefault(t.Key) ?? new();
            var b = Btn(t.Caption, () => { if (x.Type == Kind.Playlist) Start(x.Items, index); else PlayShelf(x, t); });
            string caption = known.GetValueOrDefault(t.Season)?.GetValueOrDefault(t.Episode) is string mapped ? (t with { Label = mapped }).Caption : t.Caption;
            var label = Text(caption + (t.Duration > 0 ? "    ·    " + Clock(t.Duration) : "") + (p.Resume > 0 ? "    /    " + Clock(p.Resume) : ""), 14);
            label.Width = Math.Max(160, Sheet.Width - 262); b.Content = label;
            var row = Row(b, GlyphButton("\uE72C", "Start over", () => Start(x.Items, index, true)), GlyphButton(p.Watched ? "\uE73E" : "\uE739", p.Watched ? "Mark unwatched" : "Mark watched", () =>
            {
                if (privacy) return;
                history[t.Key] = new(0, t.Duration, !p.Watched, DateTime.UtcNow.Ticks); db.Set("progress", t.Key, history[t.Key]); Refresh(); Details(x);
            }));
            Panel.Children.Add(row);
        }
    }
}
