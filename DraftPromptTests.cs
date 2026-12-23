using System;
using System.IO;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftPrompt(){
        double next=0;
        int sweeps=0;
        for(int n=0;n<20;n++)if(!DraftPrompt.Probe(n*.75,true,false,ref next))sweeps++;
        Assert(sweeps==4,"a silent battle still gets a periodic full check");
        Assert(!DraftPrompt.Probe(15.1,true,true,ref next)&&!DraftPrompt.Probe(15.5,true,true,ref next),
            "live, pending and covered drafts never wait for a prompt");
        foreach(int h in new[]{720,900,1080,1440,2160}){
            var box=DraftPrompt.Box(h*16/9,h);
            Assert(box.Width*box.Height<.11*h*1.77*h*.68,"small prompt crop");
            using(var area=new D.Bitmap(box.Width,box.Height)){
                using(var g=D.Graphics.FromImage(area)){
                    g.Clear(D.Color.AntiqueWhite);
                    Assert(!DraftPrompt.Visible(area),"flat light field is not a label");
                    g.Clear(D.Color.DarkSlateGray);
                    Assert(!DraftPrompt.Visible(area),"dark field is not a label");
                    g.ScaleTransform(area.Width/320f,area.Height/420f);
                    for(int i=-7;i<=7;i++)g.FillRectangle(D.Brushes.AntiqueWhite,157+11*i,250,6,23);
                }
                Assert(DraftPrompt.Visible(area),"centred reroll cue "+h);
            }
        }
        int tested=0;
        foreach(string file in new[]{Environment.GetEnvironmentVariable("COACH_HOVER_SAMPLE"),
                Environment.GetEnvironmentVariable("COACH_BROKER_SAMPLE"),"draft-1.jpg","draft-2.jpg","draft-6.jpg"}){
            if(String.IsNullOrEmpty(file)||!File.Exists(file))continue;
            using(var image=new D.Bitmap(file)){
                foreach(int h in new[]{720,1080,1440,2160}){
                    int w=(int)Math.Round(h*image.Width/(double)image.Height);
                    using(var frame=new D.Bitmap(image,w,h))
                    using(var crop=frame.Clone(DraftPrompt.Box(w,h),D.Imaging.PixelFormat.Format32bppRgb))
                        Assert(DraftPrompt.Visible(crop),"selection cue "+tested+" at "+h);
                }
            }
            tested++;
        }
        Console.WriteLine("Small draft probe, periodic sweeps and {0} optional selection samples passed",tested);
    }
 }
}
