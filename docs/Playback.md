# Playback checks

The initial native spike used the supported LibVLCSharp.WPF VideoView child overlay. A visible 1280 × 720 silent H.264 test pattern advanced, clicking Pause held its timestamp and clicking Fullscreen removed the title bar. Escape initially missed focus. The integrated window now handles preview keys on the host and overlay. Recheck physical keyboard and pointer behavior on an unlocked desktop.

The player prepares LibVLC on a worker thread. A dedicated worker serializes native playback, polls VLC, and publishes session-tagged snapshots. WPF supplies a realized VideoView host handle before playback. A cover in the transparent overlay dissolves when VLC reports video output and at least one displayed picture. A failed start or a seven-second wait triggers one retry with software decoding. The decoder label comes from the VLC hardware decoder diagnostic. No video frames are copied into WPF for playback.

## Repeatable local checks

The conditional desktop harness is omitted from normal builds. Use only isolated, synthetic media. The current workspace already has the generated silent samples under .tools/samples. They include two numbered Orion episodes (60s MP4 and 6s MKV), a 3s WebM movie, silent tagged FLAC, MP3 and WAV and test.png. The optional .tools/wide.mp4 is a 1280 × 536 silent clip used to test Fill and Zoom. The harness also plays the supplied menu audio when present. The first episode must exceed 22 seconds. FFmpeg testsrc2 supplied the video pattern, anullsrc supplied digital silence. Do not use a personal folder.

```powershell
$env:ORPHEUS_PROFILE = "$PWD\.tools\regression"
$env:ORPHEUS_CHECK = "$PWD\artifacts\regression"
$env:ORPHEUS_SAMPLES = "$PWD\.tools\samples"
New-Item -Force -ItemType Directory $env:ORPHEUS_CHECK
dotnet build src/Orpheus.App -c Release -p:Smoke=true
& .\src\Orpheus.App\bin\Release\net10.0-windows\win-x64\Orpheus.exe
```

Wait for Done in result.txt. Run twice to inspect persisted history. The harness calls real application handlers, scans, opens VLC and renders WPF surfaces. The overlay PNG captures just the transparent WPF layer, excluding native video. These are development checks, not a substitute for verifying composited motion, sound, HDR, high DPI, hardware switching, minimize/restore or a long playback session. Keep the normal publish free of the smoke property.


## Overlay regression

The foreground window belongs to VideoView and can remain visible if only its host is collapsed. ExitVideo now hides the window explicitly, disables the overlay and releases input capture. The harness posts key messages to that foreground handle, checks the five-second timer with button focus and invokes Back through the real control. It opens Settings after each return and ends by invoking Close. This is application-level Windows testing, without a human driving the physical keyboard. Test runs also search for Suits and The Matrix in Artwork Studio using synthetic local tracks. The images use those queries for verification only.
