# Orpheus for Windows

Run `D:\Projects\Orpheus\artifacts\win-x64\Orpheus.exe`. Keep the published folder intact. No system VLC installation or global .NET installation is needed for this build.

## First use

- Open a local file with Ctrl+O or drop it on the window. Multiple selected files form a naturally ordered queue.
- Add a folder with Ctrl+Shift+O. Choose Series for a show, Mixed for a combined library, Music for albums or Playlist for a folder in file order. Watch for changes is optional. Library lists the sources and lets you rescan or detach them.
- Select a title, then use Episodes or Details to start a specific file. Right-click a tile or use More for artwork, identity and playlist commands. Save a manual playlist to combine files from multiple folders and edit their order independently.
- Use Space, Left/Right, Up/Down, M, F, A and C for pause, seeking, volume, mute, fullscreen, audio and subtitles. Escape leaves fullscreen first. The arrow at the top of the video returns directly.
- Music has a separate queue. With a song active, use the buttons beside an album to insert it next or append it. Settings lets you opt into your own local menu ambience. No music is bundled.

## Optional TMDB lookup

Get a personal API read access token from [TMDB](https://www.themoviedb.org/settings/api). Enter it under Settings → Metadata, save, and test the connection. The saved token is protected with Windows DPAPI for the current user. Development builds also accept the ORPHEUS_TMDB_TOKEN environment variable when no token file is present. Scanning does not send files or directory listings. Online searches transmit the query, type, optional year and language. Only select artwork you are allowed to use.

For a series use Identify → TV series, search by title, then confirm the correct year. Choose a backdrop and Apply. Open Episodes to fetch episode labels on demand. Find artwork without matching preserves your playlist identity. Choose local image works offline.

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

Run data lives in %LOCALAPPDATA%\Orpheus. Set ORPHEUS_PROFILE to a separate empty directory before launching for testing. Change to a new empty test directory to start fresh. Back up the entire closed profile before moving it. The cache subdirectory contains disposable online images. The database includes paths, progress, settings, artwork references and playlists. Private session suppresses playback history writes, while explicit imports, saved edits and operating system activity can persist.

See [STATUS.md](STATUS.md), [desktop checks](docs/Playback.md) and [component notices](THIRD-PARTY-NOTICES.md).
