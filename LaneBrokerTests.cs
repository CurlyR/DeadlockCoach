using System;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void CheckLaneBroker(){
        var c=new Coach();c.Init(false);
        try{
            var labels=new[]{new Label("브로커",.15,.09,.06),new Label("손난로",.278,.688,.035),
                new Label("방한 부츠",.5,.449,.035),new Label("페퍼민트",.722,.688,.035)};
            var ids=new uint[]{3600916897,2278225876,3165371247};
            var wheel=DraftReader.Parse(labels,c.draftNames,null,c.brokerDraftIds);
            Assert(wheel!=null&&wheel.Arc&&wheel.Broker&&wheel.Ids.SequenceEqual(ids),"regular offer order");
            Assert(DraftReader.BrokerCue(labels,c.draftNames,c.brokerDraftIds)&&
                DraftReader.BrokerCue(labels.Skip(1).ToArray(),c.draftNames,c.brokerDraftIds)&&
                !DraftReader.BrokerCue(new[]{new Label("체력",.5,.5,.04)},c.draftNames,c.brokerDraftIds)&&
                !DraftReader.BrokerCue(labels.Concat(new[]{new Label("모든 아이템",.5,.1,.03)}).ToArray(),c.draftNames,c.brokerDraftIds),
                "Broker cue without shop and without logo");
            c.AcceptDraft(wheel,1);c.AcceptDraft(wheel,1.4);
            Assert(!c.LaneBrokerShowing&&!c.DraftActive,"no queue or live clock");
            var standard=new ModeRead(PlayMode.Standard,ModeCue.Live);
            c.ModeSample(standard,1.6,-1);c.ModeSample(standard,2.1,-1);
            c.lanePicks[0]=13;
            c.AcceptDraft(wheel,3);c.AcceptDraft(wheel,3.1);
            Assert(!c.LaneBrokerShowing,"one frame cannot confirm");
            c.AcceptDraft(wheel,3.4);
            Assert(c.LaneBrokerShowing&&c.CurrentMode==PlayMode.Standard&&c.activePool==c.unrankedPool&&
                c.liveDraft==null&&c.draftChoices.Count==0&&!c.BrokerClaimed(1),"regular offer is not a purchase or a Brawl vote");
            int hero=c.ActionHeroId;
            var pick=c.BestBroker(ids,hero);
            Assert(pick.Index>=0&&pick.Rates[pick.Index].Win==pick.Rates.Max(x=>x.Win)&&
                c.BrokerWinner(wheel,pick).Contains(c.draftItems[ids[pick.Index]].Name),"recommend raw win leader");
            c.RenderShot(c.BrokerOfferLayer(wheel,hero,false),960,102,"broker-live");
            c.RenderShot(c.BrokerOfferLayer(wheel,hero,true),460,72,"broker-live-hover");
            var partial=new DraftRead{Broker=true,Arc=true,Covered=1,Ids=new[]{ids[0],0u,ids[2]}};
            c.AcceptDraft(partial,3.8);Assert(c.LaneBrokerShowing&&c.brokerTooltip,"matching tooltip keeps winner");
            partial.RetryTitle=true;c.AcceptDraft(partial,4.2);
            Assert(!c.LaneBrokerShowing,"uncertain item cannot keep the old result");
            wheel.Rerolls=2;c.AcceptDraft(wheel,4.6);c.AcceptDraft(wheel,5);
            partial.RetryTitle=false;partial.Rerolls=1;c.AcceptDraft(partial,5.4);
            Assert(!c.LaneBrokerShowing,"reroll while hovering drops winner");
            c.AcceptDraft(wheel,6);c.AcceptDraft(wheel,6.4);
            var row=new DraftRead{Broker=true,Ids=ids.Reverse().ToArray(),Enhanced=new bool[3]};
            c.AcceptDraft(row,6.8);Assert(!c.LaneBrokerShowing,"immediate clear on first change");
            c.AcceptDraft(row,7.2);Assert(c.LaneBrokerShowing&&!c.liveBrokerOffer.Arc,"regular row");
            c.tabHeld=true;c.UpdateDraft(true,D.Rectangle.Empty,7.6);c.tabHeld=false;
            Assert(!c.LaneBrokerShowing&&c.pendingBrokerOffer==null,"Tab resets both votes");
            c.draftMode.SelectedIndex=3;c.AcceptDraft(wheel,8);c.AcceptDraft(wheel,8.4);
            Assert(c.LaneBrokerShowing,"fixed Standard");
            c.BreakWindowReads(false);c.BreakWindowReads(true);
            Assert(!c.LaneBrokerShowing&&c.pendingBrokerOffer==null,"focus reset");
            c.AcceptDraft(wheel,9);c.AcceptDraft(wheel,9.5);
            c.draftMode.SelectedIndex=4;
            Assert(!c.LaneBrokerShowing&&c.activePool==c.rankedPool,"ranked switch drops Standard selection");
            c.AcceptDraft(row,10);c.AcceptDraft(row,10.4);
            Assert(c.LaneBrokerShowing&&c.liveDraft==null,"ranked row uses independent data");
            c.nextDraft=500;c.UpdateDraft(true,D.Rectangle.Empty,12.5);
            Assert(!c.LaneBrokerShowing,"stale responses expire");
            c.draftMode.SelectedIndex=2;c.AcceptDraft(wheel,13);c.AcceptDraft(wheel,13.4);
            Assert(!c.LaneBrokerShowing,"recognition disabled");
            c.draftMode.SelectedIndex=0;c.clock.Set(600,true,c.Now);
            c.AcceptDraft(wheel,14);c.AcceptDraft(wheel,14.5);
            Assert(c.LaneBrokerShowing&&c.activePool==c.unrankedPool&&!c.DraftActive,"joined after queue, active lane clock");
            c.ResetMatchData();Assert(!c.LaneBrokerShowing,"match reset");
            string file=Environment.GetEnvironmentVariable("COACH_TOOLTIP_SAMPLE");
            if(!String.IsNullOrEmpty(file)){
                // Only the common wheel crop is input. This screenshot's
                // actual round strip must veto regular mode in the live path.
                using(var screen=new D.Bitmap(file)){
                    int top=(int)(screen.Height*.16);
                    using(var crop=screen.Clone(new D.Rectangle(0,top,screen.Width,(int)(screen.Height*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                        var items=new DraftReader().Image(crop,c.draftNames,c.brokerDraftIds,true);
                        Assert(items!=null&&items.Broker&&items.Ids.SequenceEqual(new uint[]{4163013390,743563447,143512191})&&
                            c.BrokerOfferTier(items.Ids)==3,"common Korean wheel under regular scan budget");
                        c.RenderShot(c.BrokerOfferLayer(items,16,false),960,102,"broker-live-calico");
                    }
                    using(var score=screen.Clone(BrawlHud.ScoreBox(screen.Width,screen.Height),D.Imaging.PixelFormat.Format32bppRgb))
                        Assert(BrawlHud.CroppedRound(score,screen.Height)==3,"do not apply regular stats to a real Brawl HUD");
                }
            }
            Console.WriteLine("Regular Broker recognition, rate overlay, hover, mode isolation and reset passed");
        }finally{c.win.Close();}
    }
 }
}
