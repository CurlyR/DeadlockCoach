using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using D=System.Drawing;

namespace LaneCoach {
 // No roster or player-name data. 0 = team not shown, 1 = opponent, 2 = ally.
 sealed class SeenPurchase {
    public readonly ShopItem Item;
    public readonly int Side;
    public string Key{get{return Side+"-"+Item.Id;}}
    public string Label{get{return (Side==1?"적팀 ":Side==2?"아군 ":"")+"구매 추정 · "+Item.Name;}}
    public SeenPurchase(ShopItem item,int side){Item=item;Side=side;}
 }
 sealed partial class QuickBuy {
    // Inspect only the recent-purchase list and compact central notifications.
    // Normalize the two small crops to 1080p before running the icon matcher.
    static QuickBuy FeedImage(D.Bitmap strip,int width,int height){
        if(strip.Width==width&&strip.Height==height)return new QuickBuy(strip,1080);
        using(var image=new D.Bitmap(strip,width,height))return new QuickBuy(image,1080);
    }
    ShopItem MatchNotice(int x,int y,int diameter){
        ShopItem best=null;double high=0,second=0;
        for(int dx=-2;dx<=2;dx++)
        for(int dy=-1;dy<=1;dy++)
        for(int size=diameter-2;size<=diameter+2;size+=2){
            if(!Feature((x+dx)/1080.0,(rows-y-dy)/1080.0,size/1080.0))continue;
            Rank(ref best,ref high,ref second);
        }
        return high>=.84&&high-second>=.08&&best!=null&&best.Price>=3200?best:null;
    }
    int Rail(int x,int y){
        int p=(w*y+x)*4;
        int red=data[p+2],g=data[p+1],b=data[p];
        if(red>=168&&red-g>=72&&Math.Abs(g-b)<=24)return 1;
        if(red>=110&&red-g>=-5&&red-g<=23&&g-b>=-6&&g-b<32)return 2;
        return 0;
    }
    void RecentList(List<SeenPurchase> result){
        // Visible shop list has a narrow left team stripe and fixed icon
        // offsets after the time and portrait. Never infer team by item tint.
        int candidates=0;
        for(int x=3;x<=286;x++){
            if(x>116&&x<244)continue;
            int start=0,side=0;
            for(int y=0;y<rows;y++){
                int next=Rail(x,y);
                if(side==next)continue;
                int length=y-start,mid=start+length/2;
                if(side!=0&&length>=21&&length<=36&&Rail(x-1,mid)!=side&&Rail(x+1,mid)==side&&
                    Rail(x+6,mid)!=side&&Rail(x+1,start+5)==side&&Rail(x+1,y-5)==side){
                    if(++candidates>10)return;
                    int size=length>=28?26:20;
                    var item=MatchNotice(x+(size==26?97:76),mid,size);
                    if(item!=null)result.Add(new SeenPurchase(item,side));
                }
                start=y;side=next;
            }
        }
    }
    // Category backing beneath a tier 3/4 central pop-up. A full coloured
    // row plus a matching item icon are both required. No team badge here.
    int Card(int x,int y){
        int p=(w*y+x)*4;
        int r=data[p+2],g=data[p+1],b=data[p];
        if(r<60||r>193||g<53||g>158||b<54||b>201)return 0;
        if(Math.Abs(r-173)<13&&Math.Abs(g-124)<13&&Math.Abs(b-70)<13)return 1;
        if(Math.Abs(r-124)<13&&Math.Abs(g-139)<13&&Math.Abs(b-86)<13)return 2;
        if(Math.Abs(r-140)<13&&Math.Abs(g-135)<13&&Math.Abs(b-182)<13)return 3;
        if(Math.Abs(r-79)<8&&Math.Abs(g-75)<8&&Math.Abs(b-70)<8)return 4;
        return 0;
    }
    void CentralFeed(List<SeenPurchase> result){
        int tried=0;
        for(int y=2;y<rows-26;y++){
            int kind=0,start=0;
            for(int x=30;x<w-1;x++){
                int next=Card(x,y);
                if(next==kind)continue;
                int mid=(start+x)/2;
                if(kind>0&&x-start>=62&&x-start<=217&&Math.Abs(mid-w/2-13)<=8&&
                   Card(mid,y-2)!=kind&&Card(start+1,y+12)==kind){
                    int height=0;
                    for(int j=24;j<=42&&y+j<rows;j++){
                        int hits=0;
                        for(int k=start+4;k<x-4;k+=4)if(Card(k,y+j)==kind)hits++;
                        if(hits>(x-start)*.17)height=j;
                    }
                    if(height>=26){
                        if(++tried>5)return;
                        int size=height>=35?28:25;
                        var item=MatchNotice(start+height/2-1,y+height/2,size);
                        if(item!=null&&(kind==4?item.Price>=6400:item.Price==3200&&
                            item.Category==(kind==1?"무기":kind==2?"활력":"정신력"))){
                            result.Add(new SeenPurchase(item,0));
                            y+=height;break;
                        }
                    }
                }
                start=x;kind=next;
            }
        }
    }
    public static List<SeenPurchase> ScanFeed(D.Bitmap list,D.Bitmap center){
        var result=new List<SeenPurchase>();
        if(list!=null)FeedImage(list,420,400).RecentList(result);
        if(center!=null)FeedImage(center,320,230).CentralFeed(result);
        return result;
    }
 }
 static partial class GameClock {
    public static List<SeenPurchase> Purchases(int filter){
        IntPtr old=IntPtr.Zero;
        try{
            var game=ForegroundGame();
            if(game==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect area;Point origin=new Point();
            if(!GetClientRect(game,out area)||!ClientToScreen(game,ref origin)||area.B<720||area.R<area.B)return null;
            Func<int,int> px=n=>(int)Math.Round(n*(area.B/1080.0));
            using(var list=ReadPart(game,origin.X+px(30),origin.Y+px(380),px(420),px(400)))
            using(var center=filter==0?ReadPart(game,origin.X+area.R/2-px(160),origin.Y+px(78),px(320),px(230)):null){
                if(GetForegroundWindow()!=game)return null;
                var result=QuickBuy.ScanFeed(list,center);
                return GetForegroundWindow()==game?result:null;
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
 partial class Coach {
    bool autoPlan=true,readingFeed;
    int purchaseFilter,feedEpoch,saleCredit;
    double nextFeed,lastFeed=-100,noticeUntil=-100;
    HashSet<string> seenFeed=new HashSet<string>();
    readonly Dictionary<string,double> recentFeed=new Dictionary<string,double>();
    SeenPurchase purchaseNotice;
    TextBox saleEntry;
    TextBlock saleResult;
    bool SelectedSide(int team){return purchaseFilter==0||purchaseFilter==team;}
    string PurchaseHint {get{
        return hudOn&&purchaseNotice!=null&&Now<noticeUntil&&SelectedSide(purchaseNotice.Side)?purchaseNotice.Label:"";
    }}
    string PurchaseStatus {get{
        if(purchaseFilter==3)return "구매 알림 꺼짐";
        if(PurchaseHint!="")return PurchaseHint;
        return !hudOn?"화면 인식 꺼짐":"3,200 이상 · "+(purchaseFilter==0?"최근 구매와 중앙 알림":"팀 표시가 보이는 최근 구매");
    }}
    void ClearShopIntel(){
        if(!autoPlan){
            ForgetLinked();lastQueue="";lastQueueAt=-100;
        }
        nextFeed=0;lastFeed=noticeUntil=-100;feedEpoch++;
        seenFeed.Clear();purchaseNotice=null;
    }
    void ResetShopIntel(){
        ClearShopIntel();recentFeed.Clear();saleCredit=0;saleErrorUntil=-1;
        if(saleEntry!=null)saleEntry.Clear();
    }
    void AcceptPurchases(List<SeenPurchase> visible,double stamp){
        if(stamp<=lastFeed)return;
        if(visible==null||stamp-lastFeed>2.15)seenFeed.Clear();
        lastFeed=stamp;
        if(visible==null)return;
        var fresh=new HashSet<string>();
        foreach(var row in visible){
            if(row.Item.Price<3200||!SelectedSide(row.Side)||!fresh.Add(row.Key))continue;
            if(!seenFeed.Contains(row.Key))continue;
            double prior;
            bool repeat=recentFeed.TryGetValue(row.Key,out prior)&&stamp-prior<20;
            recentFeed[row.Key]=stamp;
            if(repeat)continue;
            purchaseNotice=row;noticeUntil=stamp+7;
        }
        seenFeed=fresh;
    }
    void PollShopIntel(double now){
        if(!hudOn||!ClockReady||purchaseFilter==3||readingFeed||now<nextFeed)return;
        int generation=clock.Generation,frames=framesVersion,epoch=feedEpoch,filter=purchaseFilter;
        readingFeed=true;nextFeed=now+.86;
        ThreadPool.QueueUserWorkItem(delegate{
            var items=GameClock.Purchases(filter);
            if(!closing)win.Dispatcher.BeginInvoke(new Action(delegate{
                readingFeed=false;
                if(epoch!=feedEpoch||frames!=framesVersion||filter!=purchaseFilter||generation!=clock.Generation||
                    !hudOn||!foreground||!ClockReady||Now-now>1.25)return;
                AcceptPurchases(items,now);
            }));
        });
    }
    double saleErrorUntil=-1;
    void SetSaleCredit(bool clear){
        int value=0;
        string raw=saleEntry.Text.Trim().Replace(",","");
        if(!clear&&raw!=""&&(!int.TryParse(raw,out value)||value<0||value>99999)){
            saleErrorUntil=Now+3;saleResult.Text="0~99,999 사이의 환급액을 입력하세요.";saleResult.Foreground=gold;return;
        }
        saleErrorUntil=-1;saleCredit=value;
        saleEntry.Text=value==0?"":value.ToString("N0");
        PaintHud(clock.Time(Now));
    }
    void PaintSale(int total,int cash,bool open){
        // Expected sale proceeds are scenario-only. Never inflate the
        // wallet, death-loss calculations or actual affordability signal.
        string after=Waiting?"첫 목표 대기":cash<0?"잔액 대기":PlanNeed(total,cash+saleCredit);
        if(open&&saleResult!=null&&Now>=saleErrorUntil){
            saleResult.Text=saleCredit==0?"판매 예정액만 입력 · 잔액은 그대로":
                "환급 "+saleCredit.ToString("N0")+" · 판매 후 "+after;
            saleResult.Foreground=saleCredit>0?green:grey;
        }
        if(saleCredit>0&&!Waiting)PlanHint="환급 "+saleCredit.ToString("N0")+" 예상 · 판매 후 "+after;
    }
    void InitShopIntel(){
        var row=Row(110,106,67,67,-1);row.Height=42;
        Add(row,Text("예상 환급액",15,grey,true),0);
        saleEntry=new TextBox{Height=34,MaxLength=6,Padding=new Thickness(6,2,6,2),VerticalContentAlignment=VerticalAlignment.Center,
            Foreground=white,Background=B("10191B"),CaretBrush=green,BorderBrush=B("45635F"),
            ToolTip="판매 예정인 아이템의 환급액 합계를 직접 입력하세요. 판매 후에는 지우세요. 보유 부품 할인은 그대로 계산해요."};
        saleEntry.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter){SetSaleCredit(false);e.Handled=true;}};
        Add(row,saleEntry,1);
        Add(row,PlanButton("적용","판매 후 예상 부족액 계산",()=>SetSaleCredit(false)),2);
        Add(row,PlanButton("지우기","판매 예정 환급액 지우기",()=>SetSaleCredit(true)),3);
        saleResult=Text("",14,grey);saleResult.Margin=new Thickness(12,0,0,0);saleResult.TextTrimming=TextTrimming.CharacterEllipsis;
        Add(row,saleResult,4);Get<StackPanel>("SalePanel").Children.Add(row);
    }
 }
}
