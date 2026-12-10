param(
    [Parameter(Mandatory)][string]$Source,
    [string]$Output = (Join-Path $PSScriptRoot '../neko-assets/amber/neko_walk.png')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$raw = [System.Drawing.Bitmap]::new((Resolve-Path -LiteralPath $Source).Path)
$sheet = [System.Drawing.Bitmap]::new(2048, 247, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$graphics = [System.Drawing.Graphics]::FromImage($sheet)
try {
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $boxes = foreach ($index in 0..7) {
        $col = $index % 4
        $row = [Math]::Floor($index / 4)
        $x0 = [int][Math]::Floor($col * $raw.Width / 4)
        $x1 = [int][Math]::Floor(($col + 1) * $raw.Width / 4)
        $y0 = [int][Math]::Floor($row * $raw.Height / 2)
        $y1 = [int][Math]::Floor(($row + 1) * $raw.Height / 2)
        $left = $x1; $right = -1; $top = $y1; $bottom = -1
        for ($y = $y0; $y -lt $y1; $y++) {
            for ($x = $x0; $x -lt $x1; $x++) {
                if ($raw.GetPixel($x, $y).A -le 16) { continue }
                $left = [Math]::Min($left, $x); $right = [Math]::Max($right, $x)
                $top = [Math]::Min($top, $y); $bottom = [Math]::Max($bottom, $y)
            }
        }
        if ($right -lt 0 -or $left -le $x0 -or $right -ge $x1 - 1 -or $top -le $y0 -or $bottom -ge $y1 - 1) {
            throw "Frame $index is empty or reaches its cell boundary."
        }
        [System.Drawing.RectangleF]::new($left - 1, $top - 1, $right - $left + 3, $bottom - $top + 3)
    }
    $maxWidth = ($boxes | Measure-Object Width -Maximum).Maximum
    $maxHeight = ($boxes | Measure-Object Height -Maximum).Maximum
    $scale = [Math]::Min(238 / $maxWidth, 178 / $maxHeight)
    foreach ($index in 0..7) {
        $box = $boxes[$index]
        $width = $box.Width * $scale; $height = $box.Height * $scale
        $dest = [System.Drawing.RectangleF]::new($index * 256 + (256 - $width) / 2, 241 - $height, $width, $height)
        $graphics.DrawImage($raw, $dest, $box, [System.Drawing.GraphicsUnit]::Pixel)
    }
    $sheet.Save($Output, [System.Drawing.Imaging.ImageFormat]::Png)
}
finally { $graphics.Dispose(); $sheet.Dispose(); $raw.Dispose() }
