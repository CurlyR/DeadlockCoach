using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace LaneCoach {
 sealed class ShopItem {
    public int Price;
    public string Id,Name,Category,English;
    public string[] Parts;
    public double[] Features;
    public int Credit(HashSet<string> owned){return ConsumeParts(new HashSet<string>(owned));}
    // Use a disposable copy when quoting several purchases. Once spent on one
    // upgrade, the same component cannot reduce the price of a later one.
    public int ConsumeParts(HashSet<string> available){
        int credit=0;
        foreach(string id in Parts){
            var child=ShopBook.ById[id];
            credit+=available.Remove(id)?child.Price:child.ConsumeParts(available);
        }
        return credit;
    }
 }
 static class ShopBook {
    public static readonly Dictionary<string,ShopItem> ById=new Dictionary<string,ShopItem>();
    public static readonly ShopItem[] All;
    static string[] Lines(string name){
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name),Encoding.UTF8))
            return reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
    }
    static ShopBook(){
        foreach(var line in Lines("items.tsv")){
            var x=line.Split('\t');
            ById.Add(x[0],new ShopItem{Id=x[0],Name=x[1],Price=int.Parse(x[2]),Category=x[3],
                Parts=x[4].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries),English=x[5]});
        }
        foreach(var line in Lines("shapes.tsv")){
            var x=line.Split('\t');
            var f=x[1].Select(c=>(double)("0123456789abcde".IndexOf(c)-7)).ToArray();
            double length=Math.Sqrt(f.Sum(v=>v*v));
            if(f.Length!=129||length==0)throw new InvalidDataException("Bad item index");
            ById[x[0]].Features=f.Select(v=>v/length).ToArray();
        }
        All=ById.Values.OrderBy(z=>z.Price).ThenBy(z=>z.Name).ToArray();
    }
 }
 sealed class PurchaseGoal {
    public ShopItem Item;
    public int Price;
    public readonly HashSet<string> Owned;
    public readonly ShopItem[] Following;
    public PurchaseGoal(ShopItem item,HashSet<string> owned,params ShopItem[] following){
        Owned=new HashSet<string>(owned);
        Following=following;
        Item=item;Price=item.Price-item.Credit(owned);
    }
    public bool Same(PurchaseGoal other){return other!=null&&Item==other.Item&&Price==other.Price;}
 }
 // Identify a visible quickbuy icon by local contrast, not by the number on its badge.
 // Match inventory slots separately so that already-owned upgrades are credited once.
 sealed partial class QuickBuy {
    readonly int h,w,rows;
    readonly byte[] data;
    readonly double[] vector=new double[129];
    readonly int[] xs=new int[48],ys=new int[48];
    public QuickBuy(Bitmap strip,int height){
        h=height;w=strip.Width;rows=strip.Height;
        var bits=strip.LockBits(new Rectangle(0,0,w,rows),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
        try{
            data=new byte[rows*w*4];
            for(int y=0;y<rows;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),data,y*w*4,w*4);
        }finally{strip.UnlockBits(bits);}
    }
    bool Feature(double cx,double by,double size){
        cx*=h;by=rows-by*h;size*=h;
        for(int i=0;i<48;i++){
            double q=((i+.5)/48-.5)*size;
            xs[i]=(int)(cx+q);ys[i]=(int)(by+q);
        }
        if(xs[0]<0||ys[0]<0||xs[47]>=w||ys[47]>=rows)return false;
        int n=0;
        double total=0,norm=0;
        for(int y=0;y<12;y++)for(int x=0;x<12&&x-y<=6;x++){
            int lum=0;
            for(int v=0;v<4;v++){
                int offset=w*ys[4*y+v];
                for(int u=0;u<4;u++){
                    int j=(offset+xs[4*x+u])*4;
                    lum+=29*data[j+2]+57*data[j+1]+14*data[j];
                }
            }
            vector[n++]=lum;total+=lum;
        }
        double mean=total/n;
        for(int i=0;i<n;i++){vector[i]-=mean;norm+=vector[i]*vector[i];}
        if(norm<n*6400.0*6400)return false;
        double length=Math.Sqrt(norm);
        for(int i=0;i<n;i++)vector[i]/=length;
        return true;
    }
    double Score(ShopItem item){
        var f=item.Features;
        double score=0;
        for(int i=0;i<f.Length;i++)score+=vector[i]*f[i];
        return score;
    }
    bool MintBadge(double x,double y){
        int votes=0;
        for(int i=-4;i<=4;i++)for(int j=-4;j<=4;j++){
            int a=(int)((x+.024+i*.0015)*h);
            int b=rows-(int)((y+.024+j*.0015)*h);
            if(a<0||b<0||a>=w||b>=rows)continue;
            int p=4*(b*w+a);
            int r=data[p+2],g=data[p+1],blue=data[p];
            if(g>=128&&g-r>=31&&blue>r+12&&g>=blue-5)votes++;
        }
        return votes>26;
    }
    ShopItem Queued(out double anchor){
        anchor=0;
        ShopItem best=null; double high=0,second=0;
        bool badge=false;
        foreach(double x in new[]{.395,.4025,.449,.458,.464,.50463})
        foreach(double y in new[]{.049,.051})
        foreach(double size in new[]{.046,.050,.052}){
            if(!Feature(x,y,size))continue;
            foreach(var item in ShopBook.All){
                double s=Score(item);
                if(s>high){
                    if(item!=best)second=high;
                    best=item;high=s;badge=MintBadge(x,y);anchor=x;
                }else if(item!=best&&s>second)second=s;
            }
        }
        return high>=(badge?.77:.855)&&high-second>.055?best:null;
    }
    // The small numeric badge is a count, not an item. Only match a
    // contiguous row of visible, distinct icons to the right of the head.
    ShopItem Preview(int x){
        ShopItem best=null;double high=0,second=0;
        foreach(int dx in new[]{0,-2,2})foreach(int by in new[]{55,53,57})
        foreach(int size in new[]{50,54,58}){
            if(!Feature((x+dx)/1080.0,by/1080.0,size/1080.0))continue;
            Rank(ref best,ref high,ref second);
        }
        return high>=.825&&high-second>=.065?best:null;
    }
    void Rank(ref ShopItem best,ref double high,ref double second){
        foreach(var item in ShopBook.All){
            double s=Score(item);
            if(s>high){
                if(item!=best)second=high;
                best=item;high=s;
            }else if(item!=best&&s>second)second=s;
        }
    }
    ShopItem[] Upcoming(ShopItem head,double anchor){
        if(anchor<.45||w<h*.55)return new ShopItem[0];
        int x=anchor>.49?615:565;
        var next=Preview(x);
        if(next==null||next==head)return new ShopItem[0];
        var last=Preview(x+78);
        return last==null||last==head||last==next?new[]{next}:new[]{next,last};
    }
    HashSet<string> Inventory(){
        var owned=new HashSet<string>();
        // Standard and investment-bar HUD layouts.
        for(int layout=0;layout<2;layout++)for(int row=0;row<2;row++)for(int col=0;col<6;col++){
            double x=layout==0?.049+col*.0574:.1256+col*.0516;
            double y=layout==0?.0417+row*.0574:.039+row*.0516;
            if(!Feature(x,y,layout==0?.050:.046))continue;
            double high=.80;
            ShopItem found=null;
            foreach(var item in ShopBook.All){
                double score=Score(item);
                if(score>high){high=score;found=item;}
            }
            if(found!=null)owned.Add(found.Id);
        }
        return owned;
    }
    public PurchaseGoal Read(ShopItem requested=null,bool plan=false,bool preview=false){
        double anchor=0;
        var item=requested??Queued(out anchor);
        if(item==null)return null;
        var next=preview&&requested==null?Upcoming(item,anchor):new ShopItem[0];
        return new PurchaseGoal(item,plan||item.Parts.Length>0||next.Length>0?Inventory():new HashSet<string>(),next);
    }
 }
 static partial class GameClock {
    // Extend only the right edge of the calibrated strip, keeping the
    // existing position and scale of the inventory and first purchase.
    static Bitmap ReadPlanArea(IntPtr game,int x,int y,int width,int height){
        var box=Layout.Area(true,width,height);
        int initial=(int)Math.Ceiling(ExtraLayout.QuickDefault.W*height);
        int rows=(int)Math.Ceiling(ExtraLayout.QuickDefault.H*height);
        double scale=box.Width/(double)initial;
        int cols=Math.Min(width-box.X,(int)Math.Ceiling(.68*height*scale));
        var strip=ReadPart(game,x+box.X,y+box.Y,cols,box.Height);
        if(strip.Height==rows&&box.Width==initial)return strip;
        using(strip)return new Bitmap(strip,(int)Math.Round(cols/scale),rows);
    }
    public static PurchaseGoal Purchase(ShopItem requested,bool plan=false,bool preview=false){
        IntPtr old=IntPtr.Zero;
        try{
            var game=ForegroundGame();
            if(game==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point pos=new Point();
            if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref pos)||rc.B<540||rc.R<rc.B*.51)return null;
            using(var strip=preview?ReadPlanArea(game,pos.X,pos.Y,rc.R,rc.B):ReadQuickArea(game,pos.X,pos.Y,rc.R,rc.B)){
                var goal=new QuickBuy(strip,rc.B).Read(requested,plan,preview);
                return GetForegroundWindow()==game?goal:null;
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
}
