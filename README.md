# Orpheus for Windows

Run `D:\Projects\Orpheus\artifacts\win-x64\Orpheus.exe`. Keep the published folder intact. No system VLC installation or global .NET installation is needed for this build.

## First use

- Open a local file with Ctrl+O or drop it on the window. Multiple selected files form a naturally ordered queue.
- Add a folder with Ctrl+Shift+O. Choose Series for a show, Mixed for a combined library, Music for albums or Playlist for a folder in file order. Watch for changes is optional. Library lists the sources and lets you rescan or detach them.
- Select a title, then use Episodes or Details to start a specific file. Right-click a tile or use More for artwork, custom titles and playlist commands. Save a manual playlist to combine files from multiple folders and edit their order independently.
- Use Space, Left/Right, Up/Down, M, F, B and V for pause, seeking, volume, mute, fullscreen, audio and subtitles. Escape leaves fullscreen first. The arrow at the top of the video returns directly.
- Music has a separate queue. With a song active, use the buttons beside an album to insert it next or append it. The supplied menu recording is included in this local build.

## Descriptions and video pets

Choose **More → Description** to write a synopsis for any library title. Saved text takes priority over a matching .nfo file and embedded descriptions. Open **Details** or **Episodes** for the full text. **Settings → Find missing movie and series descriptions online** optionally sends the selected title to Cinemeta or TVmaze. Matching uses the year when available. Private sessions skip this lookup.

Choose **Pets** during video playback or **Settings → Video pets**. Miso, Pip, Clover and Ada Wong react to visual changes, follow movement, and doze when paused. The choice persists. **Off** is the default. Pets use a second local FFmpeg decoder and sample four small grayscale frames per second in memory. High-resolution files can add CPU load. If decoding fails the pet remains seated. Reduced motion disables bouncing, blinking and gaze tracking.

Ada uses the supplied GIF's 80 ms pixel animation with a transparent background. Choose **Pets → Blow a kiss** or **Pets → Cute blush** for an instant reaction from any selected companion. Kiss and cute subtitle cues can trigger these automatically too.

**React to English subtitles and sound cues** in Video pets is enabled by default. Timed phrases and sound cues trigger hearts, angry shakes, tears, trembling, laughter or confetti. Pets use local text subtitles, including loaded SRT, ASS, SSA and WebVTT files. With captions hidden they can still read a matching sidecar or the first embedded subtitle stream. Bitmap subtitles and unrecognized lines leave reactions to movement and lighting. No subtitle text is uploaded.

## Artwork, fullscreen and ambience

Choose More → Customize artwork. Preview a backdrop, scroll for local scenes and framing controls, then Apply. Settings also lets you change the empty home background. Fifteen backgrounds at Full HD or better are bundled from Unsplash, NASA and the National Park Service. Artwork is fitted into a 16:9 frame without cropping the original. An out-of-focus copy fills unused space. The position sliders move the image within that space. Original artwork files keep their native resolution. The local FFmpeg helper offers up to 36 scenes in groups of 12. Shows use multiple episodes when available. Private sessions skip scene extraction.

Artwork Studio finds Full HD JPG and PNG files beside a video named `fanart`, `backdrop` or `background`, optionally prefixed by the video filename without its extension and a hyphen. For example, `Orion-fanart.jpg` matches `Orion.mp4`. Numbered variants such as `fanart2.jpg` also work. Put additional images in `extrafanart`, `backdrops` or `artwork` subfolders beside your video. Settings → Offline artwork → Choose artwork folder adds a shared gallery for all titles. Orpheus checks up to 128 image files per folder without descending into subfolders. These sources work offline without credentials.

Online searches match titles using Cinemeta or TVmaze, with images from MetaHub and TVmaze. Movie and show galleries also include available trailer thumbnails from YouTube via Cinemeta. Only still images are requested. Settings → Online artwork sources accepts an optional TMDB read token and fanart.tv project key for additional backdrops at 1920 × 1080 or larger. Choose More online artwork to load up to 48 images in groups of 12. The number depends on the title and enabled sources. Hover for source and resolution. Disable online artwork in Settings or use a private session for offline-only choices. Scans do not trigger searches.

In Artwork Studio, open Pinterest & web images. Search Pinterest or Wallhaven in your browser, then paste up to 24 public Pinterest Pin links or direct image URLs, one per line. Supported image hosts include i.pinimg.com, w.wallhaven.cc, wallpapers.com, image.tmdb.org and assets.fanart.tv. Choose 1080p, 1440p or 2160p and select Download & preview. If a Pin page requires sign-in or has no public image, use the direct image address. Smaller images are enlarged to the selected dimensions without adding detail. Open downloaded artwork shows the saved JPEGs for this title. These copies survive clearing the preview cache.

The app reads the current monitor’s refresh rate for animations and follows Windows rendering events for visible playback progress. Settings → Appearance shows the display rate. Video timing and the Windows display mode stay unchanged.

The bottom-left clock shows local time throughout video playback, even with the controls hidden. Toggle it in Settings → Playback → Show clock during video playback.

Use F to enter or leave fullscreen. Fill crops edges to preserve proportions. Z cycles zoom levels through 140%, Fit and Fill. Use Settings → Playback to make Fit the default or force software decoding. Widescreen content can have bars inside the picture itself.

The supplied assets/ambientbackground.mp3 loops in menus by default. Settings → Menu ambience offers a volume slider, custom file, Default and Silence. The app suppresses ambience during all foreground playback, including paused video. The local recording is excluded from version control. Keep this build private.

## Chameleon UI and equalizer

Settings → Appearance → Chameleon UI matches the glass tint, focus accents and primary buttons to the current artwork. Turn it off to use the fixed palette.

Settings → Audio equalizer and the Music page open the ten-band equalizer. Pick Cinema, Dialogue, Bass, Acoustic or Flat, or drag any slider to save a Custom mix. The audio track menu in the video player also switches presets. Off bypasses the filter. The equalizer runs locally through LibVLC for video and music. Menu ambience uses a separate audio player.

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
