using System;
using System.IO;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    // Valve announced an approximate holiday end. This is a local reminder
    // window only. It never certifies server status or hides the guide.
    static readonly DateTime BrokerStartUtc=new DateTime(2026,12,22,21,54,34,DateTimeKind.Utc);
    static readonly DateTime BrokerStopUtc=new DateTime(2026,12,26,8,0,0,DateTimeKind.Utc);
    const int BrokerInterval=420;
    enum BrokerAlertMode { Auto, On, Off }
    BrokerAlertMode brokerAlertMode;
    bool brokerSaveError=false;

    bool BrokerAlertsEnabled(DateTime utc){
        return brokerAlertMode==BrokerAlertMode.On ||
            (brokerAlertMode==BrokerAlertMode.Auto&&utc>=BrokerStartUtc&&utc<BrokerStopUtc);
    }
    static int BrokerNoticeTier(int seconds){
        int tier=(seconds+30)/BrokerInterval;
        return tier>=1&&tier<=4&&seconds<=tier*BrokerInterval+35?tier:0;
    }
    int BrokerReminder(int seconds){
        // Derive from the current match clock, so focus loss, re-sync and
        // corrections cannot leave a separate wall-clock countdown running.
        int tier=BrokerNoticeTier(seconds);
        if(tier==0||!BrokerAlertsEnabled(DateTime.UtcNow)||!ClockMoving||
           (!clock.Manual&&!clock.FreshAt(Now))||BrokerClaimed(tier))return 0;
        if(showingRisk||returning>=0||LowHealth||QuietMap||MapSuspended||
           rift.Near(seconds)||objectives.Landing(seconds)!=""||CombatHint()!=""||
           (MapAligned&&showMissing&&MissingHint!=""))return 0;
        return tier;
    }
    void PaintBrokerGoal(int seconds,TextBlock left,TextBlock goal){
        int tier=BrokerReminder(seconds);
        if(tier==0)return;
        int due=tier*BrokerInterval-seconds;
        left.Text=due>0?due+"초 후":"무료 1개";
        left.Foreground=gold;
        goal.Text="브로커 T"+tier+(due>0?" · 입고 예정":" · 안전할 때");
    }
    void PaintBrokerTiming(int seconds){
        bool enabled=BrokerAlertsEnabled(DateTime.UtcNow);
        var alerts=Btn("BrokerAlerts");
        alerts.Content=brokerAlertMode==BrokerAlertMode.Auto?"알림 자동":
            brokerAlertMode==BrokerAlertMode.On?"알림 켬":"알림 끔";
        alerts.Foreground=enabled?green:grey;
        alerts.ToolTip=(enabled?"입고 알림이 켜져 있어요.":"입고 알림이 꺼져 있어요.")+
            "\n자동은 한국 시간 2026년 12월 23일 06:54부터 26일 17시까지예요."+
            "\n실제 운영 기간과 다를 수 있어요."+
            "\n누르면 자동 → 켬 → 끔 순서로 바뀌어요."+
            (brokerSaveError?"\n저장에 실패해 이번 실행에만 적용했어요.":"");

        var button=Btn("BrokerBtn");
        int tier=BrokerReminder(seconds);
        int due=tier*BrokerInterval-seconds;
        button.Content=tier==0?"브로커 가이드":"브로커 T"+tier+" · "+(due>0?due+"초 후":"무료");
        button.Foreground=tier==0?green:gold;
        button.ToolTip="브로커 아이템 비교 · 일반전 07:00 / 14:00 / 21:00 / 28:00"+
            (tier>0?"\n안전할 때 브로커를 찾아 아이템 효과를 확인하고 한 개를 고르세요.":"");
    }
    void InitBrokerTiming(){
#if !TEST
        string file=Path.Combine(profileFolder,"broker-alerts.txt");
        try{
            if(File.Exists(file)&&new FileInfo(file).Length<=16){
                string mode=File.ReadAllText(file).Trim();
                if(mode=="on")brokerAlertMode=BrokerAlertMode.On;
                if(mode=="off")brokerAlertMode=BrokerAlertMode.Off;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
        Bind("BrokerAlerts",delegate{
            brokerAlertMode=(BrokerAlertMode)(((int)brokerAlertMode+1)%3);
#if !TEST
            brokerSaveError=true;
            try{
                Directory.CreateDirectory(profileFolder);
                File.WriteAllText(file,brokerAlertMode.ToString().ToLowerInvariant());
                brokerSaveError=false;
            }catch(IOException){}catch(UnauthorizedAccessException){}
#endif
            PaintBrokerTiming(clock.Time(Now));
        });
        PaintBrokerTiming(clock.Time(Now));
    }
 }
}
