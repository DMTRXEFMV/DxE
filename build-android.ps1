# Build with JDK 17 and Android SDK command-line tools. No Gradle or network step.
[CmdletBinding()]
param(
    [string]$Sdk = $env:ANDROID_HOME,
    [string]$JavaHome = $env:JAVA_HOME,
    [string]$Platform,
    [string]$BuildTools,
    [string]$SigningDirectory,
    [switch]$Unsigned
)
$ErrorActionPreference = 'Stop'
if (!$Platform) { $Platform = Join-Path $Sdk 'platforms\android-33' }
if (!$BuildTools) { $BuildTools = Join-Path $Sdk 'build-tools\33.0.2' }
$androidJar = (Resolve-Path (Join-Path $Platform 'android.jar')).Path
$bt = (Resolve-Path $BuildTools).Path
$jdk = (Resolve-Path (Join-Path $JavaHome 'bin')).Path
function Invoke-BuildTool([string]$exe) {
    & $exe @args
    if ($LASTEXITCODE) { throw "Build step failed: $exe" }
}
$src = Join-Path $PSScriptRoot 'android'
$dest = Join-Path $PSScriptRoot 'dist'
$stage = Join-Path $PSScriptRoot ('build\android-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $dest,"$stage\classes","$stage\dex" | Out-Null
if (!$Unsigned) {
    if ($SigningDirectory) {
        $keys = (Resolve-Path -LiteralPath $SigningDirectory).Path
        foreach ($item in 'panel.jks','store.pass') {
            if (!(Test-Path -LiteralPath (Join-Path $keys $item))) { throw "Missing $item in the specified signing directory." }
        }
    } else {
        $keys = Join-Path $env:LOCALAPPDATA 'DxE\AndroidDev'
        New-Item -ItemType Directory -Force $keys | Out-Null
        if (!(Test-Path "$keys\panel.jks")) {
            if (Test-Path "$keys\store.pass") { throw 'Incomplete AndroidDev signing directory.' }
            [Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)) | Set-Content "$keys\store.pass" -Encoding ascii -NoNewline
            Invoke-BuildTool "$jdk\keytool.exe" -genkeypair -alias dxe-dev '-storepass:file' "$keys\store.pass" -keystore "$keys\panel.jks" -keyalg RSA -keysize 3072 -validity 8000 -dname 'CN=DxE Development'
        }
    }
}
Push-Location $stage
try {
    Invoke-BuildTool "$jdk\javac.exe" -encoding UTF-8 --release 8 -classpath $androidJar -d classes "$src\Panel.java" "$src\Home.java" "$src\EnergyLog.java"
    Invoke-BuildTool "$jdk\jar.exe" cf code.jar -C classes .
    Invoke-BuildTool "$jdk\java.exe" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --min-api 26 --lib $androidJar --output dex code.jar
    Invoke-BuildTool "$bt\aapt.exe" package -f -M "$src\AndroidManifest.xml" -S "$src\res" -A "$src\assets" -I $androidJar -F raw.apk
    Invoke-BuildTool "$jdk\jar.exe" uf raw.apk -C dex classes.dex
    Invoke-BuildTool "$bt\zipalign.exe" -f 4 raw.apk aligned.apk
    if ($Unsigned) {
        Copy-Item aligned.apk "$dest\DxE-unsigned.apk"
    } else {
        $apk = "$dest\DxE.apk"
        Invoke-BuildTool "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" sign --v4-signing-enabled false --ks "$keys\panel.jks" --ks-pass "file:$keys\store.pass" --out $apk aligned.apk
        Invoke-BuildTool "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose $apk
    }
} finally { Pop-Location }
