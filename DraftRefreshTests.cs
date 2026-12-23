using System;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftRefresh(){
        var c=new Coach();c.Init(false);
        try{
            var entries=QuickBuy.BrokerShapes.ToDictionary(item=>uint.Parse(item.Id));
            Assert(entries.Count==67&&c.brokerDraftIds.SetEquals(entries.Keys)&&
                entries.Values.All(item=>!ShopBook.ById.ContainsKey(item.Id)),"separate broker feature catalog");
            foreach(var item in c.brokerItems){
                Assert(c.draftNames[DraftReader.Key(item.Name)]==item.Id&&
                    c.draftNames[DraftReader.Key(item.English)]==item.Id,"broker names "+item.Name);
            }
            var ids=new uint[]{3600916897,2278225876,3165371247};
            DraftRead broker;
            using(var crop=new D.Bitmap(1920,734)){
                ShapeFixture(crop,entries[ids[0]],534,406,132);
                ShapeFixture(crop,entries[ids[1]],960,230,132);
                ShapeFixture(crop,entries[ids[2]],1386,406,132);
                broker=DraftReader.Parse(new DraftReader.Label[0],c.draftNames,crop,c.brokerDraftIds);
                Assert(broker!=null&&broker.Broker&&broker.Arc&&broker.Ids.SequenceEqual(ids),"covered broker titles from three icons");
                Assert(DraftReader.Parse(new DraftReader.Label[0],c.draftNames,crop)==null,"ordinary shop protected");
            }
            var initial=new DraftRead{Ids=new uint[]{2739107182,3696726732,2163598980},Enhanced=new bool[3],
                Arc=true,Brawl=true,Specific=true};
            var reordered=new DraftRead{Ids=initial.Ids.Reverse().ToArray(),Enhanced=new bool[3],Arc=true,Brawl=true,Specific=true};
            c.AcceptDraft(initial,1);c.AcceptDraft(initial,1.4);
            Assert(c.DraftActive&&c.liveDraft!=null&&c.draftChoices.SequenceEqual(initial.Ids),"initial selection");
            c.ChangeDraft(initial.Ids[0]);c.AcceptDraft(initial,1.8);
            Assert(c.draftEditing&&c.draftChoices.Count==2,"intentional edits survive identical reads");
            c.AcceptDraft(broker,2.2);
            Assert(c.CheckingOffers&&c.liveDraft==null&&c.ManualComparison()==null&&c.miniRecommendation.Contains("확인 중"),
                "no stale recommendation while the next item group is pending");
            c.AcceptDraft(null,2.44);
            Assert(c.ManualComparison()==null&&!c.miniRecommendation.Contains("추천")&&c.liveDraft==null,
                "failed OCR cannot resurrect a stale manual suggestion");
            c.AcceptDraft(broker,2.72);c.AcceptDraft(broker,3.05);
            Assert(!c.draftEditing&&c.liveDraft.Broker&&c.draftChoices.SequenceEqual(ids)&&c.draftHeading.Text.Contains("브로커"),
                "manual to broker offer");
            c.AcceptDraft(initial,3.36);c.AcceptDraft(initial,3.66);
            Assert(!c.liveDraft.Broker&&c.draftChoices.SequenceEqual(initial.Ids),"broker back to ordinary");
            c.AcceptDraft(reordered,3.8);Assert(c.CheckingOffers&&c.draftChoices.Count==0,"reordered wheel starts a fresh pair");
            c.AcceptDraft(reordered,4.2);
            Assert(c.liveDraft.Ids.SequenceEqual(reordered.Ids)&&c.draftChoices.SequenceEqual(reordered.Ids),"updated wheel order");
            c.UpdateDraft(false,D.Rectangle.Empty,4.4);
            Assert(c.draftHeld&&c.miniRecommendation=="","held off screen only");
            c.SetOverlay(false);c.nextDraft=500;c.UpdateDraft(true,D.Rectangle.Empty,4.6);
            Assert(!c.draftHeld&&c.liveDraft==null&&c.draftChoices.Count==0,"no stale choices after focus return");
            c.AcceptDraft(broker,5);c.AcceptDraft(broker,5.4);
            c.ReadRound(1,6);c.ReadRound(1,6.5);
            int epoch=c.draftEpoch;
            c.ReadRound(2,7);c.ReadRound(2,7.5);
            Assert(c.draftEpoch!=epoch&&c.draftChoices.Count==0&&c.liveDraft==null&&c.SelectedRound==2,
                "advance invalidates pending OCR and recommendations");
            c.AcceptDraft(initial,8);c.AcceptDraft(initial,8.4);c.nextDraft=500;
            c.UpdateDraft(true,D.Rectangle.Empty,10.4);
            Assert(c.draftChoices.Count==0&&c.miniRecommendation==""&&c.DraftActive,"stale frame expiry preserves Brawl mode");
            c.AcceptDraft(broker,11,12.05);c.nextDraft=500;
            c.UpdateDraft(true,D.Rectangle.Empty,13.01);
            c.AcceptDraft(broker,12.1,13.1);
            Assert(c.liveDraft!=null&&c.liveDraft.Broker,"slow consecutive OCR replies still confirm");
            Console.WriteLine("Broker icon fallback, live refresh, rerolls, manual edits, focus and round turnover passed");
        }finally{c.win.Close();}
    }
 }
}
