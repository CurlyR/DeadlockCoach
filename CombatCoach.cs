using System;
using System.Threading;

namespace LaneCoach {
    sealed class CombatWatch {
        public readonly ReloadMeter Reload=new ReloadMeter();
        double lastHp=-100,lastText=-100,combatUntil=-100;
        int hp=-1,priorSecond=-1;
        string seenEffect="",effect="";
        readonly int[] observed=new int[12],due=new int[12],confirmations=new int[12];
        public void Health(int value,double at){
            if(value<0||value>100)return;
            if(hp>=0&&at>lastHp&&at-lastHp<=1.65&&value>0&&hp-value>=5)
                combatUntil=at+3.25;
            hp=value;lastHp=at;
        }
        public bool Active(double now){return now<combatUntil;}
        public void Observe(CombatText reading,int seconds,double now){
            int dt=seconds-priorSecond;
            bool fresh=reading!=null&&now>lastText&&now-lastText<=2.25&&dt>=0&&dt<=3;
            effect=fresh&&reading.Effect==seenEffect?seenEffect:"";
            seenEffect=reading==null?"":reading.Effect;
            for(int i=0;i<12;i++){
                int current=reading==null?0:reading.Times[i],old=observed[i];
                bool plausible=fresh&&old>0&&current>0&&current<=old&&
                    Math.Abs(old-current-dt)<=1&&Math.Abs(seconds+current-due[i])<=1;
                if(!plausible){confirmations[i]=0;due[i]=seconds+current;}
                else if(old>current)confirmations[i]++;
                observed[i]=current;
            }
            lastText=now;priorSecond=seconds;
        }
        public string Effect(double now){return now-lastText<1.65?effect:"";}
        public string Timer(int seconds,double now){
            if(now-lastText>1.65)return "";
            int best=-1;
            for(int i=0;i<12;i++)if(confirmations[i]>=2&&due[i]>seconds&&
               (best<0||due[i]<due[best]))best=i;
            return best<0?"":(best<6?"아랫줄 ":"윗줄 ")+(best%6+1)+"번 아이템 · "+(due[best]-seconds)+"초";
        }
    }
    static class SoulForecast {
        // Estimate the time to secure the amount at risk, not time to earn
        // additional cash. Recompute from the latest visible total each time.
        public static int Seconds(int amount,int needed,int second,double factor){
            if(amount<=0||amount>99999||needed<=0||needed>amount||second<0||factor<=0)return -1;
            double remaining=amount;
            for(int elapsed=0;elapsed<3600;elapsed++){
                int minute=(second+elapsed)/60;
                double baseRate=1.28*(1+.08*minute);
                remaining-=factor*(baseRate+remaining*.00401);
                if(remaining<=amount-needed)return elapsed+1;
            }
            return -1;
        }
        public static string Estimate(int amount,int need,int second){
            int low=Seconds(amount,need,second,1.75),high=Seconds(amount,need,second,1);
            if(low<0||high<0)return "";
            return high<=low+1?"약 "+high+"초":"약 "+low+"~"+high+"초";
        }
    }
    partial class Coach {
        bool showCombat=true,showReload=true,showEffects=true,showTimers=true,investmentGrid;
        bool combatBusy,ringBusy;
        double nextCombat,nextRing;
        CombatWatch combatWatch=new CombatWatch();
        bool ClockMoving{get{return ClockReady&&(clock.Manual?clock.Running:!clock.Paused);}}
        bool InCombat{get{return showCombat&&hudOn&&foreground&&ClockMoving&&!Respawning&&combatWatch.Active(Now);}}
        bool QuietMap{get{return Respawning||InCombat;}}
        string CombatHint(){
            if(!hudOn||!foreground||!ClockMoving||Respawning)return "";
            double t=Now;
            string effect=showEffects?combatWatch.Effect(t):"";
            if(effect!="")return effect;
            double left=showReload?combatWatch.Reload.Left(t):-1;
            if(left>0)return "재장전 약 "+Math.Max(.1,left).ToString("0.0")+"초 · 엄폐";
            if(InCombat)return "체력 급감 · 교전 주의";
            return "";
        }
        string CooldownHint(int s){
            return showTimers&&hudOn&&foreground&&ClockMoving&&!Respawning?combatWatch.Timer(s,Now):"";
        }
        void ClearCombat(){
            combatWatch=new CombatWatch();nextCombat=nextRing=0;
        }
        void PollCombat(double now){
            if(!hudOn||!foreground||!ClockMoving||Respawning||expandedMap||Blocking)return;
            var receiver=combatWatch;int version=framesVersion,gen=clock.Generation;
            if(!ringBusy&&showReload&&now>=nextRing){
                ringBusy=true;nextRing=now+.13;
                ThreadPool.QueueUserWorkItem(delegate{
                    double fraction=GameClock.ReadRing();
                    if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                        ringBusy=false;
                        if(receiver!=combatWatch||version!=framesVersion||gen!=clock.Generation||
                          !hudOn||!foreground||Respawning||Now-now>.46)return;
                        receiver.Reload.Push(fraction,now);
                    }));
                });
            }
            if(combatBusy||(!showTimers&&!showEffects)||now<nextCombat)return;
            nextCombat=now+.85;combatBusy=true;
            int second=clock.Time(now);
            bool effects=showEffects,timers=showTimers,investment=investmentGrid;
            ThreadPool.QueueUserWorkItem(delegate{
                var result=GameClock.ReadCombat(effects,timers,investment);
                if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                    combatBusy=false;
                    if(receiver!=combatWatch||version!=framesVersion||gen!=clock.Generation||
                       !hudOn||!foreground||Respawning||Now-now>1.25)return;
                    receiver.Observe(result,second,now);
                }));
            });
        }
        string Forecast(int s){
            if(!ClockReady||AtRisk<=0||HasCash&&balance<AtRisk)return "";
            bool goalAtRisk=Shortfall>0;
            string estimate=SoulForecast.Estimate(AtRisk,goalAtRisk?Shortfall:AtRisk,s);
            if(estimate=="")return "";
            return (goalAtRisk?"목표액 확보 ":"전액 확보 ")+estimate;
        }
    }
}
