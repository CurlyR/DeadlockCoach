using System;
using System.Drawing;
using System.IO;

namespace LaneCoach {
 partial class Coach {
    // Geometry-only fixtures: no HUD images are shipped.
    static Bitmap EyeFixture(double scale,EyeState state,double fill,Color hue){
        int size=(int)Math.Round(22*scale);
        double x0=32+size%2*.5,y0=Math.Round(125*scale)+size*.5;
        var b=new Bitmap(64,(int)Math.Ceiling(162*scale));
        for(int y=(int)(y0-12*scale);y<=y0+12*scale;y++){
            for(int x=0;x<b.Width;x++){
                double dx=(x+.5-x0)/scale,dy=(y+.5-y0)/scale;
                double d=dx*dx+dy*dy;
                var color=Color.FromArgb(27,27,27);
                if(state==EyeState.Ready&&d<=81){
                    if(Math.Abs(dy)>4||d>49||d<8&&d>1)color=Color.AntiqueWhite;
                }
                if(state==EyeState.Cooling){
                    if(Math.Abs(dx)<5.2&&dy>=-4.1&&dy<-1||
                        dy>2&&dy<5&&(Math.Abs(dx)<1.5||Math.Abs(Math.Abs(dx)-4.5)<1))
                        color=Color.Gray;
                }
                double turn=Math.Atan2(dx,-dy)/(2*Math.PI);
                if(turn<0)turn++;
                if(d>79&&d<122&&(fill<0?turn>.2&&turn<.6:turn<fill))color=hue;
                b.SetPixel(x,y,color);
            }
        }
        return b;
    }
    void CheckUltimateEye(){
        Assert(UltimateEye.Read(null,0,1).State==EyeState.Unknown,"no top bar");
        foreach(double s in new[]{2.0/3,5.0/6,1.0,4.0/3,2.0}){
            foreach(var hue in new[]{Color.Goldenrod,Color.CornflowerBlue}){
                using(var b=EyeFixture(s,EyeState.Unknown,.5,hue)){
                    var missing=UltimateEye.Read(b,32,s);
                    Assert(missing.State==EyeState.Unknown&&missing.Remaining<0,"no eye, no state");
                }
                using(var b=EyeFixture(s,EyeState.Ready,0,hue)){
                    var on=UltimateEye.Read(b,32,s);
                    Assert(on.State==EyeState.Ready&&on.Remaining==0,"open eye");
                    Assert(UltimateEye.Read(b,5,s).State==EyeState.Unknown&&
                        UltimateEye.Read(b,32,2*s).State==EyeState.Unknown,"reject clipped badge");
                }
                foreach(double fill in new[]{.25,.5,.75,0,-1}){
                    using(var b=EyeFixture(s,EyeState.Cooling,fill,hue)){
                        var off=UltimateEye.Read(b,32,s);
                        Assert(off.State==EyeState.Cooling,"closed eye "+s);
                        Assert(fill<=0?off.Remaining<0:Math.Abs(off.Remaining+fill-1)<.05,
                            "clockwise arc confidence "+s+" "+fill);
                    }
                }
            }
        }
        string path=Environment.GetEnvironmentVariable("COACH_EYE_SAMPLES");
        int tested=0;
        if(!String.IsNullOrEmpty(path)){
            // Read left-to-right. U includes hidden and obstructed positions.
            string[] frames={"0347-1080 UUUUUUUUUUUU","1036-1080 CCRRCCRRRCCC",
                "1251-1080 RRCRRCRCCRCR","1518-1440 RRRRCRRRRRCR","1539-1080 RCRRRCRRRCRR",
                "1558-1080 CRRRCCRRRRRR","1737-1080 RRCRRCRRCCRR","2619-1080 RRRRRRRRRRRR",
                "2727-1440 UCCCCCCRRRCR","2849-2160 RRCCRCRCCCRC","3051-1080 RRRRRRRCCCCR",
                "3826-1080 CCRCRCCRCRRR","4648-1080 CCCRRCRCURCR"};
            foreach(string row in frames){
                string[] fields=row.Split(' ');
                using(var b=new Bitmap(Path.Combine(path,fields[0]+".png"))){
                    double s=b.Width/1920.0;
                    for(int i=0;i<12;i++){
                        double x=b.Width*.5+s*(i<6?-586+88*i:146+88*(i-6));
                        var eye=UltimateEye.Read(b,x,s);
                        Assert(eye.State.ToString()[0]==fields[1][i],"eye state "+fields[0]+" "+i);
                        if(fields[0]=="2727-1440"&&(i==1||i==5)){
                            Assert(Math.Abs(eye.Remaining-(i==1?.8:.25))<.07,"arc direction");
                        }
                        tested++;
                    }
                }
            }
        }
        Console.WriteLine("Ultimate status, occlusion and cooldown ring checks passed, {0} optional slots",tested);
    }
 }
}
