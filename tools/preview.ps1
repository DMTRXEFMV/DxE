# Local offline previews. Only the test fixture supplies data.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $panel = Get-Content app/panel.html -Raw
    $mock = Get-Content tools/demo.js -Raw
    $dest = New-Item -ItemType Directory -Force build/preview
    $insert = "change('deck');setInterval"
    if (!$panel.Contains($insert)) { throw 'Panel initialization changed. Update the preview fixture.' }
    foreach ($page in 'deck','ai','game','art') {
        $p = $panel.Replace("history.replaceState(null,'','/');", "")
        $p = $p.Replace($insert, $mock.Replace('DEMO_PAGE',$page) + $insert)
        $p | Set-Content (Join-Path $dest "$page.html") -Encoding utf8
    }
    Write-Output $dest.FullName
} finally { Pop-Location }
