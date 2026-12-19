# Draws the WipeLock icon (padlock with a wipe shine) and writes WipeLock.ico + a preview PNG.
Add-Type -AssemblyName System.Drawing
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Draw-Icon([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 256.0

    # Background tile: deep blue-black with a soft gradient
    $bg = New-RoundRect (8*$s) (8*$s) (240*$s) (240*$s) (52*$s)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush `
        (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $size, $size), `
        ([System.Drawing.Color]::FromArgb(255, 32, 44, 70)), ([System.Drawing.Color]::FromArgb(255, 12, 16, 28))
    $g.FillPath($bgBrush, $bg)

    # Shackle
    $teal = [System.Drawing.Color]::FromArgb(255, 94, 214, 200)
    $pen = New-Object System.Drawing.Pen $teal, ([Math]::Max(2, 22*$s))
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawArc($pen, 82*$s, 46*$s, 92*$s, 96*$s, 180, 180)
    $g.DrawLine($pen, 82*$s, 94*$s, 82*$s, 120*$s)
    $g.DrawLine($pen, 174*$s, 94*$s, 174*$s, 120*$s)

    # Body
    $body = New-RoundRect (56*$s) (112*$s) (144*$s) (108*$s) (22*$s)
    $bodyBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush `
        (New-Object System.Drawing.PointF 0, (112*$s)), (New-Object System.Drawing.PointF 0, (220*$s)), `
        ([System.Drawing.Color]::FromArgb(255, 120, 232, 216)), ([System.Drawing.Color]::FromArgb(255, 54, 170, 160))
    $g.FillPath($bodyBrush, $body)

    # Wipe shine: a bright diagonal streak across the body, clipped to it
    $g.SetClip($body)
    $shine = New-Object System.Drawing.Drawing2D.GraphicsPath
    $shine.AddPolygon(@(
        (New-Object System.Drawing.PointF (92*$s), (112*$s)),
        (New-Object System.Drawing.PointF (124*$s), (112*$s)),
        (New-Object System.Drawing.PointF (84*$s), (220*$s)),
        (New-Object System.Drawing.PointF (52*$s), (220*$s))))
    $shine.AddPolygon(@(
        (New-Object System.Drawing.PointF (136*$s), (112*$s)),
        (New-Object System.Drawing.PointF (148*$s), (112*$s)),
        (New-Object System.Drawing.PointF (108*$s), (220*$s)),
        (New-Object System.Drawing.PointF (96*$s), (220*$s))))
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(110, 255, 255, 255))), $shine)
    $g.ResetClip()

    # Keyhole
    $dark = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 18, 28, 44))
    $g.FillEllipse($dark, 114*$s, 140*$s, 28*$s, 28*$s)
    $g.FillRectangle($dark, 122*$s, 158*$s, 12*$s, 34*$s)

    # Sparkle (four-point star) top right, for "clean"
    if ($size -ge 24) {
        $cx = 204*$s; $cy = 60*$s; $r1 = 26*$s; $r2 = 7*$s
        $pts = @()
        for ($i = 0; $i -lt 8; $i++) {
            $a = [Math]::PI / 4 * $i - [Math]::PI / 2
            $r = if ($i % 2 -eq 0) { $r1 } else { $r2 }
            $pts += New-Object System.Drawing.PointF ($cx + $r * [Math]::Cos($a)), ($cy + $r * [Math]::Sin($a))
        }
        $g.FillPolygon((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)), $pts)
    }

    $g.Dispose()
    return $bmp
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($sz in $sizes) {
    $bmp = Draw-Icon $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    if ($sz -eq 256) { $bmp.Save((Join-Path $dir 'icon-preview.png'), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
}

# ICO file with PNG-compressed entries
$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $sz = $sizes[$i]; $b = if ($sz -ge 256) { 0 } else { $sz }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
[System.IO.File]::WriteAllBytes((Join-Path $dir 'WipeLock.ico'), $out.ToArray())
"wrote WipeLock.ico"
