using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;

namespace LaneCoach {
 partial class Coach {
    void CheckMatchModes(){
        var c=new Coach();c.Init(false);
        var standard=new ModeRead(PlayMode.Standard,ModeCue.Queue);
        var ranked=new ModeRead(PlayMode.Ranked,ModeCue.Pregame);
        var draft=new ModeRead(PlayMode.Brawl,ModeCue.Brawl);
        var end=new ModeRead(PlayMode.Unknown,ModeCue.End);
        c.ModeSample(standard,1,-1);c.BreakModeReads();c.ModeSample(standard,2,-1);
        Assert(c.CurrentMode==PlayMode.Unknown,"mode votes cannot bridge alt-tab");
        c.ModeSample(standard,2.65,-1);
        Assert(c.CurrentMode==PlayMode.Standard&&!c.DraftActive&&c.StatsModeLabel=="일반전","standard");
        c.ModeSample(ranked,4,-1);c.ModeSample(null,5,-1);c.ModeSample(ranked,6,-1);
        Assert(c.CurrentMode==PlayMode.Standard,"interrupted votes");
        c.ModeSample(ranked,6.6,-1);c.Shot("mode-ranked");
        Assert(c.CurrentMode==PlayMode.Ranked&&c.StatsModeLabel=="랭크전"&&
            c.Txt("BrokerStamp").Text.Contains("랭크전")&&c.Txt("MainTip").Text.Contains("조합"),"ranked guidance");
        c.OpenMode();c.Shot("mode-menu");c.ClosePanel();
        c.clock.Observe(1499,10,true);c.clock.Observe(1500,11,true);
        Assert(c.clock.Synced,"old match");
        c.ModeSample(ranked,12,-1);c.ModeSample(ranked,12.7,-1);
        Assert(c.CurrentMode==PlayMode.Ranked&&!c.clock.Synced,"new pregame is not lost to previous match clock");
        c.clock.Set(612,true,c.Now);c.campDue[0]=500;c.balance=2700;
        c.ModeSample(draft,14,-1);c.ModeSample(draft,14.8,-1);
        Assert(c.DraftActive&&c.BrowsingDraft&&!c.clock.Manual&&c.campDue[0]==0&&c.balance<0,"brawl switch clears normal data");
        c.BreakModeReads();c.ModeSample(null,230,-1);c.Render(true);c.Shot("mode-brawl");
        Assert(c.DraftActive&&c.Txt("SmTime").Text=="4v4"&&c.Get<Grid>("RegularBody").Visibility==Visibility.Collapsed&&
            c.draftContent.Parent==c.Get<StackPanel>("BrawlHost")&&c.draftContent.ActualHeight<745,"brawl persists between rounds");
        c.Toggle();Assert(!c.clock.Manual,"no timer in brawl");
        c.ModeSample(null,232,8);c.ModeSample(null,235,8);
        Assert(c.DraftActive,"frozen clock is not a lane return");
        c.ModeSample(null,238,11);
        Assert(!c.DraftActive&&c.CurrentMode==PlayMode.Unknown&&c.draftContent.Parent==c.Get<StackPanel>("DraftPane"),"two trusted lane frames");
        c.draftMode.SelectedIndex=4;
        c.ModeSample(draft,240,-1);c.ModeSample(draft,241,-1);
        Assert(!c.DraftActive&&c.CurrentMode==PlayMode.Ranked,"manual override");
        c.draftMode.SelectedIndex=0;
        var sample=new DraftRead{Brawl=true,Ids=new uint[]{2739107182,3696726732,2163598980},Enhanced=new bool[3]};
        c.AcceptDraft(sample,242);c.AcceptDraft(sample,243);
        Assert(!c.DraftActive,"generic broker prompt");
        c.AcceptHero(13,c.Now-.6);c.AcceptHero(13,c.Now);
        c.counterFocus=(int)Threat.Heal;
        sample.Specific=true;c.AcceptDraft(sample,244);c.AcceptDraft(sample,245);
        Assert(c.DraftActive&&c.CurrentHero!=null&&c.counterFocus==(int)Threat.Heal&&c.liveDraft!=null,"confirmed draft retains setup");
        c.OpenCounters();c.ClearLiveDraft();c.ClosePanel();
        Assert(c.draftChoices.Count==0&&c.draftHeading.Text.Contains("0 / 4"),"close modal refreshes brawl board");
        c.ModeSample(end,251,-1);c.ModeSample(end,252,-1);
        Assert(!c.DraftActive&&c.CurrentMode==PlayMode.Unknown&&c.draftChoices.Count==0&&c.counterFocus==-1,"results clear old match");
        c.draftMode.SelectedIndex=2;
        c.ModeSample(draft,253,-1);c.ModeSample(draft,254,-1);
        Assert(!c.AutoMode&&!c.DraftActive,"opt-out");
        c.draftMode.SelectedIndex=0;
        c.hudOn=false;c.ModeSample(standard,255,-1);c.ModeSample(standard,256,-1);
        Assert(c.CurrentMode==PlayMode.Unknown,"respect HUD off");
        c.win.Close();Console.WriteLine("Mode continuity, auto/override, ranked feed, Brawl lifecycle and lane recovery passed");
    }
 }
}
