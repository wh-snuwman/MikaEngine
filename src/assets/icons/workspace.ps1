# 24px grid, 2x output. Cell order matches chrome.mika.
Add-Type -AssemblyName System.Drawing
$sheet=[Drawing.Bitmap]::new(384,144)
$g=[Drawing.Graphics]::FromImage($sheet)
$g.SmoothingMode='AntiAlias'
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(244,244,250),2.05)
$pen.LineJoin='Round'
$pen.StartCap='Round'
$pen.EndCap='Round'
$i=0
function Draw-Glyph([string]$lines) {
    $g.ResetTransform()
    $g.TranslateTransform(($script:i%8)*48,[Math]::Floor($script:i/8)*48)
    $g.ScaleTransform(2,2)
    $accent = [Drawing.ColorTranslator]::FromHtml($palette[$script:i])
    $brush = [Drawing.SolidBrush]::new($accent)
    foreach ($path in $lines.Split('|')) {
        # + solid accent, ~ translucent surface, * accent stroke
        $mode = $path[0]
        $v = [single[]]$path.TrimStart([char[]]'+~*').Split(' ')
        $fill = $mode -in '+','~'
        $brush.Color = if ($mode -eq '~') { [Drawing.Color]::FromArgb(95,$accent) } else { $accent }
        $pen.Color = if ($mode -eq '*') { $accent } else { [Drawing.Color]::FromArgb(244,244,250) }
        if ($v.Length -eq 3) {
            $box = [Drawing.RectangleF]::new($v[0]-$v[2],$v[1]-$v[2],2*$v[2],2*$v[2])
            if ($fill) { $g.FillEllipse($brush,$box) } else { $g.DrawEllipse($pen,$box) }
        } else {
            $points = [Drawing.PointF[]]@(for ($j=0; $j -lt $v.Length; $j+=2) {
                [Drawing.PointF]::new($v[$j],$v[$j+1])
            })
            if ($fill) { $g.FillPolygon($brush,$points) } else { $g.DrawLines($pen,$points) }
        }
    }
    $brush.Dispose()
    $script:i++
}
$palette = @(
    '#FFD183','#9FAFFF','#68DFCA','#83CDFF','#D9ACFF','#B9ACFF','#95CCFF','#C3ACFF'
    '#72E6B0','#FF919F','#91CAFF','#91CAFF','#7CE6CE','#B8A7FF','#BDAAFF','#BDAAFF'
    '#BDAAFF','#95CAFF','#71E6B6','#FFC574','#C7BAFF','#C5A6FF','#95DCFF','#83D9FF'
)
Draw-Glyph '~3 19 3 5 10 5 13 8 21 8 21 19|3 19 3 5 10 5 13 8 21 8 21 11|+2 20 5 10 23 10 20 20'
Draw-Glyph '~3 8 12 3 21 8 12 13|+12 13 21 8 21 17 12 22|12 3 21 8 21 17 12 22 3 17 3 8 12 3|3 8 12 13 21 8|12 13 12 22'
Draw-Glyph '+3 18 9 10 14 15 17 12 21 17 21 20 3 20|+16 9 2|3 4 21 4 21 20 3 20 3 4'
Draw-Glyph '5 5 19 5 19 19 5 19 5 5|9 2 9 5|15 2 15 5|9 19 9 22|15 19 15 22|2 9 5 9|19 9 22 9|2 15 5 15|19 15 22 15|+9 9 15 9 15 15 9 15'
Draw-Glyph '+10 2 13 10 20 13 13 16 10 23 7 16 1 13 7 10|19 2 19 8|16 5 22 5'
Draw-Glyph '*12 12 7|12 12 3|*12 2 12 5|*12 19 12 22|*2 12 5 12|*19 12 22 12|*5 5 7 7|*17 17 19 19|*5 19 7 17|*17 7 19 5'
Draw-Glyph '~5 3 14 3 19 8 19 21 5 21|5 3 14 3 19 8 19 21 5 21 5 3|14 3 14 8 19 8|*9 13 15 13|*9 17 13 17'
Draw-Glyph '3 5 21 5|3 12 21 12|3 19 21 19|+8 5 3|+16 12 3|+8 19 3'
Draw-Glyph '+5 2 22 12 5 22'
Draw-Glyph '+5 4 19 4 20 5 20 19 19 20 5 20 4 19 4 5'
Draw-Glyph '*3 9 3 3 9 3|15 3 21 3 21 9|3 15 3 21 9 21|*15 21 21 21 21 15'
Draw-Glyph '*3 9 9 9 9 3|15 3 15 9 21 9|3 15 9 15 9 21|*15 21 15 15 21 15'
Draw-Glyph '3 6 9 12 3 18|*11 18 21 18'
Draw-Glyph '*12 4 12 20|4 12 12 4 20 12'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|+4 5 10 5 10 19 4 19'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|+4 13 20 13 20 19 4 19'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|+14 5 20 5 20 19 14 19'
Draw-Glyph '12 7 12 11|5 16 5 11 19 11 19 16|+12 5 3|+5 18 3|+19 18 3'
Draw-Glyph '~12 12 9|*12 12 9|8 12 11 15 17 9'
Draw-Glyph '~12 12 9|*12 12 9|12 7 12 13|12 16 12 17'
Draw-Glyph '3 6 21 6|*3 12 21 12|3 18 21 18'
Draw-Glyph '5 7 19 7 22 17 19 19 15 15 9 15 5 19 2 17 5 7|6 11 10 11|8 9 8 13|+16 11 2'
Draw-Glyph '5 12 19 12|*12 5 12 19'
Draw-Glyph '~3 5 21 5 21 17 3 17|3 5 21 5 21 17 3 17 3 5|12 17 12 20|8 20 16 20'
$sheet.Save((Join-Path $PSScriptRoot 'workspace.png'),[Drawing.Imaging.ImageFormat]::Png)
$pen.Dispose()
$g.Dispose()
$sheet.Dispose()
