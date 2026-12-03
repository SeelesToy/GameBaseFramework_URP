#requires -Version 7.0
param([string]$ProjectRoot = (Resolve-Path "$PSScriptRoot/../.."))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
if (-not ('LittleRedPixelPacking' -as [type])) {
Add-Type -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives -TypeDefinition @'
using System;
using System.Drawing;
public static class LittleRedPixelPacking {
    static readonly string[] Hex = {"200c20","4e1028","901934","bf3047","e66469","f5c5a9","cf8a7c","e7e4e5","aaa5ae","6b6577","4b2730","754630","a9744c","93661e","d4a733","ffe17a","fff5c4","6b7f96","b9c9db","edf0ed","4c2e4e","78556a","ce123d","ef5c7b"};
    static readonly Color[] Palette = Array.ConvertAll(Hex, h => Color.FromArgb(255, Convert.ToInt32(h.Substring(0,2),16),Convert.ToInt32(h.Substring(2,2),16),Convert.ToInt32(h.Substring(4,2),16)));
    public static Rectangle Bounds(Bitmap image, Rectangle cell) {
        int x0=cell.Right,y0=cell.Bottom,x1=cell.Left,y1=cell.Top;
        for(int y=cell.Top;y<cell.Bottom;y++)for(int x=cell.Left;x<cell.Right;x++)if(image.GetPixel(x,y).A>=128){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
        if(x1<x0||y1<y0)throw new Exception("Empty sprite cell");
        return Rectangle.FromLTRB(x0,y0,x1+1,y1+1);
    }
    public static Bitmap Native(Bitmap image, Rectangle source, int width, int height) {
        var result=new Bitmap(width,height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
            int sx=source.X+Math.Min(source.Width-1,(int)((x+0.5)*source.Width/width));
            int sy=source.Y+Math.Min(source.Height-1,(int)((y+0.5)*source.Height/height));
            Color c=image.GetPixel(sx,sy); if(c.A<128)continue;
            int best=0; double distance=double.MaxValue;
            for(int i=0;i<Palette.Length;i++) { Color p=Palette[i]; double d=2*Math.Pow(c.R-p.R,2)+3*Math.Pow(c.G-p.G,2)+Math.Pow(c.B-p.B,2);if(d<distance){distance=d;best=i;} }
            result.SetPixel(x,y,Palette[best]);
        }
        return result;
    }
    public static void Paste(Bitmap atlas, Bitmap part, int x, int y) {
        for(int sy=0;sy<part.Height;sy++)for(int sx=0;sx<part.Width;sx++)atlas.SetPixel(x+sx,y+sy,part.GetPixel(sx,sy));
    }
}
'@
}
$assetDir=Join-Path $ProjectRoot 'Client/Assets/GameMain/Res/Character/LittleRedHood'
$imagesDir=Join-Path $PSScriptRoot 'Images'
[IO.Directory]::CreateDirectory($imagesDir)|Out-Null
$pages=@(
    @{source='body.png';file='LittleRedHood.png';cols=4;rows=4;names=@('head','torso','cape','skirt','upperarm_back','forearm_back','upperarm_front','forearm_front','thigh_back','shin_back','thigh_front','shin_front','hand_back','hand_front','weapon','potion');sizes=@(@(28,24),@(14,11),@(16,18),@(16,7),@(4,5),@(3,4),@(4,5),@(3,4),@(4,5),@(6,7),@(4,5),@(6,7),@(4,4),@(4,4),@(6,20),@(3,5))},
    @{source='effects.png';file='LittleRedHoodFX.png';cols=2;rows=2;names=@('fx_slash','fx_burst','fx_ring','fx_spark');sizes=@(@(28,28),@(24,24),@(28,10),@(8,8))},
    @{source='faces.png';file='LittleRedHoodFaces.png';cols=4;rows=2;alignHeads=6;names=@('head_neutral','head_blink','head_attack','head_hurt','head_drink','head_tired','neck','collar_front');sizes=@(@(28,24),@(28,24),@(28,24),@(28,24),@(28,24),@(28,24),@(3,3),@(8,3))}
)
$result=@()
foreach($page in $pages){
    $raw=[Drawing.Bitmap]::FromFile((Join-Path "$PSScriptRoot/PixelSource" $page.source))
    $bounds=@();$cells=@()
    for($i=0;$i -lt $page.names.Count;$i++){
        $col=$i%$page.cols;$row=[math]::Floor($i/$page.cols)
        $left=[int][math]::Floor($col*$raw.Width/$page.cols);$right=[int][math]::Floor(($col+1)*$raw.Width/$page.cols)
        $top=[int][math]::Floor($row*$raw.Height/$page.rows);$bottom=[int][math]::Floor(($row+1)*$raw.Height/$page.rows)
        if($page.source -eq 'body.png' -and $i -eq 0){$right+=40;$bottom+=25}
        $cell=[Drawing.Rectangle]::FromLTRB($left,$top,$right,$bottom);$cells+=$cell
        $bounds+=[LittleRedPixelPacking]::Bounds($raw,$cell)
    }
    if($page.alignHeads){
        $left=100000;$top=100000;$right=0;$bottom=0
        for($i=0;$i -lt $page.alignHeads;$i++){$b=$bounds[$i];$c=$cells[$i];$left=[math]::Min($left,$b.Left-$c.Left);$top=[math]::Min($top,$b.Top-$c.Top);$right=[math]::Max($right,$b.Right-$c.Left);$bottom=[math]::Max($bottom,$b.Bottom-$c.Top)}
        for($i=0;$i -lt $page.alignHeads;$i++){$c=$cells[$i];$bounds[$i]=[Drawing.Rectangle]::new($c.Left+$left,$c.Top+$top,$right-$left,$bottom-$top)}
    }
    $atlas=[Drawing.Bitmap]::new($page.cols*32,$page.rows*32,[Drawing.Imaging.PixelFormat]::Format32bppArgb);$regions=@()
    for($i=0;$i -lt $page.names.Count;$i++){
        $w=$page.sizes[$i][0];$h=$page.sizes[$i][1]
        $part=[LittleRedPixelPacking]::Native($raw,$bounds[$i],$w,$h)
        $x=($i%$page.cols)*32+[int][math]::Floor((32-$w)/2);$y=[int][math]::Floor($i/$page.cols)*32+[int][math]::Floor((32-$h)/2)
        [LittleRedPixelPacking]::Paste($atlas,$part,$x,$y)
        $part.Save((Join-Path $imagesDir ($page.names[$i]+'.png')),[Drawing.Imaging.ImageFormat]::Png)
        $regions+=@{name=$page.names[$i];page=$page.file;x=$x;y=$y;width=$w;height=$h};$part.Dispose()
    }
    $atlas.Save((Join-Path $assetDir $page.file),[Drawing.Imaging.ImageFormat]::Png)
    $result+=@{file=$page.file;width=$atlas.Width;height=$atlas.Height;regions=$regions}
    $atlas.Dispose();$raw.Dispose()
}
$result|ConvertTo-Json -Depth 8|Set-Content -LiteralPath "$PSScriptRoot/regions.json" -Encoding utf8
Write-Output 'Packed 28 native pixel sprites, shared 24-color palette, binary alpha; atlas pages 128x128 / 64x64 / 128x64.'
