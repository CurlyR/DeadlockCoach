using System;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void CheckBrokerDraft(){
        var c=new Coach();c.Init(false);
        try{
            var ids=new uint[]{3600916897,2278225876,3165371247};
            Assert(c.brokerDraftIds.Count==67&&ids.All(c.brokerDraftIds.Contains),"broker catalog");
            Func<Label[],DraftRead> parse=labels=>DraftReader.Parse(labels,c.draftNames,null,c.brokerDraftIds);
            var wheel=new[]{
                new Label("브로커",.14,.075,.06),
                new Label("페퍼민트",.722,.688,.040),
                new Label("방한 부츠",.500,.449,.040),
                new Label("손난로",.278,.688,.040)};
            var read=parse(wheel);
            Assert(read!=null&&read.Broker&&read.Arc&&read.Ids.SequenceEqual(ids)&&
                !read.Enhanced.Any(x=>x),"Korean seasonal wheel in game order");
            var plain=parse(wheel.Skip(1).ToArray());
            Assert(plain!=null&&plain.Broker&&plain.Ids.SequenceEqual(ids),"broker logo without readable text");
            var original=parse(new[]{
                new Label("Hand Warmers",.278,.770,.04),new Label("Snow Boots",.5,.435,.04),
                new Label("Peppermint",.722,.770,.04)});
            Assert(original!=null&&original.Broker&&original.Arc&&original.Ids.SequenceEqual(ids),"original wheel with broker offers");
            var row=new[]{
                new Label("The Broker's Offer",.5,.12,.05),
                new Label("Hand Warmers",.26,.49,.04),new Label("Snow Boots",.5,.49,.04),
                new Label("Peppermint",.74,.49,.04)};
            var horizontal=parse(row);
            Assert(horizontal!=null&&horizontal.Broker&&!horizontal.Arc&&horizontal.Ids.SequenceEqual(ids),"English broker row");
            var wrapped=parse(new[]{
                new Label("브로커의 제안",.16,.07,.04),
                new Label("눈삽",.278,.688,.04),new Label("선물 교환",.5,.449,.04),
                new Label("너도 여기 있으면",.722,.672,.036),new Label("좋을 텐데",.722,.711,.036)});
            Assert(wrapped!=null&&wrapped.Broker&&wrapped.Ids.SequenceEqual(new uint[]{2868007498,2970038317,401807582}),
                "wrapped broker item name");
            Assert(parse(wheel.Take(3).ToArray())==null,"incomplete broker offer");
            Assert(parse(wheel.Concat(new[]{new Label("모든 아이템",.25,.22,.04)}).ToArray())==null&&
                parse(row.Concat(new[]{new Label("Quick Buy",.15,.26,.04)}).ToArray())==null,
                "normal shop controls override broker captions");
            var mixed=(Label[])wheel.Clone();mixed[3]=new Label("급속 사격",.278,.688,.04);
            Assert(parse(mixed)==null,"ordinary item in seasonal wheel");

            var unconfirmed=DraftReader.Parse(wheel,c.draftNames,null,null);
            Assert(unconfirmed==null||!unconfirmed.Specific,"broker offers cannot identify the game mode");
            c.AcceptDraft(read,1);c.AcceptDraft(read,1.5);
            Assert(!c.DraftActive&&c.liveDraft==null,"no brawl switch from broker offers alone");
            c.draftMode.SelectedIndex=1;
            c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==13)+1;
            c.SetRound(1);
            var heroPick=c.PickDraft(ids,id=>false,13);
            var allPick=c.PickDraft(ids,id=>false,0);
            Assert(heroPick.Cohort==13&&allPick.Cohort==0&&ids.Contains(heroPick.Id)&&ids.Contains(allPick.Id)&&
                c.draftStats.Stat(13,heroPick.Id,false).Score>=0&&c.draftStats.Stat(0,allPick.Id,false).Score>=0,
                "broker offers ranked in hero and global brawl cohorts");
            var sparse=c.brokerDraftIds.First(id=>{
                var h=c.draftStats.Stat(13,id,false);var a=c.draftStats.Stat(0,id,false);
                return (h==null||h.Score<0)&&a!=null&&a.Score>=0;
            });
            var pool=new[]{ids[0],ids[1],sparse};
            var fallback=c.PickDraft(pool,id=>false,13);
            Assert(fallback.Cohort==0&&pool.Contains(fallback.Id),"sparse broker item uses one global cohort");
            c.AcceptDraft(read,3);
            Assert(c.liveDraft==null,"one broker frame is insufficient");
            c.AcceptDraft(plain,3.5);
            Assert(c.liveDraft!=null&&c.liveDraft.Broker&&c.draftChoices.SequenceEqual(ids)&&
                c.miniRecommendation.Contains(c.draftItems[heroPick.Id].Name),"broker recommendation after two consistent frames");
            c.RenderShot(c.DraftLayer(read,13),960,128,"brawl-broker");
            c.AcceptDraft(wrapped,4);
            Assert(c.liveDraft==null&&c.draftChoices.Count==0,"new offers remove previous recommendation");
            if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1"){
                var reader=new DraftReader();
                foreach(bool korean in new[]{true,false}){
                    using(var image=new D.Bitmap(3840,1468)){
                        using(var g=D.Graphics.FromImage(image))
                        using(var font=new D.Font(korean?"Malgun Gothic":"Arial",64,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                        using(var center=new D.StringFormat{Alignment=D.StringAlignment.Center,LineAlignment=D.StringAlignment.Center}){
                            g.Clear(D.Color.FromArgb(26,38,43));
                            g.DrawString(korean?"브로커":"The Broker",font,D.Brushes.White,550,122,center);
                            for(int i=0;i<ids.Length;i++){
                                var item=c.draftItems[ids[i]];
                                g.DrawString(korean?item.Name:item.English,font,D.Brushes.White,1068+852*i,i==1?659:1010,center);
                            }
                        }
                        var sample=reader.Image(image,c.draftNames,c.brokerDraftIds);
                        Assert(sample!=null&&sample.Arc&&sample.Broker&&sample.Ids.SequenceEqual(ids),
                            "Windows OCR seasonal broker wheel "+(korean?"Korean":"English"));
                    }
                }
            }
            Console.WriteLine("Broker wheel, row, mode guard, reroll and brawl scores passed");
        }finally{c.win.Close();}
    }
 }
}
