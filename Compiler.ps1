<#
  Compiler.ps1 : compile Mr Duss et son module de miniatures avec le compilateur C#
  fourni par Windows (.NET Framework 4.x) — aucun outil à installer.
  Sortie : .\bin\MrDuss.exe, .\bin\MrDuss.Miniatures.dll, .\bin\MrDuss.ico
#>
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src  = Join-Path $root 'src'
$bin  = Join-Path $root 'bin'
$fw   = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc  = Join-Path $fw 'csc.exe'
if (-not (Test-Path $csc)) { throw "Compilateur C# introuvable : $csc" }
New-Item -ItemType Directory -Force -Path $bin | Out-Null

# ---------------------------------------------------------------- icône (cube isométrique)
Add-Type -AssemblyName System.Drawing
function New-CubePng([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap($s, $s, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([System.Drawing.Color]::Transparent)
    $c = $s / 2.0; $r = $s * 0.44; $h = $r * 0.5
    $top   = [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF($c, ($c - $r))), (New-Object System.Drawing.PointF(($c + $r * 0.87), ($c - $h))), (New-Object System.Drawing.PointF($c, $c)), (New-Object System.Drawing.PointF(($c - $r * 0.87), ($c - $h))))
    $left  = [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF(($c - $r * 0.87), ($c - $h))), (New-Object System.Drawing.PointF($c, $c)), (New-Object System.Drawing.PointF($c, ($c + $r))), (New-Object System.Drawing.PointF(($c - $r * 0.87), ($c + $h))))
    $right = [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF($c, $c)), (New-Object System.Drawing.PointF(($c + $r * 0.87), ($c - $h))), (New-Object System.Drawing.PointF(($c + $r * 0.87), ($c + $h))), (New-Object System.Drawing.PointF($c, ($c + $r))))
    $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 120, 200, 255))), $top)
    $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 30, 111, 178))), $left)
    $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 18, 70, 120))), $right)
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 235, 245, 255), [Math]::Max(1, $s / 48))
    $g.DrawPolygon($pen, $top); $g.DrawPolygon($pen, $left); $g.DrawPolygon($pen, $right)
    $g.Dispose()
    $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    return ,$ms.ToArray()
}
$sizes = 16, 24, 32, 48, 64, 256
$pngs = foreach ($s in $sizes) { ,(New-CubePng $s) }
$ico = New-Object IO.MemoryStream; $bw = New-Object IO.BinaryWriter($ico)
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $bw.Write([byte]($s % 256)); $bw.Write([byte]($s % 256)); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$d.Length); $bw.Write([uint32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $bw.Write($d) }
$bw.Flush()
$icoPath = Join-Path $bin 'MrDuss.ico'
[IO.File]::WriteAllBytes($icoPath, $ico.ToArray())

# ---------------------------------------------------------------- compilation
$common = @('/nologo', '/optimize+', '/platform:anycpu', '/warn:3',
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Drawing.dll',
    "/r:$fw\System.IO.Compression.dll", "/r:$fw\System.IO.Compression.FileSystem.dll")

Write-Host 'Compilation de MrDuss.Miniatures.dll...'
& $csc @common '/target:library' "/out:$bin\MrDuss.Miniatures.dll" "$src\MeshModel.cs" "$src\SoftRenderer.cs" "$src\ThumbnailProvider.cs"
if ($LASTEXITCODE -ne 0) { throw 'Échec de compilation (MrDuss.Miniatures.dll)' }

Write-Host 'Compilation de MrDuss.exe...'
$logoRes = @(); if (Test-Path "$src\logo-mrduss.png") { $logoRes = @("/resource:$src\logo-mrduss.png,MrDuss.logo.png") }
& $csc @common '/target:winexe' "/out:$bin\MrDuss.exe" "/win32icon:$icoPath" @logoRes `
    "/r:$fw\WPF\PresentationCore.dll" "/r:$fw\WPF\PresentationFramework.dll" "/r:$fw\WPF\WindowsBase.dll" "/r:$fw\System.Xaml.dll" `
    "/r:$fw\System.Web.Extensions.dll" "/r:System.Windows.Forms.dll" "/r:Microsoft.VisualBasic.dll" `
    "$src\MeshModel.cs" "$src\SoftRenderer.cs" "$src\Segmenter.cs" "$src\PhotoProjection.cs" "$src\Decal.cs" "$src\Plate.cs" "$src\Icons.cs" "$src\PlateWindow.cs" "$src\MeshCut.cs" "$src\CutWindow.cs" "$src\SvgImage.cs" "$src\BodyParts.cs" "$src\ColorAdvisor.cs" "$src\WebImages.cs" "$src\ColorExport.cs" "$src\ColorStl.cs" "$src\ColorTest.cs" "$src\Machines.cs" "$src\FsRange.cs" "$src\FsRangeWindow.cs" "$src\ImageRetouch.cs" "$src\Slicers.cs" "$src\Estimate.cs" "$src\PrinterPresets.cs" "$src\KeyDialog.cs" "$src\SpoolDialog.cs" "$src\StockWindow.cs" "$src\OtherMachines.cs" "$src\Lang.cs" "$src\ViewerApp.cs"
if ($LASTEXITCODE -ne 0) { throw 'Échec de compilation (MrDuss.exe)' }

Write-Host "OK -> $bin"
