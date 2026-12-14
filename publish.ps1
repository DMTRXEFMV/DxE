# Copy one verified Windows package into an explicitly configured local feed.
# This requires the maintainer's private key. Do not use it to test the updater.
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$Channel,
    [Parameter(Mandatory)][ValidateRange(1,99999999)][int]$Build,
    [Parameter(Mandatory)][string]$PlatformTools,
    [string]$SigningScript
)
$ErrorActionPreference = 'Stop'
$feed = (Resolve-Path -LiteralPath $Channel).Path
if (!(Test-Path -LiteralPath (Join-Path $feed 'DxE.exe') -PathType Leaf)) {
    throw 'Select an existing channel directory containing the DxE.exe launcher.'
}
$latest = Get-ChildItem -LiteralPath $feed -File -Filter 'DxE-*.deck' |
    Where-Object Name -Match '^DxE-[0-9]{8}\.deck$' |
    Sort-Object Name -Descending | Select-Object -First 1
if ($latest -and $Build -le [int]$latest.BaseName.Substring(4)) {
    throw 'The new build number must be higher than all published builds.'
}
$name = 'DxE-{0:D8}.deck' -f $Build
$destination = Join-Path $feed $name
if (!$PSCmdlet.ShouldProcess($destination, 'Build, sign and copy an update')) { return }
$settings = @{PlatformTools=(Resolve-Path -LiteralPath $PlatformTools).Path; Build=$Build}
if ($SigningScript) { $settings.SigningScript = (Resolve-Path -LiteralPath $SigningScript).Path }
& "$PSScriptRoot\test.ps1"
& "$PSScriptRoot\build.ps1" @settings
$source = Join-Path "$PSScriptRoot\dist" $name
$temp = $destination + '.' + [guid]::NewGuid().ToString('N') + '.part'
[IO.File]::Copy($source, $temp, $false)
& "$PSScriptRoot\dist\Pack.exe" $temp
if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $temp).Hash) {
    throw 'The staged package failed verification.'
}
[IO.File]::Move($temp, $destination)
Write-Output "Verified package $name copied to the selected folder."
