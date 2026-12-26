using System;
using System.IO;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static void DrawEnhancedTag(D.Graphics g,int slot,string title,D.Color color,int dy){
        int x=960+(slot-1)*426,y=(slot==1?370:616)+dy;
        var saved=g.Save();
        g.TranslateTransform(x,y);g.RotateTransform(-3);
        bool compact=title=="강화";
        using(var brush=new D.SolidBrush(color))
        using(var font=new D.Font(compact?"Malgun Gothic":"Arial",22,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
        using(var align=new D.StringFormat{Alignment=D.StringAlignment.Center,LineAlignment=D.StringAlignment.Center}){
            // Windows Server runners may omit the Korean language pack.
            // Keep the narrow footprint without testing missing-glyph boxes.
            if(compact&&font.Name!="Malgun Gothic"&&font.Name!="맑은 고딕")title="ENH";
            int tip=compact?32:72;
            g.DrawString(title,font,brush,-10,-2,align);
            g.FillPolygon(brush,new[]{new D.Point(tip-11,-2),new D.Point(tip,-14),new D.Point(tip+11,-2),
                new D.Point(tip+4,-2),new D.Point(tip+4,10),new D.Point(tip-4,10),new D.Point(tip-4,-2)});
        }
        g.Restore(saved);
    }
    void CheckEnhancedCatalog(){
        // Tint synthetic contrast cells, without storing screenshots or art.
        // Rotate the samples through the left, top and right slots.
        int count=0;
        using(var plate=new D.Bitmap(1920,734))
        using(var wash=new D.SolidBrush(D.Color.FromArgb(166,0,190,245))){
            foreach(var item in ShopBook.All.Concat(QuickBuy.BrawlShapes)){
                uint id=uint.Parse(item.Id);
                if(!draftNames.ContainsValue(id))continue;
                int slot=count++%3,x=960+(slot-1)*426,y=slot==1?220:466;
                ShapeFixture(plate,item,x,y,132);
                using(var g=D.Graphics.FromImage(plate))g.FillRectangle(wash,x-66,y-66,132,132);
                Assert(QuickBuy.EnhancedIcon(plate,slot,draftNames,0)==id,"enhanced icon without OCR "+item.Id);
            }
        }
        Assert(count==draftItems.Count-brokerDraftIds.Count,"complete non-Broker catalog");
        Console.WriteLine("Enhanced icon fixtures passed for {0} draft items",count);
    }
    void CheckTintedWheel(){
        var ids=new uint[]{915014646,3270001687,3294954488};
        using(var plate=new D.Bitmap(1920,734)){
            for(int i=0;i<3;i++){
                int x=534+i*426,y=i==1?220:466;
                ShapeFixture(plate,ShopBook.ById[ids[i].ToString()],x,y,132);
                // A gradient dominates normal luminance in every slot.
                for(int u=x-66;u<x+66;u++)for(int v=y-66;v<y+66;v++)
                    plate.SetPixel(u,v,D.Color.FromArgb(plate.GetPixel(u,v).R,160+u-x,210));
                using(var g=D.Graphics.FromImage(plate))
                    DrawEnhancedTag(g,i,"ENHANCED",D.Color.FromArgb(63,220,255),0);
                Assert(QuickBuy.DraftIcon(plate,i,draftNames)==0,"tinted fixture must require recovery");
            }
            var reader=new DraftReader();
            var prompt=new DraftReader.Label("다시 굴리기",.5,.745,.04);
            var name=new DraftReader.Label("초월 쿨다운",.278,.77,.04);
            var read=reader.RecoverHeadings(plate,draftNames,brokerDraftIds,new[]{prompt,name},null);
            Assert(read!=null&&read.Covered<0&&read.Ids.SequenceEqual(ids)&&read.Enhanced.All(v=>v),
                "three simultaneous enhanced offers");
            Assert(reader.RecoverHeadings(plate,draftNames,brokerDraftIds,new[]{prompt},null)==null,
                "do not recommend without a matching title");
            var wrong=new DraftReader.Label("저거노트",.50,.435,.04);
            read=reader.RecoverHeadings(plate,draftNames,brokerDraftIds,new[]{prompt,name,wrong},null);
            Assert(read==null||read.Covered==1,"do not overrule a conflicting exact name");
        }
    }
    void CheckEnhancedColourLead(){
        // Mix two healing patterns in red only. Their original interiors
        // still differ. A matching title must not resolve a near tie alone.
        const uint nova=2956256701,other=2947183272;
        using(var plate=new D.Bitmap(1920,734))
        using(var alt=new D.Bitmap(132,132)){
            ShapeFixture(alt,ShopBook.ById[other.ToString()],66,66,132);
            foreach(int mix in new[]{6,9}){
                ShapeFixture(plate,ShopBook.ById[nova.ToString()],1386,466,132);
                for(int x=0;x<132;x++)for(int y=0;y<132;y++){
                    int grey=plate.GetPixel(1320+x,400+y).G;
                    int red=(10*grey+mix*alt.GetPixel(x,y).R)/20;
                    plate.SetPixel(1320+x,400+y,D.Color.FromArgb(red,grey,grey));
                }
                Assert(QuickBuy.EnhancedIcon(plate,2,draftNames,nova)==(mix==6?nova:0u)&&
                    QuickBuy.EnhancedIcon(plate,2,draftNames,other)==0&&QuickBuy.EnhancedIcon(plate,2,draftNames,0)==0,
                    "close red match requires three consistent scores and a title, mix "+mix);
            }
        }
    }
    void CheckEnhancedRead(){
        const uint cooldown=915014646,superior=3261353684;
        var ids=new uint[]{cooldown,3028234315,1250307611};
        Assert(DraftReader.EnhancedHint("초월클다운",draftNames)==cooldown&&
            DraftReader.EnhancedHint("초원쿨다운",draftNames)==cooldown,"one Korean syllable in a complete title");
        Assert(DraftReader.EnhancedHint("쿨다운",draftNames)==0&&DraftReader.EnhancedHint("초원클다운",draftNames)==0&&
            DraftReader.EnhancedHint("절대쿨다운",draftNames)==0&&DraftReader.EnhancedHint("초월쿨다운",draftNames)==0,
            "no substring, second error or exact title reinterpretation");
        Assert(DraftReader.EnhancedHint("시공의들",draftNames)==3270001687&&
            DraftReader.EnhancedHint("시공의손",draftNames)==0&&DraftReader.EnhancedHint("시공의",draftNames)==0&&
            DraftReader.EnhancedHint("폭발강화",draftNames)==0,"short names require a single Hangul component change");
        var shortNames=new System.Collections.Generic.Dictionary<string,uint>{{"반격",1},{"광전사",2},{"시공의돌",3}};
        Assert(DraftReader.EnhancedHint("반걱",shortNames)==1&&DraftReader.EnhancedHint("광전서",shortNames)==2&&
            DraftReader.EnhancedHint("반살",shortNames)==0,"two and three syllable hints");
        shortNames.Add("시공의달",4);
        Assert(DraftReader.EnhancedHint("시공의들",shortNames)==0,"ambiguous vowel substitution");
        var tied=new System.Collections.Generic.Dictionary<string,uint>{{"초월쿨다운",cooldown},{"초월물다운",superior}};
        Assert(DraftReader.EnhancedHint("초월클다운",tied)==0,"two plausible items are not evidence");
        using(var plate=new D.Bitmap(1920,734)){
            foreach(int slot in new[]{0,1,2}){
                int x=960+(slot-1)*426,y=slot==1?220:466;
                ShapeFixture(plate,ShopBook.ById[cooldown.ToString()],x,y,132);
                for(int u=x-66;u<x+66;u++)for(int v=y-66;v<y+66;v++){
                    var r=plate.GetPixel(u,v).R;
                    plate.SetPixel(u,v,D.Color.FromArgb(r,169,210));
                }
                Assert(QuickBuy.EnhancedIcon(plate,slot,draftNames,cooldown)==cooldown&&
                    QuickBuy.EnhancedIcon(plate,slot,draftNames,superior)==0,"tinted icon must confirm the same item in each position");
            }
            using(var g=D.Graphics.FromImage(plate))g.Clear(D.Color.DarkCyan);
            Assert(QuickBuy.EnhancedIcon(plate,0,draftNames,cooldown)==0,"flat glow is not an icon");
        }
        Console.WriteLine("Enhanced wheel title, colour overlay and ambiguity checks passed");
        CheckEnhancedCatalog();CheckTintedWheel();CheckEnhancedColourLead();
        Assert(DraftReader.EnhancedHint("치유의및",draftNames)==2956256701&&
            DraftReader.EnhancedHint("치유의",draftNames)==0,"one initial error, not a truncated title");
        CheckEnhancedScreen("COACH_DECAY_SAMPLE",4,2,new uint[]{3144988365,3270001687,690458959},0,"decay");
        CheckEnhancedScreen("COACH_NOVA_SAMPLE",6,4,new uint[]{2095565695,3585132399,2956256701},2,"nova");
        CheckEnhancedScreen("COACH_COOLDOWN_SAMPLE",88,3,ids,0,"cooldown");
        CheckEnhancedScreen("COACH_WARP_SAMPLE",16,2,new uint[]{2108215830,3270001687,3294954488},1,"warp");
    }
    void CheckEnhancedScreen(string variable,int heroId,int round,uint[] ids,int slot,string item){
        string file=Environment.GetEnvironmentVariable(variable);
        if(String.IsNullOrEmpty(file))return;
        var c=new Coach();c.Init(false);
        try{
            var reader=new DraftReader();
            using(var screen=new D.Bitmap(file)){
                var score=GameClock.MatchScreen(screen,true);
                Assert(score!=null&&score.Round==round&&score.Countdown,item+" preparation screen");
                c.ModeSample(score,1,-1);c.ModeSample(score,1.6,-1);
                c.draftHero.SelectedIndex=c.builds.FindIndex(hero=>hero.Id==heroId)+1;
                foreach(int height in new[]{720,768,900,1080,1200,1440,1600,2160}){
                    int top=(int)(height*.16);
                    using(var frame=height==screen.Height?new D.Bitmap(screen):new D.Bitmap(screen,height*16/9,height))
                    using(var crop=frame.Clone(new D.Rectangle(0,top,frame.Width,(int)(height*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                        var read=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(read!=null&&!read.Broker&&read.Arc&&read.Covered<0&&!read.RetryTitle&&read.Ids.SequenceEqual(ids)&&
                            read.Enhanced.SequenceEqual(new[]{slot==0,slot==1,slot==2}),"enhanced "+item+" and both other offers "+height);
                        if(slot==2)Assert(read.Extras(0).Length==1&&read.Extras(0)[0].Id==1439347412&&
                            !read.Extras(0)[0].Enhanced&&read.Extras(1).Length==0&&read.Extras(2).Length==0,
                            "left bonus stays separate from the enhanced right offer "+height);
                        if(height!=1080)continue;
                        c.CheckDraftPositions(crop,ids,slot,item);
                        if(slot==0)Assert(read.Rerolls==2,"preserve remaining rerolls");
                        if(slot==2){
                            Assert(QuickBuy.EnhancedIcon(crop,slot,c.draftNames,0)==0&&
                                QuickBuy.EnhancedIcon(crop,slot,c.draftNames,1710079648)==0,
                                "weak red evidence needs a correct title");
                        }
                        c.AcceptDraft(read,2);
                        Assert(c.liveDraft==null,"two OCR sizes are still only one frame");
                        c.AcceptDraft(reader.Image(crop,c.draftNames,c.brokerDraftIds),2.5);
                        Assert(c.liveDraft!=null&&c.coveredDraft==null&&c.BrawlPreparing(2.5)&&c.draftChoices.SequenceEqual(ids)&&
                            c.draftUp.SetEquals(new[]{ids[slot]})&&c.miniRecommendation.Contains("추천")&&
                            c.SelectedRound==round&&c.DraftHeroId==heroId,"show the complete recommendation "+item);
                        c.RenderShot(c.DraftLayer(c.liveDraft,heroId),960,128,"brawl-enhanced-"+item);
                        using(var g=D.Graphics.FromImage(crop))g.FillRectangle(D.Brushes.DarkSlateGray,460+426*slot,slot==1?144:390,150,151);
                        var covered=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(covered==null||covered.Covered==slot,"damaged title and missing icon cannot confirm a choice "+item);
                        c.AcceptDraft(covered,3);
                        Assert(c.liveDraft==null,"drop the old recommendation on loss of evidence");
                    }
                }
            }
            Console.WriteLine("Optional {0} round {1} enhanced {2} screenshot passed at eight sizes",heroId==4?"Lady Geist":heroId==16?"Calico":heroId==6?"Abrams":"Baba",round,item);
        }finally{c.win.Close();}
    }
    void CheckDraftEnhanced(){
        CheckEnhancedRead();
        Assert(!DraftEnhanced.Visible(null,0),"no draft image");
        var blue=D.Color.FromArgb(63,220,255);
        foreach(int height in new[]{720,1080,1440,2160}){
            int h=(int)(height*.84)-(int)(height*.16);
            using(var crop=new D.Bitmap(height*16/9,h)){
                using(var g=D.Graphics.FromImage(crop)){
                    g.Clear(D.Color.FromArgb(26,20,36));
                    g.ScaleTransform(h/734f,h/734f);
                    DrawEnhancedTag(g,0,"강화",blue,-5);
                    DrawEnhancedTag(g,1,"ENHANCED",blue,5);
                    DrawEnhancedTag(g,2,"RARE!",D.Color.FromArgb(182,255,227),0);
                }
                Assert(DraftEnhanced.Visible(crop,0)&&DraftEnhanced.Visible(crop,1)&&!DraftEnhanced.Visible(crop,2),
                    "short and long enhancement tags, no Rare boost "+height);
                using(var g=D.Graphics.FromImage(crop)){
                    g.Clear(D.Color.Black);g.ScaleTransform(h/734f,h/734f);
                    DrawEnhancedTag(g,0,"ENHANCED",blue,-96);
                    using(var b=new D.SolidBrush(blue)){
                        g.FillRectangle(b,910,360,100,21);
                        g.FillRectangle(b,544,607,15,17);
                    }
                    DrawEnhancedTag(g,2,"강화",blue,0);
                }
                Assert(!DraftEnhanced.Visible(crop,0)&&!DraftEnhanced.Visible(crop,1)&&DraftEnhanced.Visible(crop,2),
                    "ignore isolated arrow, solid patch and misplaced labels "+height);
                Assert(!DraftEnhanced.Visible(crop,3)&&!DraftEnhanced.Visible(crop,-1),"wheel slots only");
            }
        }
        int count=0;
        foreach(string file in new[]{"draft-0.jpg","draft-1.jpg","draft-2.jpg","draft-6.jpg","draft-8.jpg"}){
            if(!File.Exists(file))continue;
            using(var image=new D.Bitmap(file)){
                int top=(int)(image.Height*.16),w=Math.Min(image.Width,(int)(image.Height*1.78));
                var box=new D.Rectangle((image.Width-w)/2,top,w,(int)(image.Height*.84)-top);
                using(var crop=image.Clone(box,D.Imaging.PixelFormat.Format32bppRgb)){
                    for(int slot=0;slot<3;slot++)
                        Assert(!DraftEnhanced.Visible(crop,slot),"no Enhanced tag on public sample "+file+" slot "+slot);
                }
                count++;
            }
        }
        Console.WriteLine("Draft enhancement tags passed across four resolutions and {0} optional images",count);
    }
 }
}
