$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

public static class UISpriteExport
{
    public static void Export(string source, string destination)
    {
        string[] names = { "Panel_Forest", "Panel_Paper", "Button_Sage", "Track",
            "Fill_Sage", "Fill_Gold", "Bobber", "Fish", "Strike" };
        using (var atlas = new Bitmap(source))
        {
            for (int index = 0; index < names.Length; index++)
            {
                int left = index % 3 * atlas.Width / 3;
                int top = index / 3 * atlas.Height / 3;
                int width = (index % 3 + 1) * atlas.Width / 3 - left;
                int height = (index / 3 + 1) * atlas.Height / 3 - top;
                using (var cell = atlas.Clone(new Rectangle(left, top, width, height), PixelFormat.Format32bppArgb))
                {
                    var visited = new bool[width * height];
                    var largest = new List<int>();
                    for (int pixel = 0; pixel < visited.Length; pixel++)
                    {
                        if (visited[pixel] || cell.GetPixel(pixel % width, pixel / width).A < 96)
                            continue;
                        var component = new List<int> { pixel };
                        visited[pixel] = true;
                        for (int next = 0; next < component.Count; next++)
                        {
                            int current = component[next];
                            int x = current % width;
                            int y = current / width;
                            int[] neighbors = { x > 0 ? current - 1 : -1, x < width - 1 ? current + 1 : -1,
                                y > 0 ? current - width : -1, y < height - 1 ? current + width : -1 };
                            foreach (int neighbor in neighbors)
                            {
                                if (neighbor < 0 || visited[neighbor] || cell.GetPixel(neighbor % width, neighbor / width).A < 96)
                                    continue;
                                visited[neighbor] = true;
                                component.Add(neighbor);
                            }
                        }
                        if (component.Count > largest.Count)
                            largest = component;
                    }
                    if (largest.Count < 100)
                        throw new InvalidOperationException("Missing sprite " + names[index]);

                    int minX = width, minY = height, maxX = 0, maxY = 0;
                    var support = new bool[width * height];
                    foreach (int pixel in largest)
                    {
                        int x = pixel % width, y = pixel / width;
                        minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
                        for (int dy = -2; dy <= 2; dy++)
                            for (int dx = -2; dx <= 2; dx++)
                                if (x + dx >= 0 && x + dx < width && y + dy >= 0 && y + dy < height)
                                    support[(y + dy) * width + x + dx] = true;
                    }
                    minX = Math.Max(0, minX - 3); minY = Math.Max(0, minY - 3);
                    maxX = Math.Min(width - 1, maxX + 3); maxY = Math.Min(height - 1, maxY + 3);
                    using (var sprite = new Bitmap(maxX - minX + 1, maxY - minY + 1, PixelFormat.Format32bppArgb))
                    {
                        for (int y = minY; y <= maxY; y++)
                            for (int x = minX; x <= maxX; x++)
                                if (support[y * width + x])
                                    sprite.SetPixel(x - minX, y - minY, cell.GetPixel(x, y));
                        sprite.Save(System.IO.Path.Combine(destination, names[index] + ".png"), ImageFormat.Png);
                        Console.WriteLine(names[index] + " " + sprite.Width + "x" + sprite.Height);
                    }
                }
            }
        }
    }
}
'@

$assetDirectory = Join-Path $PSScriptRoot '..\..\Assets\Nature  Paradaise\Resources\UI\GameplaySkin'
New-Item -Path $assetDirectory -ItemType Directory -Force | Out-Null
[UISpriteExport]::Export((Join-Path $PSScriptRoot 'NatureParadise_UI_Master.png'), $assetDirectory)

$templatePath = Join-Path $PSScriptRoot '..\..\Assets\Nature  Paradaise\Resources\UI\FishBook\Paper.png.meta'
$template = Get-Content -Raw -LiteralPath $templatePath
$borders = @{
    Panel_Forest = '24, y: 24, z: 24, w: 24'
    Panel_Paper = '24, y: 24, z: 24, w: 24'
    Button_Sage = '20, y: 20, z: 20, w: 20'
    Track = '22, y: 10, z: 22, w: 10'
    Fill_Sage = '18, y: 10, z: 18, w: 10'
    Fill_Gold = '18, y: 10, z: 18, w: 10'
}
foreach ($image in Get-ChildItem -LiteralPath $assetDirectory -Filter '*.png') {
    $metaPath = $image.FullName + '.meta'
    if (Test-Path -LiteralPath $metaPath) { continue }
    $guid = [guid]::NewGuid().ToString('N')
    $meta = $template -replace '(?m)^guid: \w+', ('guid: ' + $guid)
    $meta = $meta -replace '(?m)^  textureType: .*', '  textureType: 8'
    $meta = $meta -replace '(?m)^  spriteMode: .*', '  spriteMode: 1'
    $meta = $meta -replace '(?m)^  alphaIsTransparency: .*', '  alphaIsTransparency: 1'
    $meta = $meta -replace '(?m)^    textureCompression: .*', '    textureCompression: 0'
    $meta = $meta -replace '(?m)^  spritePixelsToUnits: .*', '  spritePixelsToUnits: 100'
    $meta = $meta -replace '(?m)^  spriteMeshType: .*', '  spriteMeshType: 0'
    $meta = $meta -replace '(?m)^  maxTextureSize: .*', '  maxTextureSize: 512'
    $meta = $meta -replace '(?m)^    maxTextureSize: .*', '    maxTextureSize: 512'
    if ($borders.ContainsKey($image.BaseName)) {
        $meta = $meta -replace '(?m)^  spriteBorder: .*', ('  spriteBorder: {x: ' + $borders[$image.BaseName] + '}')
    } else {
        $meta = $meta -replace '(?m)^  spriteBorder: .*', '  spriteBorder: {x: 0, y: 0, z: 0, w: 0}'
    }
    $meta = $meta -replace '(?m)^    spriteID: .*', ('    spriteID: ' + [guid]::NewGuid().ToString('N'))
    [IO.File]::WriteAllText($metaPath, $meta, [Text.UTF8Encoding]::new($false))
}

$folderMeta = $assetDirectory + '.meta'
if (-not (Test-Path -LiteralPath $folderMeta)) {
    $guid = [guid]::NewGuid().ToString('N')
    Set-Content -LiteralPath $folderMeta -Value "fileFormatVersion: 2`nguid: $guid`nfolderAsset: yes`nDefaultImporter:`n  externalObjects: {}`n  userData:`n  assetBundleName:`n  assetBundleVariant:" -Encoding utf8
}
