# How Vice Air shares activity

[Return to setup](../README.md) · [Radio project](https://github.com/jon2281/Vice-Air-Radio)

The companion runs in the system tray. The optional Vice Air plugin supplies short, structured snapshots over a Windows shared memory mapping. The companion does not inject code into the game.

The v5 mapping is named `Local\ViceAirPresence5-<pid>` and uses the current game process ID. Numeric fields are little-endian. Strings are NUL-terminated UTF-8 with the terminator inside the field. Offsets and sizes are in bytes.

| Offset | Size | Meaning |
| --- | --- | --- |
| 0 | 4 | Sequence, nonzero and even for a complete write |
| 4 | 4 | Process ID |
| 8 | 8 | Sample time from GetTickCount64 |
| 16 | 4 | Version marker `0x35534156` |
| 20 | 4 | Character · 0 unknown, 1 Jason, 2 Lucia, 3 together |
| 24 | 4 | Mode · 0 unknown, 1 free-roaming, 2 on a mission |
| 28 | 4 | Playback · 0 inactive, 1 paused, 2 playing |
| 32 | 4 | Source · 0 radio, 1 YouTube Music, 2 Spotify, 3 Apple Music, 4 TIDAL, 5 YouTube |
| 36 | 96 | Station |
| 132 | 256 | Artist |
| 388 | 512 | Track |
| 900 | 4 | Menu · 0 none, 1 menu, 2 paused |
| 904 | 8 | Independent menu pulse, usable while the main game clock is suspended |

The reader checks the sequence before and after the copy and validates the process ID and marker. Regular samples expire after 6.5 seconds. A newer menu pulse can confirm a menu for up to 2.8 seconds. Unrecognized values are discarded. The legacy v4 reader has fewer fields.

Shared memory is local to the Windows session. Discord visibility is controlled separately by the companion. Disable the fields you want to keep off your profile. For bug reports, describe which fields went missing and whether you were playing or paused. Omit raw packets, paths, song history and logs.

## Optional R5.3 signals

Vice Air R5.3 keeps the v5 record. It publishes two smaller maps for additional detail. Both use the same sequence, PID and tick layout at bytes 0–15 as v5. The companion requires a fresh v5 sample with the same timestamp. A pause or missing field suppresses the extra details.

| Map | Bytes | Fields from offset 16, each a 32-bit integer |
| --- | --- | --- |
| Local\ViceAirPresence6-&lt;pid&gt; | 48 | Marker 0x36534156, stars, pursuit, health percent, transport, hour, weather, active character |
| Local\ViceAirPresence7-&lt;pid&gt; | 32 | Marker 0x37534156, speed in cm/s, refined transport, active character |

The v7 packet must agree with the v6 character and transport. Speed −1 means unavailable. A real zero is a stopped vehicle. Plane and helicopter refine the older aircraft category. No coordinates, mission names or objectives are used. The companion can fall back to v5 when the newer maps are absent.

[What we tested](ROADMAP.md)
