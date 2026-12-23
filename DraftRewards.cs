using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace LaneCoach {
 // A bonus is part of one offer. Id == 0 means a confirmed bonus with
 // no reliable name. Never insert an unknown item into the stats catalog.
 internal sealed class DraftBonus {
    public uint Id;
    public bool Enhanced;
    public static readonly DraftBonus[] None=new DraftBonus[0];
 }
 internal sealed partial class DraftRead {
    public DraftBonus[][] Bonuses;
    public DraftBonus[] Extras(int slot){
        return Bonuses!=null&&slot>=0&&slot<Bonuses.Length&&Bonuses[slot]!=null?
            Bonuses[slot]:DraftBonus.None;
    }
    public DraftBonus[] ForItem(uint id){return Extras(Array.IndexOf(Ids,id));}
    public string RewardKey(){
        return String.Join("/",Ids.Select((id,i)=>id+(Enhanced[i]?"+":"")+
            String.Concat(Extras(i).Select(b=>"~"+b.Id+(b.Enhanced?"+":"")))));
    }
 }
 internal sealed partial class DraftReader {
    // The text sits below the item name, whereas the Bonus tag is above
    // the smaller tilted icon. Rare and Legendary are independent badges.
    static readonly Regex BoostLabel=new Regex(
        @"^(?:(?:tier|t)[1-5]|[1-5](?:티어|단계))?(?:enhanced|강화)(?:아이템|item)?$");
    static readonly Regex BonusLabel=new Regex(
        @"^(?:보너스(?:아이템)?|추가아이템|bonus(?:item)?)(?:[!！]?[x×+]?[12](?:개)?)?$");
    static bool IsBoost(string s){return BoostLabel.IsMatch(s);}
    static void ReadRewards(DraftRead read,Label[] parts,Bitmap crop,Dictionary<string,uint> names,
                            int slot,double x,double y,double step){
        if(read.Broker)return;
        bool wheel=read.Arc&&crop!=null;
        bool bonus=false,two=false;
        foreach(var label in parts){
            if(label.H<.012||label.H>.082)continue;
            double dx=(label.X-x)/step,dy=label.Y-y;
            if(Math.Abs(dx)<.36&&dy>-.305&&dy<.132&&IsBoost(label.Text))
                read.Enhanced[slot]=true;
            if(dx<-.42||dx>.30||dy<-.39||dy>.17||!BonusLabel.IsMatch(label.Text))continue;
            bonus=true;two|=label.Text.EndsWith("2")||label.Text.EndsWith("2개");
        }
        if(wheel&&!read.Enhanced[slot])read.Enhanced[slot]=DraftEnhanced.Visible(crop,slot);
        var first=wheel?QuickBuy.ReadBonusIcon(crop,slot,1):null;
        var second=wheel?QuickBuy.ReadBonusIcon(crop,slot,2):null;
        if(first==null&&!bonus&&second==null)return;
        if(first==null)first=new DraftBonus();
        if(second==null&&two)second=new DraftBonus();
        var extras=second==null?new[]{first}:new[]{first,second};
        foreach(var extra in extras){
            if(extra.Id!=0&&(!names.ContainsValue(extra.Id)||extra.Id==read.Ids[slot]))extra.Id=0;
        }
        if(read.Bonuses==null)read.Bonuses=new DraftBonus[read.Ids.Length][];
        read.Bonuses[slot]=extras;
    }
 }
 partial class Coach {
    static DraftBonus[] Bundle(DraftRead read,uint id){
        return read==null?DraftBonus.None:read.ForItem(id);
    }
    string BonusLine(DraftBonus[] extras){
        if(extras.Length==0)return "";
        if(extras.Length==1&&extras[0].Id==0&&!extras[0].Enhanced)return "추가 지급  ·  이름 미확인";
        return "추가 "+extras.Length+"개   "+String.Join("  +  ",extras.Select(b=>
            (b.Enhanced?"강화 ":"")+(b.Id==0?"이름 미확인":draftItems[b.Id].Name)));
    }
    static string RewardSuffix(bool up,DraftBonus[] extras){
        return (up?"  강화":"")+(extras.Length==0?"":extras.Length==1&&extras[0].Id==0?"  +보너스":"  +"+extras.Length+"개");
    }
 }
}
