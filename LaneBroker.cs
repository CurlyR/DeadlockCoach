using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    // Regular offers share the game's Broker artwork, never Brawl's mode
    // votes, choice board, counters, item grades or skill plan.
    DraftRead pendingBrokerOffer,liveBrokerOffer;
    bool brokerTooltip;
    double brokerAt=-100,brokerResponse=-100;
    bool LaneBrokerShowing{get{return liveBrokerOffer!=null;}}
    bool LaneBrokerMode{get{
        return CurrentMode==PlayMode.Standard||CurrentMode==PlayMode.Ranked||
            AutoMode&&CurrentMode==PlayMode.Unknown&&(clock.Manual||clock.Synced);
    }}
    void ClearLaneBroker(){
        if(liveBrokerOffer!=null)HideDraftLayer();
        liveBrokerOffer=pendingBrokerOffer=null;
        brokerTooltip=false;brokerAt=brokerResponse=-100;
    }
    void AcceptLaneBroker(DraftRead read,double at,double received){
        if(!LaneBrokerMode||read==null||!read.Broker||read.Ids==null||read.Ids.Length!=3){
            ClearLaneBroker();return;
        }
        if(read.Covered>=0){
            // Keep an already confirmed offer only if the other two slots
            // still agree. An unreadable title or reroll invalidates it.
            if(read.Covered>=3||!read.Continues(liveBrokerOffer)){ClearLaneBroker();return;}
            brokerTooltip=true;brokerResponse=received;brokerAt=at;nextDraft=at+.40;return;
        }
        if(BrokerOfferTier(read.Ids)==0){ClearLaneBroker();return;}
        if(!SameChoices(read,pendingBrokerOffer)||read.Rerolled(pendingBrokerOffer)||at<=brokerAt||at-brokerAt>2.8){
            ClearLaneBroker();
            pendingBrokerOffer=read;brokerAt=at;brokerResponse=received;nextDraft=at+.28;return;
        }
        if(at-brokerAt<.24)return;
        if(read.Rerolls<0)read.Rerolls=pendingBrokerOffer.Rerolls;
        bool first=liveBrokerOffer==null;
        liveBrokerOffer=pendingBrokerOffer=read;
        brokerTooltip=false;brokerAt=at;brokerResponse=received;
        if(first)RefreshStats(false);
    }
    string BrokerWinner(DraftRead read,BrokerChoice pick){
        int i=pick.Index;
        if(i<0)return "추천 보류  ·  일부 후보의 승률 자료가 없어요";
        return DraftPosition(i,read.Arc)+"   "+draftItems[read.Ids[i]].Name+"   "+pick.Rates[i].Rate;
    }
    FrameworkElement BrokerOfferLayer(DraftRead read,int hero,bool compact){
        var pick=BestBroker(read.Ids,hero);
        string cohort=StatsModeLabel+"  ·  "+DraftWho(pick.Hero);
        if(hero!=0&&pick.Hero==0)cohort+="  (영웅별 표본 부족)";
        string winner=BrokerWinner(read,pick);
        var stack=new StackPanel();
        if(compact){
            stack.Children.Add(BrawlLine("브로커  ·  "+cohort,15,grey));
            stack.Children.Add(BrawlLine((pick.Index<0?"":"추천   ")+winner,19,green));
            return new Border{Width=460,Height=72,Background=B("F3102023"),BorderBrush=B("47796D"),
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),Padding=new Thickness(14,8,14,6),Child=stack};
        }
        var top=Row(405,-1);top.Height=34;
        Add(top,BrawlLine("브로커   ·   "+cohort,16,grey),0);
        Add(top,BrawlLine((pick.Index<0?"":"승률 1위 추천    ")+winner,19,pick.Index<0?gold:green),1);
        stack.Children.Add(new Border{Width=952,Height=38,Background=B("F3132326"),Padding=new Thickness(14,2,14,2),
            CornerRadius=new CornerRadius(8),Child=top});
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        for(int i=0;i<3;i++){
            bool best=i==pick.Index;
            var f=pick.Rates[i];
            var lines=new StackPanel();
            lines.Children.Add(BrawlLine(DraftPosition(i,read.Arc)+"   "+draftItems[read.Ids[i]].Name+(best?"   추천":""),17,best?green:white));
            string rate=f==null?"집계 없음":"승률 "+f.Rate+"    ·    "+f.Count.ToString("N0")+"건"+(f.Count<50?"   표본 적음":"");
            lines.Children.Add(BrawlLine(rate,15,f!=null&&f.Count<50?gold:grey));
            row.Children.Add(new Border{Width=312,Height=60,Margin=new Thickness(4,4,4,0),Padding=new Thickness(12,6,12,5),
                Background=B(best?"FA183D35":"FA132326"),BorderBrush=best?green:B("597074"),
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Child=lines});
        }
        stack.Children.Add(row);
        return stack;
    }
    void DisplayLaneBroker(D.Rectangle client){
        var read=liveBrokerOffer;
        int hero=ActionHeroId;
        bool compact=HoveringWheel(client,brokerTooltip);
        string key="broker/"+StatsModeLabel+"/"+stats.EventEnd.Ticks+"/"+hero+"/"+read.Arc+"/"+compact+"/"+String.Join(",",read.Ids);
        if(compact)ShowDraftLayer(client,key,460,72,()=>BrokerOfferLayer(read,hero,true),dock:DraftHoverBounds(client));
        else ShowDraftLayer(client,key,960,102,()=>BrokerOfferLayer(read,hero,false),items:true);
    }
 }
}
