Add-Type -AssemblyName System.Drawing
$dest = Join-Path $PSScriptRoot 'src\Chirp.ico'
$output = [IO.BinaryWriter]::new([IO.File]::Create($dest))
$output.Write([uint16]0)
$output.Write([uint16]1)
$sizes= @(32,48,64,128,256)
$output.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
$streams= [Collections.Generic.List[IO.MemoryStream]]::new()
foreach($size in $sizes){
    $bmp=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.ScaleTransform([single]($size/128),[single]($size/128))
    $teal=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#067565'))
    $gold=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#FF9E5B'))
    $g.FillEllipse($teal,6,8,108,108)
    $g.FillPolygon($teal,[Drawing.Point[]]@([Drawing.Point]::new(4,122),[Drawing.Point]::new(23,65),[Drawing.Point]::new(66,103)))
    $g.FillPolygon($gold,[Drawing.Point[]]@([Drawing.Point]::new(103,48),[Drawing.Point]::new(126,63),[Drawing.Point]::new(103,75)))
    $g.FillEllipse([Drawing.Brushes]::White,75,35,16,16)
    $pen=[Drawing.Pen]::new([Drawing.Color]::White,8)
    $pen.StartCap=$pen.EndCap=[Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($pen,31,56,31,72)
    $g.DrawLine($pen,46,45,46,85)
    $g.DrawLine($pen,61,59,61,70)
    $mem=[IO.MemoryStream]::new()
    $bmp.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
    $streams.Add($mem)
    $g.Dispose();$bmp.Dispose();$teal.Dispose();$gold.Dispose();$pen.Dispose()
    $output.Write([byte]($size%256));$output.Write([byte]($size%256));$output.Write([uint16]0)
    $output.Write([uint16]1);$output.Write([uint16]32)
    $output.Write([uint32]$mem.Length);$output.Write([uint32]$offset)
    $offset+=$mem.Length
}
foreach($stream in $streams){$output.Write($stream.ToArray());$stream.Dispose()}
$output.Close()
