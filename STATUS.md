# Orpheus 1.0.0 for Windows x64

[Downloads](https://github.com/SobanFarooq/Orpheus/releases/tag/v1.0.0) · [Getting started](README.md) · [Playback checks](docs/Playback.md) · [Component notices](THIRD-PARTY-NOTICES.md)

## Release scope

The self-contained Windows build plays local media through LibVLC. It includes film and series libraries, playback history, custom art, music queues, an equalizer and optional animated video companions. Online description lookup is opt-in. The setup program and portable ZIP use the same files and omit personal recordings, debug symbols and profiles.

## Verification

- The .NET test suite covers library indexing, persistence, playback coordination, metadata, artwork, visual scene changes and English caption cues.
- Desktop testing exercised MP4, MKV, WebM, FLAC, WAV and MP3 playback, pause, seek, resume, track changes and switching back to the library.
- Fullscreen testing covered normal and maximized windows on a 1920 × 1080 display. The native video window and overlay reached the monitor bounds in one resize each and restored their previous bounds.
- Test videos exercised caption reactions, visual changes, pause, seeking, switching companions, and reduced motion.

## Known limitations

- The app and installer are unsigned. Use the published SHA-256 file to check downloads.
- Mixed-DPI multi-monitor setups, unusual codecs, HDR and very large libraries need broader hardware testing.
- Companions analyze motion, brightness and English keywords. They use extra CPU and can miss or misinterpret cues. Disable them if playback stutters.
- Uninstalling leaves the local profile in place. Back it up before changing machines or manually removing it.
