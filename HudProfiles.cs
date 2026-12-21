using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using D=System.Drawing;
using Forms=System.Windows.Forms;

namespace LaneCoach {
 // Extra crops use a top-centre strip for the clock and bottom-left strip for the shop.
 sealed class ExtraLayout {
    public static readonly Region ClockDefault=new Region(.291,.012,.058,.019);
    public static readonly Region QuickDefault=new Region(0,.175,.51,.135);
    public readonly Region Clock,Quick;
    public ExtraLayout(Region c,Region q){Clock=c;Quick=q;}
    public static D.Rectangle Strip(bool quick,int width,int height){
        int w=Math.Min(width,(int)Math.Ceiling(height*(quick?.8:.64)));
        int h=(int)Math.Ceiling(height*(quick?.31:.145));
        return new D.Rectangle(quick?0:(width-w)/2,quick?height-h:0,w,h);
    }
    public D.Rectangle Area(bool quick,int width,int height){
        if(!quick&&Clock.Equals(ClockDefault))return GameClock.Roi(width,height);
        if(quick&&Quick.Equals(QuickDefault)){
            int rows=(int)Math.Ceiling(height*.135);
            return new D.Rectangle(0,height-rows,(int)Math.Ceiling(height*.51),rows);
        }
        var strip=Strip(quick,width,height);
        var box=(quick?Quick:Clock).Box(height);
        box.Offset(strip.Location);
        box.X=Math.Min(box.X,strip.Right-box.Width);box.Y=Math.Min(box.Y,strip.Bottom-box.Height);
        if(!strip.Contains(box))throw new ArgumentException("HUD bounds");
        return box;
    }
 }
 static partial class GameClock {
    public static volatile ExtraLayout Layout=new ExtraLayout(ExtraLayout.ClockDefault,ExtraLayout.QuickDefault);
    static D.Rectangle AdjustedClock(int w,int h){return Layout.Area(false,w,h);}
    static D.Bitmap ReadQuickArea(IntPtr game,int x,int y,int width,int height){
        var box=Layout.Area(true,width,height);
        var strip=ReadPart(game,x+box.X,y+box.Y,box.Width,box.Height);
        var normal=ExtraLayout.QuickDefault;
        int w=(int)Math.Ceiling(normal.W*height),h=(int)Math.Ceiling(normal.H*height);
        if(strip.Width==w&&strip.Height==h)return strip;
        using(strip)return new D.Bitmap(strip,w,h);
    }
    static BitmapSource HudPreview(IntPtr game,Point origin,int w,int h,bool quick){
        var r=ExtraLayout.Strip(quick,w,h);
        using(var b=ReadPart(game,origin.X+r.X,origin.Y+r.Y,r.Width,r.Height))return ViewFrame.From(b);
    }
 }
 partial class Coach {
    int profileVersion,editExtra,profileIndex,previewHeight;
    bool mapPaused,expandedMap,badLayout;
    int guardVotes;
    bool MapSuspended{get{return mapPaused||expandedMap||badLayout;}}
    bool MapAligned{get{return MapLive&&!MapSuspended;}}
    BitmapSource clockPreview,queuePreview;
    double nextPreview;
    D.Size resolution;
    string profileFolder;
    string ProfileName{get{return profileIndex==1?"QoLLock":"기본 HUD";}}
    string ProfileFile{get{return Path.Combine(profileFolder,resolution.Width+"x"+resolution.Height+".hud");}}
    void ForgetMap(){
        framesVersion++;goodTime=-100;directionVotes=0;movement=new Movement();
        manualPin=null;currentDest="";nearHits=0;ClearLoot();ClearIntel();ClearCombat();RefreshRadar();
    }
    // Only query the two detail keys while the game owns the foreground.
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int virtualKey);
    void CheckMapMode(bool active){
        bool tab=active&&GetAsyncKeyState(0x09)<0;
        if(tab!=expandedMap){expandedMap=tab;ForgetMap();}
    }
    void PauseMap(bool pause){
        mapPaused=pause;badLayout=false;guardVotes=0;ForgetMap();
    }
    void GuardMap(int value){
        if(value==0){guardVotes=0;return;}
        guardVotes=Math.Max(-2,Math.Min(2,(Math.Sign(guardVotes)==value?guardVotes:0)+value));
        if(guardVotes==-2&&!badLayout||guardVotes==2&&badLayout){
            badLayout=guardVotes<0;ForgetMap();
        }
    }
    void AreaLabels(){
        Btn("EditClock").Foreground=editExtra==1?green:grey;
        Btn("EditQueue").Foreground=editExtra==2?green:grey;
        Btn("EditMap").Foreground=editExtra==0&&!editMoney?green:grey;
        Btn("EditCash").Foreground=editExtra==0&&editMoney?green:grey;
        Btn("VideoToggle").Content=hudOn?"HUD 인식 끄기":"HUD 인식 켜기";
        Btn("ReturnToggle").Content=returnOn?"복귀 알림 끄기":"복귀 알림 켜기";
        Btn("ProfileBase").Foreground=profileIndex==0?green:grey;
        Btn("ProfileQol").Foreground=profileIndex==1?green:grey;
    }
    void CalibrateExtra(int dx,int dy,int zoom,bool clear){
        bool q=editExtra==2;
        var layout=GameClock.Layout;
        Region basis=q?ExtraLayout.QuickDefault:ExtraLayout.ClockDefault;
        Region z=q?layout.Quick:layout.Clock;
        if(clear)z=basis;
        else if(dx!=0||dy!=0||zoom!=0){
            double step=q?.005:.001;
            double w=Math.Max(basis.W*.55,Math.Min(basis.W*1.55,z.W+zoom*2*step));
            double h=w*basis.H/basis.W;
            z.X=Math.Max(0,Math.Min((q?.8:.64)-w,z.X+dx*step+(z.W-w)/2));
            z.Y=Math.Max(0,Math.Min((q?.31:.145)-h,z.Y+dy*step+(z.H-h)/2));
            z.W=w;z.H=h;
        }
        if(clear||dx!=0||dy!=0||zoom!=0){
            GameClock.Layout=q?new ExtraLayout(layout.Clock,z):new ExtraLayout(z,layout.Quick);
            profileVersion++;nextSample=0;
            if(q)ClearShop();
        }
        var prev=ViewFrame.Crop(q?queuePreview:clockPreview,z,previewHeight);
        Get<Image>("Preview").Source=prev;
        Txt("NoPreview").Visibility=prev==null?Visibility.Visible:Visibility.Collapsed;
        Txt("TuneText").Text=q?"좌측 하단 빠른 구매와 보유 아이템 전체가 기본 배치와 같은 비율로 들어오게 맞추세요.":"상단 경기 시각의 분과 초만 들어오게 맞추세요. 팀 영혼 영역은 기본 배치를 사용해요.";
        Txt("TuneAmount").Text=String.Format("가로 {0:F1}%    세로 {1:F1}%   (화면 높이 기준)",z.W*100,z.H*100);
        AreaLabels();
    }
    string SerializeProfile(){
        var c=CultureInfo.InvariantCulture;
        var regions=new[]{map,wallet,GameClock.Layout.Clock,GameClock.Layout.Quick};
        return String.Join(" ",regions.SelectMany(z=>new[]{z.X,z.Y,z.W,z.H}).Select(v=>v.ToString("R",c)))+
            " "+(calibrated?1:0)+" "+lootMode+" "+(int)slotDisplay+" "+(returnOn?1:0)+" "+(mapPaused?1:0);
    }
    static bool SafeRegion(Region v,double w,double h,double min,double max,double ratio){
        return v.X>=0&&v.Y>=0&&v.W>=min&&v.W<=max&&v.H>0&&v.X+v.W<=w+.00001&&v.Y+v.H<=h+.00001&&
            Math.Abs(v.H-v.W*ratio)<.0001;
    }
    bool ApplyProfile(string line){
        string[] cols=line.Split(' ');
        if(cols.Length!=21)return false;
        var nums=new double[16];var opts=new int[5];
        for(int i=0;i<16;i++)if(!double.TryParse(cols[i],NumberStyles.Float,CultureInfo.InvariantCulture,out nums[i]))return false;
        for(int i=0;i<5;i++)if(!int.TryParse(cols[i+16],out opts[i])||opts[i]<0||opts[i]>(i==1?4:i==2?2:1))return false;
        Func<int,Region> zone=i=>new Region(nums[i],nums[i+1],nums[i+2],nums[i+3]);
        Region m=zone(0),w=zone(4),c=zone(8),q=zone(12);
        if(!SafeRegion(m,.488,.488,.18,.488,1)||!SafeRegion(w,.268,.168,.055,.19,.505)||
           !SafeRegion(c,.64,.145,.031,.091,19.0/58)||!SafeRegion(q,.8,.31,.28,.791,135.0/510))return false;
        map=m;wallet=w;calibrated=opts[0]==1;lootMode=opts[1];slotDisplay=(SlotDisplay)opts[2];
        returnOn=opts[3]==1;mapPaused=opts[4]==1;
        GameClock.Layout=new ExtraLayout(c,q);return true;
    }
    string[] SavedProfiles(){
        string path=ProfileFile;
        if(!File.Exists(path))return new[]{"0","",""};
        if(new FileInfo(path).Length>4096)throw new InvalidDataException();
        var lines=File.ReadAllLines(path);
        if(lines.Length!=3||(lines[0]!="0"&&lines[0]!="1"))throw new InvalidDataException();
        return lines;
    }
    void ProfileNotice(string action){
        Txt("ProfileState").Text=resolution.Width+" × "+resolution.Height+"   ·   "+ProfileName+"   ·   "+action;
    }
    void SaveProfile(){
        string temp=null;
        try{
            Directory.CreateDirectory(profileFolder);
            string[] lines;
            try{lines=SavedProfiles();}catch(InvalidDataException){lines=new[]{"0","",""};}
            lines[0]=profileIndex.ToString();lines[profileIndex+1]=SerializeProfile();
            temp=ProfileFile+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllLines(temp,lines);
            if(File.Exists(ProfileFile))File.Replace(temp,ProfileFile,null);
            else File.Move(temp,ProfileFile);
            profilePinned=true;CacheOtherMap();
            ProfileNotice("영역 4개와 주변·슬롯·복귀·지도 안내 설정을 저장했어요.");
        }catch(Exception){ProfileNotice("저장에 실패했어요. 현재 설정은 유지됩니다.");}
        finally{if(temp!=null)try{File.Delete(temp);}catch(Exception){}}
    }
    void LoadProfile(int index){
        bool loaded=false,invalid=false;
        profileIndex=Math.Max(0,index);
        try{
            var lines=SavedProfiles();
            if(index<0)profileIndex=lines[0]=="1"?1:0;
            var line=lines[profileIndex+1];
            if(line!=""){loaded=ApplyProfile(line);invalid=!loaded;}
        }catch(Exception){invalid=true;}
        if(!loaded){
            map=initialMap;wallet=initialMoney;calibrated=mapPaused=false;
            GameClock.Layout=new ExtraLayout(ExtraLayout.ClockDefault,ExtraLayout.QuickDefault);
            lootMode=0;slotDisplay=SlotDisplay.Auto;returnOn=true;
        }
        profileVersion++;badLayout=false;guardVotes=0;nextSample=nextFrame=0;
        ForgetMap();ClearShop();InvalidateWallet();ClearVitals();ClearGuidance();UpdateSlotLabel();CacheOtherMap();
        ProfileNotice(invalid?"저장값을 읽지 못해 기본 설정을 사용해요.":loaded?"저장한 설정을 불러왔어요.":"저장 전 · 기본 위치를 사용해요.");
        Calibrate(0,0,0);
    }
    void SelectResolution(D.Size size){
        if(resolution==size)return;
        resolution=size;profilePinned=false;
        latestMap=latestWallet=clockPreview=queuePreview=null;nextPreview=0;
        LoadProfile(-1);
    }
    void InitProfiles(){
        profileFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DeadlockCoach","HUD");
        resolution=Forms.Screen.PrimaryScreen.Bounds.Size;
#if TEST
        ProfileNotice("테스트");
#else
        LoadProfile(-1);
#endif
        Bind("EditClock",()=>{editExtra=1;Calibrate(0,0,0);});
        Bind("EditQueue",()=>{editExtra=2;Calibrate(0,0,0);});
        Bind("ProfileBase",()=>SelectSavedProfile(0));
        Bind("ProfileQol",()=>SelectSavedProfile(1));
        Bind("SaveHud",SaveProfile);
        Bind("LoadHud",()=>{profilePinned=true;LoadProfile(profileIndex);});
    }
 }
}
