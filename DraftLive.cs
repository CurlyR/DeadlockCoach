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
    DraftRead pendingDraft,liveDraft,sourceDraft;
    bool draftBusy,reviewManual;
    int draftEpoch;
    double nextDraft,lastDraftResponse=-100,pendingAt=-100;
    Window draftOverlay;
    string draftOverlayKey="";
    static bool SameDraft(DraftRead a,DraftRead b){
        return a!=null&&b!=null&&a.Arc==b.Arc&&a.Broker==b.Broker&&a.Ids.SequenceEqual(b.Ids)&&a.Enhanced.SequenceEqual(b.Enhanced);
    }
    void DropDraftSignal(){
        pendingDraft=liveDraft=null;pendingAt=-100;
        draftEpoch++;nextDraft=0;
        if(draftOverlay!=null&&draftOverlay.IsVisible)draftOverlay.Hide();
    }
    void ClearLiveDraft(){
        if(liveDraft==null&&pendingDraft==null)return;
        if(DraftActive&&liveDraft!=null)ShowSkillReminder(18);
        DropDraftSignal();
        if(!draftEditing&&!draftHeld)ApplyDraft(null);
        else if(BrowsingDraft)PaintDraft();
    }
    void AcceptDraft(DraftRead read,double at,double received=-1){
        if(read==null||draftMode.SelectedIndex>=2||(!DraftActive&&(!AutoMode||!read.Brawl||!read.Specific||
            read.Broker||read.Ids.All(brokerDraftIds.Contains)))){
            ClearLiveDraft();return;
        }
        // OCR may take longer than one poll. Votes use capture time, while
        // the pending read expires from its arrival, not the start of OCR.
        lastDraftResponse=Math.Max(at,received);
        if(!SameDraft(read,pendingDraft)||at-pendingAt>2.8||at<=pendingAt){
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
        heroSignal.BreakSequence();roundVote=0;nextHeroScan=nextDraft=0;BreakModeReads();
        if(active&&DraftActive)ShowSkillReminder(12);
    }
    void UpdateDraft(bool active,D.Rectangle client,double now){
        // Tab may be seen one tick before focus changes. Preserve the last
        // comparison on the board only. Never restore an unverified live pick.
        if((!active||expandedMap||Blocking&&!BrowsingDraft)&&liveDraft!=null&&!draftEditing&&DraftActive){
            DropDraftSignal();draftHeld=true;miniRecommendation="";
            if(BrowsingDraft)PaintDraft();
        }
        if(BrowsingDraft&&DraftHeroId!=draftHeroId)PaintDraft();
        bool eligible=active&&hudOn&&(!Blocking||BrowsingDraft)&&draftMode.SelectedIndex<2&&!expandedMap;
        if(eligible&&draftHeld&&!draftEditing)ApplyDraft(null);
        if(!eligible||pendingDraft!=null&&now-lastDraftResponse>1.8)ClearLiveDraft();
        if(eligible&&!draftBusy&&now>=nextDraft){
            draftBusy=true;
            int gen=clock.Generation,epoch=draftEpoch,version=framesVersion;
            var brokerIds=DraftActive?brokerDraftIds:null;
            nextDraft=now+(pendingDraft!=null?.40:DraftActive?.70:clock.FreshAt(now)?3.0:1.7);
            ThreadPool.QueueUserWorkItem(delegate{
                var sample=GameClock.ReadDraft(draftNames,brokerIds);
                if(closing)return;
                win.Dispatcher.BeginInvoke(new Action(delegate{
                    draftBusy=false;
                    if(closing||gen!=clock.Generation||epoch!=draftEpoch||version!=framesVersion||
                       !hudOn||!foreground||expandedMap||(Blocking&&!BrowsingDraft)||Now-now>1.6)return;
                    AcceptDraft(sample,now,Now);
                }));
            });
        }
        // Counter hints can be consulted on Tab even before a map snapshot is available.
        bool canDraw=showOnGame&&!mini&&active&&!closing&&(!Blocking||BrowsingDraft);
        if(canDraw&&eligible&&liveDraft!=null&&!draftEditing)DisplayDraft(client);
        else if(canDraw&&BrawlStripAllowed)DisplayBrawlStrip(client,now);
        else if(canDraw&&expandedMap&&!Blocking&&!DraftActive&&!LowHealth&&!showingRisk&&
                (counterEnemies.Count!=0||counterFocus>=0)){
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
    void DisplayDraft(D.Rectangle client){
        var read=liveDraft;
        int hero=DraftHeroId;
        string key="pick/"+autoHero+"/"+BrawlSelection+"/"+hero+"/"+read.Arc+"/"+RoundLabel+"/"+counterFocus+"/"+String.Join(",",counterEnemies)+"/"+
            String.Join(",",read.Ids.Select((id,i)=>id+(read.Enhanced[i]?"+":"")));
        ShowDraftLayer(client,key,read.Ids.Length*320,128,()=>DraftLayer(read,hero),false,true);
    }
    FrameworkElement DraftLayer(DraftRead read,int hero){
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var advice=PickDraft(read.Ids,id=>read.Enhanced[Array.IndexOf(read.Ids,id)],hero);
        uint best=advice.Id;
        for(int i=0;i<read.Ids.Length;i++){
            uint id=read.Ids[i];var item=draftItems[id];bool up=read.Enhanced[i],on=id==best;
            var f=DraftFigure(id,up,advice.Cohort);
            string who=advice.Cohort==0?"전체":DraftWho(hero);
            var lines=new StackPanel();
            var subject=DraftPosition(i,read.Arc)+"   "+item.Name+(up?"  강화":"")+(on?"    추천":"");
            var values=who+"   ·   "+(f==null?"집계 없음":f.Grade+"    승률 "+f.Rate+"    "+f.Count.ToString("N0")+"건");
            string reason=CounterKind(id);
            if(reason!="")reason+=" · "+item.Tip;
            foreach(var line in new[]{Text(subject,17,on?green:white,true),Text(values,14,grey),Text(reason==""?item.Tip:reason,reason.Length>23?13:14,gold)}){
                line.Height=21;line.TextTrimming=TextTrimming.CharacterEllipsis;lines.Children.Add(line);
            }
            row.Children.Add(new Border{Width=312,Height=72,Margin=new Thickness(4,4,4,2),Padding=new Thickness(11,3,11,3),
                Background=B(on?"FA183D35":"FA132326"),BorderBrush=on?green:grey,BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(9),Child=lines});
        }
        var panel=new StackPanel();
        panel.Children.Add(ChoiceHeader(read,advice,hero));
        panel.Children.Add(row);
        return panel;
    }
    void ShowDraftLayer(D.Rectangle client,string key,int width,int height,Func<FrameworkElement> make,bool skill=false,bool items=false){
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
        double factor=Math.Min(client.Height/1080.0,client.Width*.93/width);
        draftOverlay.Width=width*factor/scale;draftOverlay.Height=height*factor/scale;
        draftOverlay.Left=(skill?client.Right-client.Width*.025-width*factor:client.Left+(client.Width-width*factor)/2)/scale;
        // Keep item advice above the wheel and the player's ability strip.
        double top=skill?client.Top+client.Height*.095:items?client.Top+client.Height*.106:
            client.Bottom-client.Height*.04-height*factor;
        draftOverlay.Top=top/scale;
        if(!draftOverlay.IsVisible)draftOverlay.Show();
    }
 }
}
