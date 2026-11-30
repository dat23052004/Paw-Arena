Add-Type -AssemblyName System.Drawing

$outputDirectory = Join-Path $PSScriptRoot '..\..\Assets\Plugins\PawArenaUI\Sprites\Cards'
$outputDirectory = [System.IO.Path]::GetFullPath($outputDirectory)

$palettes = [ordered]@{
    'rarity_common.png'    = @('#5CB9FF', '#167EE4', '#0D59BF')
    'rarity_uncommon.png'  = @('#63EE80', '#13C95A', '#07933F')
    'rarity_rare.png'      = @('#58D9FF', '#18AFE3', '#087EC0')
    'rarity_epic.png'      = @('#C36CFF', '#9539E4', '#6823B9')
    'rarity_legendary.png' = @('#FFE24B', '#FFAA19', '#F07808')
    'rarity_mythic.png'    = @('#FF68B5', '#F52C7D', '#C90D56')
}

function New-RoundedPath {
    param(
        [System.Drawing.RectangleF]$Bounds,
        [float]$Radius
    )

    $diameter = $Radius * 2
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $path.AddArc($Bounds.X, $Bounds.Y, $diameter, $diameter, 180, 90)
    $path.AddArc($Bounds.Right - $diameter, $Bounds.Y, $diameter, $diameter, 270, 90)
    $path.AddArc($Bounds.Right - $diameter, $Bounds.Bottom - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($Bounds.X, $Bounds.Bottom - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

foreach ($entry in $palettes.GetEnumerator()) {
    $bitmap = [System.Drawing.Bitmap]::new(176, 210, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

    $outerBounds = [System.Drawing.RectangleF]::new(2, 2, 172, 206)
    $innerBounds = [System.Drawing.RectangleF]::new(7, 7, 162, 196)
    $outerPath = New-RoundedPath -Bounds $outerBounds -Radius 18
    $innerPath = New-RoundedPath -Bounds $innerBounds -Radius 14

    $outerBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(238, 5, 15, 34))
    $graphics.FillPath($outerBrush, $outerPath)

    $top = [System.Drawing.ColorTranslator]::FromHtml($entry.Value[0])
    $bottom = [System.Drawing.ColorTranslator]::FromHtml($entry.Value[2])
    $gradient = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        $innerBounds,
        $top,
        $bottom,
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
    $graphics.FillPath($gradient, $innerPath)

    $graphics.SetClip($innerPath)
    $stripeBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(42, 255, 255, 255))
    $stripe = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new(18, -8),
        [System.Drawing.PointF]::new(59, -8),
        [System.Drawing.PointF]::new(166, 218),
        [System.Drawing.PointF]::new(119, 218)
    )
    $graphics.FillPolygon($stripeBrush, $stripe)

    $shineBrush = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        [System.Drawing.RectangleF]::new(7, 7, 162, 70),
        [System.Drawing.Color]::FromArgb(62, 255, 255, 255),
        [System.Drawing.Color]::FromArgb(0, 255, 255, 255),
        [System.Drawing.Drawing2D.LinearGradientMode]::Vertical)
    $graphics.FillRectangle($shineBrush, 7, 7, 162, 70)
    $graphics.ResetClip()

    $innerPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(185, 235, 247, 255), 2)
    $graphics.DrawPath($innerPen, $innerPath)

    $destination = Join-Path $outputDirectory $entry.Key
    $bitmap.Save($destination, [System.Drawing.Imaging.ImageFormat]::Png)

    $innerPen.Dispose()
    $shineBrush.Dispose()
    $stripeBrush.Dispose()
    $gradient.Dispose()
    $outerBrush.Dispose()
    $innerPath.Dispose()
    $outerPath.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
}

Write-Output "UPDATED_RARITY_CARDS=$($palettes.Count)"
