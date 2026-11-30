# Performance and acceptance (plan 2, Task 13)

Measured on 2026-11-30 on Willy's PC (240 Hz screen, so "fps" can reach 240) against the real server, Release build,
`ATHEIYA_PERF=1` (`perf.log`: one line per second with frames, slowest frame and memory; `note` lines for events).

| Target | Measured | Verdict |
|---|---|---|
| Startup under 2 s | 0.37 to 0.74 s (43 launches in `startup-ms.txt`, usual 0.55 to 0.60 s) | met |
| 60 fps scrolling the home page | 235 to 240 fps, slowest frame 5 to 8 ms (one 17 ms frame at load) | met |
| 60 fps scrolling a long library (Films, 346 titles, scrolled top to bottom and back for 20 s, paging included) | 221 to 225 fps, slowest frame 11 to 19 ms | met |
| Memory under 400 Mo on the home page | 181 to 190 Mo on the home page, 269 to 294 Mo after scrolling the whole Films library | met |
| 4K playback, 5 minutes, no lost frames (David, HEVC 3840x2160 Dolby Vision/HDR10, 12 Mb/s, Direct Play) | LibVLC statistics: 7191 pictures displayed, 0 lost, 14425 decoded after 5 min; interface stayed at 239 to 240 fps with slowest frame 5 to 8 ms | met |

## Findings

- **Slow frames only while something loads.** Over the whole session the only frames above 33 ms were at page or stream start: 81 ms (home loading), 66 ms and 242 ms (opening the player and its first picture). None while scrolling or playing.
- **Memory during 4K playback is 486 to 569 Mo** (home page 168 Mo before). It jumps by about 320 Mo when the stream starts (LibVLC decoder and picture buffers for 4K HEVC) and then grows by about 12 Mo in 5 minutes: no leak, but above 400 Mo. The 400 Mo target in the plan is the home page; the playback figure is recorded here rather than fixed, because lowering it means tuning LibVLC buffers (risk of dropped frames) for no visible gain.
- **Quality switch** (Original, 720p, 480p, Original) keeps the position within a second and shows the first picture in 0.7 to 1.4 s.
- **Resize** to 900, 1280 and 1920 px of width: home, library, film page, series page, search and the Bibliotheques panel were all checked in screenshots; nothing clipped, empty or abrupt. Pages that open slowly (a series page on a cold cache) can need over 2.5 s before the content appears.

## Not measured

- 4K playback of an HDR title is shown slightly flat (LibVLC 3 does not tone map HDR10 to SDR as well as other players).
- Startup on a machine without the Windows App SDK runtime installed (the app is unpackaged and self contained here).
- Battery and GPU load.
