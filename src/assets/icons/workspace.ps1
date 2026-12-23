# 24px grid, 2x output. Cell order matches chrome.mika.
Add-Type -AssemblyName System.Drawing
$sheet=[Drawing.Bitmap]::new(384,144)
$g=[Drawing.Graphics]::FromImage($sheet)
$g.SmoothingMode='AntiAlias'
$pen=[Drawing.Pen]::new([Drawing.Color]::FromArgb(244,244,250),1.65)
$pen.LineJoin='Round'
$pen.StartCap='Round'
$pen.EndCap='Round'
$i=0
function Draw-Glyph([string]$lines) {
    $g.ResetTransform()
    $g.TranslateTransform(($script:i%8)*48,[Math]::Floor($script:i/8)*48)
    $g.ScaleTransform(2,2)
    foreach($path in $lines.Split('|')){
        $v=[single[]]$path.Split(' ')
        if($v.Length -eq 3){$g.DrawEllipse($pen,$v[0]-$v[2],$v[1]-$v[2],2*$v[2],2*$v[2])}
        else {for($j=2;$j -lt $v.Length;$j+=2){$g.DrawLine($pen,$v[$j-2],$v[$j-1],$v[$j],$v[$j+1])}}
    }
    $script:i++
}
Draw-Glyph '3 19 3 5 10 5 12 8 21 8 21 19 3 19'
Draw-Glyph '12 3 21 8 21 17 12 22 3 17 3 8 12 3|3 8 12 13 21 8|12 13 12 22'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|3 17 9 11 14 16 17 13 21 17|16 9 2'
Draw-Glyph '5 6 19 6 19 18 5 18 5 6|8 3 8 6|16 3 16 6|8 18 8 21|16 18 16 21|2 10 5 10|19 10 22 10|2 14 5 14|19 14 22 14|12 10 12 14'
Draw-Glyph '10 3 12 10 19 12 12 14 10 21 8 14 2 12 8 10 10 3|19 2 19 8|16 5 22 5'
Draw-Glyph '12 12 7|12 12 3|12 2 12 5|12 19 12 22|2 12 5 12|19 12 22 12|5 5 7 7|17 17 19 19|5 19 7 17|17 7 19 5'
Draw-Glyph '5 3 14 3 19 8 19 21 5 21 5 3|14 3 14 8 19 8|9 13 15 13|9 17 14 17'
Draw-Glyph '3 6 8 6|12 6 21 6|10 6 2|3 12 14 12|18 12 21 12|16 12 2|3 18 6 18|10 18 21 18|8 18 2'
Draw-Glyph '7 4 20 12 7 20 7 4'
Draw-Glyph '5 5 19 5 19 19 5 19 5 5'
Draw-Glyph '3 9 3 3 9 3|15 3 21 3 21 9|3 15 3 21 9 21|15 21 21 21 21 15'
Draw-Glyph '3 9 9 9 9 3|15 3 15 9 21 9|3 15 9 15 9 21|15 21 15 15 21 15'
Draw-Glyph '3 6 9 12 3 18|11 18 21 18'
Draw-Glyph '12 4 12 20|4 12 12 4 20 12'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|9 4 9 20'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|3 14 21 14'
Draw-Glyph '3 4 21 4 21 20 3 20 3 4|15 4 15 20'
Draw-Glyph '12 5 2|5 18 2|19 18 2|12 7 12 11|5 16 5 11 19 11 19 16'
Draw-Glyph '12 12 9|8 12 11 15 17 9'
Draw-Glyph '12 12 9|12 7 12 13|12 16 12 17'
Draw-Glyph '3 6 21 6|3 12 21 12|3 18 21 18'
Draw-Glyph '5 7 19 7 22 17 19 19 15 15 9 15 5 19 2 17 5 7|6 11 10 11|8 9 8 13|16 11 1'
Draw-Glyph '5 12 19 12|12 5 12 19'
Draw-Glyph '3 5 21 5 21 17 3 17 3 5|12 17 12 20|8 20 16 20'
$sheet.Save((Join-Path $PSScriptRoot 'workspace.png'),[Drawing.Imaging.ImageFormat]::Png)
$pen.Dispose()
$g.Dispose()
$sheet.Dispose()
