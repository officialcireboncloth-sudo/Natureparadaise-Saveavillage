# Draws the Nature Connect line icons (white, transparent, 256 px) into Resources/UI/ConnectIcons.
# The game tints them. Geometry is on a 24-unit grid with a 2-unit stroke and round caps.
# Run: powershell -ExecutionPolicy Bypass -File Tools/ConnectIcons/BuatIcon.ps1
param([string]$Out = (Join-Path $PSScriptRoot "..\..\Assets\Nature  Paradaise\Resources\UI\ConnectIcons"))

Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Size = 256
$Scale = $Size / 24.0

function New-Icon([string]$name, [scriptblock]$draw, [double]$stroke = 2.0) {
    $bmp = New-Object System.Drawing.Bitmap $Size, $Size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.ScaleTransform($Scale, $Scale)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), $stroke
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $script:g = $g; $script:pen = $pen; $script:brush = $brush
    & $draw
    $bmp.Save((Join-Path $Out "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $pen.Dispose(); $brush.Dispose(); $g.Dispose(); $bmp.Dispose()
}

function P([double]$x, [double]$y) { New-Object System.Drawing.PointF ([single]$x), ([single]$y) }
# Polyline from a flat list of numbers: L 3 4 10 4 ...
function L { $pts = @(); for ($i = 0; $i -lt $args.Count; $i += 2) { $pts += P $args[$i] $args[$i + 1] }; $script:g.DrawLines($script:pen, [System.Drawing.PointF[]]$pts) }
function Pg { $pts = @(); for ($i = 0; $i -lt $args.Count; $i += 2) { $pts += P $args[$i] $args[$i + 1] }; $script:g.DrawPolygon($script:pen, [System.Drawing.PointF[]]$pts) }
function PgFill { $pts = @(); for ($i = 0; $i -lt $args.Count; $i += 2) { $pts += P $args[$i] $args[$i + 1] }; $script:g.FillPolygon($script:brush, [System.Drawing.PointF[]]$pts) }
function C([double]$x, [double]$y, [double]$r) { $script:g.DrawEllipse($script:pen, [single]($x - $r), [single]($y - $r), [single](2 * $r), [single](2 * $r)) }
function D([double]$x, [double]$y, [double]$r) { $script:g.FillEllipse($script:brush, [single]($x - $r), [single]($y - $r), [single](2 * $r), [single](2 * $r)) }
# Arc of the circle (x, y, r); angles in degrees, clockwise from +x with y pointing down.
function A([double]$x, [double]$y, [double]$r, [double]$start, [double]$sweep) { $script:g.DrawArc($script:pen, [single]($x - $r), [single]($y - $r), [single](2 * $r), [single](2 * $r), [single]$start, [single]$sweep) }
function RR([double]$x, [double]$y, [double]$w, [double]$h, [double]$r, [switch]$Fill) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc([single]$x, [single]$y, [single]$d, [single]$d, 180, 90)
    $p.AddArc([single]($x + $w - $d), [single]$y, [single]$d, [single]$d, 270, 90)
    $p.AddArc([single]($x + $w - $d), [single]($y + $h - $d), [single]$d, [single]$d, 0, 90)
    $p.AddArc([single]$x, [single]($y + $h - $d), [single]$d, [single]$d, 90, 90)
    $p.CloseFigure()
    if ($Fill) { $script:g.FillPath($script:brush, $p) } else { $script:g.DrawPath($script:pen, $p) }
    $p.Dispose()
}
# Closed or open path of cubic beziers: B $closed x0 y0  c1x c1y c2x c2y x y  ...
function B([bool]$closed, [switch]$Fill) {
    $nums = $args
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $cx = $nums[0]; $cy = $nums[1]
    for ($i = 2; $i -lt $nums.Count; $i += 6) {
        $p.AddBezier((P $cx $cy), (P $nums[$i] $nums[$i + 1]), (P $nums[$i + 2] $nums[$i + 3]), (P $nums[$i + 4] $nums[$i + 5]))
        $cx = $nums[$i + 4]; $cy = $nums[$i + 5]
    }
    if ($closed) { $p.CloseFigure() }
    if ($Fill) { $script:g.FillPath($script:brush, $p) } else { $script:g.DrawPath($script:pen, $p) }
    $p.Dispose()
}
function Heart([switch]$Fill) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $p.AddLine((P 12 20.2), (P 4.6 12.1))
    $p.AddArc([single]3.4, [single]4.2, [single]9, [single]9, 135, 198)
    $p.AddArc([single]11.6, [single]4.2, [single]9, [single]9, 207, 198)
    $p.CloseFigure()
    if ($Fill) { $script:g.FillPath($script:brush, $p) } else { $script:g.DrawPath($script:pen, $p) }
    $p.Dispose()
}
function Person([double]$x, [double]$headR = 4, [double]$bodyR = 8, [double]$y = 0) {
    C $x (8 + $y) $headR
    A $x (21 + $y) $bodyR 180 180
}
function Sprout {
    L 12 21 12 11.5
    B $true 12 13.5  12 9  9 6.5  4.5 6.5  4.5 10.5  7.5 13.5  12 13.5
    B $true 12 11.5  12 7  15 4  19.5 4  19.5 8.5  16.5 11.5  12 11.5
}
function Store {
    Pg 4.5 3.5 19.5 3.5 21 9 3 9
    foreach ($cx in 5.25, 9.75, 14.25, 18.75) { A $cx 9 2.25 0 180 }
    L 5 12 5 20.5 19 20.5 19 12
    L 10 20.5 10 15 14 15 14 20.5
}
function Chat {
    B $true 12 3.5  17 3.5  21 7  21 11.25  21 15.5  17 19  12 19  10.8 19  9.6 18.8  8.5 18.4  6.5 20  4.5 20.7  3.5 20.7  4.3 19.5  5 18  5.1 16.4  3.8 15  3 13.2  3 11.25  3 7  7 3.5  12 3.5
    D 8 11.3 1.15; D 12 11.3 1.15; D 16 11.3 1.15
}
function Grid { RR 3.5 3.5 7 7 1.8; RR 13.5 3.5 7 7 1.8; RR 3.5 13.5 7 7 1.8; RR 13.5 13.5 7 7 1.8 }

