# PowerShell 7. Self-contained HTML previews using only sample data and bundled artwork.
param([string]$ScenesDirectory)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $panel = Get-Content app/panel.html -Raw
    $mock = Get-Content tools/demo.js -Raw
    $dest = New-Item -ItemType Directory -Force build/preview
    $init = 'setInterval(tick,1050);tick();'
    $start = "token=location.hash.slice(1)||sessionStorage.session||'';"
    $session = "sessionStorage.session=token;history.replaceState(null,'','/');"
    foreach ($marker in $init, $start, $session, '/*FONTS*/') {
        if (!$panel.Contains($marker)) { throw "Preview fixture is out of sync. Marker missing $marker" }
    }
    $fonts = foreach ($font in Get-ChildItem 'android/assets/*.ttf') {
        $data = [Convert]::ToBase64String([IO.File]::ReadAllBytes($font.FullName))
        "@font-face{font-weight:500;font-family:$($font.BaseName);src:url(data:font/ttf;base64,$data) format('truetype');}"
    }
    $icons = foreach ($name in 'codex','vscode','chrome','files','github','telegram','notion','figma','youtube') {
        $file = Get-Item "src/assets/$name.png"
        'data:image/png;base64,' + [Convert]::ToBase64String([IO.File]::ReadAllBytes($file.FullName))
    }
    $panel = $panel.Replace('/*FONTS*/', ($fonts -join [Environment]::NewLine)).Replace($start, "token='';").Replace($session,'')
    $panel = $panel.Replace('<head>', '<head><meta http-equiv="Content-Security-Policy" content="connect-src ''none''; img-src data:; font-src data:; media-src ''none''">')
    $mock = $mock.Replace('DEMO_ICONS', (ConvertTo-Json -InputObject $icons -Compress))
    $posters=@{}
    foreach($n in 1,2,4,5){
        $posters["$n"]='data:image/png;base64,'+[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path "src/assets/scene$n.png")))
    }
    $motion='false'
    if($ScenesDirectory){
        foreach($slug in 'neon','leo','relay','foundry'){
            foreach($size in 'wide','pad','mini'){Copy-Item -LiteralPath (Join-Path $ScenesDirectory "$slug-$size.mp4") -Destination $dest.FullName -Force}
        }
        $panel=$panel.Replace("media-src 'none'","media-src 'self' file: blob:").Replace("img-src data:","img-src data: blob: file:")
        foreach($sample in 'studio.png','demo.mp4','demo.png','sample1.jpg','sample2.jpg','sample3.jpg','sample4.jpg','sample5.jpg','sample6.jpg'){
            Copy-Item -LiteralPath (Join-Path $ScenesDirectory $sample) -Destination $dest.FullName -Force
        }
        $motion='true'
    }
    $art=ConvertTo-Json -InputObject $posters -Compress
    foreach ($page in 'deck','ai','game','art','analytics','tracker','focus','panel','spaces','health') {
        $play=if($page -eq 'art'){$motion}else{'false'}
        $demo=$mock.Replace('DEMO_ART',$art).Replace('DEMO_MOTION',$play)
        $p = $panel.Replace($init, $demo.Replace('DEMO_PAGE',$page) + [Environment]::NewLine + $init)
        $p | Set-Content (Join-Path $dest "$page.html") -Encoding utf8NoBOM
    }
    if($ScenesDirectory){
        $content=[Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $dest 'art.html')))
        (Get-Content tools/showcase.html -Raw).Replace('PANEL_CONTENT',$content) | Set-Content (Join-Path $dest 'showcase.html') -Encoding utf8NoBOM
    }
    Write-Output $dest.FullName
} finally { Pop-Location }
