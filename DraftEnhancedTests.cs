using System;
using System.IO;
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
    void CheckDraftEnhanced(){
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