# ---------- Dock and headers ----------
New-Icon dock_profil { Person 12 }
New-Icon ic_penjual { Person 12 }
New-Icon dock_teman { Person 9 3.6 7 ; C 17 8.6 3; A 17.5 20 5.5 270 90 }
New-Icon head_teman { Person 9 3.6 7 ; C 17 8.6 3; A 17.5 20 5.5 270 90 }
New-Icon dock_chat { Chat }
New-Icon head_chat { Chat }
New-Icon dock_pasar { Store }
New-Icon head_pasar { Store }
New-Icon head_profil { Sprout }
New-Icon daun_kecil { B $true 4.5 19.5  4.5 10  10.5 4.5  20 4  20 13.5  14 19.5  4.5 19.5 -Fill }
New-Icon ic_level { B $true 4.5 19.5  4.5 10  10.5 4.5  20 4  20 13.5  14 19.5  4.5 19.5; L 4.5 19.5 13.5 10.5 }

# ---------- Glyphs ----------
New-Icon ic_tutup { L 6 6 18 18; L 18 6 6 18 }
New-Icon ic_cari { C 10.8 10.8 6.8; L 15.8 15.8 20.5 20.5 }
New-Icon ic_filter { Pg 3.5 4.5 20.5 4.5 14 12.5 14 19 10 21 10 12.5 }
New-Icon ic_panah_bawah { L 6.5 9.5 12 15 17.5 9.5 }
New-Icon ic_kembali { L 15 5.5 8.5 12 15 18.5 }
New-Icon ic_lanjut { L 9 5.5 15.5 12 9 18.5 }
New-Icon ic_favorit { Heart }
New-Icon ic_favorit_isi { Heart -Fill }
New-Icon ic_jual { Pg 3.5 3.5 11.5 3.5 20.8 12.8 12.8 20.8 3.5 11.5; D 8 8 1.6 }
New-Icon ic_barang_saya { RR 3.5 9.5 17 11 2; L 3.5 9.5 6 4.5 18 4.5 20.5 9.5; L 9.5 13.5 14.5 13.5 }
New-Icon ic_riwayat { A 12 12 8.5 205 300; L 3.2 5.5 3.8 9.6 7.9 9.1; L 12 7.5 12 12 15.2 14 }
New-Icon ic_kotak_surat { RR 3 5.5 18 13.5 2.2; L 3.8 6.8 12 13 20.2 6.8 }
New-Icon ic_keranjang { L 2 3.5 4.8 3.5 7.3 15 18.2 15 20.8 7.3 5.8 7.3; D 9 19.6 1.5; D 17 19.6 1.5 }
New-Icon ic_populer { B $true 12 21.5  7.6 21.5  5 18.6  5 15  5 11  8.6 9  9.2 4.8  11.4 6.5  12.4 8.4  12.2 10.4  13.4 9.4  14 8.2  14.3 6.6  17.2 9  19 11.9  19 15  19 18.6  16.4 21.5  12 21.5 }
New-Icon ic_grid { Grid }
New-Icon ic_tambah_teman { Person 9.5 4 7.5; L 19.5 7.5 19.5 14.5; L 16 11 23 11 }
New-Icon ic_titik_tiga { D 5 12 1.8; D 12 12 1.8; D 19 12 1.8 }
New-Icon ic_titik_tiga_v { D 12 5 1.8; D 12 12 1.8; D 12 19 1.8 }
New-Icon ic_emoji { C 12 12 9; D 9 10 1.2; D 15 10 1.2; A 12 12.5 4.5 25 130 }
New-Icon ic_kirim { Pg 3 10.8 21 3 13.2 21 10.6 13.4; L 10.6 13.4 21 3 }
New-Icon ic_terbaca { L 1.8 12.8 5.8 16.8 13.2 8.2; L 10.2 15.4 11.6 16.8 19 8.2 }
New-Icon ic_edit { Pg 15.5 4 20 8.5 8.5 20 3.8 20.2 4 15.5; L 13 6.5 17.5 11 }
New-Icon ic_kalender { RR 3.5 5 17 15.5 2.2; L 3.5 10 20.5 10; L 8 3 8 7; L 16 3 16 7; D 8 14 1.1; D 12 14 1.1; D 16 14 1.1 }
New-Icon ic_trofi { B $true 7 4  17 4  17 4  17 4  17 10  15 13.5  12 13.5  9 13.5  7 10  7 4; A 7 8 2.8 90 180; A 17 8 2.8 270 180; L 12 13.5 12 17.5; L 8.5 20.5 15.5 20.5; L 9.5 17.5 14.5 17.5 }
New-Icon ic_rumah { L 3 11.5 12 4 21 11.5; L 5.5 9.5 5.5 20.5 18.5 20.5 18.5 9.5; L 10 20.5 10 14.5 14 14.5 14 20.5 }
New-Icon ic_keluar { L 13.5 4 5.5 4 5.5 20 13.5 20; L 10 12 21 12; L 17.5 8.5 21 12 17.5 15.5 }
New-Icon ic_bintang { $pts = @(); for ($i = 0; $i -lt 10; $i++) { $a = -90 + $i * 36; $r = if ($i % 2 -eq 0) { 9.5 } else { 4.2 }; $pts += 12 + $r * [Math]::Cos($a * [Math]::PI / 180); $pts += 12.6 + $r * [Math]::Sin($a * [Math]::PI / 180) }; PgFill @pts }
New-Icon ic_muat_ulang { A 12 12 8 40 280; L 18.1 2.8 18.1 6.9 14 6.9 }
New-Icon ic_tambah { L 12 5 12 19; L 5 12 19 12 } 2.4
New-Icon ic_kurang { L 5 12 19 12 } 2.4

