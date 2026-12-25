using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using D=System.Drawing;

namespace LaneCoach {
 static partial class GameClock {
    internal static InvestmentRead ReadInvestment(IntPtr game,D.Rectangle client,InvestmentRead showing){
        var box=InvestmentReader.Box(client.Width,client.Height);
        if(box.IsEmpty||game==IntPtr.Zero)return null;
        IntPtr old=IntPtr.Zero;
        try{
            D.Rectangle current;
            if(GetForegroundWindow()!=game||!ActiveClient(out current)||current!=client)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            using(var crop=ReadPart(game,client.X+box.X,client.Y+box.Y,box.Width,box.Height)){
                if(GetForegroundWindow()!=game)return null;
                return InvestmentReader.Read(crop,box,client.Height,showing);
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }

 partial class Coach {
    Window investmentWindow;
    InvestmentRead pendingInvestment,visibleInvestment;
    bool investmentBusy;
    double lastInvestment=-100;
    bool InvestmentEnabled{
        get{return tabHeld&&hudOn&&showOnGame&&!DraftActive&&!mini&&!Blocking&&!closing;}
    }
    void HideInvestment(){
        pendingInvestment=visibleInvestment=null;
        if(investmentWindow!=null&&investmentWindow.IsVisible)investmentWindow.Hide();
    }
    bool ConfirmInvestment(InvestmentRead sample,double now){
        if(sample==null||!InvestmentEnabled){HideInvestment();return false;}
        bool confirmed=sample.Same(pendingInvestment)&&now>lastInvestment&&now-lastInvestment<=.55;
        if(!confirmed)HideInvestment();
        pendingInvestment=sample;lastInvestment=now;
        return confirmed;
    }
    void UpdateInvestment(bool active,D.Rectangle client,double now){
        if(!active||!InvestmentEnabled){HideInvestment();return;}
        if(now-lastInvestment>.55)HideInvestment();
        if(investmentBusy)return;
        var game=GameClock.GameHandle();
        if(game==IntPtr.Zero){HideInvestment();return;}
        int version=framesVersion;
        var prior=visibleInvestment;
        investmentBusy=true;
        ThreadPool.QueueUserWorkItem(delegate{
            var sample=GameClock.ReadInvestment(game,client,prior);
            if(closing)return;
            win.Dispatcher.BeginInvoke(new Action(delegate{
                investmentBusy=false;
                D.Rectangle current;
                if(closing||!foreground||version!=framesVersion||Now-now>.4||
                   GetAsyncKeyState(0x09)>=0||GameClock.GameHandle()!=game||
                   !GameClock.ActiveClient(out current)||current!=client){
                    HideInvestment();return;
                }
                if(ConfirmInvestment(sample,now))DisplayInvestment(sample,client);
            }));
        });
    }
    void DisplayInvestment(InvestmentRead sample,D.Rectangle client){
        if(investmentWindow==null){
            investmentWindow=new Window{Title="데드락 코치 · 투자 보너스",WindowStyle=WindowStyle.None,
                WindowStartupLocation=WindowStartupLocation.Manual,ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=Brushes.Transparent,ShowActivated=false,
                IsHitTestVisible=false,ShowInTaskbar=false,Topmost=true,Focusable=false,FontFamily=win.FontFamily};
        }
        var handle=new WindowInteropHelper(investmentWindow).EnsureHandle();
        if(!investmentWindow.IsVisible){
            SetWindowFlags(handle,ExStyle,WindowFlags(handle,ExStyle)|TransparentToolWindow);
            if((WindowFlags(handle,ExStyle)&TransparentToolWindow)!=TransparentToolWindow)return;
        }
        var src=HwndSource.FromHwnd(handle);
        if(src==null||src.CompositionTarget==null)return;
        if(!sample.Same(visibleInvestment)){
            investmentWindow.Content=new Viewbox{Stretch=Stretch.Fill,Child=InvestmentCard(sample.Category,sample.Tier)};
        }
        double scale=src.CompositionTarget.TransformToDevice.M11;
        investmentWindow.Width=sample.Card.Width/scale;investmentWindow.Height=sample.Card.Height/scale;
        investmentWindow.Left=(client.Left+sample.Card.X)/scale;
        investmentWindow.Top=(client.Top+sample.Card.Y)/scale;
        if(!investmentWindow.IsVisible)investmentWindow.Show();
        visibleInvestment=sample;
    }
 }
}
