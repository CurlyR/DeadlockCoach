using System;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void RoundOffer(D.Bitmap crop,ShopItem item,int x,int y){
        ShapeFixture(crop,item,x,y,132);
        // A different scene shines through each corner of a round icon.
        for(int u=-72;u<72;u++)for(int v=-72;v<72;v++){
            if(u*u+v*v>=65*65)crop.SetPixel(x+u,y+v,(u<0)==(v<0)?D.Color.White:D.Color.Black);
        }
    }
    void CheckBrokerRecovery(){
        var c=new Coach();c.Init(false);
        try{
            var reader=new DraftReader();
            var ids=new uint[]{1248317188,732324797,143512191};
            var entries=QuickBuy.BrokerShapes.ToDictionary(item=>uint.Parse(item.Id));
            var prompt=new[]{new Label("아이템 건너뛰기",.5,.906,.03),new Label("남은 리롤: 0회",.5,.823,.023)};
            DraftRead sample;
            using(var crop=new D.Bitmap(1920,734)){
                ShapeFixture(crop,entries[ids[0]],534,406,132);
                RoundOffer(crop,entries[ids[1]],960,230);
                ShapeFixture(crop,entries[ids[2]],1386,406,132);
                Assert(QuickBuy.DraftIcon(crop,1,c.draftNames,true,true)==ids[1],"round Broker interior");
                sample=DraftReader.Parse(prompt,c.draftNames,crop,c.brokerDraftIds);
                Assert(sample!=null&&sample.Broker&&sample.Ids.SequenceEqual(ids),"mixed square and circular Broker wheel");
                Assert(DraftReader.Parse(prompt,c.draftNames,crop)==null,"do not switch mode based on the Broker");
                using(var g=D.Graphics.FromImage(crop))g.FillRectangle(D.Brushes.Black,880,150,160,160);
                Assert(reader.RecoverHeadings(crop,c.draftNames,c.brokerDraftIds,new Label[0],null)==null,
                    "two icons alone do not establish a draft");
                Assert(reader.RecoverHeadings(crop,c.draftNames,c.brokerDraftIds,
                    prompt.Concat(new[]{new Label("모든 아이템",.5,.1,.03)}).ToArray(),null)==null,"shop guard");
                var retry=reader.RecoverHeadings(crop,c.draftNames,c.brokerDraftIds,prompt,null);
                Assert(retry!=null&&retry.RetryTitle&&retry.Covered==1&&retry.Rerolls==0&&!retry.Continues(sample)&&
                    retry.Ids.SequenceEqual(new uint[]{ids[0],0,ids[2]}),"explicit missing position, no recommendation");
                c.draftMode.SelectedIndex=1;
                c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==64)+1;
                c.ReadRound(3,1);c.ReadRound(3,1.4);
                c.AcceptDraft(retry,2);c.AcceptDraft(retry,2.4);
                Assert(c.liveDraft==null&&c.coveredDraft==retry&&c.draftChoices.Count==0,"never score an incomplete wheel");
                c.RenderShot(c.ChoiceHeader(retry,new PickAdvice(),64),960,50,"brawl-checking");
                using(var g=D.Graphics.FromImage(crop))g.Clear(D.Color.Black);
                RoundOffer(crop,ShopBook.ById["2739107182"],534,466);
                Assert(QuickBuy.DraftIcon(crop,0,c.draftNames)==2739107182,"ordinary round item");
            }
            string file=Environment.GetEnvironmentVariable("COACH_BROKER_SAMPLE");
            if(!String.IsNullOrEmpty(file)){
                using(var screen=new D.Bitmap(file)){
                    foreach(int h in new[]{720,900,1080,1440,2160}){
                        int top=(int)(h*.16);
                        using(var frame=new D.Bitmap(screen,h*16/9,h))
                        using(var crop=frame.Clone(new D.Rectangle(0,top,frame.Width,(int)(h*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                            var current=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                            Assert(current!=null&&current.Broker&&current.Covered<0&&current.Ids.SequenceEqual(ids),
                                "Broker screenshot "+h);
                        }
                    }
                    int y=(int)(screen.Height*.16);
                    using(var crop=screen.Clone(new D.Rectangle(0,y,screen.Width,(int)(screen.Height*.84)-y),D.Imaging.PixelFormat.Format32bppRgb)){
                        sample=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(sample!=null&&sample.Broker&&sample.Ids.SequenceEqual(ids),"native Broker capture");
                        Assert(reader.IsolatedTitles(crop,c.draftNames,true).SequenceEqual(ids),"three isolated Korean headings");
                        using(var g=D.Graphics.FromImage(crop))g.FillRectangle(D.Brushes.DarkSlateGray,888,156,144,151);
                        var recovered=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(recovered!=null&&recovered.Broker&&recovered.Ids.SequenceEqual(ids),"title fallback after removing top icon");
                        Assert(reader.RecoverHeadings(crop,c.draftNames,c.brokerDraftIds,
                            prompt.Concat(new[]{new Label("손난로",.5,.463,.035)}).ToArray(),null)==null,"conflicting heading vetoes recovery");
                    }
                }
                Console.WriteLine("Optional three-item Broker OCR sample passed at five sizes and with a missing icon");
            }
            c.AcceptDraft(sample,3);Assert(c.liveDraft==null,"one frame is not two votes");
            c.AcceptDraft(sample,3.4);
            Assert(c.liveDraft!=null&&c.liveDraft.Broker&&c.draftChoices.SequenceEqual(ids)&&
                c.miniRecommendation.Contains("추천")&&c.SelectedRound==3&&c.DraftHeroId==64,"recovered recommendation for round three");
            c.RenderShot(c.DraftLayer(sample,64),960,128,"brawl-broker-round");
            c.AcceptDraft(null,3.8);Assert(c.liveDraft==null,"dismiss on exit");
            Console.WriteLine("Round icon, missing title, mode guards and Broker recovery passed");
        }finally{c.win.Close();}
    }
 }
}
