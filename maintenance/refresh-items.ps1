param(
    [string]$Destination=(Join-Path $PSScriptRoot '../items.tsv'),
    [switch]$Cached
)
# pwsh 7+; UTF-8 without BOM. Review output before committing a catalog refresh.
# id, Korean name, full price, category, direct component IDs (CSV), English name
$ErrorActionPreference='Stop'
$base='https://api.deadlock-api.com/v1/assets/items/by-type/upgrade'
function Get-CoachShop([string]$Language,[string]$Cache){
    if ($Cached) {
        $all=Get-Content -LiteralPath (Join-Path $PSScriptRoot $Cache) -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
    } else {
        $all=Invoke-RestMethod -Uri ("${base}?language="+$Language) -TimeoutSec 45
    }
    $all|Where-Object {$_.type -eq 'upgrade' -and $_.shopable -and !$_.disabled -and $_.item_tier -in 1..4}
}
$ko=@(Get-CoachShop 'koreana' 'ko.json')
$en=@(Get-CoachShop 'english' 'en.json')
if($ko.Count -lt 100 -or $ko.Count -ne $en.Count){throw 'Suspicious catalog counts. Review response.'}
$labels=@{weapon='무기';vitality='활력';spirit='정신력'}
$lookup=@{}; $names=@{}
foreach($e in $en){
    $names.Add([string]$e.id,$e)
}
foreach($k in $ko){
    $lookup.Add($k.class_name,$k)
}
$rows=foreach($item in $ko | Sort-Object -Property cost,item_slot_type,name -Culture ko-KR){
    $id=[string]$item.id
    $english=$names[$id]
    $category=$labels[$item.item_slot_type]
    if(!$category -or !$item.name -or !$english.name -or $item.cost -ne $english.cost -or $item.cost -le 0 -or $id -notmatch '^[0-9]+$'){throw "Invalid item $id"}
    $price=0
    $parts=foreach($class in $item.component_items){
        $part=$lookup[$class]
        if(!$part -or $part.cost -ge $item.cost){throw "Missing or invalid component $class for $id"}
        $price += $part.cost
        [string]$part.id
    }
    if($price -ge $item.cost){throw "Invalid recipe price $id"}
    $fields=@($id,$item.name,[string]$item.cost,$category,($parts -join ','),$english.name)
    if($fields.Count -ne 6 -or ($fields -match '[\r\n\t]')){throw "Invalid text $id"}
    $fields -join "`t"
}
[IO.File]::WriteAllText($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination),(($rows -join "`n")+"`n"),[Text.UTF8Encoding]::new($false))
Write-Output "Wrote $($rows.Count) shop items to $Destination"
