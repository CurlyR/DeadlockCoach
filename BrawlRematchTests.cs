using System;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckBrawlRematch(){
        ModeRead third,opening;
        using(var image=ScoreSample(1080,1,1))third=GameClock.MatchScreen(image);
        string file=Environment.GetEnvironmentVariable("COACH_NEXT_SAMPLE");
        int hero=64;
        using(var image=String.IsNullOrEmpty(file)?ScoreSample(1080,0,0):new D.Bitmap(file)){
            opening=GameClock.MatchScreen(image,true);
            Assert(opening!=null&&opening.Scoreboard&&opening.Round==1&&ReadScoreCrop(image)==1,
                "opening score in the full client and small probe");
            if(!String.IsNullOrEmpty(file)){
                hero=HeroReader.ReadViewport(image.Width,image.Height,box=>image.Clone(box,D.Imaging.PixelFormat.Format32bppRgb));
                Assert(hero==64,"Drifter skill bar in the new match");
                Console.WriteLine("Optional rematch frame passed: Drifter, round 1, 0-0");
            }
        }
        var c=new Coach();c.Init(false);
        c.ModeSample(third,1,-1);c.ModeSample(third,1.6,-1);
        c.AcceptHero(2,2);c.AcceptHero(2,2.5);
        Assert(c.BrawlLocked&&c.DraftHeroId==2&&c.SelectedRound==3&&
            c.CurrentUpgrades(2,false).Contains("번개 폭탄"),"Seven locked in round 3");

        // A teammate's abilities, OCR captions and interrupted votes are insufficient.
        var caption=new ModeRead(PlayMode.Brawl,ModeCue.Brawl,1);
        c.ModeSample(caption,3,-1);c.ModeSample(caption,3.6,-1);
        c.ModeSample(opening,4,-1);c.ModeSample(caption,4.6,-1);
        c.ModeSample(opening,5,-1);c.ModeSample(null,5.5,-1);
        c.ModeSample(opening,6,-1);c.ModeSample(opening,11,-1);
        c.BreakWindowReads(false);c.BreakWindowReads(true);
        c.ModeSample(opening,12,-1);c.ModeSample(third,12.6,-1);
        c.AcceptHero(hero,13);c.AcceptHero(hero,13.5);
        Assert(c.DraftHeroId==2&&c.SelectedRound==3,"no false reset across focus loss or noisy frames");

        var offers=new DraftRead{Ids=new uint[]{2739107182,3696726732,2163598980},
            Enhanced=new[]{true,false,false},Arc=true,Brawl=true,Specific=true};
        c.AcceptDraft(offers,14);c.AcceptDraft(offers,14.5);
        Assert(c.liveDraft!=null&&c.draftChoices.Count==3&&c.draftUp.Count==1,"old choices visible");
        int gen=c.clock.Generation,epoch=c.draftEpoch,frames=c.framesVersion;
        c.ModeSample(opening,15,-1);c.ModeSample(opening,15.1,-1);
        Assert(c.DraftHeroId==2&&c.SelectedRound==3&&c.liveDraft!=null,"wait for independent score samples");
        c.ModeSample(ModeRead.FromScore(1),15.6,-1);
        Assert(c.DraftActive&&c.AutoMode&&c.BrawlStripAllowed&&c.SelectedRound==1&&c.DraftHeroId==0&&
            !c.BrawlLocked&&c.nextHeroScan==0&&c.nextDraftSweep==0,"same mode, new match, ready to rescan");
        Assert(c.clock.Generation!=gen&&c.framesVersion!=frames&&c.draftEpoch!=epoch&&c.liveDraft==null&&
            c.pendingDraft==null&&c.sourceDraft==null&&c.draftChoices.Count==0&&c.draftUp.Count==0&&
            c.miniRecommendation==""&&!c.skillTitle.Text.Contains("번개 폭탄"),"discard old results and outstanding reads");

        c.AcceptHero(hero,16);Assert(c.DraftHeroId==0,"require a second hero reading");
        c.AcceptHero(hero,16.5);c.UpdateDraft(false,D.Rectangle.Empty,16.6);c.PaintMode();
        Assert(c.BrawlLocked&&c.DraftHeroId==64&&c.skillHero.Text.Contains("드리프터")&&
            c.skillRound.Text.Contains("1R")&&c.skillRound.Text.Contains("6점")&&
            c.skillTitle.Text.Contains("할퀴기 2단계")&&c.Txt("SmTip").Text.Contains("드리프터"),
            "Drifter opener on the board and mini view");
        c.RenderShot(c.BrawlStrip(c.DraftHeroId,null,false),460,105,"brawl-rematch");
        c.AcceptDraft(offers,17);c.AcceptDraft(offers,17.5);
        c.ModeSample(opening,18,-1);c.ModeSample(opening,18.6,-1);
        Assert(c.DraftHeroId==64&&c.liveDraft!=null,"same first round keeps new offers and hero");

        c.draftMode.SelectedIndex=1;
        c.ModeSample(third,20,-1);c.ModeSample(third,20.6,-1);
        c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==2)+1;c.SetRound(4);
        c.ModeSample(opening,21,-1);c.ModeSample(opening,21.6,-1);
        Assert(c.DraftActive&&!c.AutoMode&&c.SelectedRound==1&&c.manualRound==0&&
            c.DraftHeroId==0&&c.BrawlSelection==0,"keep pinned Brawl mode but clear match selections");
        c.win.Close();
        Console.WriteLine("Consecutive Brawls, hero unlock, scoreboard debounce and draft reset passed");
    }
 }
}
