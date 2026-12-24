using System;
using System.Drawing;

namespace LaneCoach {
 internal enum EyeState { Unknown, Ready, Cooling }
 internal struct EyeReading {
    internal EyeState State;
    // Fraction of the observed ring still unfilled. Not seconds.
    internal double Remaining;
 }
 internal static class UltimateEye {
    // Top-bar StatusRow starts at y=125, with a 22-pixel badge at 1080p.
    // https://github.com/SteamTracking/GameTracking-Deadlock/blob/master/game/citadel/pak01_dir/panorama/styles/citadel_hud_top_bar.css
    const int Segments=48;
    static readonly EyeReading Unknown=new EyeReading{Remaining=-1};
    struct Probe {
        internal Bitmap Image;
        internal double X,Y,Scale;
        internal Color At(double x,double y){
            return Image.GetPixel((int)Math.Floor(X+Scale*x),(int)Math.Floor(Y+Scale*y));
        }
        static double Luma(Color c){return (c.R+2*c.G+c.B)*.25;}
        // Average mirrored points. A closed eye has a bright cap and
        // three downward lashes. An open eye has two dark side wedges.
        double Pair(double x,double y){return (Luma(At(-x,y))+Luma(At(x,y)))*.5;}
        internal EyeState Shape(out double score){
            score=0;
            double sky=(Pair(1.5,-6.5)+Pair(3.5,-5.5)+Pair(4.5,-5.5))/3;
            double floor=(Pair(1.5,6.5)+Pair(3.5,5.5)+Pair(4.5,5.5))/3;
            double top=(Pair(1.5,-3.5)+Pair(3.5,-2.5)+Pair(4.5,-2.5))/3;
            double wings=(Pair(4.5,-.5)+Pair(4.5,.5)+Pair(3.5,-.5)+Pair(3.5,.5))/4;
            if(Math.Min(sky,floor)>186){
                double iris=(Pair(1.5,-.5)+Pair(1.5,.5)+Pair(.5,-1.5)+Pair(.5,1.5))/4;
                double pupil=(Pair(.5,-.5)+Pair(.5,.5))/2;
                double outside=(Pair(7.5,-6.5)+Pair(7.5,6.5))/2;
                score=iris-pupil+sky+floor-top-wings;
                return wings<104&&iris>158&&iris-pupil>36&&top<146&&outside<178
                    ?EyeState.Ready:EyeState.Unknown;
            }
            if(Math.Max(sky,floor)>145||Math.Abs(sky-floor)>28)return EyeState.Unknown;
            double bg=(sky+floor)/2;
            if(top-bg<18||top>164)return EyeState.Unknown;
            double middle=(Pair(2.5,-1.5)+Pair(.5,-1.5)+Pair(3.5,-1.5))/3;
            double crease=(Pair(.5,1.5)+Pair(1.5,1.5)+Pair(2.5,1.5))/3;
            double lashes=(Pair(.5,3.5)+Pair(.5,4.5)+Pair(4.5,3.5)+Pair(4.5,2.5))/4;
            double gaps=(Pair(2.5,4.5)+Pair(6.5,3.5)+Pair(6.5,-3.5))/3;
            double l=Luma(At(-4.5,3.5))-Luma(At(-6.5,3.5)),r=Luma(At(4.5,3.5))-Luma(At(6.5,3.5));
            score=top+middle+lashes+Math.Min(l,r)-gaps-crease-bg-wings;
            return l>8&&r>8&&middle-bg>19&&middle-crease>11&&lashes-gaps>11&&
                lashes-crease>5&&top-wings>4&&Math.Abs(top-middle)<20&&Math.Abs(bg-gaps)<18
                ?EyeState.Cooling:EyeState.Unknown;
        }
        // The team-coloured arc fills clockwise from twelve o'clock.
        // Reject broken or ambiguous arcs, including nearly full/empty ones.
        internal double Unfilled(){
            int end=0,best=0,balance=0,lit=0,warm=0;
            for(int i=0;i<Segments;i++){
                double a=(i+.5)*2*Math.PI/Segments,x=Math.Sin(a),y=-Math.Cos(a);
                Color inner=At(7.6*x,7.6*y),rim=At(9.9*x,9.9*y);
                double delta=Luma(rim)-Luma(inner);
                bool filled=delta>27&&Math.Abs(rim.R-rim.B)>23;
                if(filled){lit++;if(rim.R>rim.B)warm++;}
                balance+=filled?1:-1;
                if(balance>best){best=balance;end=i+1;}
            }
            int errors=lit-best;
            if(end<4||end>Segments-4||errors>2||Math.Min(warm,lit-warm)>1)return -1;
            return 1.0-(double)end/Segments;
        }
    }

    internal static EyeReading Read(Bitmap top,double cx,double scale){
        if(top==null||!(scale>=.64&&scale<=8)||!(cx>=12*scale&&cx<=top.Width-12*scale)
           ||top.Height<148*scale)return Unknown;
        var p=new Probe{Image=top,X=cx,Y=Math.Round(125*scale)+Math.Round(22*scale)/2,Scale=scale};
        double half=((int)Math.Round(22*scale)%2)*.5;
        double cx0=Math.Round(cx-half)+half;
        // The game rounds each slot to integer pixels. At 1440p the last
        // portrait can be almost 2 pixels away from the scaled position.
        int drift=(int)Math.Ceiling(5*Math.Abs(88*scale-Math.Round(88*scale)));
        double bestScore=double.NegativeInfinity;
        EyeState state=EyeState.Unknown;
        for(int k=-drift;k<=drift;k++){
            p.X=cx0+k;
            if(p.X<11*scale||p.X>top.Width-11*scale)continue;
            double score;
            var next=p.Shape(out score);
            if(next==EyeState.Unknown||score<=bestScore)continue;
            state=next;bestScore=score;cx=p.X;
        }
        p.X=cx;
        if(state==EyeState.Unknown)return Unknown;
        return new EyeReading{State=state,Remaining=state==EyeState.Ready?0:p.Unfilled()};
    }
 }
}
