<div align="center">

<h1><img src="src/assets/logo.png" alt="" width="34" height="34"> D×E</h1>

**Turn an Android phone into a USB touch controller for Windows**

[![Build and test](https://github.com/DMTRXEFMV/DxE/actions/workflows/checks.yml/badge.svg?branch=main)](https://github.com/DMTRXEFMV/DxE/actions/workflows/checks.yml)
![Windows x64](https://img.shields.io/badge/Windows-x64-d1fb62?labelColor=1b2029)
![Android 8+](https://img.shields.io/badge/Android-8%2B-d1fb62?labelColor=1b2029)
[![MIT](https://img.shields.io/badge/license-MIT-d1fb62?labelColor=1b2029)](LICENSE)

[Русский](README.md) · [Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md)

[![D×E touch controller with app icons, a clock, PC metrics and audio controls](docs/images/deck.png)](docs/images/deck.png)

**[Download for Windows](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE-Setup.exe)** · **[Download APK](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE.apk)** · [All releases](https://github.com/DMTRXEFMV/DxE/releases)

</div>

> Screenshots show **D×E 2.4.0** with sample data. [Preview the UI](#offline-preview) or [build it locally](#build-and-connect). The app interface is in Russian.

Plug in a phone to open a project, check PC load or mute audio with a tap. Each PC stores its own shortcuts. Move the cable to a different computer and the phone loads that computer’s layout and name.

The full-screen panel works over USB with stock Android. No root, custom firmware or Wi-Fi required. D×E provides dedicated controls and does not extend the Windows desktop.

## On the phone

The launcher has nine configurable tiles per profile. An arrow marks web links. Calculator, calendar and downloads sit below the audio controls.

| Codex | Games |
| --- | --- |
| [![Context usage and available limits](docs/images/ai.png)](docs/images/ai.png) | [![Game buttons, FPS, memory and elapsed time](docs/images/game.png)](docs/images/game.png) |
| Track up to four tasks with individual context estimates and timestamps. Tap a card for details. Pin and label tasks on Windows. The panel shows shared limits once, even when only the weekly window is available. | Assign six keys to a game. The active window selects the profile. See memory usage, time in focus and FPS when RTSS provides a current reading. |

## Monitor mode and analytics

[![Top five local Codex chats by token count](docs/images/analytics.png)](docs/images/analytics.png)

Analytics ranks chats by their share of local token usage over seven days. Account credits and quota consumption per chat are unavailable in these logs. Pin tasks by name or section and see working and waiting states when lifecycle events are available.

With both apps on 2.4.0, enable **Устройство → Монитор** on a dedicated phone to follow Windows lock, sleep, resume and shutdown. It sets the Android display timeout to 10 seconds and disables staying awake on power. Use the same PC to restore previous settings before uninstalling. A wake request requires a running Android device with authorized USB debugging.

## On Windows

Double-click the tray icon to edit the active layout. Drag a tile to move it, choose an action and click **Сохранить** to save. You can override an icon with a PNG or ICO file.

| Shortcuts | Appearance |
| --- | --- |
| [![Shortcut editor on Windows](docs/images/editor.png)](docs/images/editor.png) | [![Colours, fonts and clock styles](docs/images/appearance.png)](docs/images/appearance.png) |
| Return to an open app or folder and set up [game profiles](docs/images/game-editor.png) in advance. | Choose an accent colour, interface font and clock style. The connected phone updates immediately. |

## Ambient mode

[![Synthwave clock](docs/images/ambient.png)](docs/images/ambient.png)

[Choose a scene](docs/images/art.png), a local image or a video. Hide the clock, set a 10- or 25-minute timer or dim the scene at night. Videos that would have empty bars on both sides move to the right, with a clock and date on the left. Matching videos stay full-screen. The original framing is preserved.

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
Start-Process .\build\preview\deck.html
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

D×E 2.4.0 includes Android 2.4.0. Showing local chat titles on the phone is optional and disabled by default. Custom labels take priority.

The Android build generates a local development signing key. An installed copy signed with a different key cannot be updated in place. If USB installation is disabled, copy the APK to the phone and confirm the install on the device. Do not share signing keys or your local profiles.

Double-click the tray icon to edit the active layout. Use `--work` on first launch for the work layout. To stop, exit from the tray and disconnect the phone. Remove D×E from Android Settings to uninstall the client. A source build runs directly from the checkout. Preserve any keys you still need before removing local data from `%LOCALAPPDATA%\DxE`.

Direct source builds and the legacy signed-folder updater are separate from the installed GitHub release channel. [Privacy and code signing](SECURITY.md) · [Contributing](CONTRIBUTING.md)

[MIT](LICENSE) © 2026 DMTRXEFMV · [Fonts and third-party assets](docs/ASSETS.md)
