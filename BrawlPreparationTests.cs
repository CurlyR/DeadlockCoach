using System;
using System.IO;
using System.Linq;
using D=System.Drawing;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftHoverPlacement(){
        foreach(int h in new[]{720,1080,1440,2160})
        foreach(int w in new[]{h*4/3,h*16/9,h*21/9}){
            // Physical screen coordinates include negative monitor origins.
            var client=new D.Rectangle(-w-17,65,w,h);
            double scale=h/1080.0;
            Func<int,int,D.Point> cursor=(x,y)=>new D.Point(client.Left+w/2+(int)Math.Round(x*scale),
                client.Top+(int)Math.Round(y*scale));
            foreach(int x in new[]{-426,0,426}){
                int y=x==0?392:638;
                Assert(OverDraftItem(client,cursor(x,y))&&OverDraftItem(client,cursor(x+168,y+35))&&
                    OverDraftItem(client,cursor(x,y+151))&&OverDraftItem(client,cursor(x-194,y))&&
                    OverDraftItem(client,cursor(x-110,y-118)),"hover covers icon, rim, label and bonuses");
            }
            Assert(OverDraftItem(client,cursor(426,453))&&!OverDraftItem(client,cursor(0,715))&&
                !OverDraftItem(client,cursor(0,835))&&!OverDraftItem(client,cursor(0,77))&&
                !OverDraftItem(client,D.Point.Empty),"Broker hover and full comparison away from items");
            var dock=DraftHoverBounds(client);
            Assert(dock.Top>client.Top+h*.84&&dock.Left>client.Left+w*.5+265*scale&&
                dock.Right<=client.Right&&dock.Bottom<client.Bottom&&dock.Width>400*scale,
                "hover strip stays outside OCR and ability HUD at "+w+"x"+h);
        }
        var screen=new D.Rectangle(0,0,1920,1080);
        var bounds=DraftHoverBounds(screen);
        Assert(OverDraftItem(screen,new D.Point(960,403))&&bounds.Left==1436&&bounds.Top==918&&
            !bounds.IntersectsWith(new System.Windows.Rect(375,16,449,457))&&
            !bounds.IntersectsWith(new System.Windows.Rect(1176,166,418,542)),
            "Calico upper and Warden side tooltip bounds");
        var read=new DraftRead{Arc=true,Broker=true,Ids=new uint[]{4163013390,743563447,143512191},Enhanced=new bool[3]};
        string sample=Environment.GetEnvironmentVariable("COACH_TOOLTIP_SAMPLE");
        if(!String.IsNullOrEmpty(sample)){
            using(var game=new D.Bitmap(sample)){
                int top=(int)(game.Height*.16);
                using(var crop=game.Clone(new D.Rectangle(0,top,game.Width,(int)(game.Height*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                    var actual=new DraftReader().Image(crop,draftNames,brokerDraftIds);
                    Assert(actual!=null&&actual.Arc&&actual.Broker&&actual.Covered<0&&actual.Ids.SequenceEqual(read.Ids),
                        "tooltip can overlap advice while leaving three readable items");
                    read=actual;
                }
            }
            Console.WriteLine("Optional Calico round 3 Broker tooltip screenshot passed");
        }
        var pick=ChoiceText(read,16,false);
        Assert(pick.Contains("위쪽")&&pick.Contains("유쾌한 늙은 요정"),"Calico keeps the recommended Broker item while reading");
        ReadRound(3,1);ReadRound(3,1.4);
        RenderShot(BrawlStrip(16,read,false,true),460,72,"brawl-tooltip-dock");
        ResetBrawlPlan();
        read.Covered=1;read.Ids[1]=0;
        Assert(ChoiceText(read,16,false)=="호두까기 인형  ·  ?  ·  자정의 종소리","covered hover shows known names without ranking");
        Console.WriteLine("Brawl tooltip position and compact recommendations passed");
    }
    void CheckBrawlPreparation(){
        var c=new Coach();c.Init(false);
        try{
            c.CheckDraftHoverPlacement();
            ModeRead prep,fight;
            using(var game=ScoreSample(1080,0,0)){
                fight=GameClock.MatchScreen(game,true);
                Assert(!fight.Countdown,"clock and round alone do not mean preparation");
                var box=BrawlHud.CountdownBox(game.Width,game.Height);
                Assert(box.Bottom<game.Height*.095&&box.Width*box.Height<9000,"small caption above the coach");
                using(var g=D.Graphics.FromImage(game))
                    for(int x=box.Left+28;x<box.Right-25;x+=12)
                        g.FillRectangle(D.Brushes.AntiqueWhite,x,box.Top+10,7,18);
                prep=GameClock.MatchScreen(game,true);
                Assert(prep.Countdown&&prep.Round==1,"score plus preparation caption");
                using(var g=D.Graphics.FromImage(game)){
                    g.FillRectangle(D.Brushes.Black,box);
                    for(int x=box.Left+75;x<box.Right-5;x+=12)
                        g.FillRectangle(D.Brushes.AntiqueWhite,x,box.Top+10,7,18);
                }
                Assert(GameClock.MatchScreen(game,true).Countdown,"caption shifted on the regular wheel");
                using(var g=D.Graphics.FromImage(game)){
                    g.FillRectangle(D.Brushes.Black,box);
                    g.FillRectangle(D.Brushes.AntiqueWhite,box.Left+104,box.Top+10,80,18);
                }
                Assert(!GameClock.MatchScreen(game,true).Countdown,"a broad patch is not a countdown");
            }
            foreach(var name in new[]{"3860313141","3860331472","3860335744"}){
                string file=Path.Combine("eventtest",name+".jpg");
                if(!File.Exists(file))continue;
                using(var image=new D.Bitmap(file)){
                    var combat=GameClock.MatchScreen(image,true);
                    Assert(combat!=null&&combat.Scoreboard&&!combat.Countdown,"combat and spectator HUD "+name);
                }
            }
            c.ModeSample(prep,1,-1);c.ModeSample(prep,1.6,-1);
            Assert(c.BrawlPreparing(1.7)&&!c.BrawlPreparing(3),"countdown expires without fresh evidence");
            c.ModeSample(prep,3,-1);c.BreakWindowReads(false);c.BreakWindowReads(true);
            Assert(!c.BrawlPreparing(3.2),"no old countdown on focus return");
            c.ModeSample(prep,4,-1);c.ModeSample(fight,4.7,-1);c.ShowSkillReminder(24);
            Assert(!c.BrawlPreparing(4.8)&&c.DraftActive,"fight hides the overlay even during a skill reminder");
            c.draftHero.SelectedIndex=c.builds.FindIndex(h=>h.Id==76)+1;
            var ids=new uint[]{382309054,2238059955,1883017096};
            var wheel=new DraftRead{Broker=true,Arc=true,Ids=ids,Enhanced=new bool[3]};
            string sample=Environment.GetEnvironmentVariable("COACH_COOKIE_SAMPLE");
            if(!String.IsNullOrEmpty(sample)){
                // Only the game viewport inside the video player is an input.
                var reader=new DraftReader();
                using(var screen=new D.Bitmap(sample))
                using(var game=screen.Clone(new D.Rectangle(130,34,1659,933),D.Imaging.PixelFormat.Format32bppRgb)){
                    foreach(int h in new[]{720,900,933,1080,1440,2160}){
                        int top=(int)(h*.16);
                        using(var scaled=new D.Bitmap(game,h==game.Height?game.Width:h*16/9,h))
                        using(var crop=scaled.Clone(new D.Rectangle(0,top,scaled.Width,(int)(h*.84)-top),D.Imaging.PixelFormat.Format32bppRgb)){
                            if(h==game.Height){
                                using(var probe=scaled.Clone(DraftPrompt.Box(scaled.Width,h),D.Imaging.PixelFormat.Format32bppRgb))
                                    Assert(DraftPrompt.Visible(probe),"selection visible through the tooltip");
                            }
                            var current=reader.Image(crop,c.draftNames,c.brokerDraftIds);
                            Assert(current!=null&&current.Broker&&current.Covered<0&&current.Ids.SequenceEqual(ids),
                                "Broker under cursor and tooltip "+h);
                            Assert(GameClock.MatchScreen(scaled,true).Countdown,"upper countdown "+h);
                            wheel=current;
                        }
                    }
                }
                Console.WriteLine("Optional Broker cursor, overlapping tooltip and countdown passed at six sizes");
            }
            c.AcceptDraft(wheel,5);Assert(!c.BrawlPreparing(5),"no recommendation after just one read");
            c.AcceptDraft(wheel,5.4);
            Assert(c.BrawlPreparing(5.4)&&c.draftChoices.SequenceEqual(ids)&&c.miniRecommendation.Contains("추천")&&
                c.DraftHeroId==76&&!c.BrawlPreparing(7.3),"fresh Broker wheel enables the Graves opener");
            c.RenderShot(c.DraftLayer(wheel,76),960,128,"brawl-broker-hover");
            var partial=new DraftRead{Broker=true,Arc=true,Covered=2,RetryTitle=true,
                Ids=new uint[]{ids[0],ids[1],0},Enhanced=new bool[3]};
            c.AcceptDraft(partial,7.5);
            Assert(c.BrawlPreparing(7.5)&&c.liveDraft==null&&c.draftChoices.Count==0,"partial wheel never scores old picks");
            c.AcceptDraft(null,8);
            Assert(!c.BrawlPreparing(8),"no persistent guide after wheel closes in combat");

            string lobby=Environment.GetEnvironmentVariable("COACH_ATRIUM_SAMPLE");
            var menu=ModeReader.Parse(new[]{ModeLine("아트리움",.12),ModeLine("연습 공간",.16)},true);
            Assert(menu!=null&&menu.Cue==ModeCue.Menu&&ModeReader.Parse(new[]{ModeLine("아트리움",.12)},true)==null,
                "require the Atrium title and subtitle");
            if(!String.IsNullOrEmpty(lobby)){
                using(var screen=new D.Bitmap(lobby)){
                    menu=GameClock.MatchScreen(screen,true);
                    Assert(menu!=null&&menu.Cue==ModeCue.Menu&&!menu.Countdown,"Atrium clears Brawl");
                    Console.WriteLine("Optional Atrium after round four passed");
                }
            }
            c.ModeSample(ModeRead.FromScore(4,true),9,-1);c.ModeSample(ModeRead.FromScore(4,true),9.6,-1);
            Assert(c.SelectedRound==4&&c.BrawlPreparing(9.7),"next round restores preparation");
            c.ModeSample(menu,10,-1);
            Assert(!c.BrawlPreparing(10)&&c.SelectedRound==4,"hide on first menu without forgetting hero");
            c.ModeSample(menu,10.6,-1);
            Assert(!c.DraftActive&&c.SelectedRound==0&&c.DraftHeroId==0,"confirmed return clears old game");
            c.draftMode.SelectedIndex=1;
            c.ModeSample(menu,12,-1);c.ModeSample(menu,12.6,-1);
            c.AcceptHero(76,13);c.AcceptHero(76,13.5);
            Assert(c.DraftActive&&!c.BrawlPreparing(13.5)&&!c.BrawlLocked,"pinned mode stays quiet in the Atrium");
            Console.WriteLine("Brawl preparation, combat suppression and lobby reset passed");
        }finally{c.win.Close();}
    }
 }
}
