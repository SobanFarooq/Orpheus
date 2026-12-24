# Orpheus • 25 December 2026

Personal Windows x64 preview. Keep the published folder intact.

```powershell
& 'D:\Projects\Orpheus\artifacts\win-x64\Orpheus.exe'
```

[Setup and controls](README.md) · [Test procedure](docs/Playback.md) · [Regression log](artifacts/regression/result.txt) · [Artwork Studio](artifacts/regression/studio.png)

## Current changes

- Home Resume now waits for the native WPF host. A separate serial VLC worker owns playback commands, shutdown and polling. WPF reads snapshots without waiting for the decoder. Only a displayed picture reveals video. An unsuccessful start retries with software decoding. Settings also allows forcing it.
- Player exit hides the separate LibVLCSharp foreground window and its content, releases mouse capture and restores browsing. The player handles keyboard messages from the main window, overlay and native child handles. The five-second idle timer operates independently of playback polling, including when paused. It respects open pickers, time entry and drags.
- Artwork Studio automatically looks up the title online unless disabled in Settings or in a private session. A live lookup of Suits returned eight TVmaze images. The film service returns up to two images via Cinemeta and MetaHub. Local scenes or bundled artwork fill remaining slots to eight. The earlier TMDB provider remains unused. Only selected artwork is saved as a durable copy.
- Home, player and lists now wrap full titles. Frosted wallpaper sampling extends to sheets, Music and hero actions. Shared edge lighting, pointer highlights, translucent video controls and new sliders follow the supplied glass reference. The native player uses layered transparency rather than live video blur.
- Fullscreen uses the current monitor bounds, fills by cropping and restores the previous window. Z cycles zoom, fit and fill. Settings supports Fit by default.
- The supplied ambientbackground.mp3 loops in menus at a default 12% and pauses during foreground playback, including opening and pause. The MP3 stays out of Git. This private build includes a copy.

## Checks and limitations

Windows build 26300, Intel UHD, .NET SDK 10.0.405. An isolated test profile exercised the real Home button three times from a saved position. The player reported displayed frames and advancing clocks. The user's personal files were not used.

The desktop harness loaded eight backgrounds and six scenes. It dismissed Artwork Studio by dispatching a mouse event on its backdrop. It verified artwork storage, D3D11 hardware decoding, playback across MP4, MKV, WebM, FLAC, MP3 and WAV, seek persistence and queue advance. It measured a 1920 × 1080 player and overlay on the 1920 × 1080 screen. It logged menu progress and gain at Home, zero gain during video and pause, then 12% after Back. This measures playback state, not acoustic output or a full loop.

Release build completed with zero warnings and errors. All 34 tests passed, including legacy provider fixtures. The published app launched from the Windows temporary directory and closed cleanly. Verified the local recording matches its published copy. A 1280 × 536 clip continued advancing during fullscreen Zoom and the window returned to 960 × 600.

The latest desktop checks exercised the actual Back button three times. The foreground window became invisible and stopped intercepting input each time. Settings opened after each return. Native key messages exercised pause, resume and fullscreen. The controls were hidden at the 5.35 second check while paused with a button focused. The harness also tested the time jump handler, long title layout, full-monitor crop and zoom. The keyboard map targets VLC desktop playback commands, with Orpheus additions and no full VLC feature parity.

[Long title](artifacts/regression/long.png) · [Series artwork](artifacts/regression/shows.png) · [Film fallback](artifacts/regression/films.png) · [Controls layer](artifacts/regression/overlay.png)

## Remaining work

- Verify physical input, taskbar occlusion and display changes on different DPI and monitor configurations. Test long-form media and multiple subtitle and audio tracks. No claim of universal codec support.
- Improve large-library virtualization, offline source recovery, diagnostics and accessibility. Scene previews are disk cached until cleared. Collections, alternate versions, richer Home rows and music shuffle remain unfinished.
- Keep this a personal build. Review third-party licensing and remove personal audio before any redistribution.
