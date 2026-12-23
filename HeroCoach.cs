using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 // Do not select a hero on the strength of one frame, or join votes across Alt+Tab.
 sealed class HeroSignal {
    public int Id {get;private set;}
    int candidate;
    double at=-100,lastGood=-100;
    public void BreakSequence(){candidate=0;at=-100;}
    public void Expire(double now){
        if(now-lastGood>22)Id=0;
    }
    public bool Observe(int id,double now){
        Expire(now);
        if(id<=0){BreakSequence();return false;}
        if(Id==id){lastGood=now;BreakSequence();return false;}
        Id=0;
        if(candidate==id&&now-at>=.20&&now-at<=1.7){
            Id=id;lastGood=now;BreakSequence();return true;
        }
        candidate=id;at=now;return false;
    }
 }

 partial class Coach {
    bool autoHero=true,heroBusy,hotBuild,buildKeyAttempted;
    int heroEpoch;
    double nextHeroScan,heroNoticeUntil,copyMessageUntil;
    string copyMessage="";
    HeroSignal heroSignal=new HeroSignal();
    // A Brawl spectator can show a full teammate skill bar. Once we know
    // our own hero, only explicit re-selection or a match boundary may change it.
    bool BrawlLocked{get{return DraftActive&&heroSignal.Id!=0;}}
    int BrawlSelection{get{return draftHero==null?-1:draftHero.SelectedIndex;}}
    int EffectiveHeroId{get{
        if(DraftActive&&BrawlSelection>0)return BrawlSelection<=builds.Count?builds[BrawlSelection-1].Id:0;
        return heroSignal.Id;
    }}
    BuildHero CurrentHero {get{
        if(DraftActive&&BrawlSelection>0)return BrawlSelection<=builds.Count?builds[BrawlSelection-1]:null;
        if(!hudOn||!autoHero||heroSignal.Id==0)return null;
        return builds.FirstOrDefault(h=>h.Id==heroSignal.Id);
    }}
    void ForgetHero(){
        heroEpoch++;heroSignal=new HeroSignal();
        heroNoticeUntil=copyMessageUntil=nextHeroScan=0;
        BuildHotkey(false);
        RefreshHeroBadge(Now);
    }
    void AcceptHero(int id,double stamp){
        if(BrawlLocked||DraftActive&&(BrawlSelection>0||matchMode.Cue==ModeCue.Queue))return;
        int previous=heroSignal.Id;
        bool found=heroSignal.Observe(id,stamp);
        if(previous!=heroSignal.Id){
            copiedUntil=copyMessageUntil=heroNoticeUntil=0;
            if(found&&CurrentHero!=null){
                heroNoticeUntil=Now+18;
                if(DraftActive)ShowSkillReminder(24);
            }
            RefreshHeroBadge(Now);
        }
    }
    void RefreshHeroBadge(double now){
        if(!BrawlLocked)heroSignal.Expire(now);
        if(now<copiedUntil)return;
        copiedUntil=0;
        var hero=CurrentHero;
        if(followHero&&BrowsingBuilds&&panelHeroId!=EffectiveHeroId){
            panelHeroId=EffectiveHeroId;
            // Let someone reading on the desktop keep the detail panel after HUD expiry.
            ShowHeroes(hero??displayHero);
        }
        var label=Txt("BuildBadge");
        string next=DraftActive?(hero==null?"난투 영웅 가이드":hero.Korean+" · 스킬"):hero==null?"영웅 빌드 번호":hero.Korean+" · "+hero.Choices[0].Id;
        if(label.Text!=next)label.Text=next;
        string tip=DraftActive?"난투 영웅과 스킬 확인 · 빌드 번호는 일반전 기준":hero==null?"영웅별 추천 빌드 번호 찾기 · 코치에서 Ctrl + F":
            hero.Korean+" 자동 인식 · 클릭해서 다른 빌드 보기"+(hotBuild?" · 게임에서 Ctrl + F11로 첫 번호 복사":"");
        if((string)Btn("Builds").ToolTip!=tip)Btn("Builds").ToolTip=tip;
    }
    void UpdateHero(bool active,double now){
        if(!BrawlLocked)heroSignal.Expire(now);
        bool eligible=active&&autoHero&&hudOn&&!BrawlLocked&&(!DraftActive||BrawlSelection==0&&matchMode.Cue!=ModeCue.Queue)&&(!Blocking||BrowsingBuilds||BrowsingDraft)&&!Respawning&&!expandedMap;
        BuildHotkey(eligible&&!Blocking&&!DraftActive&&CurrentHero!=null);
        if(!eligible){heroSignal.BreakSequence();return;}
        if(heroBusy||now<nextHeroScan)return;
        heroBusy=true;
        nextHeroScan=now+(heroSignal.Id==0?.48:now<heroNoticeUntil?1.15:2.4);
        int version=framesVersion,gen=clock.Generation,epoch=heroEpoch;
        ThreadPool.QueueUserWorkItem(delegate{
            int id=GameClock.ReadHero();
            if(closing)return;
            win.Dispatcher.BeginInvoke(new Action(delegate{
                heroBusy=false;
                if(closing||!autoHero||!hudOn||!foreground||(Blocking&&!BrowsingBuilds&&!BrowsingDraft)||Respawning||expandedMap||
                   epoch!=heroEpoch||version!=framesVersion||gen!=clock.Generation||Now-now>1.1)return;
                AcceptHero(id,now);
                if(heroSignal.Id==0&&id>0)nextHeroScan=now+.48;
            }));
        });
    }
    void BuildHotkey(bool enabled){
        if(enabled==buildKeyAttempted||hwnd==IntPtr.Zero)return;
        buildKeyAttempted=enabled;
        if(hotBuild)GameClock.UnregisterHotKey(hwnd,86);
        hotBuild=enabled&&GameClock.RegisterHotKey(hwnd,86,0x4002,0x7A);
    }
    void CopyCurrentBuild(){
        System.Drawing.Rectangle client;
        if(!foreground||Blocking||DraftActive||Respawning||!GameClock.ActiveClient(out client))return;
        var hero=CurrentHero;
        if(hero==null)return;
        string id=hero.Choices[0].Id;
        try{
            Clipboard.SetText(id);
            copyMessage="복사 완료 · "+id;
        }catch(System.Runtime.InteropServices.ExternalException){
            copyMessage="직접 입력 · "+id;
        }
        Txt("BuildBadge").Text=copyMessage;
        copiedUntil=copyMessageUntil=Now+4;
    }
    bool ShowBuildNotice {get{
        return showOnGame&&!mini&&!Blocking&&!closing&&!showingRisk&&!LowHealth&&!Respawning&&!InCombat&&
               !expandedMap&&CurrentHero!=null&&(Now<heroNoticeUntil||Now<copyMessageUntil);
    }}
    string NoticeText(){
        var hero=CurrentHero;
        if(hero==null)return "";
        if(Now<copyMessageUntil)return hero.Korean+"   "+copyMessage;
        return hero.Korean+"   "+hero.Choices[0].Id+(hotBuild?"     Ctrl + F11 복사":"     추천 빌드");
    }
 }
}
