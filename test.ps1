$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (Get-Command node -ErrorAction SilentlyContinue) {
        & node tools/functions.cjs
        if ($LASTEXITCODE) { throw 'Review docs/functions.json' }
    }
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force tests/artifacts | Out-Null
    $assets=Get-ChildItem 'src/assets/*.png','android/assets/*.ttf','tools/demo.js' | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
    & $csc @assets /nologo /nowarn:0649 /target:exe /main:Checks /codepage:65001 "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationClient.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationTypes.dll" /reference:System.Xaml.dll /reference:System.Web.Extensions.dll /win32icon:src\DxE.ico /out:tests\artifacts\checks.exe src\DeckHost.cs src\AwayDesktop.cs src\DisplayPlan.cs src\AwayPlayback.cs src\StudioDisplays.cs src\Draft.cs src\LayoutExchange.cs src\DeskLayout.cs src\StudioDesk.cs src\Scenes.cs src\Follow.cs src\GpuMeter.cs src\SessionMixer.cs src\ToolOptions.cs src\Transfers.cs src\StudioTools.cs src\WorkSet.cs src\Players.cs src\PanelActions.cs src\StudioActions.cs src\StudioModes.cs src\StudioScreens.cs src\Looks.cs src\FrameRate.cs src\StudioWindow.cs src\StudioControls.cs src\ExistingWindow.cs src\RunningApps.cs src\Games.cs src\CodexCatalog.cs src\WeekIndex.cs src\PhoneMonitor.cs src\WorkSchedule.cs src\DailyStats.cs src\Workday.cs src\StudioDay.cs src\EnergyHistory.cs src\EnergyPage.cs src\CodexStats.cs src\Release.cs src\ReleaseKey.cs src\Profiles.cs src\Editor.cs src\Download.cs src\GitHubUpdates.cs src\AndroidUpdate.cs tests\Test.cs
    if ($LASTEXITCODE) { throw 'Test build failed.' }
    & .\tests\artifacts\checks.exe tests/artifacts
    if ($LASTEXITCODE) { throw 'Host checks failed.' }
    & $csc /nologo /nowarn:0649 /target:exe /codepage:65001 /out:tests\artifacts\channel.exe src\Release.cs src\Download.cs src\GitHubUpdates.cs src\AndroidUpdate.cs tests\ChannelTest.cs tests\Upgrade.cs tests\PublicReleaseTest.cs
    if ($LASTEXITCODE) { throw 'Channel test build failed.' }
    & .\tests\artifacts\channel.exe tests/artifacts
    if ($LASTEXITCODE) { throw 'Channel checks failed.' }
} finally { Pop-Location }
