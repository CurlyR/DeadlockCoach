# PowerShell 7 on Windows. Produce compact coverage measurements for HUD matching.
param([string]$Cache = "", [string]$Destination = (Join-Path $PSScriptRoot '../hero-signatures.tsv'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$ids = Get-Content -Encoding UTF8 (Join-Path $PSScriptRoot '../builds.tsv') | Select-Object -Skip 1 | ForEach-Object { ($_ -split "\t")[0] }
if (!$Cache) {
    $heroes = Invoke-RestMethod 'https://api.deadlock-api.com/v1/assets/heroes?language=english'
    $abilities = Invoke-RestMethod 'https://api.deadlock-api.com/v1/assets/items/by-type/ability?language=english'
}
$rows = foreach ($id in $ids) {
    if ($id -notmatch '^\d+$') { throw "Invalid hero ID $id" }
    if (!$Cache) { $hero = $heroes | Where-Object id -eq $id }
    $fields = foreach ($slot in 1..4) {
        if ($Cache) {
            $stream = [IO.File]::OpenRead((Join-Path $Cache "$id-$slot.png"))
        } else {
            $name = $hero.items."signature$slot"
            $url = ($abilities | Where-Object class_name -eq $name).image
            if ($url -notmatch '^https://assets-bucket\.deadlock-api\.com/.+\.png$') { throw "Missing icon for $id $slot" }
            $stream = (Invoke-WebRequest $url -TimeoutSec 15).RawContentStream
        }
        try {
            $img = [Drawing.Bitmap]::FromStream($stream)
            $small = [Drawing.Bitmap]::new(16,16)
            $g = [Drawing.Graphics]::FromImage($small)
            $g.InterpolationMode = 'HighQualityBilinear'
            $g.PixelOffsetMode = 'Half'
            $g.DrawImage($img,0,0,16,16)
            $cells = foreach ($y in 0..13) { foreach ($x in 0..15) {
                [byte]([Math]::Round($small.GetPixel($x,$y).A / 17))
            }}
            if (($cells | Measure-Object -Maximum).Maximum -lt 8) { throw "Empty signature $id $slot" }
            $bytes = for ($p=0; $p -lt $cells.Count; $p+=2) { $cells[$p] * 16 + $cells[$p+1] }
            [Convert]::ToBase64String([byte[]]$bytes)
        } finally {
            $g.Dispose()
            $small.Dispose()
            $img.Dispose()
            $stream.Dispose()
        }
    }
    $id + [char]9 + ($fields -join [char]9)
}
if (($rows | Sort-Object -Unique).Count -ne $ids.Count) { throw "Check roster" }
[IO.File]::WriteAllText($Destination, ($rows -join [char]10) + [char]10, [Text.UTF8Encoding]::new($false))
"Updated $($rows.Count) hero signatures"
