using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckBrawlCoach(){
        var c=new Coach();c.Init(false);
        Assert(c.brawlPlans.Count==44,"all 44 heroes have five cumulative skill targets");
        foreach(var lesson in c.lessons.Values)for(int r=1;r<=5;r++){
            var p=c.brawlPlans[lesson.Id];
            Assert(p.Steps(r,lesson,false).Length>0,"round "+r+" upgrades for "+lesson.Id);
        }
        Assert(ModeReader.Parse(new[]{ModeLine("Round 4")})==null&&
            ModeReader.Parse(new[]{ModeLine("Round 4")},true).Round==4,"single round label cannot change mode");
        Assert(ModeReader.Parse(new[]{ModeLine("2 라운드"),ModeLine("3선승제",.14)}).Round==2,"KR round number");
        // Start after the queue and the whole first draft were missed on Alt+Tab.
        c.clock.Observe(201,1,true);c.clock.Observe(202,2,true);c.Render(true);
        Assert(c.clock.Synced&&c.CurrentMode==PlayMode.Unknown&&!c.Btn("ModeBtn").Content.ToString().Contains("일반"),"clock alone is not a mode");
        ModeRead mid;
        using(var sample=ScoreSample(1080,1,0))mid=GameClock.MatchScreen(sample);
        Assert(mid!=null&&mid.Mode==PlayMode.Brawl&&mid.Round==2,"score strip integration");
        c.ModeSample(mid,3,-1);
        c.BreakWindowReads(false);c.BreakWindowReads(true);
        c.ModeSample(mid,4,-1);
        Assert(!c.DraftActive&&c.SelectedRound==0,"no vote bridging focus change");
        c.AcceptHero(13,c.Now-.5);c.AcceptHero(13,c.Now);
        c.ModeSample(mid,4.7,-1);
        Assert(c.DraftActive&&!c.clock.Synced&&c.SelectedRound==2&&c.DraftHeroId==13,"mid-round recovery and hero");
        Assert(c.skillTitle.Text.Contains("3번")&&c.skillTitle.Text.Contains("3단계"),"Haze second round");
        c.BreakWindowReads(false);c.UpdateHero(false,c.Now+90);c.RefreshHeroBadge(c.Now+90);
        c.BreakWindowReads(true);
        c.AcceptHero(15,101);c.AcceptHero(15,101.6);c.AcceptHero(0,112);
        Assert(c.DraftHeroId==13&&c.SelectedRound==2&&c.Txt("BuildBadge").Text.Contains("헤이즈"),"spectator cannot replace hero even after long alt-tab");
        var sampleDraft=new DraftRead{Ids=new uint[]{2739107182,3696726732,2163598980},Enhanced=new bool[3],
            Arc=true,Brawl=true,Specific=true};
        c.counterFocus=(int)Threat.Heal;c.AcceptDraft(sampleDraft,113);c.AcceptDraft(sampleDraft,113.5);
        Assert(c.draftHeading.Text.Contains("위")&&c.draftHeading.Text.Contains("독성탄"),"item and actual location");
        c.SetOverlay(true);c.Render(true);c.Shot("brawl-coach");
        c.mini=true;c.PaintMode();
        Assert(c.Txt("SmTip").Text.Contains("독성탄")&&c.Txt("SmNext").Text.Contains("3번"),"mini item and upgrades");
        c.mini=false;
        Assert(c.draftContent.ActualHeight<745,"upgrades and choices fit");
        c.RenderShot(c.DraftLayer(sampleDraft,13),960,128,"brawl-pick");
        c.RenderShot(c.BrawlStrip(13,null,false),460,105,"brawl-skills");
        c.RenderShot(c.BrawlStrip(13,sampleDraft,true,true),460,72,"brawl-compact");
        c.RenderShot(c.BrawlStrip(13,null,false,true),460,72,"brawl-wait");
        c.RenderShot(c.DraftLayer(sampleDraft,0),960,128,"brawl-unidentified");
        Assert(c.BrawlStripAllowed&&c.ChoiceText(sampleDraft,13,false).Contains("위쪽")&&
            c.ChoiceText(sampleDraft,13,true).Contains("2번")&&c.BrawlUpgradeText(13,true).Contains("3번"),
            "both skills and the right item position in the persistent layout");
        Assert(c.Btn("PreviewOverlay").Visibility==Visibility.Visible,"Brawl layout preview accessible");
        c.PreviewOverlay();c.Shot("brawl-preview");
        Assert(c.Get<StackPanel>("BrawlPreview").Visibility==Visibility.Visible&&
            c.Get<StackPanel>("RegularPreview").Visibility==Visibility.Collapsed&&
            c.Get<Border>("BrawlChoicesPreview").Child!=null&&c.Get<Border>("ModalCard").ActualHeight<850,
            "Brawl layout preview");
        c.ClosePanel();
        c.tabHeld=true;c.UpdateDraft(true,D.Rectangle.Empty,114);c.tabHeld=false;
        c.BreakWindowReads(false);c.UpdateDraft(false,D.Rectangle.Empty,116);
        Assert(c.draftHeld&&c.liveDraft==null&&c.draftChoices.Count==3&&c.miniRecommendation=="","hold prior choices only on dashboard");
        Assert(c.ManualComparison()==null&&!c.ChoiceText(null,13,false).Contains("독성탄"),
            "no unconfirmed picks in persistent layout after tab");
        c.BreakWindowReads(true);c.nextDraft=300;c.SetOverlay(false);c.UpdateDraft(true,D.Rectangle.Empty,210);
        c.AcceptDraft(sampleDraft,210.1);c.AcceptDraft(null,210.8);
        Assert(!c.draftHeld&&c.liveDraft==null&&c.draftChoices.Count==0,"return discards stale offers");
        c.AcceptDraft(sampleDraft,211);c.AcceptDraft(sampleDraft,211.5);
        Assert(!c.draftHeld&&c.liveDraft!=null&&c.DraftHeroId==13,"same offers confirmed again");
        c.skillsUntil=-100;c.ClearLiveDraft();
        Assert(c.skillsUntil>c.Now&&c.miniRecommendation=="","show skill guidance after selecting an item");
        c.AcceptDraft(sampleDraft,212);c.AcceptDraft(sampleDraft,212.5);
        c.counterFocus=-1;
        var sparse=c.draftItems.Keys.First(id=>{
            var f=c.draftStats.Stat(13,id,false);var g=c.draftStats.Stat(0,id,false);
            return (f==null||f.Score<0)&&g!=null&&g.Score>=0;
        });
        var pool=c.draftItems.Keys.Where(id=>id!=sparse&&c.draftStats.Stat(0,id,false)!=null&&c.draftStats.Stat(0,id,false).Score>=0).Take(2).Concat(new[]{sparse}).ToArray();
        var picked=c.PickDraft(pool,id=>false,13);
        Assert(picked.Cohort==0&&pool.Contains(picked.Id)&&picked.Reason.Contains("전체"),"fallback to a single global cohort");
        c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==76)+1;
        c.AcceptHero(15,215);c.AcceptHero(15,216);c.SetRound(1);
        Assert(c.DraftHeroId==76&&c.CurrentHero.Id==76&&c.skillTitle.Text.Contains("속박의 손"),"manual hero controls both skills and items");
        Assert(c.skillTitle.Text.Contains("나머지")&&c.skillTitle.Text.Length<39,"spread opening upgrades");
        c.Shot("brawl-first");c.SetRound(0);
        var advance=new ModeRead(PlayMode.Brawl,ModeCue.Brawl,3);
        c.ModeSample(advance,220,-1);c.ModeSample(advance,220.7,-1);
        Assert(c.SelectedRound==3,"next round from scoreboard");
        c.ModeSample(mid,222,-1);c.ModeSample(mid,222.8,-1);
        Assert(c.SelectedRound==3,"ignore flicker backwards");
        c.RetryHero();Assert(c.DraftHeroId==0,"explicit rescan");
        c.AcceptHero(15,225);c.AcceptHero(15,225.6);
        Assert(c.DraftHeroId==15,"rescan commits own hero");
        var end=new ModeRead(PlayMode.Unknown,ModeCue.End);
        c.ModeSample(end,230,-1);c.ModeSample(end,230.7,-1);
        Assert(!c.DraftActive&&c.CurrentHero==null&&c.SelectedRound==0&&c.draftChoices.Count==0,"reset between matches");
        c.PreviewOverlay();
        Assert(!c.BrawlStripAllowed&&c.Get<StackPanel>("RegularPreview").Visibility==Visibility.Visible&&
            c.Get<StackPanel>("BrawlPreview").Visibility==Visibility.Collapsed&&c.Get<Border>("ModalCard").Width==740,
            "regular preview restored after a Brawl");
        c.ClosePanel();
        c.draftMode.SelectedIndex=1;
        c.ModeSample(mid,232,-1);c.ModeSample(mid,232.7,-1);
        Assert(c.DraftActive&&c.SelectedRound==2,"round detection in pinned Brawl");
        c.ModeSample(end,234,-1);c.ModeSample(end,234.7,-1);
        Assert(c.AutoMode&&!c.DraftActive&&c.SelectedRound==0,"completed pinned Brawl returns home");
        c.draftMode.SelectedIndex=0;
        var queue=new ModeRead(PlayMode.Brawl,ModeCue.Queue);
        c.AcceptHero(15,235);c.AcceptHero(15,235.5);
        c.ModeSample(queue,236,-1);c.ModeSample(queue,236.7,-1);
        c.AcceptHero(15,237);c.AcceptHero(15,237.6);
        Assert(c.DraftActive&&!c.BrawlStripAllowed&&c.DraftHeroId==0,"queue must not lock a hideout hero");
        c.ModeSample(mid,238,-1);c.ModeSample(mid,238.6,-1);
        c.AcceptHero(13,239);c.AcceptHero(13,239.6);
        Assert(c.DraftHeroId==13,"identify actual match hero after queue");
        c.win.Close();
        Console.WriteLine("Brawl alt-tab recovery, hero lock, round upgrades, item fallback, rescan and mode resets passed");
    }
 }
}
