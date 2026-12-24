$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
foreach($asset in "iconapp","icontran","iconlang"){
$svg=New-Object Xml.XmlDocument
$svg.XmlResolver=$null
$svg.Load("$PSScriptRoot\$asset.svg")
$sizes=16,20,24,32,40,48,64,128,256
$stream=[IO.MemoryStream]::new()
$w=[IO.BinaryWriter]::new($stream)
$w.Write([byte[]](0,0,1,0,$sizes.Count,0))
$offset=6+16*$sizes.Count
$images=@()
foreach($n in $sizes){
 $v=[Windows.Media.DrawingVisual]::new()
 $dc=$v.RenderOpen()
 $dc.PushTransform([Windows.Media.ScaleTransform]::new($n/400.0,$n/400.0))
 foreach($group in $svg.svg.g){
  $geo=[Windows.Media.Geometry]::Parse($group.path.d).Clone()
  if($asset -eq "iconlang"){$geo.FillRule=[Windows.Media.FillRule]::Nonzero}
  $geo.Transform=[Windows.Media.MatrixTransform]::new([Windows.Media.Matrix]::Parse($group.transform.Replace('matrix(','').TrimEnd(')')))
  $brush=[Windows.Media.Brushes]::White
  if($group.path.style -match 'rgb\((\d+),(\d+),(\d+)\)'){
   $brush=[Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromRgb($Matches[1],$Matches[2],$Matches[3]))
  }
  $dc.DrawGeometry($brush,$null,$geo)
 }
 $dc.Pop()
 $dc.Close()
 $bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new($n,$n,96,96,[Windows.Media.PixelFormats]::Pbgra32)
 $bmp.Render($v)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
 $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
 $ms=[IO.MemoryStream]::new()
 $enc.Save($ms)
  if($asset -ne "iconapp"){
  $file=if($asset -eq "iconlang"){"read.png"}else{"translate.png"}
  if($n -eq 128){[IO.File]::WriteAllBytes("$PSScriptRoot\$file",$ms.ToArray())}
  continue
 }
 $images+=,$ms.ToArray()
 $dim=$n%256
 $w.Write([byte[]]($dim,$dim,0,0,1,0,32,0))
 $w.Write([int]$ms.Length)
 $w.Write([int]$offset)
 $offset+=$ms.Length
}
foreach($img in $images){$w.Write([byte[]]$img)}
if($asset -eq "iconapp"){[IO.File]::WriteAllBytes("$PSScriptRoot\fox.ico",$stream.ToArray())}
$w.Dispose()

}

