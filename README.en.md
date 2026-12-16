<div align="center">

<h1><img src="src/assets/logo.png" alt="" width="34" height="34"> D×E</h1>

**Turn an Android phone into a USB touch controller for Windows**

[![Build and test](https://github.com/DMTRXEFMV/DxE/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/DMTRXEFMV/DxE/actions/workflows/checks.yml)
[![Release 2.7.1](https://img.shields.io/badge/D%C3%97E-2.7.1-d1fb62?labelColor=1b2029)](https://github.com/DMTRXEFMV/DxE/releases/tag/v2.7.1)
![Windows x64](https://img.shields.io/badge/Windows-x64-d1fb62?labelColor=1b2029)
![Android 8+](https://img.shields.io/badge/Android-8%2B-d1fb62?labelColor=1b2029)
[![MIT](https://img.shields.io/badge/license-MIT-d1fb62?labelColor=1b2029)](LICENSE)

[Русский](README.md) · [Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md)

[![D×E ambient mode with five scenes and two custom files](docs/images/ambient.png)](docs/images/ambient.png)

**[Download for Windows](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE-Setup.exe)** · **[Download APK](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE.apk)** · [All releases](https://github.com/DMTRXEFMV/DxE/releases)

</div>

> **Windows 2.7.1 · Android 2.5.0** · Screenshots use sample data. [Preview the UI](#offline-preview) or [build it locally](#build-and-connect). The app interface is in Russian.

Plug in a phone to open a project, check PC load or mute audio with a tap. Each PC stores its own shortcuts. Move the cable to a different computer and the phone loads that computer’s layout and name.

The full-screen panel works over USB with stock Android. No root, custom firmware or Wi-Fi required. D×E provides dedicated controls and does not extend the Windows desktop.

## Windows 2.7.1 · Live backgrounds

Choose from five silent 30-second loops or assign two of your own photos or videos in [Windows settings](docs/images/art.png). Switch from the phone or the Windows tray.

[![Five D×E scenes in a short time-lapse](docs/images/scenes.webp)](docs/images/scenes.webp)

The clock moves to the left or top when there is room. Hiding it centres the frame without restarting playback. You can schedule a night scene, rotate scenes and return from idle mode with a tap. Windows fetches the selected clip from GitHub on demand, verifies its SHA-256 digest and caches it locally. The tray menu also includes a USB log for startup and reconnection.

## Windows 2.6.0 · Task tracker

[![Ten recent Codex chats with status, unread dots and context rings](docs/images/tracker.png)](docs/images/tracker.png)

Open **Задачи** to see your ten most recent local Codex chats. Priority sorting puts questions first, followed by errors, unread replies and active tasks. The **Новые** filter also finds unread replies in older chats.

Tap for [details](docs/images/detail.png) without marking the reply as read. Double-tap to open the chat in the single Codex window on your PC. Hold for [labels and sound controls](docs/images/more.png). Swipe right to pin or unpin a chat on the Codex tab. Swipe left to hide it from the tracker. Use **Вернуть скрытые** to restore all hidden cards.

### Six chats and shared limits

[![Six context estimates beside shared limits and the daily budget](docs/images/ai.png)](docs/images/ai.png)

Both tabs use the full screen width. In [Windows settings](docs/images/codex-settings.png), choose up to six chats and optionally enable titles and sound alerts.

**6% used today out of 20% · 14% left** means 14% of your weekly quota is still available within today’s plan. With five working days, the daily target stays at 20% from morning to evening. Tap the [weekly card](docs/images/pace.png) for details.

A blue dot means there’s an unread reply. Tap a task for context details or double-tap it to open that chat on the PC. D×E sends the [chat link](https://learn.chatgpt.com/docs/app/commands#deep-links) only when one Codex window is open and the registered Windows handler matches.

### Windows 2.5.2 · Pick a running app

Select a tile in **Пульт → Из запущенных**. Search by app name or EXE, choose a row and click **Сохранить**. Enable **Фоновые** to include accessible background processes in your Windows session. D×E fills in the label, launch target and icon. The list stays on this PC.

[![Running app picker with icons, search and background filter](docs/images/running.png)](docs/images/running.png)

### Windows 2.5.1 · Automatic updates

After a temporary network failure, D×E retries the download after 10 seconds. [Update settings](docs/images/updates.png) show the next retry time, explain why a restart is pending and let you open the local log. If your phone runs Android client 2.5.0, you’re all set.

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

With both apps on 2.5.0 or later, enable **Устройство → Монитор** on a dedicated phone to follow Windows lock, sleep, resume and shutdown. It sets the Android display timeout to 10 seconds and disables staying awake on power. Use the same PC to restore previous settings before uninstalling. A wake request requires a running Android device with authorized USB debugging.

## On Windows

Double-click the tray icon to edit the active layout. Drag a tile to move it, choose an action and click **Сохранить** to save. You can override an icon with a PNG or ICO file.

| Shortcuts | Appearance |
| --- | --- |
| [![Shortcut editor on Windows](docs/images/editor.png)](docs/images/editor.png) | [![Colours, fonts and clock styles](docs/images/appearance.png)](docs/images/appearance.png) |
| Return to an open app or folder and set up [game profiles](docs/images/game-editor.png) in advance. | Choose an accent colour, interface font and clock style. The connected phone updates immediately. |

## Ambient mode

[![Ambient settings](docs/images/art.png)](docs/images/art.png)

Pick a start scene, night dimming or a 10- or 25-minute timer. For personal media choose black, blurred or patterned margins.

When unplugged, the phone can use the optional [D×E landscape home screen](docs/HOME.md).

## Install the stable release

1. Run [DxE-Setup.exe](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE-Setup.exe) on each PC. The installer downloads Android Platform Tools from Google if needed.
2. Connect one phone with a USB data cable. Enable USB debugging and authorise only a trusted PC.
3. Choose the install action under **Android · APK** in the tray menu. If MIUI blocks USB installation, confirm the transferred APK in Downloads on the phone.

The installer has no Authenticode signature. Check the [release checksums](https://github.com/DMTRXEFMV/DxE/releases/latest) and local policies before running. The app checks GitHub Releases at startup and every six hours, verifies signed packages and serves the panel UI from Windows. An APK update may need confirmation on the phone.

## Offline preview

Use PowerShell 7 on Windows. The preview uses local sample data and never triggers PC actions.

```powershell
git clone https://github.com/DMTRXEFMV/DxE.git
Set-Location DxE
.\tools\preview.ps1
Start-Process .\build\preview\tracker.html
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

D×E for Windows 2.7.1 includes Android client 2.5.0. Showing local chat titles on the phone is optional and disabled by default. Custom labels take priority.

The Android build generates a local development signing key. An installed copy signed with a different key cannot be updated in place. If USB installation is disabled, copy the APK to the phone and confirm the install on the device. Do not share signing keys or your local profiles.

Double-click the tray icon to edit the active layout. Use `--work` on first launch for the work layout. To stop, exit from the tray and disconnect the phone. Remove D×E from Android Settings to uninstall the client. A source build runs directly from the checkout. Preserve any keys you still need before removing local data from `%LOCALAPPDATA%\DxE`.

Direct source builds and the legacy signed-folder updater are separate from the installed GitHub release channel. [Privacy and code signing](SECURITY.md) · [Contributing](CONTRIBUTING.md)

[MIT](LICENSE) © 2026 DMTRXEFMV · [Fonts and third-party assets](docs/ASSETS.md)
