<div align="center">

# D×E

**Turn an Android phone into a USB touch controller for Windows**

[Русский](README.md) · [Build and test](https://github.com/DMTRXEFMV/DxE/actions/workflows/checks.yml) · [Roadmap (RU)](ROADMAP.md) · [MIT](LICENSE)

</div>

[![D×E touch panel with nine shortcuts and live PC metrics](docs/images/deck.png)](docs/images/deck.png)

Plug in a phone and tap to launch a project, open a folder or mute audio. Each computer keeps its own layout. A full-screen Android WebView loads the panel from the connected PC over USB. No root, custom firmware or Wi-Fi is required. The panel provides its own controls and does not extend the Windows desktop.

Version 2.1.1 adds an optional [landscape Android home screen](docs/HOME.md) with a clock, date, battery level and local app shortcuts. It works without USB. Tap **Сменить рабочий стол** to switch back to your system launcher.

| Codex | Game |
| --- | --- |
| [![Estimated Codex usage](docs/images/ai.png)](docs/images/ai.png) | [![Game controls](docs/images/game.png)](docs/images/game.png) |
| Estimate context use and show available limits from recent local Codex events. The latest sample can belong to a different session. | Send a single key when the configured game is in focus. Check process memory, PC load and time in focus. |
| **Ambient clock** | **Windows editor** |
| [![Animated sunset](docs/images/art.png)](docs/images/art.png) | [![Profile settings](docs/images/editor.png)](docs/images/editor.png) |
| Pick one of two animated scenes or a local photo. | Assign nine shortcuts per profile and configure [six game buttons](docs/images/game-editor.png) per game. |

The current UI is in Russian. Screenshots use sample data.

## Try it locally

Download [DxE-Setup.exe](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE-Setup.exe) on each PC. The per-user installer reuses a matching set of Android Platform Tools or downloads it from Google. The Windows installer has no Authenticode signature. Check [release checksums](https://github.com/DMTRXEFMV/DxE/releases/latest) and local policies before running.

Connect one authorized phone over USB. Open **Android · APK** from the tray menu and select the install action. If Android blocks USB installation, confirm the APK in Downloads or use the [standalone Android package](https://github.com/DMTRXEFMV/DxE/releases/latest/download/DxE.apk).

The installed app checks GitHub Releases at startup and every six hours. It verifies the package signature and restarts after editors and configured games are closed. UI changes arrive with the PC update. When needed, the PC attempts an in-place APK update over ADB. Some devices require confirmation. Exit D×E from the tray and use Windows Settings to uninstall. Profiles are kept.

To preview the UI with simulated actions on Windows, run these commands in PowerShell 7.

```powershell
git clone https://github.com/DMTRXEFMV/DxE.git
cd DxE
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

The Android build generates a local development signing key. An installed copy signed with a different key cannot be updated in place. If USB installation is disabled, copy the APK to the phone and confirm the install on the device. Do not share signing keys or your local profiles.

Double-click the tray icon to edit the active layout. Use `--work` on first launch for the work layout. To stop, exit from the tray and disconnect the phone. Remove D×E from Android Settings to uninstall the client. A source build runs directly from the checkout. Preserve any keys you still need before removing local data from `%LOCALAPPDATA%\DxE`.

Direct source builds and the legacy signed-folder updater are separate from the installed GitHub release channel. [Privacy and code signing](SECURITY.md) · [Contributing](CONTRIBUTING.md)

[MIT](LICENSE) © 2026 DMTRXEFMV. Third-party Android development tools are installed separately under their own terms.
