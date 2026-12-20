# Renders assets/logo/*.svg to .ico files with sizes 16 to 256. Needs Google Chrome or Microsoft Edge.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$browser = "$env:ProgramFiles\Google\Chrome\Application\chrome.exe", "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe", "${env:ProgramFiles(x86)}\Microsoft\EdgeCore\*\msedge.exe" | Where-Object { Test-Path $_ } | Resolve-Path | Select-Object -First 1 -ExpandProperty Path
if (-not $browser) { throw 'Chrome or Edge was not found.' }
$work = Join-Path ([IO.Path]::GetTempPath()) ('tip-icons-' + [guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory $work)
Add-Type -AssemblyName System.Drawing
try {
    foreach ($name in 'tip', 'tip-alert') {
        $svg = [IO.File]::ReadAllText("$root\assets\logo\$name.svg") -replace 'width="64" height="64"', 'width="1024" height="1024"'
        [IO.File]::WriteAllText("$work\$name.html", "<style>*{margin:0}svg{display:block}</style>$svg")
        Start-Process $browser -Wait -WindowStyle Hidden -ArgumentList '--headless', '--disable-gpu', '--no-first-run', "--user-data-dir=`"$work\profile`"", '--default-background-color=00000000', '--window-size=1024,1024', "--screenshot=`"$work\$name.png`"", "`"file:///$work/$name.html`""
        $big = [Drawing.Image]::FromFile("$work\$name.png")
        $images = foreach ($size in 16, 24, 32, 48, 64, 128, 256) {
            $bmp = New-Object Drawing.Bitmap $size, $size
            $g = [Drawing.Graphics]::FromImage($bmp)
            $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
            $g.DrawImage($big, 0, 0, $size, $size)
            $s = New-Object IO.MemoryStream
            $bmp.Save($s, [Drawing.Imaging.ImageFormat]::Png)
            $g.Dispose(); $bmp.Dispose()
            [pscustomobject]@{ Size = $size; Bytes = $s.ToArray() }
        }
        $big.Dispose()
        $out = New-Object IO.MemoryStream
        $w = New-Object IO.BinaryWriter $out
        $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$images.Count)
        $offset = 6 + 16 * $images.Count
        foreach ($i in $images) {
            $w.Write([byte]($i.Size % 256)); $w.Write([byte]($i.Size % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
            $w.Write([uint32]$i.Bytes.Length); $w.Write([uint32]$offset); $offset += $i.Bytes.Length
        }
        foreach ($i in $images) { $w.Write([byte[]]$i.Bytes) }
        [IO.File]::WriteAllBytes("$root\src\Tip.App\Assets\$name.ico", $out.ToArray())
        "$name.ico $($out.Length) bytes"
    }
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
