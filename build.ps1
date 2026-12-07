# Builds LogiLight.exe with the C# compiler built into Windows (.NET Framework 4.x). Nothing to install.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$ico = Join-Path $root 'src\app.ico'

if (-not (Test-Path $ico)) {
    # Draws the icon: an RGB ring, stored as a PNG inside a .ico container.
    Add-Type -AssemblyName System.Drawing
    $n = 256
    $bmp = New-Object System.Drawing.Bitmap $n, $n
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 24, 24, 27))), 8, 8, $n - 16, $n - 16)
    for ($a = 0; $a -lt 360; $a += 2) {
        $h = $a / 60.0; $x = 1 - [math]::Abs(($h % 2) - 1)
        $rgb = switch ([int][math]::Floor($h)) { 0 { 1, $x, 0 } 1 { $x, 1, 0 } 2 { 0, 1, $x } 3 { 0, $x, 1 } 4 { $x, 0, 1 } default { 1, 0, $x } }
        $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, [int](255 * $rgb[0]), [int](255 * $rgb[1]), [int](255 * $rgb[2]))), 34
        $g.DrawArc($pen, 48, 48, $n - 96, $n - 96, $a - 90, 3)
        $pen.Dispose()
    }
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $png = $ms.ToArray()
    $out = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter $out
    $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]1)                 # ICONDIR
    $w.Write([byte]0); $w.Write([byte]0); $w.Write([byte]0); $w.Write([byte]0)   # 256x256
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$png.Length); $w.Write([uint32]22)
    $w.Write($png); $w.Flush()
    [IO.File]::WriteAllBytes($ico, $out.ToArray())
}

New-Item -ItemType Directory -Force (Join-Path $root 'dist') | Out-Null
$cscArgs = @('-nologo', '-codepage:65001', '-optimize+', '-target:winexe', '-platform:anycpu', "-win32icon:$ico", "-win32manifest:$(Join-Path $root 'src\app.manifest')",
    "-resource:$(Join-Path $root 'src\catalog.tsv'),catalog.tsv",
    "-out:$(Join-Path $root 'dist\LogiLight.exe')", (Join-Path $root 'src\*.cs'))
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Get-Item (Join-Path $root 'dist\LogiLight.exe') | Select-Object Name, @{n = 'KB'; e = { [math]::Round($_.Length / 1KB) } }
