# Orpheus • 25 December 2026

Working personal preview for Windows x64. Launch from PowerShell with

```powershell
& 'D:\Projects\Orpheus\artifacts\win-x64\Orpheus.exe'
```

Keep the adjacent runtime and libvlc folders. [Setup and shortcuts](README.md) · [Test procedure](docs/Playback.md)

## Implemented

- WPF Home, custom Windows chrome, search, favourites, tile strip with Windows thumbnails, original fallback art, layered glass with a downsampled blurred backdrop, live tint and reduced motion.
- Open, multi-file queue, file and folder drop, background indexing, watched sources, rescan, local parsing, music tags, nested seasons, manual playlists with reorder, watched state and resume. SQLite v1 stores source links, file metadata and keyed JSON records. File identity uses path, size and modification time. Files are never deleted by detaching a source.
- LibVLC playback with an overlay, pause, seeking, volume, speed, audio and subtitle menus, fullscreen, progress, next episode prompt and private history switch. Separate album and queue view, repeat, queue edits, mini transport and optional local menu audio.
- Local artwork preview, framing, Apply and Cancel. Optional TMDB search, matching, season labels on demand, artwork-only search, cached backdrops, per-user protected token and offline custom copies.

## Evidence

Windows build 26300, Intel UHD, project-local SDK 10.0.405. Restore, Release build (zero warnings/errors), 29 passing xUnit tests and self-contained win-x64 publish. Launched from %TEMP%, observed bundled coreclr, libvlc and D3D11VA, 321 x64 plugin DLLs, no other VLC architecture in publish. Closed the published process and observed exit.

The initial spike visibly rendered H.264 and accepted overlay Pause and Fullscreen. Integrated desktop checks used a separate test profile. VLC reported D3D11 hardware decoding on the silent 720p MP4. MKV, WebM, FLAC, MP3 and WAV clocks advanced. Paused seek saved 21,500 ms, a second process loaded it and advanced past 22 seconds. Verified natural queue advance, 1920-wide fullscreen overlay, Back, custom art copy and decode, and WPF renders at 1240 × 760 and 960 × 600. See [captures](artifacts/checks/) and [run log](artifacts/checks/result.txt). The overlay render excludes native pixels. Earlier runs recorded a generic first album under FLAC after adding WAV. The final harness selects the FLAC file explicitly.

## Remaining work

1. Test the full Identify → backdrop → offline restart journey with a real TMDB token. Only synthetic provider responses were tested. Add poster/logo browsing, credits, provider branding and redistribution review.
2. Repeat click, Escape, resize and transition checks on an unlocked desktop with audible media, multiple audio/subtitle tracks, spanning displays and varied DPI. The initial spike missed Escape. The integrated build listens on both windows, but the machine locked before final physical input verification. Audible handoff, gain ramps, track loading and frame-perfect transitions remain unverified.
3. Improve source recovery, partial copy handling, database migrations and large-library performance. Snapshots are stored atomically as JSON, source changes reload the library and long detail lists lack virtualization. Watcher overflow, inaccessible paths and disconnects need further testing. Progress can reset if a file is moved or edited.
4. Finish collections, richer Home rows, navigation restoration, alternate versions, music shuffle and per-song favourites, accessibility, diagnostics and release QA. Several WPF views still use code-behind for presentation state. Glass is an approximation. No bundled ambience, installer or public release. Only the written visual direction was available.

