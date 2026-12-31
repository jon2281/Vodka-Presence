# Vodka Presence · testing and next steps

[Setup and downloads](../README.md) · [Bridge reference](bridge.md) · [Report a problem](https://github.com/jon2281/Vodka-Presence/issues/new)

## Tested for 3.5.2

We tested the companion preview in live sessions with Vodka Continued 1.1.2, VISE 1.1.0 and Vice Air Radio. We observed character changes, health, mission status, wanted-level changes, walking, driving, speed and music. The listener confirmed the transitions and saw activity on Discord. In the final audio test, the companion restored the sharing choice, connected automatically and cleared activity on game exit. Discord client acceptance does not establish visibility on every friend's device.

The public Windows build passed ten offline suites. They cover 3.4 settings migration, privacy, the Settings window, sample isolation, formatting, simulated activity and telemetry, speed timing, build detection and a mock Discord connection. Native probes also checked v5, v6 and v7 data, including the helicopter and speed fields. Aircraft labels have simulated coverage and still need a live flight check.

## Launcher integration under development

We’re testing an optional way to start Presence when the game opens and close it after play. It should respect your sharing choice and leave an app you opened yourself running. Version 3.5.2 still uses the tray app or its Windows startup option.

Another idea is a private comparison between the local preview and the last update acknowledged by Discord. It could help explain a delayed card without showing friends the launcher path or a test profile.

## What to try next

- Compare the 5, 10 and 15 second speed targets on desktop and mobile. Check a full stop and leaving the vehicle. Discord can cache the last card.
- Verify boats, bikes, planes and helicopters in more sessions. Check health ownership when the active character changes while both are present.
- Check short and long pursuits. A wanted level alone should never promise a specific chase phase.
- Confirm privacy through a Discord restart, loss of the radio signal, a long pause and build switching. Check activity with and without artwork.
- Investigate additional spoiler-free signals. Chapter, shopping, changing clothes, heists and hangouts are examples in the preview. We will keep them out of live cards until reliable signals are available.

For a useful report, include the companion, runner and radio versions, the switches involved, and which field was missing or late. Skip story details, private paths, account information and full logs.
