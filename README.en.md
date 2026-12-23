<div align="center">

<h1><img src="src/assets/logo.png" alt="" width="34" height="34"> TaktDex</h1>

**Turn an Android phone or tablet into a USB touch controller for Windows**

[![Build and test](https://github.com/DMTRXEFMV/TaktDex/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/DMTRXEFMV/TaktDex/actions/workflows/checks.yml)
[![Release 2.17.0](https://img.shields.io/badge/TaktDex-2.17.0-d1fb62?labelColor=1b2029)](https://github.com/DMTRXEFMV/TaktDex/releases/tag/v2.17.0)
![Windows x64](https://img.shields.io/badge/Windows-x64-d1fb62?labelColor=1b2029)
![Android 8+](https://img.shields.io/badge/Android-8%2B-d1fb62?labelColor=1b2029)
[![MIT](https://img.shields.io/badge/license-MIT-d1fb62?labelColor=1b2029)](LICENSE)

[Русский](README.md) · [Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md)

[![TaktDex · A touch controller for Windows](docs/images/hero-en.png)](docs/PANEL-216.md)

**[Download for Windows](https://github.com/DMTRXEFMV/TaktDex/releases/latest/download/DxE-Setup.exe)** · **[Download APK](https://github.com/DMTRXEFMV/TaktDex/releases/latest/download/DxE.apk)** · [All releases](https://github.com/DMTRXEFMV/TaktDex/releases)

</div>

> **Windows 2.17.0 · Android 2.17.0** · Screenshots use sample data. [Preview the UI](#offline-preview) or [build it locally](#build-and-connect). The app interface is in Russian.

Plug in a phone to open a project, check PC load or mute audio with a tap. Each PC stores its own shortcuts. Move the cable to a different computer and the phone loads that computer’s layout and name.

The full-screen panel works over USB with stock Android. No root, custom firmware or Wi-Fi required. TaktDex provides dedicated controls and does not extend the Windows desktop.

## What's new in TaktDex 2.17.0

Build instrument pages for KSP 1, No Man’s Sky and racing. Try the navball or follow a simulated lap without starting a game. Windows now includes settings search (Ctrl+F), shared Away preferences, four timed display presets and a dedicated About section.

[![KSP 1 navball in demo mode](docs/images/flight217-4.png)](docs/PANEL-217.md)

The [kRPC](tools/ksp217.py) and [Forza Motorsport Dash](tools/Forza217.ps1) bridges are separate experimental tools. The expedition log uses manual entries. [Setup guide in Russian](docs/PANEL-217.md).

## Desktop screensavers

When you step away, your phone triggers a **live screensaver on one or both monitors**. Mirror the video, span a panorama across displays or choose different scenes. Apps keep running. Return to view or move the mouse to reveal the desktop. Any face can dismiss the scene, so use **Win+L** to secure the PC.

[![Horizon · one synchronized animation across two displays](docs/images/horizon.jpg)](docs/PANEL-216.md)

[Setup and controls in Russian](docs/PANEL-216.md) · [Release notes](https://github.com/DMTRXEFMV/TaktDex/releases/tag/v2.17.0) · [Tablet preview](docs/images/1024-layouts.png)

| Display settings | Six layouts |
| --- | --- |
| [![Display settings](docs/images/monitor-displays.png)](docs/images/monitor-displays.png) | [![Six layouts](docs/images/layouts.png)](docs/images/layouts.png) |
| Preview the scene for five seconds and set exceptions for presentations. | Open a mode on the phone or import a template on another PC. |

| Screenshot to Codex | Task labels |
| --- | --- |
| [![Screenshot to Codex](docs/images/draft.png)](docs/images/draft.png) | [![Task labels](docs/images/marks.png)](docs/images/marks.png) |
| Review the image and the chat. You send the message yourself. | Flag urgent chats, work or personal tasks. |

| Clipboard search | Active app commands |
| --- | --- |
| [![Clipboard search](docs/images/clipboard.png)](docs/images/clipboard.png) | [![Active app commands](docs/images/program.png)](docs/images/program.png) |
| Filter text, code, links and favourites. | The panel checks the active window before acting. |

| Audio mixer | USB diagnostics |
| --- | --- |
| [![Audio mixer](docs/images/audio.png)](docs/images/audio.png) | [![USB diagnostics](docs/images/diagnosis.png)](docs/images/diagnosis.png) |
| Control Windows volume, individual apps and the microphone. | Check latency, the panel and recent connection events. |

## Focus

Tap **Фокус** at the top of the phone to see a Codex chat, its context usage and the next tasks in the queue. Open the apps for that chat with **Набор**. Start a focus timer, pause it and pick up where you left off.

| Windows layout editor | My panel on Android |
| --- | --- |
| [![Five sections with a choice of widgets](docs/images/constructor.png)](docs/images/constructor.png) | [![Time, device health, weekly quota, tasks and apps](docs/images/panel.png)](docs/images/panel.png) |
| Choose from 12 widgets, reorder sections or swap the two columns. | Keep the clock, phone status and weekly quota next to your tasks and app shortcuts. |
| **Codex workspaces** | **Device health** |
| [![A chat with its app shortcuts](docs/images/spaces.png)](docs/images/spaces.png) | [![CPU usage, available memory and battery temperature](docs/images/health.png)](docs/images/health.png) |
| Link up to five shortcuts to a chat. Keep one Codex window open to return to the conversation. | Compare total phone CPU use with the TaktDex main process. The panel automatically reduces load when the phone gets hot. |

Open **Настройки → Пространства** on Windows, choose a chat and its shortcuts, then select **Сохранить**. Tap **Фокус → Пространства → Открыть набор** on the phone. Start the timer separately. By default, it silences TaktDex sounds for 25 minutes. Codex questions remain visible.

After a restart, the task tracker now continues searching older log blocks for the status of long-running turns.

> Upgrades preserve profiles and settings. The updater uses the original filenames `DxE-Setup.exe`, `DxE.apk` and `DxE.deck`.

[Setup guide in Russian](docs/FOCUS.md) · [Release notes](https://github.com/DMTRXEFMV/TaktDex/releases/tag/v2.17.0) · [Roadmap](ROADMAP.md)

## Quick controls

Swipe up from the bottom edge to mute a microphone, adjust output volume, start a timer, or return to a recent window. The ribbon opens over the current tab. In the Windows **Команды** section, choose up to twelve actions per profile and set the input device.

[![Eight controls with separate mic and system volume sliders](docs/images/ribbon.png)](docs/images/ribbon.png)

| Pinned player | Lightshot gallery |
|---|---|
| [![Player below ten tasks](docs/images/dock.png)](docs/images/dock.png) | [![Multi-select screenshot viewer](docs/images/gallery.png)](docs/images/gallery.png) |

Tap **Плеер** for playback controls and the title to switch sessions. Under Tasks, jump to the next chat that needs attention or go back to the last one. Windows stores prompt templates and sends only their labels and groups to the panel. Pasting never presses Enter.

**Music on a second monitor.** If you have [Phase Visualizer](https://github.com/DMTRXEFMV/Phase-Visualizer-Windows) installed, put a scene on the second display and switch tracks from your phone. TaktDex controls a compatible Windows player while Phase reacts to the audio. [Try both apps together](https://dmtrxefmv.github.io/?lang=en#together)

Clipboard history and the screenshot gallery are **off by default**. Enable them separately under **Команды → Обмен**. Approve text on the PC one item at a time or opt in to automatic sharing of new copies for a specific phone. Keyboard-triggered Lightshot copies have their own switch. Turn history off before copying sensitive data. [Setup and limitations in Russian](docs/QUICK.md) · [Release notes](https://github.com/DMTRXEFMV/TaktDex/releases/tag/v2.17.0)

## Workday

Keep three tasks in fixed positions and set reminders for the rest. After you return to your desk, tap **Посмотреть** in the recap to open the chats that changed while you were away.

| Return summary | Weekly quota outlook |
| :---: | :---: |
| [![Changes while away](docs/images/return.png)](docs/images/return.png) | [![Daily usage and estimate](docs/images/weekly.png)](docs/images/weekly.png) |
| **Gesture analytics** | **Windows scenarios** |
| [![Gesture latency and rejections](docs/images/stats-gestures.png)](docs/images/stats-gestures.png) | [![Per-profile rules](docs/images/scenarios.png)](docs/images/scenarios.png) |

Hold a task to set a position, reminder or completion alert. Tap the clock icon for task events. The weekly estimate uses at least two measured workdays from the same quota period. The Analytics tab includes Codex, panel controls, gestures and device statistics for today, 7 or 30 days.

Tap the hand and **Запустить** to reuse your camera settings. Open **Сценарии** in Windows to set startup and event rules per profile, disable collection or clear local counters.

[Workday guide in Russian](docs/WORKDAY.md)

## Gesture tuning and away mode

Drag the camera frame, calibrate it using two poses and adjust the hold time for each gesture. Select a different action set for Codex, YouTube or games in Windows. The last 30 events are available in memory until the app exits.

**Weekly usage** appears next to the [task filters](docs/images/tracker.png). Tap **Неделя** for the [remaining quota, reset and daily plan](docs/images/weekly.png) without losing your filter.

**Away mode** is optional. Tap the hand and select **Отошёл**. Choose the delay, brightness and background. Tap **Проверить с камерой**, check the face indicator and enable the selected modes. After a face disappears from the frame, the panel dims and shows the selected background. Return to the camera or tap once to restore the previous screen. Presence detection is local and can work with gesture commands disabled.

| Gesture timing | Away mode |
| --- | --- |
| ![Per-pose timing](docs/images/hand-speed.png) | ![Presence controls](docs/images/hand-away.png) |

Keep one hand on the mouse. Tap **Скрин** to select a region in [Lightshot](https://app.prntscr.com/en/hotkeys.html) or hold for a three- or five-second delay. When the capture window is recognised, copy, save and cancel controls appear on the panel. Tap the music note for the mini-player. Hold it to pick a Windows session. The master mute indicator follows the current Windows output.

| Lightshot controls | Gesture assignments |
| --- | --- |
| [![Capture a region](docs/images/capture.png)](docs/images/capture.png) | [![Configure gestures and two shortcuts](docs/images/gestures.png)](docs/images/gestures.png) |

### Optional gesture preview

Install Android 2.17.0. The camera starts off. Tap the hand, choose **Жесты**, adjust your hand and region under **Рамка**, then tap **Проверить с камерой**. Training never executes commands. Once you explicitly enable gestures, hold a raised index finger for Lightshot, a fist for mute, a V for tasks awaiting attention, or a thumbs-up for recent windows. Remove your hand before repeating a command. To require an open palm first, turn off **Все четыре жеста без ладони** in Windows. Tap the highlighted hand and choose **Выключить** to stop or select a pause of 5, 15 or 60 minutes.

Processing runs locally on Android. Frames stay in memory. Configure bindings and foreground app filters per profile in **Режимы → Жесты и кнопки**. Long-press a task to link its chat. Recognition speed depends on the device. [Test method and limitations](docs/GESTURES.md).

## Faster switching

**On a Redmi 9A, the first video frame arrived 6.4× faster.** With all four scenes ready, mean time fell from 1,647 ms to 257 ms. The still image appeared in 18 ms on average. [Method and 40 paired measurements](docs/PERFORMANCE.md).

| Recent windows | Media sessions |
| --- | --- |
| [![Recent windows](docs/images/windows.png)](docs/images/windows.png) | [![Choosing a player](docs/images/player.png)](docs/images/player.png) |
| Hold **Пульт** to pick one of the last three windows. After opening a Codex chat, a shortcut lets you return to your previous window for two minutes. | Open **Микшер → Плеер** to select a source. When there are no individual sessions, the panel labels Windows global playback commands explicitly. |

### One tile for a workspace

[![Windows workspace editor](docs/images/workflow.png)](docs/images/workflow.png)

Under **Пульт → Сценарии и окна**, add up to four programs or folders to one tile. Choose which window to request last and which panel page to show. If multiple 1C databases are open, pick the right one on the phone. Showing window titles is optional and off by default.

Codex and Tasks show how long a task has been running or waiting for your input when the start time is known.

## Tasks that need your attention

Select **Ждут меня** to see questions, errors and unread replies in priority order, including older chats. Double-tap a card to open it on the PC. A moving waveform marks active tasks. In Codex, a small arc spins beside the status.

[![A question, an error and two unread replies](docs/images/inbox.png)](docs/images/inbox.png)

| [![App-specific buttons](docs/images/quick.png)](docs/images/quick.png) | [![Display settings](docs/images/screens.png)](docs/images/screens.png) |
| --- | --- |
| **6 + 3** keeps six tiles fixed and changes the bottom row for the foreground app. Tap the switch to restore all nine fixed tiles. | **Экраны** sets a layout and three tablet shortcuts. Open an offline preview for any of four screen sizes. |

Task details appear on the right on 16∶10 displays and [below the list on 4∶3](docs/images/tablet43.png). Connect one Android device at a time.

[![Task tracker on a 16∶10 tablet](docs/images/tablet.png)](docs/images/tablet.png)

Jump to the remote or tracker from ambient mode. Enable optional task counts in **Заставки**. Tap a count to see the matching chats. All four built-in scenes come in 60, 30 and 24 fps. The panel steps down or pauses playback as the device warms up.

## App modes, games and audio

Assign a panel tab to a running application or an EXE under **Настройки → Режимы**. Keep the application in focus for three seconds to switch tabs. Pin the current tab on the phone to keep it in place.

| [![Rules for the foreground application](docs/images/modes.png)](docs/images/modes.png) | [![Per-app audio mixer](docs/images/mixer.png)](docs/images/mixer.png) |
| --- | --- |
| **Up to 32 rules per PC.** Games take priority. Leaving a mapped application restores the previous tab. | **Mixer.** Tap the sliders beside the volume buttons on the remote or game screen. Control volume and mute per application. Pin up to four favorites. |

[![Game controls with GPU history](docs/images/game.png)](docs/images/game.png)

- **Games.** See the last minute of system GPU usage and current game FPS when RTSS provides a reading. Missing data appears as a dash.
- **Quiet Codex notifications.** Enable the indicator in Modes. On game and ambient screens, blue means an unread reply and yellow means a question. Tap to see the matching tasks. The indicator shows no chat titles.
- **USB.** The Device tab shows connection time and the panel’s last response. Use **Вернуть связь** to reconnect.

### Four live backgrounds and two personal slots

[![Night Rain, Above Earth, Mountain Pass and Molten Metal](docs/images/scenes.webp)](docs/images/scenes.webp)

Choose **Night Rain**, **Above Earth**, **Mountain Pass** or **Molten Metal**. Each scene comes in three sizes. Windows selects a size and frame rate. The panel verifies SHA-256 and stores one variant per scene. The Windows ambient settings show the number of prepared scenes and their size. Personal media stays out of this cache.

[Ambient settings](docs/images/art.png) include night and slideshow options and playback counters on supported WebViews. Economy mode pauses motion after two minutes without touch. Tap to resume. Hiding the clock centers your media.

## Task tracker

[![Ten recent Codex chats with status, unread dots and context rings](docs/images/tracker.png)](docs/images/tracker.png)

Open **Задачи** to see your ten most recent local Codex chats. Priority sorting puts questions first, followed by errors, unread replies and active tasks. The **Новые** filter also finds unread replies in older chats.

Tap for [details](docs/images/detail.png) without marking the reply as read. Double-tap to open the chat in the single Codex window on your PC. Hold for [labels and sound controls](docs/images/more.png). Swipe right to pin or unpin a chat on the Codex tab. Swipe left to hide it from the tracker. Use **Вернуть скрытые** to restore all hidden cards.

### Six chats and shared limits

[![Six context estimates beside shared limits and the daily budget](docs/images/ai.png)](docs/images/ai.png)

Both tabs use the full screen width. In [Windows settings](docs/images/codex-settings.png), choose up to six chats and optionally enable titles and sound alerts.

**6% used today out of 20% · 14% left** means 14% of your weekly quota is still available within today’s plan. With five working days, the daily target stays at 20% from morning to evening. Tap the [weekly card](docs/images/pace.png) for details.

A blue dot means there’s an unread reply. Tap a task for context details or double-tap it to open that chat on the PC. TaktDex sends the [chat link](https://learn.chatgpt.com/docs/app/commands#deep-links) only when one Codex window is open and the registered Windows handler matches.

### Pick a running app

Select a tile in **Пульт → Из запущенных**. Search by app name or EXE, choose a row and click **Сохранить**. Enable **Фоновые** to include accessible background processes in your Windows session. TaktDex fills in the label, launch target and icon. The list stays on this PC.

[![Running app picker with icons, search and background filter](docs/images/running.png)](docs/images/running.png)

### Automatic updates

After a temporary network failure, TaktDex retries the download after 10 seconds. [Update settings](docs/images/updates.png) show the next retry time, explain why a restart is pending and let you open the local log. If your phone runs Android client 2.5.0, you’re all set.

## Daily budget and phone power

| Codex work schedule | Phone power history |
| --- | --- |
| [![Working days on Windows](docs/images/schedule.png)](docs/images/schedule.png) | [![Battery level and temperature over a day](docs/images/energy.png)](docs/images/energy.png) |
| Choose working days under **Codex → План на день**. Usage starts at local midnight or at the weekly reset, whichever came later. | Open **Питание** to review overnight, 24-hour or seven-day readings. Gaps remain visible. Time above 90% is estimated. |

Monitor mode can dim the panel after five minutes of inactivity on both devices. A 60% day and 20% night preset is optional. Playback pauses at a battery reading of 42 °C. The phone retains control of charging.

## On the phone

The launcher has nine configurable tiles per profile. An arrow marks web links. Calculator, calendar and downloads sit below the audio controls.

| Launcher | Games |
| --- | --- |
| [![Nine shortcuts and audio controls](docs/images/deck.png)](docs/images/deck.png) | [![Game buttons, FPS, memory and elapsed time](docs/images/game.png)](docs/images/game.png) |
| Use a separate layout on each PC. The phone displays the connected computer’s name and application icons. | Assign six keys to a game. The active window selects the profile. See memory usage, time in focus and FPS when RTSS provides a current reading. |

## Codex, monitor mode and analytics

Track up to six tasks with individual context estimates and timestamps. Tap a card for details. Pin and label tasks on Windows. The panel shows the shared limits once.

[![Top five local Codex chats by token count](docs/images/analytics.png)](docs/images/analytics.png)

Analytics ranks chats by their share of local token usage over seven days. Account credits and quota consumption per chat are unavailable in these logs. Pin tasks by name or section and see task status when lifecycle events are available.

With both apps on 2.5.0 or later, enable **Устройство → Монитор** on a dedicated phone to follow Windows lock, sleep, resume and shutdown. In 2.12.0, **Вне панели** sets the Android screen timeout outside the panel from 10 seconds to 5 minutes. Monitor mode disables staying awake on power. Use the same PC to restore previous settings before uninstalling. A wake request requires a running Android device with authorized USB debugging.

## On Windows

Double-click the tray icon to edit the active layout. Drag a tile to move it, choose an action and click **Сохранить** to save. You can override an icon with a PNG or ICO file.

| Shortcuts | Appearance |
| --- | --- |
| [![Shortcut editor on Windows](docs/images/editor.png)](docs/images/editor.png) | [![Colours, fonts and clock styles](docs/images/appearance.png)](docs/images/appearance.png) |
| Return to an open app or folder and set up [game profiles](docs/images/game-editor.png) in advance. | Choose an accent colour, interface font and clock style. The connected phone updates immediately. |

## Ambient mode

| Windows background settings | Ambient mode on Android |
| --- | --- |
| [![Four built-in backgrounds and two personal slots](docs/images/art.png)](docs/images/art.png) | [![Night Rain with a clock and a shortcut to Tasks](docs/images/ambient.png)](docs/images/ambient.png) |

Pick a start scene, night dimming or a 10- or 25-minute timer. For personal media choose black, blurred or patterned margins.

When unplugged, the phone can use the optional [TaktDex landscape home screen](docs/HOME.md).

## Install the stable release

1. Run [DxE-Setup.exe](https://github.com/DMTRXEFMV/TaktDex/releases/latest/download/DxE-Setup.exe) on each PC. The installer downloads Android Platform Tools from Google if needed.
2. Connect one phone with a USB data cable. Enable USB debugging and authorise only a trusted PC.
3. Choose the install action under **Android · APK** in the tray menu. If MIUI blocks USB installation, confirm the transferred APK in Downloads on the phone.

The installer has no Authenticode signature. Check the [release checksums](https://github.com/DMTRXEFMV/TaktDex/releases/latest) and local policies before running. The app checks GitHub Releases at startup and every six hours, verifies signed packages and serves the panel UI from Windows. An APK update may need confirmation on the phone.

## Offline preview

Use PowerShell 7 on Windows. The preview uses local sample data and never triggers PC actions.

```powershell
git clone https://github.com/DMTRXEFMV/TaktDex.git
Set-Location TaktDex
.\tools\preview.ps1
Start-Process .\build\preview\focus.html
```

## Build and connect

Use Windows x64 with .NET Framework 4.8, JDK 17 (`JAVA_HOME`), Android SDK (`ANDROID_HOME`) with platform 33, Build Tools 33.0.2 and [Platform Tools](https://developer.android.com/tools/releases/platform-tools). Use an Android 8+ phone with an up-to-date WebView. Enable USB debugging only on a trusted PC. Connect a single authorized device with a data cable.

```powershell
.\build.ps1 -PlatformTools "$env:ANDROID_HOME\platform-tools"
.\test.ps1
.\build-android.ps1
.\app\adb.exe devices
.\app\adb.exe install -r .\dist\DxE.apk
.\app\DeckApp.exe --settings
```

TaktDex for Windows 2.17.0 includes Android client 2.17.0. Showing local chat titles on the phone is optional and disabled by default. Custom labels take priority.

The Android build generates a local development signing key. An installed copy signed with a different key cannot be updated in place. If USB installation is disabled, copy the APK to the phone and confirm the install on the device. Do not share signing keys or your local profiles.

Double-click the tray icon to edit the active layout. Use `--work` on first launch for the work layout. To stop, exit from the tray and disconnect the phone. Remove TaktDex from Android Settings to uninstall the client. A source build runs directly from the checkout. Preserve any keys you still need before removing local data from `%LOCALAPPDATA%\DxE`.

Direct source builds and the legacy signed-folder updater are separate from the installed GitHub release channel. [Privacy and code signing](SECURITY.md) · [Contributing](CONTRIBUTING.md)

[MIT](LICENSE) © 2026 DMTRXEFMV · [Fonts and third-party assets](docs/ASSETS.md)
