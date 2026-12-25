# PowerShell 7. Read only the visible article text, never execute page content.
[CmdletBinding(DefaultParameterSetName='Compare')]
param(
    [Parameter(Mandatory,ParameterSetName='Compare')][string]$ArticlePath,
    [Parameter(ParameterSetName='Compare')][switch]$Apply,
    [Parameter(ParameterSetName='Compare')][switch]$Record,
    [Parameter(Mandatory,ParameterSetName='Verify')][switch]$Verify
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$file=Join-Path $root 'builds.tsv'
$review=Join-Path $PSScriptRoot 'build-review.json'
$url='https://gall.dcinside.com/mgallery/board/view/?id=deadlock&no=150435'
$coach=Get-Content -LiteralPath (Join-Path $root 'Coach.cs') -Raw -Encoding utf8
if($coach -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)\.0"\)'){throw 'Missing release version'}
$version=$Matches[1]
$lines=@(Get-Content -LiteralPath $file -Encoding utf8)
function Get-BuildReview([string[]]$data){
    $bytes=[Text.Encoding]::UTF8.GetBytes(($data -join "`n")+"`n")
    $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes))
    $count=0
    foreach($line in $data[1..($data.Count-1)]){$count+=($line -split "`t").Length-4}
    [ordered]@{version=$version;source=$url;updated=$data[0].Substring(2);heroes=$data.Count-1;builds=$count;sha256=$hash}
}
if($Verify){
    $expected=Get-BuildReview $lines
    $saved=Get-Content -LiteralPath $review -Raw -Encoding utf8 | ConvertFrom-Json
    foreach($key in $expected.Keys){
        if($saved.$key -cne $expected[$key]){throw "Review $url for v$version before publishing ($key changed)."}
    }
    Write-Output "Verified gallery review for v$version ($($saved.heroes) heroes, $($saved.builds) builds)."
    return
}

$text=Get-Content -LiteralPath $ArticlePath -Raw -Encoding utf8
$text=$text -replace '(?m)^L\d+:[ \t]*',''
if($text -notmatch '(?m)^\s*(20\d\d[/.-]\d{1,2}[/.-]\d{1,2})\s*갱신'){throw 'Missing gallery update date'}
$updated=[DateTime]::ParseExact(($Matches[1] -replace '[./]','-'),'yyyy-M-d',[Globalization.CultureInfo]::InvariantCulture)
if($updated.ToString('yyyy-MM-dd') -lt $lines[0].Substring(2)){throw 'Source is older than builds.tsv'}
$roster=@{}
foreach($line in $lines[1..($lines.Count-1)]){
    $p=$line -split "`t"
    foreach($name in @($p[1],$p[2])+($p[3] -split ' ')){
        if(!$name){continue}
        $key=$name -replace '[ &-]',''
        if($roster[$key] -and $roster[$key] -ne $p[0]){throw "Ambiguous hero $name"}
        $roster[$key]=$p[0]
    }
}
$styles=@{'건'='총기';'펀치'='근접';'탱'='탱커';'건+탱'='총기 + 탱커';'스피릿+탱'='스피릿 + 탱커'
    '서폿'='지원';'L-R'='왼쪽부터';'궁+유틸'='궁극기 + 유틸';'1스'='1번 스킬'}
$found=@{}
$sections=$text -split '(?m)^[ \t]*-{8,}[ \t]*\r?$'
if($sections.Count -lt 2){throw 'No gallery sections'}
foreach($part in $sections[1..($sections.Count-1)]){
    $body=@($part -split '\r?\n' | ForEach-Object {$_.Trim()} | Where-Object {$_})
    if(!$body.Count){continue}
    $heading=$body[0]
    $hero=$roster[($heading -replace '[ &-]','')]
    if(!$hero){
        if($body -match '^[0-9]{4,9}$'){throw "Review unmapped section: $heading"}
        continue
    }
    if($found.ContainsKey($hero)){throw "Repeated hero $heading"}
    $options=@()
    for($i=1;$i -lt $body.Count;$i++){
        if($body[$i] -notmatch '^[1-9][0-9]{3,8}$'){
            if($body[$i] -match '\d{4,}'){throw "Review unparsed number for $heading"}
            continue
        }
        $id=$body[$i]
        $i++
        if($i -ge $body.Count){throw "Missing metadata for $heading $id"}
        $credit=$body[$i] -replace '\s+빌드$',''
        $type=''
        if($credit -match '\(([^()|\t]{1,24})\)$'){
            $type=$Matches[1]
            $credit=$credit.Substring(0,$credit.LastIndexOf('(')).TrimEnd()
            if($styles.ContainsKey($type)){$type=$styles[$type]}
        }
        if($credit -cnotmatch '(?:^|\s)([a-zA-Z0-9_.-]{1,36})(?:\s+(EU|OCE|KR|CN|NA|ASIA))?$'){
            throw "Review credit for $heading $id"
        }
        $author=$Matches[1];$region=$Matches[2]
        if($author -ceq $id -or $author -match '^\d{4,}$'){throw "Review author for $heading $id"}
        $options+="$id|$author|$region|$type"
    }
    if(!$options.Count -or ($options | ForEach-Object {($_ -split '\|')[0]} | Sort-Object -Unique).Count -ne $options.Count){
        throw "Missing or duplicate builds for $heading"
    }
    $found[$hero]=$options
}
$next=@("# "+$updated.ToString('yyyy-MM-dd'))
foreach($line in $lines[1..($lines.Count-1)]){
    $p=$line -split "`t";$hero=$p[0]
    if(!$found.ContainsKey($hero)){throw "Incomplete article, missing $($p[1])"}
    $new=($p[0..3]+$found[$hero]) -join "`t"
    if($line -cne $new){Write-Output "- $line";Write-Output "+ $new"}
    $next+=$new
}
if(($next -join "`n") -cne ($lines -join "`n")){
    if(!$Apply){throw 'Gallery changed. Inspect the differences before applying.'}
    [IO.File]::WriteAllLines($file,$next,[Text.UTF8Encoding]::new($false))
}
$entry=Get-BuildReview $next
if($Record){
    $entry | ConvertTo-Json | Set-Content -LiteralPath $review -Encoding utf8NoBOM
}
Write-Output "Gallery $($entry.updated) matches $($entry.heroes) heroes and $($entry.builds) builds for v$version."
