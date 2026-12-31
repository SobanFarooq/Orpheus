# Orpheus 1.1.0 for Windows x64

[Downloads](https://github.com/SobanFarooq/Orpheus/releases/tag/v1.1.0) · [Getting started](README.md) · [Playback checks](docs/Playback.md) · [Component notices](THIRD-PARTY-NOTICES.md)

## Release scope

The self-contained Windows build plays local media through LibVLC. It includes film and series libraries, playback history, custom art, music queues, an equalizer and optional animated video companions. The glass home screen supports custom and dynamic wallpapers. Episode summaries and posters are opt-in. The player supports a floating window, saved language choices and local prefetch with an in-video countdown. The setup program and portable ZIP use the same files and omit personal recordings, debug symbols and profiles.

## Verification

- Desktop checks covered the floating ghost, dynamic wallpaper, poster fixtures, compact playback controls and stopping video refraction when controls hide.
- The .NET test suite covers library indexing, persistence, playback coordination, metadata, artwork, visual scene changes and English caption cues.
- Desktop testing exercised MP4, MKV, WebM, FLAC, WAV and MP3 playback, pause, seek, resume, track changes and switching back to the library.
- Fullscreen testing covered normal and maximized windows on a 1920 × 1080 display. The native video window and overlay reached the monitor bounds in one resize each and restored their previous bounds.
- The desktop test checked caption-off restoration, mini player resizing and auto-hide, the in-video countdown and advancing to the next local file.
- Test videos exercised caption reactions, visual changes, pause, seeking, switching companions, and reduced motion.

## Known limitations

- The app and installer are unsigned. Use the published SHA-256 file to check downloads.
- Local prefetch reduces file startup work but cannot guarantee gapless decoding.
- Mixed-DPI multi-monitor setups, unusual codecs, HDR and very large libraries need broader hardware testing.
- Companions analyze motion, brightness and English keywords. They use extra CPU and can miss or misinterpret cues. Disable them if playback stutters.
- Uninstalling leaves the local profile in place. Back it up before changing machines or manually removing it.
