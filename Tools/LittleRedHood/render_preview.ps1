param([string]$ProjectRoot = (Resolve-Path "$PSScriptRoot/../.."))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$dir=Join-Path $ProjectRoot 'Client/Assets/GameMain/Res/Character/LittleRedHood'
$poses=Get-Content -Raw -LiteralPath "$PSScriptRoot/Validation/sampled-poses.json" | ConvertFrom-Json
$manifest=Get-Content -Raw -LiteralPath (Join-Path $dir 'AnimationManifest.json') | ConvertFrom-Json
$unitsPerPixel=if($manifest.pixelArt.spineUnitsPerPixel){[float]$manifest.pixelArt.spineUnitsPerPixel}else{8.0}
$regions=@{}; $textures=@{}
foreach($page in (Get-Content -Raw -LiteralPath "$PSScriptRoot/regions.json" | ConvertFrom-Json)) {
    $textures[$page.file]=[Drawing.Bitmap]::FromFile((Join-Path $dir $page.file))
    foreach($region in $page.regions){$regions[$region.name]=$region}
}
function Draw-PoseRaw($graphics,$pose,[float]$ox,[float]$oy,[float]$scale) {
    foreach($slot in $pose.slots){
        $r=$regions[$slot.path]; if(!$r){continue}
        $u=@($slot.uvs[0],$slot.uvs[2],$slot.uvs[4],$slot.uvs[6]);$v=@($slot.uvs[1],$slot.uvs[3],$slot.uvs[5],$slot.uvs[7])
        $minU=($u|Measure-Object -Minimum).Minimum;$maxU=($u|Measure-Object -Maximum).Maximum
        $minV=($v|Measure-Object -Minimum).Minimum;$maxV=($v|Measure-Object -Maximum).Maximum
        $points=[Drawing.PointF[]]::new(3)
        for($p=0;$p -lt 3;$p++){
            $wantedU=if($p -eq 1){$maxU}else{$minU};$wantedV=if($p -eq 2){$maxV}else{$minV}
            $best=0;$distance=[float]::MaxValue
            for($i=0;$i -lt 4;$i++){$d=[math]::Abs($u[$i]-$wantedU)+[math]::Abs($v[$i]-$wantedV);if($d -lt $distance){$best=$i;$distance=$d}}
            $points[$p]=[Drawing.PointF]::new($ox+$slot.vertices[$best*2]*$scale,$oy-$slot.vertices[$best*2+1]*$scale)
        }
        $attr=[Drawing.Imaging.ImageAttributes]::new();$matrix=[Drawing.Imaging.ColorMatrix]::new()
        $matrix.Matrix00=$slot.color[0];$matrix.Matrix11=$slot.color[1];$matrix.Matrix22=$slot.color[2];$matrix.Matrix33=$slot.color[3]
        $attr.SetColorMatrix($matrix)
        $graphics.DrawImage($textures[$r.page],$points,[Drawing.RectangleF]::new($r.x,$r.y,$r.width,$r.height),[Drawing.GraphicsUnit]::Pixel,$attr)
        $attr.Dispose()
    }
}
function Draw-PixelPose($graphics,$pose,[float]$ox,[float]$oy,[int]$zoom) {
    # One grid for the assembled rig, not separately enlarged/rotated body parts.
    $native=[Drawing.Bitmap]::new(128,128,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $ng=[Drawing.Graphics]::FromImage($native)
    $ng.Clear([Drawing.Color]::Transparent);$ng.SmoothingMode='None'
    $ng.InterpolationMode='NearestNeighbor';$ng.PixelOffsetMode='Half'
    Draw-PoseRaw $ng $pose 64 80 (1.0/$unitsPerPixel)
    $ng.Dispose()
    $saved=$graphics.Save();$graphics.InterpolationMode='NearestNeighbor';$graphics.PixelOffsetMode='Half';$graphics.SmoothingMode='None'
    $graphics.DrawImage($native,[Drawing.Rectangle]::new([int][math]::Round($ox-64*$zoom),[int][math]::Round($oy-80*$zoom),128*$zoom,128*$zoom),0,0,128,128,[Drawing.GraphicsUnit]::Pixel)
    $graphics.Restore($saved);$native.Dispose()
}
$times=@{idle=0.5;walk=0.2;attack_01=0.25;attack_02=0.25;attack_03=0.4;attack_combo=1.04;defend=0.24;defend_loop=0.4;dodge=0.22;skill_cast=0.82;knockdown=0.6;getup=0.55;knockback=0.43;pickup=0.57;use_item=0.64;down_loop=0.2}
$labels=@{idle='IDLE';walk='WALK';attack_01='01 / CUT';attack_02='02 / RETURN';attack_03='03 / FINISH';attack_combo='3-HIT COMBO';defend='GUARD';defend_loop='HOLD GUARD';dodge='EVADE';skill_cast='MOONLIGHT';knockdown='KNOCKDOWN';getup='RECOVER';knockback='LAUNCH';pickup='PICK UP';use_item='USE POTION';down_loop='DOWN / LOOP'}
$columns=if($poses.animations.Count -le 15){5}else{4};$cellWidth=1800/$columns
$sheetHeight=[int](125+[math]::Ceiling($poses.animations.Count/$columns)*445)
$bmp=[Drawing.Bitmap]::new(1800,$sheetHeight);$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode='None';$g.InterpolationMode='NearestNeighbor';$g.PixelOffsetMode='Half';$g.Clear([Drawing.ColorTranslator]::FromHtml('#11151e'))
$title=[Drawing.Font]::new('Segoe UI',27,[Drawing.FontStyle]::Bold);$font=[Drawing.Font]::new('Segoe UI',12,[Drawing.FontStyle]::Bold);$small=[Drawing.Font]::new('Segoe UI',10)
$white=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#eee6d6'));$muted=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#9a9dac'));$gold=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#d8b879'))
$g.DrawString('LITTLE RED HOOD  /  PIXEL SWORD SET',$title,$white,35,23)
$g.DrawString(('SPINE 4.3   /   '+$poses.animations.Count+' MOTIONS   /   NATIVE PIXEL GRID   /   6X NEAREST-NEIGHBOUR PREVIEW'),$small,$gold,38,76)
$index=0
foreach($anim in $poses.animations){
    $col=$index%$columns;$row=[math]::Floor($index/$columns);$x=$col*$cellWidth;$y=115+$row*445
    $panel=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#1b202b'));$g.FillRectangle($panel,$x+10,$y,$cellWidth-20,429);$panel.Dispose()
    $label=if($labels.ContainsKey($anim.name)){$labels[$anim.name]}else{$anim.name.ToUpperInvariant()}
    $g.DrawString($label,$font,$white,$x+27,$y+18)
    $g.DrawString($anim.name+'  /  '+([math]::Round($anim.duration,2))+' s',$small,$muted,$x+27,$y+42)
    $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#3b3c44'));$g.DrawLine($pen,$x+25,$y+390,$x+$cellWidth-25,$y+390);$pen.Dispose()
    $frame=$anim.frames | Sort-Object { [math]::Abs($_.time-$times[$anim.name]) } | Select-Object -First 1
    $saved=$g.Save();$g.SetClip([Drawing.Rectangle]::new($x+12,$y+65,$cellWidth-24,355))
    $poseOrigin=$x+[math]::Round($cellWidth*.45)
    if($anim.name -in @('knockdown','down_loop')) {
        # Sideways poses extend far from their standing root; centre the visible body.
        $xs=@();foreach($slot in $frame.slots){for($v=0;$v -lt $slot.vertices.Count;$v+=2){$xs+=$slot.vertices[$v]}}
        $lo=($xs|Measure-Object -Minimum).Minimum;$hi=($xs|Measure-Object -Maximum).Maximum
        $poseOrigin=$x+$cellWidth/2-($lo+$hi)*3/$unitsPerPixel
    }
    Draw-PixelPose $g $frame $poseOrigin ($y+389) 6
    $g.Restore($saved)
    $index++
}
$bmp.Save((Join-Path $dir 'AnimationOverview.png'),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$bmp.Dispose()
$hero=[Drawing.Bitmap]::new(640,640);$g=[Drawing.Graphics]::FromImage($hero);$g.Clear([Drawing.ColorTranslator]::FromHtml('#1b202b'));$g.InterpolationMode='NearestNeighbor';$g.PixelOffsetMode='Half'
$idle=$poses.animations|Where-Object name -eq idle
$g.DrawString('LITTLE RED HOOD / PIXEL',$font,$white,32,25)
$g.DrawString('8X PREVIEW    /    CRISP PIXELS',$small,$gold,32,50)
Draw-PixelPose $g $idle.frames[30] 280 520 8
$hero.Save((Join-Path $dir 'CharacterPreview.png'),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$hero.Dispose()
$review=[Drawing.Bitmap]::new(1440,980);$g=[Drawing.Graphics]::FromImage($review)
$g.Clear([Drawing.ColorTranslator]::FromHtml('#11151e'));$g.InterpolationMode='NearestNeighbor';$g.PixelOffsetMode='Half';$g.SmoothingMode='None'
$cn=[Drawing.Font]::new('Microsoft YaHei',20,[Drawing.FontStyle]::Bold)
$g.DrawString('像素表情与动作 · 12 倍近景',$cn,$white,28,24)
$cases=@(@{name='idle';t=.5;label='待机'},@{name='idle';t=1.4;label='眨眼'},@{name='attack_01';t=.25;label='攻击'},@{name='knockback';t=.26;label='受击'},@{name='getup';t=.45;label='起身'},@{name='use_item';t=.64;label='饮药'})
$headIndex=[array]::IndexOf($poses.boneNames,'head')
for($i=0;$i -lt $cases.Count;$i++) {
    $case=$cases[$i];$a=$poses.animations|Where-Object name -eq $case.name
    $frame=$a.frames|Sort-Object {[math]::Abs($_.time-$case.t)}|Select-Object -First 1
    $x=($i%3)*480;$y=82+[math]::Floor($i/3)*445
    $panel=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#1b202b'));$g.FillRectangle($panel,$x+10,$y,460,428);$panel.Dispose()
    $saved=$g.Save();$g.SetClip([Drawing.Rectangle]::new($x+12,$y+45,456,380))
    $hs=$frame.slots|Where-Object name -eq 'head'|Select-Object -First 1
    if($hs){$cx=($hs.vertices[0]+$hs.vertices[2]+$hs.vertices[4]+$hs.vertices[6])/4;$cy=($hs.vertices[1]+$hs.vertices[3]+$hs.vertices[5]+$hs.vertices[7])/4}
    else{$h=$frame.bones[$headIndex];$cx=$h[1]*72+$h[4];$cy=$h[3]*72+$h[5]}
    Draw-PixelPose $g $frame ($x+235-$cx*12/$unitsPerPixel) ($y+235+$cy*12/$unitsPerPixel) 12
    $g.Restore($saved);$g.DrawString($case.label,$cn,$white,$x+25,$y+9)
}
$review.Save((Join-Path $dir 'NeckExpressionReview.png'),[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$review.Dispose();$cn.Dispose()
$walk=$poses.animations|Where-Object name -eq 'walk'|Select-Object -First 1
if($walk) {
    $cycle=[Drawing.Bitmap]::new(1800,500);$g=[Drawing.Graphics]::FromImage($cycle)
    $g.Clear([Drawing.ColorTranslator]::FromHtml('#11151e'));$g.InterpolationMode='NearestNeighbor';$g.PixelOffsetMode='Half'
    $g.DrawString('WALK / ONE COMPLETE CYCLE',$title,$white,30,20)
    $g.DrawString('FOUR EVEN PHASES   /   SAME GROUND LINE   /   6X NATIVE PIXELS',$small,$gold,32,64)
    for($i=0;$i -lt 4;$i++) {
        $x=$i*450;$time=$walk.duration*$i/4
        $frame=$walk.frames|Sort-Object {[math]::Abs($_.time-$time)}|Select-Object -First 1
        $panel=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#1b202b'));$g.FillRectangle($panel,$x+10,85,430,395);$panel.Dispose()
        $g.DrawString(('{0:0}%  /  {1:0.000}s' -f ($i*25),$time),$font,$white,$x+27,104)
        $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#6a665a'));$g.DrawLine($pen,$x+25,441,$x+425,441);$pen.Dispose()
        $saved=$g.Save();$g.SetClip([Drawing.Rectangle]::new($x+12,140,426,335))
        Draw-PixelPose $g $frame ($x+195) 440 6
        $g.Restore($saved)
    }
    $walkPath=Join-Path $dir 'WalkCycle.png'
    $cycle.Save($walkPath,[Drawing.Imaging.ImageFormat]::Png);$g.Dispose();$cycle.Dispose()
    # Keep the new review asset importable even while the Unity window is unfocused.
    if(!(Test-Path -LiteralPath ($walkPath+'.meta')) -and (Test-Path -LiteralPath (Join-Path $dir 'CharacterPreview.png.meta'))) {
        $meta=Get-Content -Raw -LiteralPath (Join-Path $dir 'CharacterPreview.png.meta')
        $meta=[regex]::Replace($meta,'(?m)^guid: [a-fA-F0-9]+$',('guid: '+[guid]::NewGuid().ToString('N')))
        [IO.File]::WriteAllText(($walkPath+'.meta'),$meta)
    }
}
foreach($tex in $textures.Values){$tex.Dispose()};$title.Dispose();$font.Dispose();$small.Dispose();$white.Dispose();$muted.Dispose();$gold.Dispose()
Write-Output 'Rendered pixel-grid previews from sampled Spine runtime vertices at integer 6x / 8x / 12x zoom.'
