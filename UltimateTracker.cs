using System;
using System.Collections.Generic;
using System.IO;

namespace LaneCoach {
 internal sealed class UltimateTracker {
    struct Sample {
        internal int Second;
        internal double Fraction;
    }
    sealed class Track {
        internal int Base,Second;
        internal string Special;
        internal EyeState State;
        internal bool Confirmed,HasRing;
        internal double Last,Fraction,Measured;
        readonly List<Sample> arc=new List<Sample>();

        internal void Clear(){
            State=EyeState.Unknown;
            Confirmed=false;
            ClearRing();
        }
        void ClearRing(){
            arc.Clear();
            Fraction=-1;
            Measured=0;
            HasRing=false;
        }
        // Wall time only limits how long we trust a screenshot.
        internal bool Fresh(int seconds,double now){
            return State!=EyeState.Unknown&&now>=Last&&now-Last<=2.25&&
                   seconds>=Second&&seconds-Second<=3;
        }
        internal void Read(EyeReading eye,int seconds,double now){
            if(seconds<0||(eye.State!=EyeState.Ready&&eye.State!=EyeState.Cooling)){
                Clear();return;
            }
            if(!Fresh(seconds,now)||eye.State!=State)Clear();
            if(State!=EyeState.Unknown&&Last==now)return;
            Confirmed=State==eye.State;
            State=eye.State;
            Last=now;
            Second=seconds;
            double f=eye.Remaining;
            if(State!=EyeState.Cooling||!(f>=0&&f<=1)){
                ClearRing();return;
            }
            // One or two noisy pixels are expected on a 48-sector ring.
            if(Fraction>=0&&(f>Fraction+.05||Fraction-f>.10))ClearRing();
            HasRing=Fraction>=0;
            Fraction=f;
            if(Special!="-")return;
            var point=new Sample{Second=seconds,Fraction=f};
            if(arc.Count>0&&arc[arc.Count-1].Second==seconds)arc[arc.Count-1]=point;
            else arc.Add(point);
            while(seconds-arc[0].Second>36)arc.RemoveAt(0);
            Measured=Fit();
        }
        // Fit the decreasing ring against distinct in-game seconds. Reject
        // short, nearly flat, noisy or implausibly fast/slow observations.
        double Fit(){
            if(arc.Count<9||Second-arc[0].Second<12||arc[0].Fraction-Fraction<.10)return 0;
            double x=0,y=0;
            foreach(var p in arc){x+=p.Second;y+=p.Fraction;}
            x/=arc.Count;y/=arc.Count;
            double xx=0,xy=0,yy=0;
            foreach(var p in arc){
                double dx=p.Second-x,dy=p.Fraction-y;
                xx+=dx*dx;xy+=dx*dy;yy+=dy*dy;
            }
            if(xy>=0||xy*xy<.94*xx*yy)return 0;
            double duration=-xx/xy;
            if(duration<Base*.30||duration>Base*1.30)return 0;
            foreach(var p in arc)
                if(Math.Abs(p.Fraction-y+(p.Second-x)/duration)>.03)return 0;
            return duration;
        }
    }

    readonly Dictionary<int,Track> heroes=new Dictionary<int,Track>();
    internal UltimateTracker(string data,List<BuildHero> builds){
        foreach(string line in data.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
            if(line.StartsWith("#"))continue;
            string[] f=line.Split('\t');
            int id,cd;
            if(f.Length!=3||!int.TryParse(f[0],out id)||!int.TryParse(f[1],out cd)||
               id<=0||cd<=0||cd>999||string.IsNullOrWhiteSpace(f[2])||heroes.ContainsKey(id))
                throw new InvalidDataException("Invalid ultimate cooldown");
            heroes.Add(id,new Track{Base=cd,Special=f[2]});
        }
        if(heroes.Count!=builds.Count||builds.Exists(h=>!heroes.ContainsKey(h.Id)))
            throw new InvalidDataException("Ultimate hero mismatch");
    }
    internal void Break(){foreach(var t in heroes.Values)t.Clear();}
    internal void Reset(){Break();}
    internal void Observe(int heroId,EyeReading eye,int seconds,double now){
        Track t;
        if(heroes.TryGetValue(heroId,out t))t.Read(eye,seconds,now);
    }
    Track Current(int heroId,int seconds,double now){
        Track t;
        if(!heroes.TryGetValue(heroId,out t))return null;
        if(!t.Fresh(seconds,now))t.Clear();
        return t;
    }
    internal string Label(int heroId,int seconds,double now){
        var t=Current(heroId,seconds,now);
        if(t==null||!t.Confirmed)return "미확인";
        if(t.State==EyeState.Ready)return t.Special=="-"?"준비":"준비*";
        if(!t.HasRing)return "쿨 중";
        bool percent=t.Special!="-";
        double value=percent?100*t.Fraction:t.Fraction*(t.Measured>0?t.Measured:t.Base)-(seconds-t.Second);
        int rounded=5*(int)Math.Round(value/5,MidpointRounding.AwayFromZero);
        return rounded<=0||rounded>999?"쿨 중":"쿨 약 "+rounded+(percent?"%":"초");
    }
    internal string Detail(int heroId,int seconds,double now){
        var t=Current(heroId,seconds,now);
        if(t==null)return "미확인";
        string note="기본 쿨타임 "+t.Base+"초 · 아이템과 강화에 따라 달라져요.";
        if(t.Special!="-")note+="\n"+t.Special+" · 준비*는 HUD 표시만 확인해요. 실제 사용 조건은 달라요.";
        if(!t.Confirmed)return note+"\n미해금이거나 표시가 불분명하면 미확인으로 남겨요.";
        if(t.State==EyeState.Ready)return note+"\n상단 초상화의 준비 표시를 연속으로 확인했어요.";
        if(!t.HasRing)return note+"\n쿨타임 중이지만 남은 비율은 확인되지 않아요.";
        if(t.Special!="-")return note+"\n원호에서 읽은 남은 비율만 표시해요.";
        return note+"\n"+(t.Measured>0?"원호 변화 속도":"기본 쿨타임")+"와 남은 비율로 추정한 값이에요. (5초 단위)";
    }
 }
}
