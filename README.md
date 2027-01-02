<p align="center"><img src="docs/mark.png" alt="Vodka Presence logo" width="82"></p>
<h1 align="center">Vodka Presence</h1>
<p align="center">Spoiler-free Discord Rich Presence for Vodka and Vodka Continued on Windows.</p>
<p align="center">
  <a href="https://github.com/jon2281/Vodka-Presence/releases/download/v3.5.2/Vodka-Presence-3.5.2-Windows-x64.zip"><strong>Download for Windows x64 · v3.5.2</strong></a>
  &nbsp; <a href="https://github.com/jon2281/Vodka-Presence/releases/tag/v3.5.2"><img align="absmiddle" alt="Vodka Presence ZIP downloads on GitHub, total and latest stable" src="https://raw.githubusercontent.com/jon2281/Vodka-Presence/download-counts/overview.svg"></a>
</p>
<p align="center"><a href="#first-run">Setup</a> · <a href="docs/ROADMAP.md">Roadmap</a> · <a href="https://github.com/jon2281/Vodka-Presence/releases/tag/v3.5.2">Release notes</a> · <a href="https://gta6-mods.fr/en/vodka-presence/">GTA6-Mods.fr</a> · <a href="https://github.com/jon2281/Vodka-Presence/releases">All versions</a> · <a href="https://github.com/jon2281/Vodka-Presence/releases/download/v3.5.2/Vodka-Presence-3.5.2-SHA256SUMS.txt">SHA-256</a></p>

![Three example activities showing a duo free-roaming, a mission with paused music, and a menu](docs/examples.svg)

**In 3.5.2** · Preview the live card, choose which driving and character details to share, and keep your sharing choice between sessions. [Release testing and next steps](docs/ROADMAP.md)

**Which launcher?** · The **3.5.2 download** supports Vodka and Vodka Continued. **Tequila support is in private testing.** The same app can now tell the Native game apart from shader workers in our test build. We’ve checked activity updates and clearing on exit. You don’t need a second Presence app. Keep using Tequila’s own Discord setting until a compatible public build is available.

## First run

1. **Open Discord desktop.** Enable activity sharing in Discord's Activity Privacy settings. You can still use the switches below to hide individual details.
2. **Extract the Windows ZIP** into a writable folder. Open **VodkaPresence.exe**, choose **Live game** and enable **Share live game on Discord** when ready. New installations start with sharing off. The app remembers your choice. You can start the companion before or after the game.
3. **Leave Detect automatically on** to follow the running build. To pin a build, select **Choose build…** and pick its runner or launcher. The launcher alone won't start the session timer.
4. **Press Done** to leave the app in the system tray. Start a game and check your Discord profile. Allow at least 15 seconds after a track or activity changes. Double-click the tray icon to reopen Settings.

<details>
<summary><strong>Settings guide</strong> · Select Next to preview different combinations</summary>

<p><img src="docs/settings.png" alt="Settings showing automatic build detection, activity sharing, optional track details, FPS and startup switches" width="620"></p>

The preview uses fictional examples. Changes save immediately. **Share live game on Discord** controls the entire activity. **Start with Windows** is optional and off by default. Turn off **Track title**, **Artist** and **Radio station** together to hide all music details.

</details>

**Updating from 3.4?** Exit the previous tray app first and extract into the same folder. Keep your Settings.json. Review the new activity switches after upgrading. New gameplay fields start off for existing 3.4 users.

## What appears on Discord

