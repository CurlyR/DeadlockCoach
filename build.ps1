param([switch]$Test, [string]$Destination=".\DeadlockCoach.exe")
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$lib=@("/nologo","/codepage:65001","/platform:x64","/optimize+","/resource:Main.xaml,Main.xaml","/r:System.Drawing.dll","/r:System.Windows.Forms.dll","/r:System.Xaml.dll","/r:System.Runtime.dll","/r:System.Runtime.Serialization.dll","/r:System.Runtime.InteropServices.WindowsRuntime.dll","/r:System.Runtime.WindowsRuntime.dll")
foreach($name in "PresentationFramework","PresentationCore","WindowsBase"){$lib+="/r:$f\WPF\$name.dll"}
$names="Foundation","Media","Graphics","Storage","Globalization"
$parts=@($names | ForEach-Object { "$env:windir\System32\WinMetadata\Windows.$_.winmd" })
if(@($parts|Where-Object { -not (Test-Path -LiteralPath $_) }).Count -eq 0) {
    foreach($part in $parts){$lib+="/r:$part"}
} else {
    $sdk=Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\*\Windows.winmd" -File |
      Sort-Object FullName -Descending | Select-Object -First 1
    if(!$sdk){throw "Missing Windows Runtime metadata. Install Windows 10/11 SDK."}
    $lib+="/r:$($sdk.FullName)"
}
if($Test){$lib+=@('/target:exe','/define:TEST','/out:Try.exe','Test.cs','ClockTests.cs','WaveTests.cs','FarmingTests.cs','VitalsTests.cs','LootTests.cs','PlanTests.cs','ToolsTests.cs','MapGuardTests.cs','GuideTests.cs','AutoEventTests.cs','MapIntelTests.cs','SlotIconTests.cs','CampIconTests.cs','MinimapTimerTests.cs','ShopIntelTests.cs')}
else { $lib+=@('/target:winexe',"/out:$Destination"); if(Test-Path coach.ico){$lib+="/win32icon:coach.ico"} }
$lib+=@("/resource:portrait-signatures.tsv,portrait-signatures.tsv","/resource:ultimate-times.tsv,ultimate-times.tsv")
$lib+="/resource:lane-profiles.tsv,lane-profiles.tsv"
if($Test){$lib+=@("LaneAnalysisTests.cs","LanePanelTests.cs","TopBarTests.cs","UltimateEyeTests.cs","UltimateTrackerTests.cs")}
$lib+="/resource:Overlay.xaml,Overlay.xaml"
$lib+="/resource:brawl-skills.tsv,brawl-skills.tsv"
$lib+="/resource:brawl-shapes.tsv,brawl-shapes.tsv"
if($Test){$lib+=@("DraftEnhancedTests.cs","DraftCombinationTests.cs","DraftBonusIconTests.cs","DraftRewardTests.cs","DraftHoverTests.cs","BrokerRecoveryTests.cs","DraftPromptTests.cs","BridgePinTests.cs")}
$lib+=@("/resource:patches.tsv,patches.tsv","/resource:draft-items.tsv,draft-items.tsv","/resource:draft-stats.tsv,draft-stats.tsv")
if($Test){$lib+=@("HeroGuideTests.cs","ModeReaderTests.cs","MatchModeTests.cs","MatchHomeTests.cs","MapLayoutTests.cs","CounterTests.cs","SkillCounterTests.cs","PatchNotesTests.cs","DraftTests.cs","DraftReaderTests.cs","BrokerDraftTests.cs","DraftRefreshTests.cs","BrawlTests.cs","BrawlHudTests.cs","BrawlRematchTests.cs","BrokerContrastTests.cs","BrawlPreparationTests.cs")}
if($Test){$lib+=@("HeroTests.cs","StatsTests.cs","BrokerTimingTests.cs","BrokerRateTests.cs","LaneBrokerTests.cs","RoleActionTests.cs")}
$lib+=@("/resource:broker-shapes.tsv,broker-shapes.tsv","/resource:broker.tsv,broker.tsv","/resource:stats.tsv,stats.tsv","/resource:ranked-stats.tsv,ranked-stats.tsv")
$lib+=@("/resource:hero-guide.tsv,hero-guide.tsv","/resource:skill-counters.tsv,skill-counters.tsv","/resource:role-guide.tsv,role-guide.tsv","/resource:builds.tsv,builds.tsv","/resource:hero-signatures.tsv,hero-signatures.tsv")
$lib+=@("/resource:items.tsv,items.tsv","/resource:shapes.tsv,shapes.tsv")
$src=@('RoleOverview.cs','PortraitReader.cs','LaneVision.cs','UltimateEye.cs','UltimateTracker.cs','UltimatePanel.cs','LaneAnalysis.cs','LanePanel.cs','Coach.cs','Night.cs','Match.cs','Playbook.cs','ClockReader.cs','Wallet.cs','SoulLocator.cs','Updater.cs','Overlay.cs')
$src+=@('MatchMode.cs','ModeReader.cs','ModeCoach.cs','MapLayout.cs','PatchNotes.cs','CounterCoach.cs','SkillCounters.cs','SkillCounterPanel.cs','DraftStats.cs','Draft.cs','DraftReader.cs','BrokerShapes.cs','DraftLive.cs','BrawlCoach.cs','BrawlLayout.cs','BrawlItems.cs','BrawlHud.cs')
$src+=@('BrawlShapes.cs','DraftEnhanced.cs','DraftBonusIcons.cs','DraftRewards.cs','DraftHover.cs','DraftHeadings.cs','DraftTexture.cs','DraftPrompt.cs')
$src+=@('CoachStats.cs','StatsFeed.cs','Broker.cs','BrokerTiming.cs','LaneBroker.cs','RoleActions.cs')
$src+=@('HeroBuilds.cs','HeroGuide.cs','FirstMatch.cs','HeroReader.cs','HeroCoach.cs')
$src+=@('InvestmentReader.cs','InvestmentCard.cs','InvestmentLayer.cs')
if($Test){$lib+="InvestmentTests.cs"}
$src+=@('QuickBuy.cs','QuickSetting.cs','RiftReader.cs','Shop.cs','Rift.cs','SlotMachines.cs')
$src+=@('Waves.cs','LaneReturn.cs','SlotTimers.cs','VitalsReader.cs','Vitals.cs','Loot.cs','Plan.cs','ObjectiveClocks.cs','HudProfiles.cs','MapGuard.cs','CombatCoach.cs','CombatRead.cs','AutoProfile.cs','Guide.cs','AutoEvents.cs','MapIntel.cs','CampIcons.cs','MinimapTimers.cs','ShopIntel.cs')
foreach($file in @("Hud.cs","SoulReader.cs","Tactics.cs","Roam.cs","Player.cs","Visitors.cs")){if(Test-Path $file){$src+=$file}}
& "$f\csc.exe" @lib @src
if($LASTEXITCODE){throw "Compile failed"}
if($Test){& .\Try.exe; if($LASTEXITCODE){throw "Test failed"}}
} finally {Pop-Location}

