using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D=System.Drawing;
using DI=System.Drawing.Imaging;

namespace LaneCoach {
 partial class Coach {
    // Composite the real corner paths offline, without showing an overlay.
    MapEvidence WithSlotCorners(D.Bitmap map,bool reverse){
        var sites=new Canvas{Width=424,Height=424,RenderTransform=reverse?slotTurn:Transform.Identity};
        BuildSlots(sites,false);
        var stage=new Grid();
        stage.Children.Add(new Image{Source=ViewFrame.From(map),Stretch=Stretch.Fill});
        stage.Children.Add(new Viewbox{Child=sites,Stretch=Stretch.Fill});
        int w=map.Width;
        stage.Measure(new Size(w,w));stage.Arrange(new Rect(0,0,w,w));
        var frame=new RenderTargetBitmap(w,w,96,96,PixelFormats.Pbgra32);
        frame.Render(stage);
        using(var marked=new D.Bitmap(w,w)){
            var bits=marked.LockBits(new D.Rectangle(0,0,w,w),DI.ImageLockMode.WriteOnly,DI.PixelFormat.Format32bppRgb);
            try{frame.CopyPixels(Int32Rect.Empty,bits.Scan0,bits.Stride*w,bits.Stride);}
            finally{marked.UnlockBits(bits);}
            return MapIntelReader.Read(marked);
        }
    }
    void CheckSlotIcons(){
        const int all=(1<<11)-1;
        foreach(bool reverse in new[]{false,true})using(var map=new D.Bitmap(424,424)){
            int side=reverse?1:0;
            Assert(WithSlotCorners(map,reverse).Empty[side]==0,"blank crop has no landmarks");
            for(int kind=0;kind<4;kind++){
                using(var g=D.Graphics.FromImage(map)){
                    g.Clear(D.Color.FromArgb(24,36,32));
                    g.FillPolygon(D.Brushes.Yellow,new[]{new D.Point(68,236),new D.Point(77,245),
                        new D.Point(68,254),new D.Point(59,245)});
                    for(int i=0;i<slotSites.Length;i++){
                        Point p=SoloPosition(i,reverse);
                        int x=(int)p.X,y=(int)p.Y;
                        if(kind==0){
                            g.DrawRectangle(D.Pens.Silver,x-3,y-3,6,6);
                            g.FillRectangle(D.Brushes.Silver,x-1,y-1,2,2);
                        }else if(kind==1){
                            g.FillEllipse(D.Brushes.OrangeRed,x-7,y-7,14,14);
                        }else if(kind==2){
                            g.FillPolygon(D.Brushes.Silver,new[]{new D.Point(x,y-4),
                                new D.Point(x-3,y+1),new D.Point(x+3,y+1)});
                            g.FillRectangle(D.Brushes.Silver,x-3,y+3,7,1);
                        }
                    }
                }
                var ev=WithSlotCorners(map,reverse);
                Assert(ev.Present[side]==(kind==0?all:0)&&ev.Empty[side]==(kind==3?all:0),
                    "eleven vaults, portrait, neutral triangle, clear ground "+side+"/"+kind);
            }
        }
        string[] files={"wavetest/3860245950.png","wavetest/3860253921.png","wavetest/3860275398.png",
            "wavetest/3860275900.png","wavetest/3860308969.png","slots-1080.jpg","slots-1440.jpg"};
        int[] expected={all-4-256,all-4-8-256,0,0,0,3,1+4+8+32+128};
        int tested=0;
        for(int i=0;i<files.Length;i++){
            if(!File.Exists(files[i]))continue;
            using(var screen=new D.Bitmap(files[i])){
                var bounds=new D.Rectangle(0,0,screen.Width,screen.Height);
                if(screen.Width!=screen.Height)bounds=new OverlayLayout(bounds,initialMap).Map;
                using(var map=screen.Clone(bounds,DI.PixelFormat.Format32bppRgb)){
                    int side=i==5?0:1;
                    var plain=MapIntelReader.Read(map);
                    var marked=WithSlotCorners(map,side==1);
                    Assert(plain.Present[side]==expected[i]&&marked.Present[side]==expected[i]&&
                        plain.Empty[side]==marked.Empty[side],"vaults with and without corners "+files[i]);
                    if(i==1)Assert((plain.Empty[side]&256)==0,"portrait covering Club");
                    if(i==2||i==3)Assert(plain.Empty[0]==0&&plain.Empty[1]==0,"offset minimap");
                    if(i==4||i==6)Assert((plain.Empty[side]&2)!=0,"only garage triangle left");
                }
            }
            tested++;
        }
        Console.WriteLine("Vault icon checks passed both directions and {0} optional maps",tested);
    }
 }
}
