using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using D=System.Drawing;
namespace LaneCoach {
 sealed class WalletSample {
     public int Height,Amount=-1;
     public BitmapSource Strip;
     public bool NoEngine;
 }
 static partial class GameClock {
     static SoulReader cash;
     // The wallet must still update when the match timer or minimap cannot be read.
     public static WalletSample Wallet(Region zone,bool calibrated,bool clockActive) {
         IntPtr old=IntPtr.Zero;
         try{
             IntPtr game=ForegroundGame();
             if(game==IntPtr.Zero)return null;
             old=SetThreadDpiAwarenessContext(new IntPtr(-4));
             Rect rc;Point origin=new Point();
             if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref origin)||rc.R<600||rc.B<400)return null;
             int h=rc.B;
             using(var strip=ReadPart(game,origin.X,origin.Y+(int)Math.Round(.75*h),(int)Math.Round(.27*h),(int)Math.Round(.17*h))){
                 if(GetForegroundWindow()!=game)return null;
                 WalletSample data=RecognizeWallet(strip,h,zone,calibrated,clockActive);
                 return GetForegroundWindow()==game?data:null;
             }
         }catch(Exception){return null;}
         finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
     }
     public static WalletSample RecognizeWallet(D.Bitmap strip,int h,Region zone,bool calibrated,bool clockActive){
         var data=new WalletSample{Height=h,Strip=ViewFrame.From(strip)};
         if(cash==null)cash=new SoulReader();
         var standard=zone.Box(h);
         var located=calibrated?D.Rectangle.Empty:SoulLocator.Find(strip,h);
         bool near=!located.IsEmpty && Math.Abs(located.X-standard.X)<.010*h &&
            Math.Abs((located.Y+located.Height*.5)-(standard.Y+standard.Height*.5))<.015*h;
         // Follow the currency icon even before the timer is visible.
         if(!located.IsEmpty) {
             using(var b=strip.Clone(located,D.Imaging.PixelFormat.Format32bppRgb))data.Amount=cash.Read(b);
         }
         if(data.Amount<0 && (calibrated || near || (located.IsEmpty && clockActive))){
             using(var b=strip.Clone(standard,D.Imaging.PixelFormat.Format32bppRgb))data.Amount=cash.Read(b);
         }
         data.NoEngine=cash.NoEngine;
         return data;
     }
 }
 partial class Coach {
    int walletVersion;
    double nextCash,candidateTime=-100;
    bool moneyBusy,hasWalletFrame,noEngine,calibrated;
    bool HasCash {get{return manualCash||(hudOn && Now-goodBalance<2.4 && balance>=0);}}
    void InvalidateWallet() {
        walletVersion++;suggested=-1;nextCash=0;candidateTime=goodBalance=-100;
        hasWalletFrame=noEngine=false;
        if(!manualCash)balance=-1;
    }
    void AutoCash(){
        manualCash=false;hudOn=true;InvalidateWallet();ClosePanel();PaintHud(clock.Time(Now));
    }
    void PollWallet(double now){
        if(!hudOn||manualCash||moneyBusy||now<nextCash)return;
        int epoch=walletVersion;Region zone=wallet;
        bool adjusted=calibrated,active=clock.Synced&&!clock.Lost(now)||clock.Manual;
        nextCash=now+(hasWalletFrame?.43:.75);
        moneyBusy=true;
        ThreadPool.QueueUserWorkItem(delegate{
            var data=GameClock.Wallet(zone,adjusted,active);
            if(closing)return;
            win.Dispatcher.BeginInvoke(new Action(delegate{
                moneyBusy=false;
                AcceptWallet(data,epoch,now);
            }));
        });
    }
    void AcceptWallet(WalletSample data,int epoch,double stamp){
        if(epoch!=walletVersion||manualCash||!hudOn)return;
        hasWalletFrame=data!=null;
        if(data==null){
            suggested=-1;goodBalance=-100;noEngine=false;
        }else{
            latestWallet=data.Strip;cashH=data.Height;
            noEngine=data.NoEngine;
            Consider(data.Amount,stamp);
        }
        PaintHud(clock.Time(Now));
    }
    void Consider(int n,double when){
        if(n<0 || n>99999){suggested=-1;return;}
        bool close=when-candidateTime<1.9 && suggested>=0 &&
            Math.Abs(n-suggested)<=Math.Max(140,n/20) && (n>=goalCost)==(suggested>=goalCost);
        if(close){balance=n;goodBalance=when;}
        else if((balance>=goalCost)!=(n>=goalCost) || Math.Abs(n-balance)>Math.Max(140,n/20))goodBalance=-100;
        suggested=n;candidateTime=when;
    }
    void ShowMoney(int n){
        var mode=Txt("CashMode");
        bool fixedValue=manualCash||!hudOn;
        mode.Text=manualCash?"수동 입력":!hudOn?"자동 인식 꺼짐":n>=0?"자동 인식 중":
            !hasWalletFrame?"자동 인식 대기":noEngine?"OCR 확인 필요":"영혼 찾는 중";
        mode.Foreground=fixedValue||noEngine?gold:green;
        Btn("RestoreCash").Visibility=fixedValue?Visibility.Visible:Visibility.Collapsed;
        Btn("Wallet").Content=manualCash?"잔액 수정":"직접 입력";
        Btn("CashZone").Visibility=fixedValue?Visibility.Collapsed:Visibility.Visible;
        var msg=Txt("Buy");
        if(n<0)msg.Text=!hudOn?"자동 인식을 켜면 보유 영혼을 읽어요.":
            !hasWalletFrame?"게임을 활성화하면 왼쪽 아래의 보유 영혼을 자동으로 읽어요.":
            noEngine?"Windows의 언어 옵션에서 광학 문자 인식(OCR)을 확인하세요.":
            suggested>=0?"읽은 잔액을 한 번 더 확인하고 있어요.":"숫자가 안 보이면 ‘영역 조절’에서 영혼 위치를 맞추세요.";
        else if(Waiting)msg.Text="빠른 구매 대기열에서 다음 아이템을 확인하고 있어요.";
        else if(goalCost==0)msg.Text="첫 아이템 보유 중 · 구매 목표에서 다음으로 넘기세요.";
        else msg.Text=(n>=goalCost?"목표 달성  ·  안전할 때 상점에서 아이템을 확인하세요.":
            (goalCost-n).ToString("N0")+" 영혼 더 필요  ·  안전한 병사 막타부터 챙겨요.");
        msg.Foreground=Waiting?grey:n>=goalCost?green:n<0?grey:gold;
        Txt("Money").Foreground=!Waiting&&n>=goalCost?green:n<0?grey:System.Windows.Media.Brushes.FloralWhite;
        Txt("SmStatus").Text=n<0?Txt("Status").Text:
            (manualCash?"수동 ":"")+n.ToString("N0")+(Waiting?" 영혼 · 대기열 확인 중":" / "+goalCost.ToString("N0")+" 영혼"+(n>=goalCost&&goalCost>0?" · 상점 확인":""));
        Txt("SmStatus").Foreground=!Waiting&&n>=goalCost?green:grey;
    }
 }
}