| Feature | When it appears |
| --- | --- |
| Session timer and build | A supported runner is playing GTA VI. Build and resolution come from current session evidence when available. |
| Character and activity | The optional [Vice Air Radio](https://github.com/jon2281/GTA-6-Custom-Radio-Station) v5 bridge can confirm Jason, Lucia or both together, free-roaming, missions and menus. Unknown values stay generic. |
| Travel and speed | With [Vice Air R5.3 or later](https://github.com/jon2281/GTA-6-Custom-Radio-Station), show walking or a vehicle type and speed in mph or km/h. Speed updates target 5, 10 or 15 seconds when the value changes. Fast local refresh checks for new readings more often. Discord may cache the last card. |
| Activity and health | Optional wanted stars, detected pursuits, health and low-health alerts, weather and time of day use matching game readings. Missing data stays hidden. |
| Music | The bridge provides supported station and song tags. With some older radio builds, a matching Vice Air route and a single recognized Windows player can supply YouTube Music or Spotify details. |
| Long song titles | The audio line targets 38 characters. The station moves to the large artwork tooltip when space runs out. The app trims common video labels and cuts long names at word boundaries where possible. |
| FPS and frame generation | Fresh runner telemetry feeds a 15-second average. The small badge shows base FPS and, when supported, an **estimated** generated rate marked ≈. Missing readings are omitted. With artwork off, FPS appears only where it fits. |
| AFK | After five minutes without detected input, the app can hide music and character details and show AFK. You can disable this for long scenes. |

**Minimal mode** keeps the focus on your chosen character and music. All 25 examples are private. Fields marked **Sample** are only demonstrations, including chapter and hangout scenes. The app never uses mission names, objectives or locations as gameplay text. Song and station names come from your media, so turn off those fields if your tags contain private information. [How the local bridge works](docs/bridge.md)

## Troubleshooting

**Reporting a problem** · If you also use Vice Air R5.5.1 or Vice Rewind 5.3.2, open `plugins\ViceReport.exe` and choose **Vodka Presence**. Describe your launcher and what Discord showed. You can share a written report without GitHub. [See how it works](https://github.com/jon2281/GTA-6-Custom-Radio-Station/blob/vice-air/docs/reporting.md). The Presence download itself is unchanged.

- **Waiting for a game** — Start the game through the launcher. Check that automatic detection is on or choose the correct build. A second copy of the app reopens the existing window.
- **No activity** — Check Discord desktop and the sharing switches, then right-click the tray icon and select **Reconnect to Discord**. Look for `Discord READY` and an accepted update in `Presence.log` beside the app. Acknowledgment confirms the desktop client received the activity. Friends' visibility also depends on privacy settings.
- **Only the build appears** — Check that the radio plugin loaded, select Custom, and play a tagged track. Character and menu details need a compatible bridge. Missing data stays hidden.
- **To uninstall** — Turn off **Start with Windows**, select **Exit and clear presence** from the tray menu and remove the extracted app folder. To upgrade, exit first and keep your `Settings.json`.

## Credits and reuse

[jon2281](https://github.com/jon2281) ([JFox on GTA6-Mods.fr](https://gta6-mods.fr/en/profile/jfox/)) developed Vodka Presence with help from OpenAI Codex. You can use the Windows app to share your own activity. Please ask before reusing or redistributing the code or artwork.

## Privacy and distribution

The app checks local runner processes, session logs, game and radio signals, idle time and supported Windows media sessions. It sends the enabled activity to Discord through local IPC. Optional images use public GitHub or Discord URLs. Custom badge boxes accept numeric Discord emoji IDs. Leave both blank for the bundled design.

`Settings.json` and `Presence.log` live beside the executable. Keep them private. Enabling startup adds a current-user Windows Run entry. No account password, Discord token or administrator access is needed. Developers can set `VODKA_PRESENCE_APP_ID` to their own public numeric application ID before starting the app.

<a name="build-and-test"></a>


<details>
<summary><strong>Build and test</strong></summary>

Use 64-bit Windows, .NET Framework 4.8 and a Windows 10 or 11 SDK. From PowerShell in the project root, run `.\Build.ps1`. The script compiles the app, runs ten offline suites and writes `dist\VodkaPresence.exe` and `dist\SHA256SUMS.txt`. To choose an SDK explicitly, pass `-WindowsMetadata` with its full UnionMetadata Windows.winmd path.

The tests cover build detection, formatting, privacy switches, the Settings window, simulated radio packets, frame-rate telemetry and a mock Discord pipe. They do not require the game or connect to a Discord account. The Windows build is unsigned.

This is an independent community project. It includes no game files, music, saves or radio plugin.

</details>

---

**Optional companions** · [Vice Air Radio R5.5.1](https://github.com/jon2281/GTA-6-Custom-Radio-Station) adds in-car music and the phone player. [Vice Rewind 5.3.2](https://github.com/jon2281/Vice-Rewind-Source) rewinds offline gameplay. Vodka Presence runs independently.
