param([string]$Ffmpeg='ffmpeg',[ValidateSet(24,30,60)][int]$Fps=30)
$ErrorActionPreference='Stop'
$ff=$Ffmpeg
$project=Split-Path (Split-Path $PSScriptRoot)
$d=Join-Path $project 'build/scenes'
$suffix=if($Fps -eq 30){''}else{"$Fps"}
$assets=Join-Path $d ('masters'+$suffix)
New-Item -ItemType Directory -Force "$d/posters"|Out-Null
New-Item -ItemType Directory -Force "$d/media"|Out-Null
$renders=@(@('neon',1,0.97),@('leo',4,0.87),@('relay',2,0.85),@('foundry',5,0.68))
$sha=@()
foreach($r in $renders){
 $stem,$id,$fx=$r
 $inputMp4="$assets/$stem.mp4"
 $an=[int](252*$fx)*2
 if($Fps -eq 30){
 & $ff -nostdin -v error -y -i $inputMp4 -frames:v 1 -vf 'scale=960:436:flags=lanczos' "$d/posters/scene$id.png"
 if($LASTEXITCODE){throw 'poster'}
 }
 foreach($tag in 'wide','mini','pad'){
  $size=@{wide='1600:720';mini='1280:800';pad='1920:1200'}[$tag]
  $crop=if($tag -eq 'wide'){'crop=1840:828:4:6'}else{"crop=1344:840:$($an):0"}
  $rate=@{wide='7200k';mini='4800k';pad='9600k'}[$tag]
  if($Fps -eq 60){$rate=@{wide='12500k';mini='9000k';pad='14200k'}[$tag]}
  if($Fps -eq 24){$rate=@{wide='5300k';mini='4100k';pad='6400k'}[$tag]}
  $tag=$tag+$suffix
  $file="$d/media/$stem-$tag.mp4"
  & $ff -nostdin -loglevel error -y -i $inputMp4 -vf "$crop,scale=$($size):flags=lanczos,setsar=1,format=yuv420p" -an -map_metadata -1 -vcodec libx264 -threads 5 -colorspace bt709 -color_trc bt709 -color_primaries bt709 -preset fast -crf 16 -g 60 -maxrate $rate -bufsize 10400k -movflags +faststart $file
  if($LASTEXITCODE -or (Get-Item $file).Length -gt 32MB){throw $file}
  $sha+='        {"'+$stem+'-'+$tag+'","'+(Get-FileHash $file).Hash+'"},'
  $sha|Set-Content "$d/hashes$suffix.txt";Write-Output "$stem $tag $((Get-Item $file).Length)"
 }
}
