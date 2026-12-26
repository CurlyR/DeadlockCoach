using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;

namespace LaneCoach {
 // Ordering is left, top, right on the wheel and left-to-right on a strip.
 // The caller confirms a second independent sample before showing advice.
 internal sealed partial class DraftRead {
    public uint[] Ids;
    public bool[] Enhanced;
    public bool Brawl,Specific,Arc,Broker;
 }

 internal sealed partial class DraftReader {
    readonly CombatReader ocr=new CombatReader();
    // A retry at a different OCR width still uses the same original pixels.
    // Cache misses as well as hits, only for the lifetime of this one sample.
    internal sealed class FrameIcons {
        readonly Bitmap crop;
        readonly Dictionary<string,uint> names;
        readonly uint?[] seen=new uint?[9];
        internal FrameIcons(Bitmap source,Dictionary<string,uint> catalog){crop=source;names=catalog;}
        internal uint Get(int slot,bool broker,bool shifted){
            int index=slot+(!broker?0:shifted?6:3);
            if(!seen[index].HasValue)seen[index]=QuickBuy.DraftIcon(crop,slot,names,broker,shifted);
            return seen[index].Value;
        }
    }
    internal static string Key(string text){
        return BuildHero.Normalize(text.Replace('’','\'').Trim().Trim('!','！',':','：','·'));
    }
    internal sealed class Label {
        internal readonly double X,Y,H;
        internal readonly string Text;
        internal Label(string text,double x,double y,double height){
            Text=Key(text);
            X=x;Y=y;H=height;
        }
    }
    sealed class Candidate {
        public Label Title;
        public uint Id;
        public bool Enhanced;
    }
    // Windows can return the three headings as a single line. Split only
    // across a wide horizontal gap; never search arbitrary substrings.
    internal static IEnumerable<Label> Labels(OcrResult result,int width,int height){
        foreach(var line in result.Lines){
            var words=line.Words.OrderBy(w=>w.BoundingRect.X).ToArray();
            for(int i=0;i<words.Length;){
                int start=i++;
                var r=words[start].BoundingRect;
                double l=r.X,t=r.Y,b=r.Bottom,right=r.Right;
                while(i<words.Length){
                    var next=words[i].BoundingRect;
                    if(next.X-right>Math.Max(width*.014,Math.Max(next.Height,r.Height)*1.2))break;
                    t=Math.Min(t,next.Y);b=Math.Max(b,next.Bottom);right=Math.Max(right,next.Right);
                    i++;
                }
                string value=String.Join("",words.Skip(start).Take(i-start).Select(w=>w.Text));
                yield return new Label(value,(l+right)/2/width,(t+b)/2/height,(b-t)/height);
            }
        }
    }
    static readonly Regex DraftAnchor=new Regex(
        @"^(?:길거리난투|streetbraw[li]|다시굴리기횟수사용|남은리롤[:：]?\d+회|아이템건너뛰기|[1-9]중[1-9]선택|cho[il1]ce[1-9il][o0]f[1-9il]|userero[li]{2}|\d+rero[li]{2}s?remaining|skipitem|라운드시작까지|roundbeginsin)[.…„]*$");
    static readonly Regex ShopAnchor=new Regex(
        @"^(?:allitems|brows[e]?builds|builds|quickbuy|sellitems?|inventory|corruptanitem|모든아이템|전체아이템|빌드탐색|빠른구매|아이템판매|보관함|아이템타락)$");
    static readonly Regex BrokerAnchor=new Regex(
        @"^(?:(?:the)?broker(?:'?soffer)?|(?:브로커|암상인)(?:의제안)?)$");
    internal static bool BrokerTitle(string text){return BrokerAnchor.IsMatch(text);}
    static Candidate Match(Label title,Dictionary<string,uint> names){
        uint id;
        string key=title.Text;
        if(names.TryGetValue(key,out id))return new Candidate{Id=id,Title=title};
        // Korean Windows OCR often reads the double L in Bullets as II.
        // Try this one glyph substitution only against a complete name.
        if(key.Contains("ii")&&names.TryGetValue(key.Replace("ii","ll"),out id))
            return new Candidate{Id=id,Title=title};
        if(key.StartsWith("l",StringComparison.Ordinal)&&names.TryGetValue("i"+key.Substring(1),out id))
            return new Candidate{Id=id,Title=title};
        // Exact names take precedence: 강화 탄창 is an ordinary item name.
        foreach(string prefix in new[]{"enhanced","강화"}){
            if(key.StartsWith(prefix,StringComparison.Ordinal)&&names.TryGetValue(key.Substring(prefix.Length),out id))
                return new Candidate{Id=id,Enhanced=true,Title=title};
            if(key.EndsWith(prefix,StringComparison.Ordinal)&&names.TryGetValue(key.Substring(0,key.Length-prefix.Length),out id))
                return new Candidate{Id=id,Enhanced=true,Title=title};
        }
        return null;
    }
    internal static DraftRead Parse(IEnumerable<Label> labels,Dictionary<string,uint> names){
        return Parse(labels,names,null);
    }
    internal static DraftRead Parse(IEnumerable<Label> labels,Dictionary<string,uint> names,Bitmap crop,HashSet<uint> brokers=null,FrameIcons frame=null){
        if(names==null||names.Count==0||labels==null)return null;
        var parts=labels.Where(l=>l.Text.Length>0&&l.H>=.010&&l.H<.18).Take(131).ToArray();
        if(parts.Length>130||parts.Any(l=>ShopAnchor.IsMatch(l.Text)))return null;
        if(frame==null)frame=new FrameIcons(crop,names);
        bool brokerTitle=parts.Any(l=>BrokerTitle(l.Text));
        if(brokerTitle&&brokers==null)return null;
        bool specific=parts.Any(l=>DraftAnchor.IsMatch(l.Text));
        bool brawl=specific||parts.Any(l=>l.Text=="아이템선택"||l.Text=="selectitems");
        var picks=new List<Candidate>();
        foreach(var p in parts){
            if(p.X<.035||p.X>.965||p.Y<.12||p.Y>.89||p.H<.015||p.H>.091)continue;
            var hit=Match(p,names);
            if(hit==null&&!IsBoost(p.Text)){
                // Support a wrapped long heading only when the second line
                // is immediately below, centred, and in the same font size.
                var line2=parts.Where(next=>next.Y>p.Y&&next.Y-p.Y<p.H*1.95&&
                    Math.Abs(p.X-next.X)<.037&&next.H>p.H*.62&&next.H<p.H*1.6&&!IsBoost(next.Text)).ToArray();
                uint id;
                if(line2.Length==1&&names.TryGetValue(p.Text+line2[0].Text,out id))
                    hit=new Candidate{Title=p,Id=id};
            }
            if(hit!=null&&hit.Id!=0)picks.Add(hit);
        }
        // Three items sit in a triangle in the native client. A hover
        // tooltip can obscure one heading and repeat a DIFFERENT one.
        // The holiday layout raises the outer cards and lowers the middle
        // one. A Broker offer alone cannot distinguish Brawl from a shop.
        if(brokers!=null&&(brokerTitle||picks.Count==0||picks.Any(p=>brokers.Contains(p.Id)))){
            var special=Wheel(crop,names,parts,picks,false,false,brokers,true,frame)??
                Wheel(crop,names,parts,picks,false,false,brokers,false,frame);
            if(special!=null)return special;
        }
        if(!brokerTitle){
            var wheel=Wheel(crop,names,parts,picks,brawl,specific,null,false,frame);
            if(wheel!=null&&(brokers==null||!wheel.Ids.Any(brokers.Contains)))return wheel;
        }
        if(picks.Count<3||picks.Count>4||picks.Select(p=>p.Id).Distinct().Count()!=picks.Count)return null;
        var row=picks.OrderBy(p=>p.Title.X).ToArray();
        bool broker=brokers!=null&&row.Length==3&&row.All(p=>brokers.Contains(p.Id));
        if(!broker&&(brokerTitle||brokers!=null&&row.Length==3&&row.Any(p=>brokers.Contains(p.Id))))return null;
        double step=(row.Last().Title.X-row.First().Title.X)/(row.Length-1);
        double center=(row.Last().Title.X+row.First().Title.X)*.5;
        // Reject inventory grids, sidebars, isolated tooltip words and a
        // partial row of four. All coordinates refer to the central crop.
        if(step<(broker?.075:.12)||step>.40||Math.Abs(center-.5)>Math.Min(.105,step*.43))return null;
        if(row.Max(p=>p.Title.H)>row.Min(p=>p.Title.H)*1.95||
           row.Max(p=>p.Title.Y)-row.Min(p=>p.Title.Y)>.11)return null;
        for(int i=1;i<row.Length;i++)
            if(Math.Abs(row[i].Title.X-row[i-1].Title.X-step)>step*.32)return null;
        var result=new DraftRead{Brawl=brawl&&!broker,Specific=specific&&!broker,Broker=broker,Ids=row.Select(p=>p.Id).ToArray(),
            Enhanced=row.Select(p=>!broker&&p.Enhanced).ToArray()};
        for(int i=0;i<row.Length;i++)ReadRewards(result,parts,crop,names,i,row[i].Title.X,row[i].Title.Y,step);
        return result;
    }
    static DraftRead Wheel(Bitmap crop,Dictionary<string,uint> names,Label[] parts,List<Candidate> picks,bool brawl,bool specific,HashSet<uint> brokers,bool shifted,FrameIcons frame){
        // Relative to the 16%-84% strip. In the 1080p layout the side
        // icons are 426 px either side of centre and 246 px below the top.
        double step=crop==null?.24:426.0*crop.Height/(734*crop.Width);
        if(step<.17||step>.41)return null;
        var ids=new uint[3];
        var enhanced=new bool[3];
        for(int i=0;i<3;i++){
            double x=.5+(i-1)*step,y=shifted?(i==1?.449:.688):(i==1?.435:.77);
            var labels=picks.Where(p=>Math.Abs(p.Title.X-x)<.039&&Math.Abs(p.Title.Y-y)<.06).ToArray();
            if(labels.Length>1)return null;
            if(labels.Length==1){
                // A line of tooltip stats (e.g. Spirit Resilience) can be
                // an exact item name. Require the icon within dense text.
                if(crop!=null&&HasDescription(parts,x,i==1?.30:.59,step)&&
                    frame.Get(i,brokers!=null,shifted)!=labels[0].Id)return null;
                ids[i]=labels[0].Id;enhanced[i]=labels[0].Enhanced;
                if(brokers!=null&&!brokers.Contains(ids[i]))return null;
            }
        }
        int titles=ids.Count(id=>id!=0);
        if(titles<3){
            // For a missing heading require a complete icon match, never
            // substitute an item named in the tooltip or a bonus card.
            if(crop==null)return null;
            int confirmed=0;
            for(int i=0;i<3;i++){
                uint icon=frame.Get(i,brokers!=null,shifted);
                if(icon==0&&ids[i]==0)return null;
                if(icon==0)continue;
                if(ids[i]!=0&&ids[i]!=icon)return null;
                ids[i]=icon;confirmed++;
            }
            if(confirmed<2||(!brawl&&titles<2&&confirmed<3))return null;
        }
        if(ids.Contains(0u)||ids.Distinct().Count()!=3)return null;
        if(brokers!=null){
            if(!ids.All(brokers.Contains))return null;
            return new DraftRead{Broker=true,Ids=ids,Enhanced=new bool[3],Arc=true};
        }
        var result=new DraftRead{Brawl=brawl,Specific=specific,Ids=ids,Enhanced=enhanced,Arc=true};
        for(int i=0;i<3;i++)ReadRewards(result,parts,crop,names,i,.5+(i-1)*step,i==1?.435:.77,step);
        return result;
    }
    // Avoid extra OCR sizes and seasonal icon searches on ordinary play
    // frames. The logo is stylized and can disappear even on a valid offer.
    internal static bool BrokerCue(Label[] parts,Dictionary<string,uint> names,HashSet<uint> brokers){
        if(parts.Length>130||parts.Any(p=>ShopAnchor.IsMatch(p.Text)))return false;
        foreach(var p in parts){
            uint id;
            if(BrokerTitle(p.Text)||WheelButton.IsMatch(p.Text)||
                names.TryGetValue(p.Text,out id)&&brokers.Contains(id))return true;
        }
        return false;
    }
    internal DraftRead Image(Bitmap crop,Dictionary<string,uint> names,HashSet<uint> brokers=null,bool lane=false){
        if(crop==null||crop.Width<400||crop.Height<200)return null;
        int width=Math.Min(1480,Math.Max(1140,crop.Width));
        Label[] primary=ReadAt(crop,width),other=null;
        if(lane&&brokers!=null&&!BrokerCue(primary,names,brokers))brokers=null;
        var frame=new FrameIcons(crop,names);
        var first=WithRollCount(Parse(primary,names,crop,brokers,frame),primary);
        if(first!=null||brokers==null)return first;
        // Prefer all three items at either scale over a partial observation.
        // Two reads of the same captured frame are still only one vote.
        if(width!=1140){
            other=ReadAt(crop,1140);
            var second=Parse(other,names,crop,brokers,frame);
            if(second!=null)return WithRollCount(second,primary,other);
        }
        if(primary.Any(p=>ShopAnchor.IsMatch(p.Text))||other!=null&&other.Any(p=>ShopAnchor.IsMatch(p.Text)))return null;
        var covered=CoveredWheel(primary,crop,names,brokers,frame)??(other==null?null:CoveredWheel(other,crop,names,brokers,frame));
        return covered!=null?WithRollCount(covered,primary,other):RecoverHeadings(crop,names,brokers,primary,other,frame);
    }
    Label[] ReadAt(Bitmap crop,int width){
        int height=(int)Math.Round(crop.Height*(double)width/crop.Width);
        using(var reduced=new Bitmap(crop,width,height)){
            var result=ocr.Recognize(reduced);
            // Without legible prompts all three icons can help an already
            // confirmed brawl. They cannot trigger a switch into brawl.
            return result==null?new Label[0]:Labels(result,width,height).ToArray();
        }
    }
 }
 sealed partial class QuickBuy {
    // Reuse the built-in icon fingerprints. The active-item banner can
    // obscure the bottom edge, so tolerate a few pixels of vertical shift.
    internal static uint DraftIcon(Bitmap crop,int slot,Dictionary<string,uint> names,bool broker=false,bool shifted=false){
        return DraftTile(crop,slot,shifted).RecognizeDraftIcon(names,broker);
    }
    // A cyan wash obscures the usual brightness pattern. Require the same
    // winner on the red channel with and without the four outer corners.
    // Only a strong pair can stand on its own if the heading was unreadable.
    internal static uint EnhancedIcon(Bitmap crop,int slot,Dictionary<string,uint> names,uint hint){
        var tile=DraftTile(crop,slot,false);
        for(int i=0;i<tile.data.Length;i+=4)tile.data[i]=tile.data[i+1]=tile.data[i+2];
        double whole,gap,inside,lead;
        var best=tile.RankDraftArea(false,false,out whole,out gap);
        uint id;
        if(best==null||whole<.65||gap<.025||!uint.TryParse(best.Id,out id)||!names.ContainsValue(id)||
            hint!=0&&hint!=id)return 0;
        if(tile.RankDraftArea(true,false,out inside,out lead)!=best)return 0;
        // Very close matches in both regions can share a common silhouette.
        if(whole>=.97&&inside>=.97&&gap>=.065&&lead>=.09)return id;
        if(hint==0)return whole>=.85&&gap>=.10&&inside>=.85&&lead>=.12?id:0;
        if(gap>=.06&&inside>=.60&&lead>=.12)return id;
        // A round active item can resemble other circular icons in red.
        // Require a clear third vote from its original, full-colour interior.
        bool strongRed=whole>=.84&&inside>=.85&&lead>=.075;
        // On some boosted active items the white centre is still distinct
        // in colour, but the red channel loses detail. Require an OCR hint
        // and the same winner in all three comparisons. A weaker red match
        // must have a much clearer lead in the original colour interior.
        if(!strongRed&&(whole<.72||inside<.74||lead<.03))return 0;
        double normal,margin;
        if(DraftTile(crop,slot,false).RankDraftArea(true,false,out normal,out margin)!=best)return 0;
        bool clear=strongRed ? normal>=.75&&margin>=.12 : normal>=.88&&margin>=.17;
        return clear?id:0;
    }
    static QuickBuy DraftTile(Bitmap crop,int slot,bool shifted){
        // Resample the icon alone rather than copying a full 4K draft.
        float scale=crop.Height/734f;
        float x=crop.Width*.5f+(slot-1)*426*scale,y=(shifted?(slot==1?230:406):(slot==1?220:466))*scale;
        using(var tile=new Bitmap(160,160)){
            using(var g=Graphics.FromImage(tile)){
                g.DrawImage(crop,new RectangleF(0,0,160,160),
                    new RectangleF(x-80*scale,y-80*scale,160*scale,160*scale),GraphicsUnit.Pixel);
            }
            return new QuickBuy(tile,1080);
        }
    }
    ShopItem RankDraftArea(bool interior,bool broker,out double high,out double gap){
        ShopItem best=null;high=0;double second=0;
        for(int dx=-2;dx<=2;dx+=2)
        for(int dy=-4;dy<=4;dy+=2)
        for(int size=128;size<=140;size+=4){
            if(!Feature((80+dx)/1080.0,(80-dy)/1080.0,size/1080.0))continue;
            if(interior){
                if(broker)RankRoundIcon(BrokerIndex.All,ref best,ref high,ref second);
                else{
                    RankRoundIcon(ShopBook.All,ref best,ref high,ref second);
                    RankRoundIcon(BrawlIndex.All,ref best,ref high,ref second);
                }
            }else if(broker)RankBroker(ref best,ref high,ref second);
            else {Rank(ref best,ref high,ref second);RankBrawl(ref best,ref high,ref second);}
        }
        gap=high-second;
        return best;
    }
    uint RecognizeDraftIcon(Dictionary<string,uint> names,bool broker){
        // A circular active item can expose the animated background in
        // all four corners. Keep full-tile matches first. Only retry a
        // plausible but uncertain match, using stricter interior evidence.
        ShopItem full=null;
        for(int pass=0;pass<2;pass++){
            double high,margin;
            var best=RankDraftArea(pass==1,broker,out high,out margin);
            if(best==null||high<.40)return 0;
            double gap=pass==1?.10:!broker?.09:high>=.97?.08:high>=.90?.09:.12;
            if(pass==0)full=best;
            if(high<(pass==1?.92:.79)||margin<gap){
                if(!broker||pass!=1||best!=full||high<.82||margin<.05||!ConfirmBrokerRows(best.Id))continue;
            }
            uint id;
            return uint.TryParse(best.Id,out id)&&names.ContainsValue(id)?id:0;
        }
        return 0;
    }
 }
 static partial class GameClock {
    static readonly DraftReader draftOcr=new DraftReader();
    internal static DraftRead ReadDraft(Dictionary<string,uint> names,HashSet<uint> brokers,bool probe,bool lane=false){
        IntPtr old=IntPtr.Zero;
        try{
            IntPtr game=ForegroundGame();
            if(game==IntPtr.Zero)return null;
            old=SetThreadDpiAwarenessContext(new IntPtr(-4));
            Rect rc;Point origin=new Point();
            if(!GetClientRect(game,out rc)||!ClientToScreen(game,ref origin)||rc.R<rc.B||rc.B<720||rc.B>4320)return null;
            if(probe){
                var box=DraftPrompt.Box(rc.R,rc.B);
                using(var area=ReadPart(game,origin.X+box.X,origin.Y+box.Y,box.Width,box.Height))
                    if(!DraftPrompt.Visible(area)||GetForegroundWindow()!=game)return null;
            }
            // Exclude the score strip and inventory. The advice strip ends
            // above the item-title search area, including on ultrawide.
            // Keep the left-hand "Choice n of 3" and right-hand round
            // labels. Cutting either edge can erase the only brawl cue.
            int width=Math.Min(rc.R,(int)(rc.B*1.78));
            int top=(int)(rc.B*.16),height=(int)(rc.B*.84)-top;
            using(var crop=ReadPart(game,origin.X+(rc.R-width)/2,origin.Y+top,width,height)){
                if(GetForegroundWindow()!=game)return null;
                var result=draftOcr.Image(crop,names,brokers,lane);
                // The wheel itself is shared. During a mode transition a
                // visible Brawl score strip vetoes regular-game statistics.
                if(lane&&result!=null&&result.Broker&&GetForegroundWindow()==game){
                    var strip=BrawlHud.ScoreBox(rc.R,rc.B);
                    using(var score=ReadPart(game,origin.X+strip.X,origin.Y+strip.Y,strip.Width,strip.Height))
                        if(BrawlHud.CroppedRound(score,rc.B)>0)return null;
                }
                return GetForegroundWindow()==game?result:null;
            }
        }catch(Exception){return null;}
        finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
    }
 }
}
