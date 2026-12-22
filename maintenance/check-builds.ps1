# Run with PowerShell 7. These public lookups are never performed by the EXE.
$ErrorActionPreference = "Stop"
$rows = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../builds.tsv') -Encoding UTF8
$expected = foreach ($row in $rows | Select-Object -Skip 1) {
    $hero, $name, $english, $aliases, $builds = $row -split "\t"
    foreach ($build in $builds) {
        $id = ($build -split '\|')[0]
        if ($hero -notmatch '^[1-9]\d*$' -or $id -notmatch '^[1-9]\d*$') { throw "Invalid record for $name" }
        [pscustomobject]@{ Hero = $hero; Name = $name; Id = $id }
    }
}
if (!$expected) { throw "Empty build list" }
$errors = $expected | ForEach-Object -ThrottleLimit 3 -Parallel {
    $item = $_
    $url = "https://api.deadlock-api.com/v1/builds?build_id=$($item.Id)&hero_id=$($item.Hero)&only_latest=true"
    try {
        $results = Invoke-RestMethod -Uri $url -TimeoutSec 15 -ErrorAction Stop
        $match = $results | Where-Object { $_.hero_build.hero_id -eq $item.Hero -and $_.hero_build.hero_build_id -eq $item.Id }
        if (!$match) { "No matching pair for $($item.Name) $($item.Id)" }
    } catch { "Lookup failed for $($item.Name) $($item.Id) - $($_.Exception.Message)" }
    Start-Sleep -Milliseconds 250
}
if ($errors) { throw ($errors -join [Environment]::NewLine) }
"Verified $($expected.Count) hero/build pairs."
