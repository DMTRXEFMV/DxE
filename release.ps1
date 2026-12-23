# Local release build. This script never uploads an artifact or a key.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateRange(10000,99999999)][int]$Build,
    [Parameter(Mandatory)][string]$SigningDirectory,
    [Parameter(Mandatory)][string]$CertificateSha256,
    [string]$MakeNSIS = 'C:\Program Files (x86)\NSIS\makensis.exe',
    [string]$JavaHome = $env:JAVA_HOME,
    [string]$Platform,
    [string]$BuildTools,
    [string]$ScenesDirectory
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!$BuildTools) { $BuildTools = Join-Path $env:ANDROID_HOME 'build-tools\33.0.2' }
    $version = '{0}.{1}.{2}' -f [math]::Floor($Build/10000),([math]::Floor($Build/100)%100),($Build%100)
    $keys = (Resolve-Path -LiteralPath $SigningDirectory).Path
    if ($keys.StartsWith("$PSScriptRoot\",[StringComparison]::OrdinalIgnoreCase)) { throw 'Keep signing keys outside the repository.' }
    $nsis = (Resolve-Path -LiteralPath $MakeNSIS).Path
    if ($CertificateSha256 -notmatch '^[a-fA-F0-9]{64}$') { throw 'Expected an Android signing certificate SHA-256 digest.' }
    [xml]$manifest=Get-Content android/AndroidManifest.xml -Raw
    $code=$manifest.manifest.GetAttribute('versionCode','http://schemas.android.com/apk/res/android')
    if ((Get-Content src/AndroidUpdate.cs -Raw) -notmatch "VersionCode\s*=\s*$code\s*;") { throw 'Manifest and APK update code disagree.' }
    & node tools/functions.cjs --check
    if ($LASTEXITCODE) { throw 'Run node tools/functions.cjs and commit the feature map before packaging.' }
    & ./test.ps1
    & ./build.ps1
    & ./build-android.ps1 -SigningDirectory $keys -JavaHome $JavaHome -BuildTools $BuildTools -Platform $Platform
    $data=& "$JavaHome/bin/java.exe" -jar "$BuildTools/lib/apksigner.jar" verify --print-certs dist/DxE.apk
    if ($LASTEXITCODE -or !($data -match "^Signer #1 certificate SHA-256 digest: $CertificateSha256$")) {throw 'Unexpected Android signing identity.'}
    $temp=New-Item -ItemType Directory -Path ("build\candidate-"+[guid]::NewGuid().ToString('N'))
    Copy-Item dist/DxE.apk $temp.FullName
    & ./dist/Pack.exe --github app $Build $temp.FullName
    if ($LASTEXITCODE) {throw 'Package signature failed.'}
    Copy-Item "$temp\DxE.deck" dist/DxE.deck -Force
    & ./dist/Pack.exe --github dist/DxE.deck
    if ($LASTEXITCODE) {throw 'Invalid public package.'}
    & $nsis /V3 /INPUTCHARSET UTF8 "/DVERSION=$version" installer/DxE.nsi
    if ($LASTEXITCODE) {throw 'Installer compilation failed.'}
    $output=New-Item -ItemType Directory -Force "dist/releases/v$version"
    foreach ($asset in 'DxE-Setup.exe','DxE.apk','DxE.deck') {
        Copy-Item "dist/$asset" $output.FullName -Force
    }
    $hashes=foreach ($asset in 'DxE-Setup.exe','DxE.apk','DxE.deck') {
        $digest=(Get-FileHash -LiteralPath "$output/$asset").Hash.ToLowerInvariant()
        "$digest  $asset"
    }
    if ($ScenesDirectory) {
        $items=[regex]::Matches((Get-Content 'src/Scenes.cs' -Raw),'\{"([a-z]+-(?:mini|wide|pad)(?:24|60)?)","([0-9A-F]{64})"\}')
        if($items.Count -ne 36){throw 'Expected four scenes in three sizes and three frame rates.'}
        foreach($m in $items){
            $asset=$m.Groups[1].Value+'.mp4'
            $src=Get-Item -LiteralPath (Join-Path $ScenesDirectory $asset)
            if($src.Length -gt 32MB -or (Get-FileHash $src.FullName).Hash -ne $m.Groups[2].Value){throw "Unexpected media digest: $asset"}
            Copy-Item -LiteralPath $src.FullName -Destination $output.FullName -Force
            $hashes+=$m.Groups[2].Value.ToLowerInvariant()+"  $asset"
        }
    }
    $hashes | Set-Content "$output/SHA256SUMS.txt" -Encoding ascii
    Write-Output "Release v$version built in $output"
} finally { Pop-Location }
