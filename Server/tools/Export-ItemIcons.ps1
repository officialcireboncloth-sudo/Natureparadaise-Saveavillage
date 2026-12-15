<#
  Copies the game's item icons into the website, so the admin panel shows the same pictures as the game.

  Reads Items.csv, follows each item asset's "icon" sprite to its PNG and saves a small copy as
  wwwroot/img/items/<item id without "item.">.png, plus index.json listing which items have one.
  Run it again after adding or changing icons in Unity:

    powershell -ExecutionPolicy Bypass -File Server/tools/Export-ItemIcons.ps1
#>
param([int]$Size = 96)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$assets = Join-Path $repo 'Assets'
$csv = Join-Path $repo 'Assets\Nature  Paradaise\Data\Balance\Items.csv'
$out = Join-Path $repo 'Server\src\NatureParadise.Api\wwwroot\img\items'

# Unity links assets by guid: map every PNG's guid (from its .meta) to its path.
$pngByGuid = @{}
Get-ChildItem -LiteralPath $assets -Recurse -Filter '*.png.meta' | ForEach-Object {
  $m = Select-String -LiteralPath $_.FullName -Pattern '^guid: (\w+)' | Select-Object -First 1
  if ($m) { $pngByGuid[$m.Matches[0].Groups[1].Value] = $_.FullName.Substring(0, $_.FullName.Length - 5) }
}

if (Test-Path -LiteralPath $out) { Get-ChildItem -LiteralPath $out -Filter '*.png' | Remove-Item }
New-Item -ItemType Directory -Force -Path $out | Out-Null

$done = New-Object System.Collections.Generic.List[string]
$skipped = 0
foreach ($item in Import-Csv -LiteralPath $csv -Encoding UTF8) {
  $assetPath = Join-Path $repo $item.asset_path
  $text = if (Test-Path -LiteralPath $assetPath) { [IO.File]::ReadAllText($assetPath) } else { '' }
  # fileID 21300000 is a texture imported as a single sprite (the whole picture).
  $m = [regex]::Match($text, '\n  icon: \{fileID: 21300000, guid: (\w+)')
  if (-not $m.Success -or -not $pngByGuid.ContainsKey($m.Groups[1].Value)) { $skipped++; continue }

  $name = $item.item_id -replace '^item\.', ''
  $src = [Drawing.Image]::FromFile($pngByGuid[$m.Groups[1].Value])
  try {
    $scale = [Math]::Min($Size / $src.Width, $Size / $src.Height)
    $w = [int][Math]::Round($src.Width * $scale); $h = [int][Math]::Round($src.Height * $scale)
    $bmp = New-Object Drawing.Bitmap $Size, $Size
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([Drawing.Color]::Transparent)
    $g.DrawImage($src, [int](($Size - $w) / 2), [int](($Size - $h) / 2), $w, $h)
    $g.Dispose()
    $bmp.Save((Join-Path $out "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $done.Add($item.item_id)
  } finally { $src.Dispose() }
}

$json = ConvertTo-Json -InputObject @($done) -Compress
[IO.File]::WriteAllText((Join-Path $out 'index.json'), $json, (New-Object Text.UTF8Encoding $false))
$kb = [int]((Get-ChildItem -LiteralPath $out | Measure-Object Length -Sum).Sum / 1KB)
Write-Host "Ikon diekspor: $($done.Count) barang ($kb KB). Tanpa ikon di game: $skipped barang."
