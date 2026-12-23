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
    DraftRead pendingDraft,liveDraft;
    bool draftBusy,draftAutoPanel;
    int draftEpoch;
    double nextDraft,draftUntil=-100,draftSeen=-100,pendingAt=-100;
    Window draftOverlay;
    string draftOverlayKey="";
    bool DraftActive{get{return draftMode!=null&&(draftMode.SelectedIndex==1||Now<draftUntil);}}
    static bool SameDraft(DraftRead a,DraftRead b){
        return a!=null&&b!=null&&a.Ids.SequenceEqual(b.Ids)&&a.Enhanced.SequenceEqual(b.Enhanced);
    }
    void DropDraftSignal(){
        pendingDraft=liveDraft=null;draftSeen=pendingAt=-100;
        draftEpoch++;nextDraft=0;
        if(draftOverlay!=null&&draftOverlay.IsVisible)draftOverlay.Hide();
    }
    void ClearLiveDraft(){
        if(liveDraft==null&&pendingDraft==null)return;
        DropDraftSignal();
        if(!draftEditing)ApplyDraft(null);
    }
    void AcceptDraft(DraftRead read,double at){
        if(read==null||draftMode.SelectedIndex==2||(!read.Brawl&&draftMode.SelectedIndex==0)){
            ClearLiveDraft();return;
        }
        if(!SameDraft(read,pendingDraft)||at-pendingAt>2.8||at<=pendingAt){
            ClearLiveDraft();pendingDraft=read;pendingAt=at;nextDraft=at+.52;return;
        }
        if(at-pendingAt<.24)return;
        bool changed=!SameDraft(liveDraft,read);
        pendingDraft=liveDraft=read;pendingAt=draftSeen=at;draftUntil=at+12;
        if(!changed)return;
        if(!Blocking&&!mini&&!draftEditing){
            Modal("DraftPane","길거리 난투  ·  아이템 추천",false);draftAutoPanel=true;
        }
        if(!draftEditing)ApplyDraft(read);
        RefreshDraft(false);
    }
    void UpdateDraft(bool active,D.Rectangle client,double now){
        if(draftAutoPanel&&!BrowsingDraft)draftAutoPanel=false;
        if(!hudOn&&draftMode.SelectedIndex==0)draftUntil=-100;
        if(!active&&liveDraft!=null&&!draftEditing&&BrowsingDraft){
            DropDraftSignal();draftHeld=true;PaintDraft();
        }
        if(active&&draftHeld&&!draftEditing)ApplyDraft(null);
        if(draftAutoPanel&&!DraftActive&&!draftHeld){
            if(!draftEditing&&BrowsingDraft)ClosePanel();
            draftAutoPanel=false;
        }
        if(BrowsingDraft&&DraftHeroId!=draftHeroId)PaintDraft();
        bool eligible=active&&hudOn&&!mini&&(!Blocking||BrowsingDraft)&&draftMode.SelectedIndex!=2&&!expandedMap;
        if(!eligible||now-draftSeen>2.3&&liveDraft!=null)ClearLiveDraft();
        if(eligible&&!draftBusy&&now>=nextDraft){
            draftBusy=true;
            int gen=clock.Generation,epoch=draftEpoch,version=framesVersion;
            nextDraft=now+(DraftActive||pendingDraft!=null||BrowsingDraft?.71:clock.FreshAt(now)?5.0:2.0);
            ThreadPool.QueueUserWorkItem(delegate{
                var sample=GameClock.ReadDraft(draftNames);
                if(closing)return;
                win.Dispatcher.BeginInvoke(new Action(delegate{
                    draftBusy=false;
                    if(closing||gen!=clock.Generation||epoch!=draftEpoch||version!=framesVersion||
                       !hudOn||!foreground||mini||expandedMap||(Blocking&&!BrowsingDraft)||Now-now>1.6)return;
                    AcceptDraft(sample,now);
                }));
            });
        }
        // Counter hints can be consulted on Tab even before a map snapshot is available.
        bool canDraw=showOnGame&&!mini&&active&&!closing&&(!Blocking||BrowsingDraft);
        if(canDraw&&eligible&&liveDraft!=null&&!draftEditing)DisplayDraft(client);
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
        string key=hero+"/"+counterFocus+"/"+String.Join(",",counterEnemies)+"/"+
            String.Join(",",read.Ids.Select((id,i)=>id+(read.Enhanced[i]?"+":"")));
        ShowDraftLayer(client,key,read.Ids.Length*320,99,()=>DraftLayer(read,hero));
    }
    FrameworkElement DraftLayer(DraftRead read,int hero){
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        uint best=BestDraft(read.Ids,id=>read.Enhanced[Array.IndexOf(read.Ids,id)],hero);
        for(int i=0;i<read.Ids.Length;i++){
            uint id=read.Ids[i];var item=draftItems[id];bool up=read.Enhanced[i],on=id==best;
            var f=DraftFigure(id,up,hero);
            string who=draftStats.Stat(hero,id,up)==null?"전체":DraftWho(hero);
            var lines=new StackPanel();
            var subject=(i+1)+"   "+item.Name+(up?"  강화":"")+(on?"    추천":"");
            var values=who+"   ·   "+(f==null?"집계 없음":f.Grade+"    승률 "+f.Rate+"    "+f.Count.ToString("N0")+"건");
            string reason=CounterKind(id);
            if(reason!="")reason+=" · "+item.Tip;
            foreach(var line in new[]{Text(subject,19,on?green:white,true),Text(values,16,grey),Text(reason==""?item.Tip:reason,reason.Length>23?13:15,gold)}){
                line.Height=25;line.TextTrimming=TextTrimming.CharacterEllipsis;lines.Children.Add(line);
            }
            row.Children.Add(new Border{Width=312,Height=93,Margin=new Thickness(4,3,4,3),Padding=new Thickness(12,7,12,7),
                Background=B(on?"FA183D35":"FA132326"),BorderBrush=on?green:grey,BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(9),Child=lines});
        }
        return row;
    }
    void ShowDraftLayer(D.Rectangle client,string key,int width,int height,Func<FrameworkElement> make){
        if(draftOverlay==null){
            draftOverlay=new Window{Title="데드락 코치 · 아이템 안내",WindowStyle=WindowStyle.None,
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
        draftOverlay.Left=(client.Left+(client.Width-width*factor)/2)/scale;
        draftOverlay.Top=(client.Bottom-client.Height*.04-height*factor)/scale;
        if(!draftOverlay.IsVisible)draftOverlay.Show();
    }
 }
}
