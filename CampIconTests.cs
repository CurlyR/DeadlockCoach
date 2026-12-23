using System;
using System.IO;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    static void DrawCampSample(D.Graphics g,int index,bool flip,int tier){
        var center=jungle[index].At(flip);
        int x=(int)Math.Round(center.X),y=(int)Math.Round(center.Y)+1-tier;
        using(var brush=new D.SolidBrush(D.Color.FromArgb(151,174,166))){
            g.FillRectangle(brush,x-1,y-4,2,2);
            g.FillRectangle(brush,x-2,y-2,4,2);
            g.FillRectangle(brush,x-3,y,6,1);
            for(int i=1;i<=tier;i++)g.FillRectangle(brush,x-3,y+i*3,6,1);
        }
    }
    void CheckCampIcons(){
        Assert(ReadCampIcons(null,false).All(x=>x==0),"missing camp crop");
        using(var wrong=new D.Bitmap(424,368))
            Assert(ReadCampIcons(wrong,true).All(x=>x==0),"partial map cannot clear camps");
        foreach(bool flip in new[]{false,true})using(var map=new D.Bitmap(424,424)){
            Assert(ReadCampIcons(map,flip).All(x=>x==0),"blank crop cannot clear camps");
            using(var g=D.Graphics.FromImage(map)){
                g.Clear(D.Color.FromArgb(28,25,18));
                DrawCampSample(g,0,flip,0);
                foreach(int x in new[]{214,258})g.FillRectangle(D.Brushes.OrangeRed,x-4,38,9,9);
                foreach(int x in new[]{169,215})g.FillRectangle(D.Brushes.Ivory,x-4,376,9,9);
            }
            var early=ReadCampIcons(map,flip);
            Assert(early[0]==1&&early[1]==-1&&early[4]==0,"only one small camp left before 5:00");
            using(var g=D.Graphics.FromImage(map)){
                foreach(int i in new[]{1,2,3,4,5,6,7,8,10,13,17,26,27,28,29,30,31,39})
                    DrawCampSample(g,i,flip,jungle[i].Tier);
                DrawCampSample(g,32,flip,0);
                var square=jungle[21].At(flip);
                g.DrawRectangle(D.Pens.Silver,(int)square.X-3,(int)square.Y-3,6,6);
                g.FillRectangle(D.Brushes.Silver,(int)square.X-1,(int)square.Y-1,2,2);
            }
            var seen=ReadCampIcons(map,flip);
            foreach(int i in new[]{0,1,2,3,4,5,6,7,8,10,13,17,26,27,28,29,30,31,39})
                Assert(seen[i]==1,"native triangle and tier bars "+i+" flip="+flip);
            Assert(seen[21]==0&&seen[32]==0,"vault square and small triangle in large camp");
            using(var g=D.Graphics.FromImage(map)){
                var cover=jungle[4].At(flip);
                g.FillEllipse(D.Brushes.OrangeRed,(int)cover.X-11,(int)cover.Y-11,22,22);
                var clear=jungle[29].At(flip);
                g.FillRectangle(D.Brushes.Black,(int)clear.X-9,(int)clear.Y-9,18,18);
            }
            seen=ReadCampIcons(map,flip);
            Assert(seen[4]==0&&seen[29]==-1&&seen[30]==1,"portrait, clear and remaining camp");
        }
        int count=0;
        foreach(int height in new[]{1080,1440}){
            var path="slots-"+height+".jpg";
            if(!File.Exists(path))continue;
            using(var source=new D.Bitmap(path)){
                var layout=new OverlayLayout(new D.Rectangle(0,0,source.Width,source.Height),initialMap);
                using(var map=source.Clone(layout.Map,D.Imaging.PixelFormat.Format32bppRgb)){
                    bool flip=height==1440;
                    var seen=ReadCampIcons(map,flip);
                    Assert(seen.Count(x=>x==1)>=24&&seen[2]==1&&seen[4]==1&&seen[30]==1,
                        "minimap triangles and mixed garage camp "+height);
                    Assert(ReadCampIcons(map,!flip).All(x=>x==0),"wrong camp orientation "+height);
                    count++;
                }
            }
        }
        foreach(string name in new[]{"3860245950","3860253921","3860275398","3860275900","3860308969"}){
            var path=Path.Combine("wavetest",name+".png");
            if(!File.Exists(path))continue;
            using(var map=new D.Bitmap(path)){
                var seen=ReadCampIcons(map,true);
                if(name=="3860275398"||name=="3860275900")
                    Assert(seen.All(x=>x==0),"scaled or offset minimap "+name);
                else Assert(seen.Count(x=>x==1)>=22&&seen.Count(x=>x<0)>0,"live and missing camps "+name);
                count++;
            }
        }
        Console.WriteLine("Camp icons: tiers, cover, orientation and {0} optional minimaps passed",count);
    }
 }
}
