using System;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftHover(){
        var c=new Coach();c.Init(false);
        try{
            var ids=new uint[]{2739107182,3696726732,2163598980};
            var plain=new DraftRead{Ids=ids,Enhanced=new bool[3],Brawl=true,Specific=true,Arc=true};
            var rewards=new DraftRead{Ids=ids,Enhanced=new[]{false,true,false},Brawl=true,Specific=true,Arc=true,
                Bonuses=new[]{new[]{new DraftBonus{Id=1548066885}},DraftBonus.None,
                    new[]{new DraftBonus{Id=3633614685},new DraftBonus{Id=4139877411,Enhanced=true}}}};
            var tier5=QuickBuy.BrawlShapes.ToArray();
            Assert(tier5.Length==17&&tier5.All(item=>c.draftItems[uint.Parse(item.Id)].Tier==5&&
                !ShopBook.ById.ContainsKey(item.Id)),"legendary wheel-only shapes");
            using(var crop=new D.Bitmap(1920,734)){
                foreach(var item in tier5){
                    ShapeFixture(crop,item,534,466,132);
                    Assert(QuickBuy.DraftIcon(crop,0,c.draftNames)==uint.Parse(item.Id),"legendary shape "+item.Id);
                }
            }
            c.AcceptDraft(plain,1);c.AcceptDraft(plain,1.4);
            c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==13)+1;c.SetRound(2);
            c.AcceptDraft(rewards,1.8);
            Assert(c.liveDraft==plain&&c.draftChoices.Count==3,"delayed badges don't hide the panel");
            c.AcceptDraft(rewards,2.2);
            Assert(c.liveDraft==rewards&&c.sourceDraft==rewards&&c.draftUp.SetEquals(new[]{ids[1]})&&
                c.BonusLine(rewards.Extras(2)).Contains("강화 추가 활력"),"reward-only confirmation");
            c.counterFocus=(int)Threat.Heal;c.PaintDraft();
            Assert(c.ChoiceText(rewards,13,false).Contains("독성탄  강화"),"enhancement in pick");
            c.RenderShot(c.DraftLayer(rewards,13),960,128,"brawl-rewards");
            c.SetOverlay(true);c.Render(true);c.Shot("brawl-rewards-board");
            Assert(c.draftContent.ActualHeight<745,"reward cards fit");
            c.ChangeDraft(ids[1]);
            var manual=c.ManualComparison();
            Assert(manual!=null&&manual.Extras(1).Length==2&&manual.Extras(1)[1].Enhanced,"manual extras follow IDs");
            var extraCounter=new DraftRead{Ids=manual.Ids,Enhanced=new bool[2],Bonuses=new[]{
                new[]{new DraftBonus{Id=ids[1]}},new[]{new DraftBonus(),new DraftBonus()}}};
            var pick=c.PickDraft(extraCounter.Ids,id=>false,13,extraCounter);
            Assert(pick.Id==ids[0]&&pick.Reason.Contains("추가 지급 독성탄")&&pick.Suffix.Contains("+1개"),
                "known bonus can supply a counter");
            c.counterFocus=-1;c.draftEditing=false;c.ApplyDraft(rewards);
            var sameGrade=c.PickDraft(manual.Ids,id=>false,13,manual);
            Assert(sameGrade.Id==ids[2]&&sameGrade.Reason.Contains("추가 지급 우선"),
                "two bonuses break a tie within the same leading grade");
            var different=new DraftRead{Ids=new[]{ids[0],ids[1]},Enhanced=new[]{false,true},
                Bonuses=new[]{DraftBonus.None,new[]{new DraftBonus{Id=1548066885}}}};
            Assert(c.PickDraft(different.Ids,id=>id==ids[1],13,different).Id==ids[0],
                "a bonus doesn't override a higher grade without a counter");
            for(int hidden=0;hidden<3;hidden++){
                double x=.5+(hidden-1)*426.0/1920;
                var labels=new[]{new Label("Use Re-Roll",.5,.745,.04),new Label("Tier 2",x,.21,.03),
                    new Label("Active effect",x,.34,.024),new Label("40% Damage",x,.42,.03),
                    new Label("Health Regen",x,.52,.03),new Label("Duration 10s",x,.61,.026)};
                using(var crop=new D.Bitmap(1920,734)){
                    for(int i=0;i<3;i++)if(i!=hidden)
                        ShapeFixture(crop,ShopBook.ById[ids[i].ToString()],534+426*i,i==1?220:466,132);
                    Assert(DraftReader.CoveredWheel(labels.Take(2).ToArray(),crop,c.draftNames,c.brokerDraftIds)==null,
                        "no tooltip evidence");
                    Assert(DraftReader.CoveredWheel(labels,crop,c.draftNames,null)==null,"Brawl must already be confirmed");
                    var cover=DraftReader.CoveredWheel(labels,crop,c.draftNames,c.brokerDraftIds);
                    Assert(cover!=null&&!cover.Broker&&cover.Covered==hidden&&cover.Continues(rewards),"covered slot "+hidden);
                    var tooltip=labels.Concat(ids.Select((id,i)=>new Label(c.draftItems[id].Name,
                        .5+(i-1)*426.0/1920,i==1?.435:.770,.032))).ToArray();
                    Assert(DraftReader.Parse(tooltip,c.draftNames,crop,c.brokerDraftIds)==null,
                        "a tooltip stat with an item name must not replace the missing icon");
                    for(int poll=0;poll<12;poll++)c.AcceptDraft(cover,2.6+hidden*5+poll*.4);
                    Assert(c.liveDraft==rewards&&c.draftChoices.SequenceEqual(ids)&&c.liveDraft.Extras(2).Length==2,
                        "long hover keeps the confirmed wheel and rewards");
                }
            }
            var broker=new DraftRead{Ids=new uint[]{3218191344,4278293532,3165371247},Enhanced=new bool[3],Broker=true,Arc=true};
            var partial=new DraftRead{Ids=new uint[]{3218191344,4278293532,0},Enhanced=new bool[3],Broker=true,Arc=true,Covered=2};
            string sample=Environment.GetEnvironmentVariable("COACH_HOVER_SAMPLE");
            if(!String.IsNullOrEmpty(sample)){
                using(var image=new D.Bitmap(sample)){
                    int top=(int)(image.Height*.16);
                    using(var crop=image.Clone(new D.Rectangle(0,top,image.Width,(int)(image.Height*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                        partial=new DraftReader().Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(partial!=null&&partial.Covered==2&&partial.Continues(broker),"occluded Broker OCR and icons");
                    }
                }
                Console.WriteLine("Optional Broker tooltip screenshot passed");
            }
            c.AcceptDraft(partial,18);int epoch=c.draftEpoch;c.AcceptDraft(partial,18.4);
            Assert(c.draftEpoch==epoch,"stable first hover doesn't recreate its prompt");
            Assert(c.liveDraft==null&&c.coveredDraft==partial&&c.draftChoices.Count==0&&c.miniRecommendation=="",
                "no guesses for a wheel first seen under a tooltip");
            c.RenderShot(c.ChoiceHeader(partial,new PickAdvice(),13),960,50,"brawl-covered");
            c.AcceptDraft(broker,19);c.AcceptDraft(broker,19.4);
            c.AcceptDraft(partial,19.8);c.AcceptDraft(partial,20.2);
            Assert(c.liveDraft==broker&&c.draftChoices.SequenceEqual(broker.Ids),"confirmed Broker survives hover");
            var reroll=new DraftRead{Ids=new uint[]{3600916897,4278293532,0},Enhanced=new bool[3],Arc=true,Broker=true,Covered=2};
            c.AcceptDraft(reroll,20.6);
            Assert(c.liveDraft==null&&c.draftChoices.Count==0,"visible reroll overrides tooltip");
            c.AcceptDraft(broker,21);c.AcceptDraft(broker,21.4);c.AcceptDraft(partial,21.8);c.AcceptDraft(null,22.2);
            Assert(c.liveDraft==null&&c.coveredDraft==null&&c.draftChoices.Count==0,"closed wheel clears hover");
            broker.Rerolls=1;partial.Rerolls=0;
            c.AcceptDraft(broker,22.3);c.AcceptDraft(broker,22.6);c.AcceptDraft(partial,22.9);
            Assert(c.liveDraft==null,"reroll count changes even with two matching visible items");
            partial.Rerolls=1;
            c.AcceptDraft(broker,23);c.AcceptDraft(broker,23.4);c.AcceptDraft(partial,23.8);
            c.UpdateDraft(false,D.Rectangle.Empty,24);
            Assert(c.liveDraft==null&&c.coveredDraft==null&&c.draftHeld,"hover doesn't cross focus");
            Console.WriteLine("Brawl rewards, legendary icons, tooltip continuity and rerolls passed");
        }finally{c.win.Close();}
    }
 }
}
