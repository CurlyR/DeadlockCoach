using System;

namespace LaneCoach {
 partial class Coach {
    void CheckUltimateTracker(){
        var t=new UltimateTracker(ResourceText("ultimate-times.tsv"),builds);
        var ready=new EyeReading{State=EyeState.Ready};
        var hidden=new EyeReading{State=EyeState.Unknown,Remaining=-1};
        Func<double,EyeReading> cooling=f=>new EyeReading{State=EyeState.Cooling,Remaining=f};
        t.Observe(0,ready,400,0);
        Assert(t.Label(0,400,0)=="미확인","unassigned portrait");
        t.Observe(15,ready,400,0);
        t.Observe(15,ready,400,0);
        Assert(t.Label(15,400,0)=="미확인","one ready frame");
        t.Observe(15,ready,400,.6);
        Assert(t.Label(15,400,.6)=="준비"&&t.Label(3,400,.6)=="미확인","independent ready state");
        t.Observe(15,cooling(.52),401,1);
        Assert(t.Label(15,401,1)=="미확인","ready immediately hidden on disagreement");
        t.Observe(15,cooling(.50),402,2);
        Assert(t.Label(15,402,2)=="쿨 약 60초"&&t.Detail(15,402,2).Contains("120초"),"baseline estimate");
        for(int i=3;i<=20;i++)t.Observe(15,cooling(.5),402,i);
        Assert(t.Label(15,402,20)=="쿨 약 60초","pause ignores wall clock");
        t.Observe(15,cooling(-1),403,21);
        Assert(t.Label(15,403,21)=="쿨 중","closed eye but missing ring");
        t.Observe(15,hidden,403,21.5);
        Assert(t.Label(15,403,21.5)=="미확인","locked or obstructed");
        t.Observe(15,ready,404,22);
        Assert(t.Label(15,404,22)=="미확인","reconfirm after obstruction");
        t.Observe(15,ready,405,23);
        Assert(t.Label(15,405,23)=="준비"&&t.Label(15,405,26)=="미확인","stale while paused");
        t.Observe(3,ready,406,27);
        t.Observe(3,ready,407,28);
        Assert(t.Label(3,407,28)=="준비*"&&t.Detail(3,407,28).Contains("충전식"),"conditional ready");
        t.Observe(3,cooling(.5),408,29);
        t.Observe(3,cooling(.5),409,30);
        Assert(t.Label(3,409,30)=="쿨 약 50%","no seconds on charge hero");
        t.Break();
        t.Observe(3,cooling(.5),410,31);
        Assert(t.Label(3,410,31)=="미확인","focus break clears evidence");
        t.Observe(3,cooling(.5),411,32);
        t.Observe(3,cooling(.5),391,33);
        Assert(t.Label(3,391,33)=="미확인","rewound match clock");
        for(int i=0;i<=20;i++){
            double ring=Math.Round((.75-i/80.0)*48)/48;
            t.Observe(15,cooling(ring),500+i,40+i);
        }
        Assert(t.Label(15,520,60)=="쿨 약 40초"&&t.Detail(15,520,60).Contains("원호 변화"),"quantized measured cooldown");
        t.Observe(15,cooling(.90),521,61);
        Assert(t.Label(15,521,61)=="쿨 중","ring jump invalidates estimate");
        t.Observe(15,cooling(0),522,62);
        t.Observe(15,cooling(0),523,63);
        Assert(t.Label(15,523,63)=="쿨 중"&&t.Label(15,524,64)=="쿨 중","timer never grants ready");
        foreach(var h in builds){
            t.Observe(h.Id,cooling(.90),600,70);
            t.Observe(h.Id,cooling(.90),601,71);
            string label=t.Label(h.Id,601,71);
            Assert(label.StartsWith("쿨 약 ")&&label.Length<=8,"compact cooldown "+h.Id);
        }
        t.Reset();
        foreach(var h in builds)Assert(t.Label(h.Id,601,71)=="미확인","new game "+h.Id);
    }
 }
}
