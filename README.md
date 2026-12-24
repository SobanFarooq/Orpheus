# Orpheus for Windows

Run `D:\Projects\Orpheus\artifacts\win-x64\Orpheus.exe`. Keep the published folder intact. No system VLC installation or global .NET installation is needed for this build.

## First use

- Open a local file with Ctrl+O or drop it on the window. Multiple selected files form a naturally ordered queue.
- Add a folder with Ctrl+Shift+O. Choose Series for a show, Mixed for a combined library, Music for albums or Playlist for a folder in file order. Watch for changes is optional. Library lists the sources and lets you rescan or detach them.
- Select a title, then use Episodes or Details to start a specific file. Right-click a tile or use More for artwork, custom titles and playlist commands. Save a manual playlist to combine files from multiple folders and edit their order independently.
- Use Space, Left/Right, Up/Down, M, F, B and V for pause, seeking, volume, mute, fullscreen, audio and subtitles. Escape leaves fullscreen first. The arrow at the top of the video returns directly.
- Music has a separate queue. With a song active, use the buttons beside an album to insert it next or append it. The supplied menu recording is included in this local build.

## Artwork, fullscreen and ambience

Click the picture icon beside the heart, or open More → Customize artwork. Preview a backdrop, scroll for local scenes and framing controls, then Apply. Click outside a sheet to dismiss it and cancel unsaved previews. Eight 1920 × 1080 backgrounds are bundled. For videos with known duration the local FFmpeg helper samples six scenes on demand, normalizing them to 1920 × 1080. Lower-resolution sources are scaled. Private sessions skip scene extraction. When you open Artwork Studio for a movie or series, Orpheus searches by title using Cinemeta or TVmaze. No account or token is needed. Images come from MetaHub and TVmaze. The first eight choices prioritize online matches and fill missing slots with local scenes or wallpapers. The caption reports the mix. Only the chosen image is applied. Online images retain their source resolution. Disable online artwork in Settings or use a private session for offline-only choices. Scans do not trigger searches.

Use F to enter or leave fullscreen. Fill crops edges to preserve proportions. Z cycles zoom levels through 140%, Fit and Fill. Use Settings → Playback to make Fit the default or force software decoding. Widescreen content can have bars inside the picture itself.

The supplied assets/ambientbackground.mp3 loops in menus by default. Settings → Menu ambience offers a volume slider, custom file, Default and Silence. The app suppresses ambience during all foreground playback, including paused video. The local recording is excluded from version control. Keep this build private.

## Player keys

Orpheus follows [VLC 3 desktop playback hotkeys](https://docs.videolan.me/vlc-user/desktop/3.0/en/basic/hotkeys.html) for supported operations. The controls hide after five seconds without activity, even while paused. Move the pointer or press I to bring them back.

| Keys | Action |
| --- | --- |
| Space, S, N, P | Pause or play, stop, next, previous |
| F, Escape | Toggle fullscreen, leave fullscreen or return to browsing |
| Shift, Alt, Ctrl or Ctrl+Alt with Left or Right | Jump 3, 10, 60 or 300 seconds |
| Ctrl+Up / Ctrl+Down, M | Volume, mute |
| B, V, Shift+V, Alt+V | Audio track, subtitle track, toggle or reverse subtitles |
| G / H, J / K | Adjust subtitle or audio delay by 50 ms |
| + / -, [ / ], = | Coarse speed, fine speed, normal speed |
| A, C, D, Z | Aspect ratio, crop, deinterlace, Orpheus zoom and fill |
| E, T, Ctrl+T | Next frame, time, jump to a time |
| Shift+P / Shift+N, R, L | Chapters, shuffle, repeat |
| Shift+S | Save a snapshot in Pictures |
| Ctrl+O, Ctrl+Q | Open file, quit |

Bare arrows retain the Orpheus seek and volume shortcuts. VLC features outside this player, such as recording, DVD menu commands and global hotkeys, are not included.

## Build

Windows x64 with the .NET 10 SDK and Windows Desktop targeting pack. Built on Windows build 26300 with SDK 10.0.405. The local SDK in .tools is ignored by Git. On other machines install the .NET 10 SDK from Microsoft. Use PowerShell at the repository root.

```powershell
$env:DOTNET_ROOT = "$PWD\.tools\dotnet"
$env:Path = "$env:DOTNET_ROOT;$env:Path"
dotnet restore
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet run --project src/Orpheus.App -c Release
dotnet publish src/Orpheus.App -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

The local scene helper is copied from .tools/imageio_ffmpeg/binaries during publish. This workspace uses the FFmpeg executable from the verified Windows x64 imageio-ffmpeg 0.8.2 wheel. If absent, the bundled gallery and local image picker still work. Keep assets/ambientbackground.mp3 beside the source assets when rebuilding.

Run data lives in %LOCALAPPDATA%\Orpheus. Set ORPHEUS_PROFILE to a separate empty directory before launching for testing. Change to a new empty test directory to start fresh. Back up the entire closed profile before moving it. The cache subdirectory contains disposable online images and scene previews. The database includes paths, progress, settings, artwork references and playlists. Private session suppresses playback history writes, while explicit imports, saved edits and operating system activity can persist.

See [STATUS.md](STATUS.md), [desktop checks](docs/Playback.md) and [component notices](THIRD-PARTY-NOTICES.md).
