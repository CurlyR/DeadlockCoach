using System;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftRewards(){
        var row=new[]{
            new Label("강화 탄창",.17,.46,.04),new Label("마법 강화",.39,.46,.04),
            new Label("폭발 강화",.61,.46,.04),new Label("독성탄",.83,.46,.04)};
        var exact=DraftReader.Parse(row.Concat(new[]{
            new Label("Rare!",.17,.26,.04),new Label("전설",.39,.26,.04),
            new Label("희귀!",.61,.26,.04),new Label("Legendary!",.83,.26,.04),
            new Label("보너스 피해",.39,.51,.03),new Label("강화 효과",.83,.53,.03)}),draftNames);
        Assert(exact!=null&&!exact.Arc&&exact.Ids.SequenceEqual(new uint[]{2407033488,7409189,3294954488,3696726732})&&
            !exact.Enhanced.Any(v=>v)&&exact.Ids.All(id=>exact.ForItem(id).Length==0),
            "literal item names, rarity and effect descriptions are not reward tags");
        var strip=DraftReader.Parse(row.Concat(new[]{
            new Label("2단계 강화",.17,.552,.033),new Label("보너스 아이템 2개",.33,.18,.032),
            new Label("BONUS!",.56,.18,.032),new Label("Tier 3 Enhanced!",.83,.553,.032)}),draftNames);
        Assert(strip!=null&&strip.Ids.SequenceEqual(exact.Ids)&&strip.Enhanced.SequenceEqual(new[]{true,false,false,true})&&
            strip.Extras(0).Length==0&&strip.Extras(1).Length==2&&strip.Extras(2).Length==1&&strip.Extras(3).Length==0,
            "independent tags below a four-item row and two unknown Korean bonuses");
        Assert(strip.ForItem(7409189).All(b=>b.Id==0&&!b.Enhanced)&&strip.ForItem(0).Length==0&&
            strip.Extras(-1).Length==0&&strip.Extras(4).Length==0,"no invented bonus IDs or out-of-range slots");

        var wheel=new[]{
            new Label("독성탄",.722,.770,.04),new Label("마법 강화",.5,.435,.04),
            new Label("강화 탄창",.278,.770,.04)};
        var tagged=DraftReader.Parse(wheel.Concat(new[]{
            new Label("강화",.278,.84,.027),new Label("보너스!",.222,.455,.031),
            new Label("Bonus Item ×2",.446,.125,.03),new Label("Enhanced",.5,.505,.028),
            new Label("전설!",.722,.545,.035),new Label("강화",.61,.82,.026)}),draftNames);
        Assert(tagged!=null&&tagged.Arc&&tagged.Ids.SequenceEqual(new uint[]{2407033488,7409189,3696726732})&&
            tagged.Enhanced.SequenceEqual(new[]{true,true,false})&&tagged.ForItem(2407033488).Length==1&&
            tagged.ForItem(7409189).Length==2&&tagged.ForItem(3696726732).Length==0,
            "wheel order stays left, top, right despite OCR order and unrelated tags between slots");
        var plain=DraftReader.Parse(wheel,draftNames);
        var bonus=DraftReader.Parse(wheel.Concat(new[]{new Label("추가 아이템",.66,.47,.031)}),draftNames);
        var up=DraftReader.Parse(wheel.Concat(new[]{new Label("강화 아이템",.722,.844,.03)}),draftNames);
        Assert(plain!=null&&bonus!=null&&up!=null&&bonus.Extras(2).Length==1&&up.Enhanced[2]&&
            new[]{plain,bonus,up,tagged}.Select(r=>r.RewardKey()).Distinct().Count()==4,
            "same primary items with different rewards must have different comparison keys");

        using(var crop=new D.Bitmap(1920,734)){
            using(var g=D.Graphics.FromImage(crop))g.Clear(D.Color.FromArgb(28,26,24));
            BonusFixture(crop,0,2,"2163598980",D.Color.FromArgb(123,186,29),false,false);
            BonusFixture(crop,0,1,"2739107182",D.Color.FromArgb(236,151,25),false,true);
            var icons=DraftReader.Parse(wheel,draftNames,crop);
            Assert(icons!=null&&icons.Ids.SequenceEqual(plain.Ids)&&!icons.Enhanced.Any(v=>v)&&
                icons.Extras(1).Length==0&&icons.Extras(2).Length==0,"bonus arrow does not enhance the main item");
            var pair=icons.ForItem(2407033488);
            Assert(pair.Length==2&&pair[0].Id==2739107182&&pair[0].Enhanced&&
                pair[1].Id==2163598980&&!pair[1].Enhanced,"both named bonuses belong to the left offer");
            string key=icons.RewardKey();
            pair[0].Enhanced=false;
            Assert(icons.RewardKey()!=key,"bonus enhancement changes the comparison key");
            pair[0].Enhanced=true;
            Array.Reverse(pair);
            Assert(icons.RewardKey()!=key,"bonus order changes the comparison key");

            using(var g=D.Graphics.FromImage(crop))g.Clear(D.Color.FromArgb(28,26,24));
            BonusFixture(crop,2,2,"2163598980",D.Color.FromArgb(123,186,29),false,false);
            var partial=DraftReader.Parse(wheel,draftNames,crop);
            Assert(partial!=null&&partial.Extras(2).Length==2&&partial.Extras(2)[0].Id==0&&
                partial.Extras(2)[1].Id==2163598980,"hidden first bonus preserves the visible second position");
            var duplicate=(Label[])wheel.Clone();
            duplicate[0]=new Label("마법 저항",.722,.77,.04);
            var repeated=DraftReader.Parse(duplicate,draftNames,crop);
            Assert(repeated!=null&&repeated.Ids[2]==2163598980&&repeated.Extras(2).Length==2&&
                repeated.Extras(2)[1].Id==0,"do not count the main title again as a named bonus");
        }
        Console.WriteLine("Draft reward names, rarity, slot association and comparison keys passed");
    }
 }
}