# ---------- Market categories ----------
New-Icon kat_semua { Grid }
New-Icon kat_panen { L 2.5 10 21.5 10; L 4.5 10 6.5 20.5 17.5 20.5 19.5 10; A 12 10 5.5 180 180; L 9 13.5 9.4 17.5; L 12 13.5 12 17.5; L 15 13.5 14.6 17.5 }
New-Icon kat_bibit { Sprout; L 6.5 21 17.5 21 }
New-Icon kat_ikan { B $true 3 12  6 6.5  13 6  17 12  13 18  6 17.5  3 12; Pg 17 12 21.5 7.8 21.5 16.2; D 7.5 11.2 1 }
New-Icon kat_ternak { B $true 12 3.5  16 3.5  18.5 10  18.5 14  18.5 18  15.5 20.5  12 20.5  8.5 20.5  5.5 18  5.5 14  5.5 10  8 3.5  12 3.5 }
New-Icon kat_material { C 7.5 17 3.5; C 16.5 17 3.5; C 12 9.5 3.5; D 7.5 17 1; D 16.5 17 1; D 12 9.5 1 }
New-Icon kat_peralatan { L 4 20 14 10; Pg 11.6 7.4 15.4 3.6 20.4 8.6 16.6 12.4; L 20 20 10.5 10.5; C 7.6 7.6 3.4 }
New-Icon kat_lainnya { RR 3.5 7.5 17 12.5 2; L 3.5 12 20.5 12; RR 10.5 10.5 3 4 0.8 }
New-Icon kat_langka { B $true 11 3  11.6 8.6  14.4 11.4  20 12  14.4 12.6  11.6 15.4  11 21  10.4 15.4  7.6 12.6  2 12  7.6 11.4  10.4 8.6  11 3; L 19 2.5 19 6.5; L 17 4.5 21 4.5 }

# Decorative leafy twig for panel headers (filled, the game tints it pale green).
New-Icon hiasan_daun {
    L 4 21 12 13 20.5 5
    B $true 9 16  6.5 15  4.5 12.5  4.5 9.5  7.5 10  9.5 12.5  9 16 -Fill
    B $true 13 12  12.5 9  13.5 6  16 4.5  17 7.5  15.5 10.5  13 12 -Fill
    B $true 15.5 11  18 10  21 10.5  22.5 13  19.5 14.5  17 13.5  15.5 11 -Fill
} 1.4

Write-Output "Icon dibuat di $Out"
