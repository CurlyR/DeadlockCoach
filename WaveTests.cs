using System;
using System.IO;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckWaves(){
        Assert(Waves.Find(null)==0,"no wave on an absent map");
        foreach(int size in new[]{280,421,562,842}){
            using(var map=new D.Bitmap(size,size))
            using(var red=new D.SolidBrush(D.Color.FromArgb(217,77,47)))
            using(var edge=new D.Pen(red,2))
            using(var hero=new D.Pen(D.Color.FromArgb(250,59,10),4)){
                using(var g=D.Graphics.FromImage(map)){
                    g.ScaleTransform(size/424f,size/424f);
                    g.Clear(D.Color.FromArgb(18,22,22));
                    g.DrawLine(edge,70,218,70,266);
                    g.DrawEllipse(hero,202,233,24,24);
                    g.FillPolygon(red,new[]{new D.Point(340,236),new D.Point(349,245),
                        new D.Point(340,254),new D.Point(331,245)});
                    g.FillEllipse(red,67,168,6,6);g.FillEllipse(red,67,182,6,6);
                    g.FillEllipse(red,119,254,6,6);g.FillEllipse(red,129,254,6,6);
                    g.FillEllipse(D.Brushes.White,87,274,6,6);g.FillEllipse(D.Brushes.White,94,284,6,6);
                }
                Assert(Waves.Find(map)==0,"ignore line, portrait, tower, other side, jungle and allies "+size);
                using(var g=D.Graphics.FromImage(map)){
                    g.Clear(D.Color.Black);g.ScaleTransform(size/424f,size/424f);
                    g.FillEllipse(red,66,244,6,6);g.FillEllipse(red,210,241,6,6);
                    g.FillEllipse(red,335,250,6,6);
                }
                Assert(Waves.Find(map)==0,"one dot per lane is insufficient "+size);
                using(var g=D.Graphics.FromImage(map)){
                    g.ScaleTransform(size/424f,size/424f);g.FillEllipse(red,70,256,6,6);
                }
                Assert(Waves.Find(map)==1,"left wave "+size);
                using(var g=D.Graphics.FromImage(map)){
                    g.ScaleTransform(size/424f,size/424f);
                    g.FillEllipse(red,210,252,6,6);g.FillEllipse(red,329,264,6,6);
                }
                Assert(Waves.Find(map)==7,"independent waves in all three lanes "+size);
            }
        }
        int tested=0;
        string[] files={"3860245950","3860253921","3860275398","3860275900","3860308969"};
        int[] expected={6,5,0,0,0};
        for(int i=0;i<files.Length;i++){
            string path=Path.Combine("wavetest",files[i]+".png");
            if(!File.Exists(path))continue;
            using(var frame=new D.Bitmap(path))
                Assert(Waves.Find(frame)==expected[i],"visible wave fixture "+files[i]);
            tested++;
        }
        Console.WriteLine("Wave masks passed synthetic checks and {0} optional map crops",tested);
    }
 }
}
