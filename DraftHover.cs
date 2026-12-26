using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace LaneCoach {
 internal sealed partial class DraftRead {
    // A covered wheel is evidence of continuity only. It cannot vote for
    // a choice, enter Brawl mode, or be passed to the recommendation engine.
    public int Covered=-1,Rerolls=-1;
    public bool RetryTitle; // A missing heading without a tooltip cannot preserve a prior pick.
    internal bool Rerolled(DraftRead prior){
        return prior!=null&&Rerolls>=0&&prior.Rerolls>=0&&prior.Rerolls!=Rerolls;
    }
    internal bool Continues(DraftRead prior){
        if(RetryTitle||Covered<0||prior==null||Rerolled(prior)||prior.Covered>=0||!prior.Arc||prior.Broker!=Broker||prior.Ids.Length!=3)return false;
        for(int i=0;i<3;i++)if(i!=Covered&&Ids[i]!=prior.Ids[i])return false;
        return true;
    }
 }
 internal sealed partial class DraftReader {
    static readonly Regex WheelButton=new Regex(
        @"^(?:다시[굴글]리기|남은리[롤를]|아이[템팀]건[너네][뛰튀위]기|(?:use)?rero[li]{2}|skipitem)");
    static readonly Regex RollCount=new Regex(@"^(?:남은리[롤를*][:：]?([0-9])회|([0-9])rero[li]{2}s?remaining)$");
    static int RemainingRolls(Label[] parts){
        if(parts==null)return -1;
        foreach(var p in parts){
            if(p.Y<.65||p.Y>.93||Math.Abs(p.X-.5)>.10)continue;
            var count=RollCount.Match(p.Text);
            if(count.Success)return int.Parse(count.Groups[1].Value+count.Groups[2].Value);
        }
        return -1;
    }
    static DraftRead WithRollCount(DraftRead read,Label[] parts,Label[] other=null){
        if(read==null||!read.Arc)return read;
        int a=RemainingRolls(parts),b=RemainingRolls(other);
        // A disputed counter must not preserve a stale pick under a tooltip.
        if(a>=0&&b>=0&&a!=b){
            if(read.Covered>=0)read.RetryTitle=true;
            read.Rerolls=-1;
        }else read.Rerolls=Math.Max(a,b);
        return read;
    }
    static bool HasDescription(Label[] parts,double x,double y,double step){
        // Wrapped item descriptions and stat rows fill a column over the
        // obscured icon. A lone duplicate title or a blank card isn't one.
        var rows=parts.Where(p=>Math.Abs(p.X-x)<step*.485&&p.H>=.012&&p.H<.065&&
            p.Y>.08&&p.Y<.865&&p.Text.Length>=3&&!WheelButton.IsMatch(p.Text)&&
            !IsBoost(p.Text)&&!BonusLabel.IsMatch(p.Text)&&!DraftAnchor.IsMatch(p.Text)).ToArray();
        return rows.Length>=4&&rows.Any(p=>Math.Abs(p.Y-y)<.17)&&
            rows.Max(p=>p.Y)-rows.Min(p=>p.Y)>.105&&rows.Any(p=>p.Text.Length>=6);
    }
    static bool WheelPrompt(Label[] parts,double step){
        return parts.Any(p=>DraftAnchor.IsMatch(p.Text)||BrokerAnchor.IsMatch(p.Text)||
            p.Y>.62&&Math.Abs(p.X-.5)<step*.42&&WheelButton.IsMatch(p.Text))||RemainingRolls(parts)>=0;
    }
    internal static DraftRead CoveredWheel(Label[] parts,Bitmap crop,Dictionary<string,uint> names,HashSet<uint> brokers,FrameIcons frame=null){
        if(brokers==null||crop==null||parts.Length>130||parts.Any(p=>ShopAnchor.IsMatch(p.Text)))return null;
        double step=426.0*crop.Height/(734*crop.Width);
        if(step<.17||step>.41)return null;
        if(frame==null)frame=new FrameIcons(crop,names);
        bool prompt=WheelPrompt(parts,step);
        var titles=parts.Where(p=>p.H>=.015&&p.H<.091).Select(p=>Match(p,names)).Where(p=>p!=null).ToArray();
        for(int hidden=0;hidden<3;hidden++){
            if(!HasDescription(parts,.5+(hidden-1)*step,hidden==1?.30:.59,step))continue;
            // Try holiday Broker, ordinary wheel and classic Broker positions.
            for(int layout=0;layout<3;layout++){
                bool broker=layout!=1,shifted=layout==0;
                if(!broker&&parts.Any(p=>BrokerAnchor.IsMatch(p.Text)))continue;
                var ids=new uint[3];
                int icons=0;
                for(int i=0;i<3;i++){
                    if(i==hidden)continue;
                    double x=.5+(i-1)*step,y=shifted?(i==1?.449:.688):(i==1?.435:.77);
                    var matches=titles.Where(p=>Math.Abs(p.Title.X-x)<.039&&Math.Abs(p.Title.Y-y)<.06).ToArray();
                    if(matches.Length>1)break;
                    uint title=matches.Length==1?matches[0].Id:0;
                    if(title!=0&&brokers.Contains(title)!=broker)break;
                    uint icon=frame.Get(i,broker,shifted);
                    if(icon!=0){
                        if(title!=0&&title!=icon)break;
                        icons++;
                    }
                    ids[i]=icon!=0?icon:title;
                    if(ids[i]==0)break;
                }
                if(ids.Distinct().Count()!=3||!prompt&&icons!=2)continue;
                // If the third icon is also readable, defer to the complete
                // parser. In particular, don't mask a conflicting new offer.
                if(frame.Get(hidden,broker,shifted)!=0)continue;
                return WithRollCount(new DraftRead{Covered=hidden,Arc=true,Broker=broker,Ids=ids,Enhanced=new bool[3]},parts);
            }
        }
        return null;
    }
 }
}
