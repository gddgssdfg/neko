param([Parameter(Mandatory)][string]$SleepSource)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$skin = (Resolve-Path (Join-Path $PSScriptRoot '../neko-assets/cat_pixel')).Path
$raw = [System.Drawing.Bitmap]::new((Resolve-Path -LiteralPath $SleepSource).Path)
$idle = [System.Drawing.Bitmap]::new((Join-Path $skin 'neko_idle.png'))
$idleSheet = [System.Drawing.Bitmap]::new(256, 64)
$sleepSheet = [System.Drawing.Bitmap]::new(256, 64)
try {
    # Resample only the chest rows. Face, eye registration and planted paws keep their original pixels.
    $amplitudes = @(0, 1, 2, 1)
    foreach ($frame in 0..3) {
        foreach ($y in 0..63) {
            $weight = [Math]::Max(0, 1 - [Math]::Abs($y - 39) / 9.0)
            $sourceY = $y - [int][Math]::Round($weight * $amplitudes[$frame])
            foreach ($x in 0..63) {
                $idleSheet.SetPixel($frame * 64 + $x, $y, $idle.GetPixel($x, $sourceY))
            }
        }
    }
    $bounds = foreach ($frame in 0..3) {
        $start = [int][Math]::Floor($frame * $raw.Width / 4)
        $end = [int][Math]::Floor(($frame + 1) * $raw.Width / 4)
        $left = $end; $right = -1; $top = $raw.Height; $bottom = -1
        for ($x = $start; $x -lt $end; $x++) {
            for ($y = 0; $y -lt $raw.Height; $y++) {
                if ($raw.GetPixel($x, $y).A -lt 128) { continue }
                $left = [Math]::Min($left, $x); $right = [Math]::Max($right, $x)
                $top = [Math]::Min($top, $y); $bottom = [Math]::Max($bottom, $y)
            }
        }
        if ($right -lt $left -or $left -eq $start -or $right -eq $end - 1) { throw "Invalid sleep cell $frame" }
        [Drawing.Rectangle]::new($left, $top, $right - $left + 1, $bottom - $top + 1)
    }
    $scale = 48 / ($bounds | Measure-Object Width -Maximum).Maximum
    foreach ($frame in 0..3) {
        $box = $bounds[$frame]
        $width = [int][Math]::Round($box.Width * $scale)
        $height = [int][Math]::Round($box.Height * $scale)
        $left = [int][Math]::Floor((64 - $width) / 2) + 1
        for ($y = 0; $y -lt $height; $y++) {
            for ($x = 0; $x -lt $width; $x++) {
                $sourceX = $box.X + [int][Math]::Floor(($x + .5) * $box.Width / $width)
                $sourceY = $box.Y + [int][Math]::Floor(($y + .5) * $box.Height / $height)
                $color = $raw.GetPixel($sourceX, $sourceY)
                if ($color.A -ge 128) {
                    $sleepSheet.SetPixel($frame * 64 + $left + $x, 52 - $height + $y,
                        [Drawing.Color]::FromArgb(255, $color.R, $color.G, $color.B))
                }
            }
        }
    }
    $idle.Dispose()
    $idleSheet.Save((Join-Path $skin 'neko_idle.png'), [Drawing.Imaging.ImageFormat]::Png)
    $sleepSheet.Save((Join-Path $skin 'neko_sleep.png'), [Drawing.Imaging.ImageFormat]::Png)
}
finally { $raw.Dispose(); $idle.Dispose(); $idleSheet.Dispose(); $sleepSheet.Dispose() }
