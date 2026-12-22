# PowerShell 7 on Windows. The source build does not use a signing key.
[CmdletBinding()]
param(
    [string]$PlatformTools,
    [ValidateRange(0,99999999)][int]$Build = 0,
    [string]$Destination = 'dist',
    [string]$SigningScript
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path -LiteralPath $csc)) { throw 'Install .NET Framework 4.8 on Windows x64.' }
    function Build-Executable([string]$output, [string]$type, [string[]]$sources) {
        $assets=@()
        if ($output -eq 'app\DeckApp.exe'){
            $assets=Get-ChildItem 'src/assets/*.png','android/assets/*.ttf','tools/demo.js' | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
        }
        & $csc /nologo /nowarn:0649 /target:$type /optimize+ /codepage:65001 /reference:System.Security.dll "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationClient.dll" "/reference:$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationTypes.dll" /reference:System.Xaml.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /win32icon:src\DxE.ico /out:$output @assets $sources
        if ($LASTEXITCODE) { throw "Build failed for $output" }
    }
    $shared = @('src\Release.cs','src\ReleaseKey.cs')
    New-Item -ItemType Directory -Force $Destination | Out-Null
    $public = $shared + @('src\Download.cs','src\GitHubUpdates.cs')
    Build-Executable 'app\DeckApp.exe' winexe ($public + @('src\AndroidUpdate.cs','src\DeckHost.cs','src\AwayDesktop.cs','src\DisplayPlan.cs','src\AwayPlayback.cs','src\StudioDisplays.cs','src\Draft.cs','src\LayoutExchange.cs','src\DeskLayout.cs','src\StudioDesk.cs','src\Scenes.cs','src\Follow.cs','src\GpuMeter.cs','src\SessionMixer.cs','src\ToolOptions.cs','src\Transfers.cs','src\StudioTools.cs','src\WorkSet.cs','src\Players.cs','src\PanelActions.cs','src\StudioActions.cs','src\StudioModes.cs','src\StudioScreens.cs','src\Looks.cs','src\FrameRate.cs','src\StudioWindow.cs','src\StudioControls.cs','src\ExistingWindow.cs','src\RunningApps.cs','src\Editor.cs','src\Profiles.cs','src\Games.cs','src\CodexCatalog.cs','src\WeekIndex.cs','src\PhoneMonitor.cs','src\WorkSchedule.cs','src\DailyStats.cs','src\Workday.cs','src\StudioDay.cs','src\EnergyHistory.cs','src\EnergyPage.cs','src\CodexStats.cs'))
    $probe=Start-Process -FilePath (Resolve-Path 'app/DeckApp.exe') -ArgumentList '--startup-check' -WindowStyle Hidden -PassThru
    if(!$probe.WaitForExit(30000)){ $probe.Kill(); throw 'Desktop startup timed out.' }
    if($probe.ExitCode -ne 0){throw "Desktop startup failed ($($probe.ExitCode))."}
    Write-Output 'OK desktop entry point, tray menus and first timer tick'
    Build-Executable "$Destination\WindowsStart.exe" winexe ($public + @('src\WindowsStart.cs'))
    Build-Executable "$Destination\DxE.exe" winexe ($shared + @('src\Starter.cs'))
    Build-Executable "$Destination\Pack.exe" exe ($shared + @('src\Pack.cs'))
    if ($PlatformTools) {
        foreach ($name in 'adb.exe','AdbWinApi.dll','AdbWinUsbApi.dll','NOTICE.txt') {
            Copy-Item -LiteralPath (Join-Path $PlatformTools $name) -Destination (Join-Path 'app' $name)
        }
    }
    if ($Build -gt 0) {
        if ($SigningScript) {
            & $SigningScript -Files @('app\DeckApp.exe',"$Destination\DxE.exe")
            if (!$?) { throw 'Authenticode signing failed.' }
        }
        & "$Destination\Pack.exe" app $Build $Destination
        if ($LASTEXITCODE) { throw 'Package signing or verification failed.' }
    }
    Write-Output 'Built Windows host, launcher and packaging utility.'
} finally { Pop-Location }
