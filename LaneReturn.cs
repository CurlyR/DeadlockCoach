using System;
using System.Drawing;

namespace LaneCoach {
 // Keep the last lane actually occupied while the player farms between
 // lanes. Do not interpret a missing eye, the spawn room or a pause as a roam.
 sealed class LaneReturn {
    int home=-1,maybe=-1,laneHits,waveHits,active=-1;
    double entered=-100,last=-100,firstWave=-100,until=-100;
    readonly double[] quiet={-100,-100,-100};
    public int Alert(double now){return now<until&&now-last<.85?active:-1;}
    public void Clear(){
        home=maybe=active=-1;laneHits=waveHits=0;entered=last=until=-100;
    }
    // Approximate zipline centers on the 424-unit HUD. A narrower band
    // than Movement.Side keeps a nearby jungle camp out of the lane.
    internal static double LaneX(int side,double y){
        double offset=Math.Max(-1,Math.Min(1,(y-212)/38));
        if(side==1)return y<165?235:y>265?193:214;
        double bend=Math.Max(0,Math.Abs(y-212)-40)*.68;
        return (side==0?78+bend:350-bend)-9*offset;
    }
    public void Step(PointF me,int waves,int forced,double now){
        if(now-last>.85||now<last)Clear();
        last=now;
        double x=me.X*424,y=me.Y*424;
        if(x<1||x>423||y<120||y>314){
            active=maybe=-1;laneHits=waveHits=0;return;
        }
        int nearest=Movement.Side(me);
        if(nearest>=0&&Math.Abs(x-LaneX(nearest,y))>18)nearest=-1;
        if(nearest!=maybe){maybe=nearest;laneHits=0;}
        if(forced>=0||nearest>=0&&++laneHits>=3){
            int chosen=forced>=0?forced:nearest;
            if(home!=chosen){active=-1;waveHits=0;}
            home=chosen;entered=now;
        }
        bool away=home>=0&&now-entered<35&&Math.Abs(x-LaneX(home,y))>=25;
        if(!away||(waves&(1<<home))==0){
            active=-1;waveHits=0;return;
        }
        if(waveHits++==0)firstWave=now;
        if(waveHits>=3&&now-firstWave>=.45&&now>=quiet[home]){
            active=home;until=now+6;quiet[home]=now+24;
        }
    }
 }
}
