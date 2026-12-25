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
    void CheckEnhancedRead(){
        const uint cooldown=915014646,superior=3261353684;
        var ids=new uint[]{cooldown,3028234315,1250307611};
        Assert(DraftReader.EnhancedHint("초월클다운",draftNames)==cooldown&&
            DraftReader.EnhancedHint("초원쿨다운",draftNames)==cooldown,"one Korean syllable in a complete title");
        Assert(DraftReader.EnhancedHint("쿨다운",draftNames)==0&&DraftReader.EnhancedHint("초원클다운",draftNames)==0&&
            DraftReader.EnhancedHint("절대쿨다운",draftNames)==0&&DraftReader.EnhancedHint("초월쿨다운",draftNames)==0,
            "no substring, second error or exact title reinterpretation");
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
                Assert(QuickBuy.ConfirmEnhanced(plate,slot,draftNames,cooldown)&&
                    !QuickBuy.ConfirmEnhanced(plate,slot,draftNames,superior),"tinted icon must confirm the same item in each position");
            }
            using(var g=D.Graphics.FromImage(plate))g.Clear(D.Color.DarkCyan);
            Assert(!QuickBuy.ConfirmEnhanced(plate,0,draftNames,cooldown),"flat glow is not an icon");
        }
        Console.WriteLine("Enhanced wheel title, colour overlay and ambiguity checks passed");
        string file=Environment.GetEnvironmentVariable("COACH_COOLDOWN_SAMPLE");
        if(String.IsNullOrEmpty(file))return;
        var c=new Coach();c.Init(false);
        try{
            var reader=new DraftReader();
            using(var screen=new D.Bitmap(file)){
                var score=GameClock.MatchScreen(screen,true);
                Assert(score!=null&&score.Round==3&&score.Countdown,"Baba preparation screen");
                c.ModeSample(score,1,-1);c.ModeSample(score,1.6,-1);
                c.draftHero.SelectedIndex=c.builds.FindIndex(hero=>hero.Id==88)+1;
                foreach(int height in new[]{720,768,900,1080,1200,1440,1600,2160}){
                    int top=(int)(height*.16);
                    using(var frame=height==screen.Height?new D.Bitmap(screen):new D.Bitmap(screen,height*16/9,height))
                    using(var crop=frame.Clone(new D.Rectangle(0,top,frame.Width,(int)(height*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                        var read=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(read!=null&&!read.Broker&&read.Arc&&read.Covered<0&&!read.RetryTitle&&read.Ids.SequenceEqual(ids)&&
                            read.Enhanced.SequenceEqual(new[]{true,false,false}),"enhanced cooldown and both other offers "+height);
                        if(height!=1080)continue;
                        Assert(read.Rerolls==2,"preserve remaining rerolls");
                        c.AcceptDraft(read,2);
                        Assert(c.liveDraft==null,"two OCR sizes are still only one frame");
                        c.AcceptDraft(reader.Image(crop,c.draftNames,c.brokerDraftIds),2.5);
                        Assert(c.liveDraft!=null&&c.coveredDraft==null&&c.BrawlPreparing(2.5)&&c.draftChoices.SequenceEqual(ids)&&
                            c.draftUp.SetEquals(new[]{cooldown})&&c.miniRecommendation.Contains("추천")&&
                            c.SelectedRound==3&&c.DraftHeroId==88,"show the complete Baba recommendation");
                        c.RenderShot(c.DraftLayer(c.liveDraft,88),960,128,"brawl-enhanced-cooldown");
                        using(var g=D.Graphics.FromImage(crop))g.FillRectangle(D.Brushes.DarkSlateGray,460,390,150,151);
                        var covered=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                        Assert(covered==null||covered.Covered==0,"damaged title and missing icon cannot confirm a choice");
                        c.AcceptDraft(covered,3);
                        Assert(c.liveDraft==null,"drop the old recommendation on loss of evidence");
                    }
                }
            }
            Console.WriteLine("Optional Baba round 3 enhanced cooldown screenshot passed at eight sizes");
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
