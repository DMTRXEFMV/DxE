# Optional Forza Motorsport Dash receiver. Listen only on the local PC.
param([ValidateRange(1024,65535)][int]$Port=20777)
$ErrorActionPreference='Stop'
$folder=Join-Path $env:LOCALAPPDATA 'DxE'
[void][IO.Directory]::CreateDirectory($folder)
$file=Join-Path $folder 'telemetry.json'
$source=[Net.IPEndPoint]::new([Net.IPAddress]::Loopback,$Port)
$udp=[Net.Sockets.UdpClient]::new($source)
$clock=[Diagnostics.Stopwatch]::StartNew()
$last=-200
try {
    while ($true) {
        $data=$udp.Receive([ref]$source)
        if ($data.Length -notin 311,331 -or [BitConverter]::ToInt32($data,0) -ne 1 -or $clock.ElapsedMilliseconds-$last -lt 100) {continue}
        $last=$clock.ElapsedMilliseconds
        $samples=@(3,([BitConverter]::ToSingle($data,244)*3.6),$data[302],([BitConverter]::ToUInt16($data,300)+1),-999999,$data[307],([int][BitConverter]::ToSingle($data,16)),-999999,([BitConverter]::ToSingle($data,292)),([BitConverter]::ToSingle($data,284)),([BitConverter]::ToSingle($data,232)),([BitConverter]::ToSingle($data,240)))
        [IO.File]::WriteAllText("$file.forza.tmp",($samples|ConvertTo-Json -Compress))
        try { [IO.File]::Move("$file.forza.tmp",$file,$true) } catch [IO.IOException] {}
    }
} finally { $udp.Dispose() }
