using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    // Exercise geometry, polarity and catalog alignment independently of live capture.
    void CheckSignatures(){
        var ids=builds.Select(b=>b.Id).ToList();
        using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("hero-signatures.tsv"))){
            while(!input.EndOfStream){
                string[] row=input.ReadLine().Split('\t');
                int id=int.Parse(row[0]);
                Assert(row.Length==5&&ids.Remove(id),"signature matches one hero "+id);
                using(var image=new D.Bitmap(530,148)){
                    for(int slot=0;slot<4;slot++){
                        byte[] bytes=Convert.FromBase64String(row[slot+1]);
                        Assert(bytes.Length==112,"signature size");
                        int cx=265+(int)Math.Round((slot-1.5)*89);
                        int cy=168-(int)Math.Round(slot==0||slot==3?59:74.5);
                        for(int j=0;j<224;j++){
                            int level=(j%2==0?bytes[j/2]>>4:bytes[j/2]&15)*14;
                            if(slot%2==1)level=230-level;
                            for(int y=0;y<3;y++)for(int x=0;x<3;x++)
                                image.SetPixel(cx-24+j%16*3+x,cy-24+j/16*3+y,D.Color.FromArgb(level,level,level));
                        }
                        if(slot==0)Assert(HeroReader.Read(image,265,168,1)==0,"one ability insufficient");
                    }
                    Assert(HeroReader.Read(image,265,168,1)==id,"four skills for "+id);
                }
            }
        }
        Assert(ids.Count==0,"all build heroes have signatures");
        using(var blank=new D.Bitmap(530,148)){
            Assert(HeroReader.Read(blank,265,168,1.5)==0&&HeroReader.Read(blank,1,2,1)==0,"no HUD or invalid crop");
        }
    }
    void CheckHeroCoach(OverlayLayout pos){
        CheckSignatures();
        var s=new HeroSignal();
        Assert(!s.Observe(13,0)&&!s.Observe(0,.4)&&!s.Observe(13,.9),"missing frame breaks streak");
        s.BreakSequence();
        Assert(!s.Observe(13,1.5)&&!s.Observe(13,4)&&s.Observe(13,4.5),"only nearby samples combine");
        s.BreakSequence();Assert(s.Id==13,"retain confirmed build during alt tab");
        Assert(!s.Observe(15,5)&&s.Id==0&&s.Observe(15,5.5)&&s.Id==15,"new hero invalidates last build");
        s.Expire(28);Assert(s.Id==0,"clear stale hero");
        string old=String.Join(" ",PreferenceValues().Take(15));
        Assert(ReadPreferences(old)&&autoHero&&String.Join(" ",PreferenceValues())==old+" 1","migrate guide preferences");
        AcceptHero(15,Now-.6);AcceptHero(15,Now);
        Assert(ShowBuildNotice&&!OverlayEnabled&&Txt("BuildBadge").Text.Contains("743471"),"independent of clock");
        hotBuild=true;
        PositionOverlay(pos,1,true,false);
        Assert(buildStrip.Visibility==Visibility.Visible&&overlayMap.Visibility==Visibility.Collapsed&&
            liveCard.Visibility==Visibility.Collapsed&&buildStripText.Text.Contains("743471"),"only build before clock");
        PaintOverlay(0,false);PositionOverlay(pos,1,true,true);
        Assert(Canvas.GetTop(buildStrip)+buildStrip.Height<Canvas.GetTop(liveCard)&&
            Canvas.GetTop(liveCard)+liveCard.Height<Canvas.GetTop(overlayMap),"no overlap");
        OverlayShot("hero-overlay",diagram);
        showingRisk=true;Assert(!ShowBuildNotice,"danger takes priority");showingRisk=false;
        entered.Health=35;Assert(!ShowBuildNotice,"recover first");entered.Health=-1;
        hotBuild=false;
        SetOverlay(false);Render(true);Shot("hero-dashboard");
        Assert(!ShowBuildNotice&&CurrentHero.Id==15,"dashboard only");
        OpenBuilds();Shot("hero-auto");
        Assert(Txt("BuildName").Text.Contains("비밥")&&Txt("BuildName").Text.Contains("자동 인식"),"select detected hero");
        AcceptHero(2,Now-.55);AcceptHero(2,Now);
        Assert(Txt("BuildName").Text.Contains("세븐"),"open build selector follows hero");
        RefreshHeroBadge(Now+23);
        Assert(CurrentHero==null&&Txt("BuildName").Text.Contains("세븐")&&!Txt("BuildName").Text.Contains("자동 인식"),"stale HUD keeps open details without live badge");
        Get<TextBox>("BuildQuery").Text="Haze";
        AcceptHero(15,Now-.55);AcceptHero(15,Now);
        Assert(Txt("BuildName").Text.Contains("헤이즈"),"manual search can override selection");
        SwitchPreference(15);Assert(!autoHero&&CurrentHero==null,"opt out clears hero");
        SwitchPreference(15);ClosePanel();SetOverlay(true);
        AcceptHero(13,Now-.5);AcceptHero(13,Now);
        heroNoticeUntil=0;Assert(!ShowBuildNotice&&CurrentHero.Id==13,"short notice, persistent badge");
        ResetHud();PositionOverlay(pos,1);
        Assert(CurrentHero==null&&Txt("BuildBadge").Text=="영웅 빌드 번호","reset for new match");
        Console.WriteLine("44 hero signatures, confirmation, focus, switches, copy badge and overlay priority passed");
    }
 }
}
