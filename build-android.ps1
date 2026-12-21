# Build with JDK 17 and Android SDK command-line tools. Downloaded artifacts are pinned and cached.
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
$deps=Join-Path $PSScriptRoot 'build\hand-deps'
New-Item $deps -ItemType Directory -Force | Out-Null
function Get-VerifiedDependency($name,$url,$hash){
    $file=Join-Path $deps $name
    if (!(Test-Path $file) -or (Get-FileHash $file).Hash -ne $hash) {
        $tmp="$stage\$name.part"
        Invoke-WebRequest -Uri $url -OutFile $tmp -MaximumRetryCount 3
        if ((Get-FileHash $tmp).Hash -ne $hash) { throw "Checksum mismatch: $name" }
        Copy-Item $tmp $file -Force
    }
}
$maven='https://repo.maven.apache.org/maven2/org/tensorflow'
Get-VerifiedDependency 'blaze_face_short_range.tflite' 'https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite' 'B4578F35940BF5A1A655214A1CCE5CAB13EBA73C1297CD78E1A04C2380B0152F'
Get-VerifiedDependency 'lite.aar' "$maven/tensorflow-lite/2.14.0/tensorflow-lite-2.14.0.aar" '709DB81FBFBA461B1ED27E9C1E83817C2D7CC60469074EAA36C88FB8DBEA4886'
Get-VerifiedDependency 'api.aar' "$maven/tensorflow-lite-api/2.14.0/tensorflow-lite-api-2.14.0.aar" '1D1FFFFE9D15969882C856249A3018CCD2199319E195A63B7B58699FC8CB836F'
Get-VerifiedDependency 'hand_landmark_lite.tflite' 'https://storage.googleapis.com/mediapipe-assets/hand_landmark_lite.tflite' 'D7FDE8AC11F8CE03F8663775BFC323F4FC9F2A38062B4F4EFA142874EF5B2A48'
Get-VerifiedDependency 'palm_detection_lite.tflite' 'https://storage.googleapis.com/mediapipe-assets/palm_detection_lite.tflite' 'E9A4AADDF90DDA56A87235303CF00E4C2D3FB28725F68FD88772997DAC905C18'
Push-Location $stage
try {
    foreach ($n in 'api','lite'){
        [IO.Compression.ZipFile]::ExtractToDirectory("$deps\$n.aar","$stage\$n")
    }
    New-Item 'lib','assets' -ItemType Directory | Out-Null
    foreach($abi in 'armeabi-v7a','arm64-v8a','x86','x86_64'){ Copy-Item "lite\jni\$abi" "lib\$abi" -Recurse }
    Copy-Item "$deps\palm_detection_lite.tflite","$deps\hand_landmark_lite.tflite","$deps\blaze_face_short_range.tflite" assets
    Copy-Item lite\LICENSE assets\TFLITE-LICENSE.txt
    Copy-Item api\LICENSE assets\TFLITE-API-LICENSE.txt
    Invoke-BuildTool "$jdk\javac.exe" -encoding UTF-8 --release 8 -classpath "$androidJar;api\classes.jar;lite\classes.jar" -d classes "$src\Panel.java" "$src\Home.java" "$src\EnergyLog.java" "$src\HandCamera.java" "$src\HandPreview.java" "$src\HandModel.java" "$src\HandGate.java" "$src\HandSettings.java" "$src\HandWindow.java" "$src\AwayGate.java" "$src\Presence.java"
    Invoke-BuildTool "$jdk\javac.exe" -encoding UTF-8 --release 8 -classpath classes -d checks "$PSScriptRoot\tests\HandGateTest.java"
    Invoke-BuildTool "$jdk\java.exe" -cp "classes;checks" app.tactdeck.panel.HandGateTest
    Invoke-BuildTool "$jdk\jar.exe" cf code.jar -C classes .
    Invoke-BuildTool "$jdk\java.exe" -cp "$bt\lib\d8.jar" com.android.tools.r8.D8 --min-api 26 --lib $androidJar --output dex code.jar api\classes.jar lite\classes.jar
    Invoke-BuildTool "$bt\aapt.exe" package -f -M "$src\AndroidManifest.xml" -S "$src\res" -A "$src\assets" -I $androidJar -F raw.apk
    Invoke-BuildTool "$jdk\jar.exe" uf raw.apk -C dex classes.dex assets lib
    # Keep the device candidate and the release byte-identical across packaging runs.
    $archive=[IO.Compression.ZipFile]::Open((Resolve-Path raw.apk).Path,[IO.Compression.ZipArchiveMode]::Update)
    try { foreach($e in $archive.Entries) { $e.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero) } }
    finally { $archive.Dispose() }
    Invoke-BuildTool "$bt\zipalign.exe" -f 4 raw.apk aligned.apk
    if ($Unsigned) {
        Copy-Item aligned.apk "$dest\DxE-unsigned.apk"
    } else {
        $apk = "$dest\DxE.apk"
        Invoke-BuildTool "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" sign --v4-signing-enabled false --ks "$keys\panel.jks" --ks-pass "file:$keys\store.pass" --out $apk aligned.apk
        Invoke-BuildTool "$jdk\java.exe" -jar "$bt\lib\apksigner.jar" verify --verbose $apk
    }
} finally { Pop-Location }
