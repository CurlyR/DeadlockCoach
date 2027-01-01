using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    DraftRead pendingDraft,liveDraft,sourceDraft,coveredDraft;
    bool draftBusy,reviewManual;
    int draftEpoch;
    double nextDraft,nextDraftSweep,lastDraftResponse=-100,pendingAt=-100;
    Window draftOverlay;
    string draftOverlayKey="";
    static bool SameChoices(DraftRead a,DraftRead b){
        return a!=null&&b!=null&&a.Arc==b.Arc&&a.Broker==b.Broker&&a.Ids.SequenceEqual(b.Ids);
    }
    static bool SameDraft(DraftRead a,DraftRead b){
        return SameChoices(a,b)&&a.RewardKey()==b.RewardKey();
    }
    void DropDraftSignal(){
        ClearLaneBroker();
        pendingDraft=liveDraft=coveredDraft=null;pendingAt=-100;
        draftEpoch++;nextDraft=0;
        if(draftOverlay!=null&&draftOverlay.IsVisible)draftOverlay.Hide();
    }
    void ClearLiveDraft(){
        if(liveDraft==null&&pendingDraft==null&&coveredDraft==null)return;
        if(DraftActive&&liveDraft!=null){ShowSkillReminder(18);nextMode=0;}
        DropDraftSignal();
        if(!draftEditing&&!draftHeld)ApplyDraft(null);
        else if(BrowsingDraft)PaintDraft();
    }
    void AcceptDraft(DraftRead read,double at,double received=-1){
        if(read!=null&&read.Broker&&LaneBrokerMode){
            ClearLiveDraft();
            AcceptLaneBroker(read,at,Math.Max(at,received));return;
        }
        if(pendingBrokerOffer!=null)ClearLaneBroker();
        if(read==null||draftMode.SelectedIndex>=2||(!DraftActive&&(!AutoMode||!read.Brawl||!read.Specific||
            read.Broker||read.Ids.All(brokerDraftIds.Contains)))){
            ClearLiveDraft();return;
        }
        // OCR may take longer than one poll. Votes use capture time, while
        // the pending read expires from its arrival, not the start of OCR.
        lastDraftResponse=Math.Max(at,received);
        if(read.Covered>=0){
            if(read.Continues(liveDraft)){
                // Keep exactly the last confirmed set. A tooltip doesn't
                // count as another vote for pending badge or item changes.
                pendingDraft=liveDraft;pendingAt=at;
            }else if(liveDraft!=null||pendingDraft!=null){
                if(draftEditing&&sourceDraft!=null&&!read.Continues(sourceDraft))reviewManual=true;
                ClearLiveDraft();
            }
            coveredDraft=read;nextDraft=at+.4;return;
        }
        coveredDraft=null;
        if(SameChoices(read,liveDraft)&&read.Rerolls<0)read.Rerolls=liveDraft.Rerolls;
        if(!SameDraft(read,pendingDraft)||read.Rerolled(pendingDraft)||at-pendingAt>2.8||at<=pendingAt){
            // The bonus and Enhanced badges can animate in after the names.
            // Don't flash a blank panel while validating a badge-only change.
            if(SameChoices(read,liveDraft)&&!read.Rerolled(liveDraft)){
                pendingDraft=read;pendingAt=at;nextDraft=at+.28;return;
            }
            // Hide the old pick on the first changed sample. Never keep a
            // manual comparison pinned over a newly confirmed set of offers.
            if(draftEditing&&!SameDraft(sourceDraft,read))reviewManual=true;
            ClearLiveDraft();pendingDraft=read;pendingAt=at;nextDraft=at+.28;
            if(draftHeld&&!draftEditing)ApplyDraft(null);
            else if(BrowsingDraft)PaintDraft();
            return;
        }
        if(at-pendingAt<.24)return;
        bool changed=!SameDraft(liveDraft,read);
        // A shared heading such as "Select Items" alone can also appear at the Broker.
        if(!DraftActive&&(!read.Specific||!pendingDraft.Specific)){ClearLiveDraft();return;}
        if(read.Specific&&pendingDraft.Specific||DraftActive&&matchMode.Cue==ModeCue.Queue)ConfirmDraft();
        pendingDraft=liveDraft=read;pendingAt=at;
        if(!changed)return;
        reviewManual=false;ShowSkillReminder(25);
        if(!draftEditing||!SameDraft(sourceDraft,read)){
            draftEditing=false;ApplyDraft(read);
        }else if(BrowsingDraft)PaintDraft();
        RefreshDraft(false);
    }
    void BreakWindowReads(bool active){
        ClearLaneBroker();
        heroSignal.BreakSequence();roundVote=0;nextHeroScan=nextDraft=nextDraftSweep=0;BreakModeReads();
        if(active&&DraftActive)ShowSkillReminder(12);
    }
    void UpdateDraft(bool active,D.Rectangle client,double now){
        // Tab may be seen one tick before focus changes. Preserve the last
        // comparison on the board only. Never restore an unverified live pick.
        if((!active||tabHeld||Blocking&&!BrowsingDraft)&&liveDraft!=null&&!draftEditing&&DraftActive){
            DropDraftSignal();draftHeld=true;miniRecommendation="";
            if(BrowsingDraft)PaintDraft();
        }
        if(BrowsingDraft&&DraftHeroId!=draftHeroId)PaintDraft();
        bool lane=LaneBrokerMode;
        bool eligible=active&&hudOn&&(!Blocking||BrowsingDraft)&&(draftMode.SelectedIndex<2||lane)&&!tabHeld;
        if(pendingBrokerOffer!=null&&(!eligible||!lane||now-brokerResponse>1.8))ClearLaneBroker();
        if(eligible&&draftHeld&&!draftEditing)ApplyDraft(null);
        if(!eligible||(pendingDraft!=null||coveredDraft!=null)&&now-lastDraftResponse>1.8)ClearLiveDraft();
        // Stagger large scans during ordinary play. Never stall a Brawl,
        // a pending choice or recovery from a tooltip.
        bool offers=pendingDraft!=null||coveredDraft!=null||pendingBrokerOffer!=null;
        bool defer=modeBusy&&!offers&&StableLanes(now);
        if(eligible&&!draftBusy&&!defer&&now>=nextDraft){
            draftBusy=true;
            int gen=clock.Generation,epoch=draftEpoch,version=framesVersion;
            var mode=CurrentMode;
            var brokerIds=DraftActive||lane?brokerDraftIds:null;
            // While fighting, check only the small central prompt area.
            // Periodic full reads cover unusual layouts and UI languages.
            bool probe=DraftPrompt.Probe(now,DraftActive,offers,ref nextDraftSweep);
            // Reuse the small prompt probe while a Broker offer may be
            // available. Never schedule a parallel full-screen OCR worker.
            bool watchBroker=lane&&(!clock.FreshAt(now)||clock.Time(now)>=BrokerInterval-30);
            nextDraft=now+(offers?.40:DraftActive?.70:watchBroker?1.0:clock.FreshAt(now)?3.0:1.7);
            ThreadPool.QueueUserWorkItem(delegate{
                var sample=GameClock.ReadDraft(draftNames,brokerIds,probe,lane);
                if(closing)return;
                win.Dispatcher.BeginInvoke(new Action(delegate{
                    draftBusy=false;
                    if(closing||gen!=clock.Generation||epoch!=draftEpoch||version!=framesVersion||mode!=CurrentMode||
                       !hudOn||!foreground||tabHeld||(Blocking&&!BrowsingDraft)||Now-now>1.6)return;
                    AcceptDraft(sample,now,Now);
                }));
            });
        }
        // Counter hints on Tab are independent of minimap recognition.
        bool canDraw=showOnGame&&!mini&&active&&!closing&&(!Blocking||BrowsingDraft);
        bool preparing=canDraw&&eligible&&BrawlPreparing(now);
        if(canDraw&&eligible&&lane&&LaneBrokerShowing)DisplayLaneBroker(client);
        else if(preparing&&!draftEditing&&(liveDraft!=null||coveredDraft!=null))DisplayDraft(client,liveDraft??coveredDraft);
        else if(preparing)DisplayBrawlStrip(client,now);
        else if(canDraw&&tabHeld&&!Blocking&&!DraftActive&&!LowHealth&&!showingRisk&&
                (counterEnemies.Count!=0||counterFocus>=0)){
            if(UsingSkillCounters){DisplaySkillCounters(client);return;}
            var hints=CounterHints(0);
            if(hints.Length>0){
                string text="대응 후보      "+String.Join("       /       ",hints);
                ShowDraftLayer(client,text,800,42,()=>new Border{
                    Background=B("F4132527"),BorderBrush=B("607D70"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9),
                    Padding=new Thickness(16,6,16,6),Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=Text(text,18,gold,true)}});
            }else HideDraftLayer();
        }else HideDraftLayer();
    }
    void HideDraftLayer(){if(draftOverlay!=null&&draftOverlay.IsVisible)draftOverlay.Hide();}
    // GameClock.ActiveClient is in physical desktop pixels, even on a
    // secondary monitor. An open tooltip need not hide any of the icons.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool GetPhysicalCursorPos(out D.Point point);
    static bool OverDraftItem(D.Rectangle client,D.Point cursor){
        if(!client.Contains(cursor))return false;
        double scale=client.Height/1080.0;
        double x=Math.Abs((cursor.X-client.Left-client.Width*.5)/scale);
        double y=(cursor.Y-client.Top)/scale;
        // Include the whole wheel sector, its label and the two smaller
        // bonus icons. The holiday Broker places its side offers higher.
        return x<=212&&y>=234&&y<=613||Math.Abs(x-426)<=212&&y>=412&&y<=851;
    }
    static bool HoveringWheel(D.Rectangle client,bool tooltip=false){
        D.Point cursor;
        return client.Width>=client.Height&&client.Height>0&&
            (tooltip||GetPhysicalCursorPos(out cursor)&&OverDraftItem(client,cursor));
    }
    static Rect DraftHoverBounds(D.Rectangle client){
        // Below the 16–84% OCR strip and to the right of the 530px hero
        // scan. Narrow clients can shrink the strip without moving it up.
        double scale=client.Height/1080.0;
        double w=Math.Min(460*scale,client.Width*.5-300*scale);
        return new Rect(client.Right-24*scale-w,client.Top+918*scale,w,w*72/460);
    }
    void DisplayDraft(D.Rectangle client,DraftRead read){
        int hero=DraftHeroId;
        string key="pick/"+autoHero+"/"+BrawlSelection+"/"+hero+"/"+read.Arc+"/"+RoundLabel+"/"+counterFocus+"/"+skillView+"/"+priorityEnemy+"/"+String.Join(",",counterEnemies)+"/"+
            read.Broker+"/"+read.Covered+"/"+read.RetryTitle+"/"+read.RewardKey();
        if(read.Arc&&HoveringWheel(client,coveredDraft!=null&&!coveredDraft.RetryTitle)){
            ShowDraftLayer(client,"hover/"+key,460,72,()=>BrawlStrip(hero,read,false,true),dock:DraftHoverBounds(client));
        }else if(read.Covered>=0)
            ShowDraftLayer(client,key,960,50,()=>ChoiceHeader(read,new PickAdvice(),hero),false,true);
        else ShowDraftLayer(client,key,read.Ids.Length*320,128,()=>DraftLayer(read,hero),false,true);
    }
    FrameworkElement DraftLayer(DraftRead read,int hero){
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var advice=PickDraft(read.Ids,id=>read.Enhanced[Array.IndexOf(read.Ids,id)],hero,read);
        uint best=advice.Id;
        for(int i=0;i<read.Ids.Length;i++){
            uint id=read.Ids[i];var item=draftItems[id];bool up=read.Enhanced[i],on=id==best;
            var f=DraftFigure(id,up,advice.Cohort);
            string who=advice.Cohort==0?"전체":DraftWho(hero);
            var lines=new StackPanel();
            var subject=DraftPosition(i,read.Arc)+"   "+item.Name+(up?"  강화":"")+(on?"    추천":"");
            var values=who+"   ·   "+(f==null?"집계 없음":f.Grade+"    승률 "+f.Rate+"    "+f.Count.ToString("N0")+"건");
            string reason=CounterKind(id);
            var answer=MatchSkill(id);
            if(answer!=null)reason=LaneName(answer.Hero)+" "+answer.Title+" · "+answer.Method;
            else if(reason!="")reason+=" · "+item.Tip;
            var extras=read.Extras(i);
            string detail=extras.Length>0?BonusLine(extras):reason==""?item.Tip:reason;
            var title=BrawlLine(subject,17,on?green:white);title.Height=21;lines.Children.Add(title);
            var stats=Text(values,14,grey);stats.Height=21;stats.TextTrimming=TextTrimming.CharacterEllipsis;lines.Children.Add(stats);
            var note=BrawlLine(detail,detail.Length>23?13:14,extras.Length>0?green:gold);note.Height=21;lines.Children.Add(note);
            row.Children.Add(new Border{Width=312,Height=72,Margin=new Thickness(4,4,4,2),Padding=new Thickness(11,3,11,3),
                Background=B(on?"FA183D35":"FA132326"),BorderBrush=on?green:grey,BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(9),Child=lines});
        }
        var panel=new StackPanel();
        panel.Children.Add(ChoiceHeader(read,advice,hero));
        panel.Children.Add(row);
        return panel;
    }
    void ShowDraftLayer(D.Rectangle client,string key,int width,int height,Func<FrameworkElement> make,bool skill=false,bool items=false,Rect? dock=null){
        if(draftOverlay==null){
            draftOverlay=new Window{Title="데드락 코치 · 스킬 및 아이템 안내",WindowStyle=WindowStyle.None,
                WindowStartupLocation=WindowStartupLocation.Manual,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
                Background=Brushes.Transparent,ShowActivated=false,IsHitTestVisible=false,Topmost=true,ShowInTaskbar=false,
                Focusable=false,FontFamily=win.FontFamily};
        }
        var handle=new WindowInteropHelper(draftOverlay).EnsureHandle();
        if(!draftOverlay.IsVisible){
            int flags=WindowFlags(handle,ExStyle);
            SetWindowFlags(handle,ExStyle,flags|TransparentToolWindow);
            if((WindowFlags(handle,ExStyle)&TransparentToolWindow)!=TransparentToolWindow)return;
        }
        if(draftOverlayKey!=key){
            draftOverlay.Content=new Viewbox{Child=make(),Stretch=Stretch.Fill};draftOverlayKey=key;
        }
        var src=HwndSource.FromHwnd(handle);if(src==null||src.CompositionTarget==null)return;
        double scale=src.CompositionTarget.TransformToDevice.M11;
        Rect bounds;
        if(dock.HasValue)bounds=dock.Value;
        else{
            double factor=Math.Min(client.Height/1080.0,client.Width*.93/width);
            double left=skill?client.Right-client.Width*.025-width*factor:client.Left+(client.Width-width*factor)/2;
            double top=skill?client.Top+client.Height*.095:items?client.Top+client.Height*.106:
                client.Bottom-client.Height*.04-height*factor;
            bounds=new Rect(left,top,width*factor,height*factor);
        }
        draftOverlay.Width=bounds.Width/scale;draftOverlay.Height=bounds.Height/scale;
        draftOverlay.Left=bounds.Left/scale;draftOverlay.Top=bounds.Top/scale;
        if(!draftOverlay.IsVisible)draftOverlay.Show();
    }
 }
}
