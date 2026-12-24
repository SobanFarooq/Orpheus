# Playback checks

The initial native spike used the supported LibVLCSharp.WPF VideoView child overlay. A visible 1280 × 720 silent H.264 test pattern advanced, clicking Pause held its timestamp and clicking Fullscreen removed the title bar. Escape initially missed focus. The integrated window now handles preview keys on the host and overlay. Recheck physical keyboard and pointer behavior on an unlocked desktop.

The player prepares LibVLC on a worker thread. The native session is polled from the dispatcher and replaced on stop. A cover in the transparent overlay dissolves when VLC reports video output and displayed pictures or advancing time. The second signal is a fallback, not a guarantee of a visible first frame. The decoder label comes from the VLC hardware decoder diagnostic. No video frames are copied into WPF for playback.

## Repeatable local checks

The conditional desktop harness is omitted from normal builds. Use only isolated, synthetic media. The current workspace already has the generated silent samples under .tools/samples. They include two numbered Orion episodes (60s MP4 and 6s MKV), a 3s WebM movie, silent tagged FLAC, MP3 and WAV and test.png. The first episode must exceed 22 seconds. FFmpeg testsrc2 supplied the video pattern, anullsrc supplied digital silence. Do not use a personal folder.

```powershell
$env:ORPHEUS_PROFILE = "$PWD\.tools\check"
$env:ORPHEUS_CHECK = "$PWD\artifacts\checks"
$env:ORPHEUS_SAMPLES = "$PWD\.tools\samples"
New-Item -Force -ItemType Directory $env:ORPHEUS_CHECK
dotnet build src/Orpheus.App -c Release -p:Smoke=true
& .\src\Orpheus.App\bin\Release\net10.0-windows\win-x64\Orpheus.exe
```

Wait for Done in result.txt. Run twice to inspect persisted history. The harness calls real application handlers, scans, opens VLC and renders WPF surfaces. The overlay PNG captures just the transparent WPF layer, excluding native video. These are development checks, not a substitute for verifying composited motion, sound, HDR, high DPI, hardware switching, minimize/restore or a long playback session. Keep the normal publish free of the smoke property.
