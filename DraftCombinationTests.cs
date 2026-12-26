using System;
using System.Collections.Generic;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    // Feed exact headings to the real parser. This checks the decisions after
    // OCR, not whether the game pixels will yield those headings.
    DraftRead CombinationWheel(uint[] ids,int mask,int bonuses){
        var labels=new List<Label>{new Label("아이템 선택",.1,.1,.04)};
        for(int i=2;i>=0;i--){
            double x=.26+i*.24,y=i==1?.435:.77;
            labels.Add(new Label(draftItems[ids[i]].Name,x,y,.04));
            if((mask&(1<<i))!=0)labels.Add(new Label("강화",x,y+.07,.027));
            int count=bonuses/(i==0?1:i==1?3:9)%3;
            if(count!=0)labels.Add(new Label(count==2?"보너스 아이템 2개":"보너스!",x-.055,y-.31,.031));
        }
        return DraftReader.Parse(labels,draftNames);
    }
    static void ShadeDraftIcon(D.Bitmap plate,int x,int y,int slot,bool tag){
        var box=new D.Rectangle(x-66,y-66,132,132);
        using(var g=D.Graphics.FromImage(plate))
        using(var brush=new D.Drawing2D.LinearGradientBrush(box,D.Color.FromArgb(44,0,190,245),
            D.Color.FromArgb(186,0,190,245),45f+slot*90f)){
            g.FillRectangle(brush,box);
            if(tag)DrawEnhancedTag(g,slot,"ENHANCED",D.Color.FromArgb(63,220,255),0);
        }
    }
    void CheckDraftPatterns(){
        bool full=Environment.GetEnvironmentVariable("COACH_ALL_DRAFT_CASES")=="1";
        int count=0;
        using(var plate=new D.Bitmap(1920,734)){
            foreach(var item in ShopBook.All.Concat(QuickBuy.BrawlShapes)){
                uint id=uint.Parse(item.Id);
                if(!full&&count>=3)break;
                if(!draftNames.ContainsValue(id))continue;
                for(int slot=0;slot<3;slot++){
                    int x=534+426*slot,y=slot==1?220:466;
                    ShapeFixture(plate,item,x,y,132);
                    uint plain=QuickBuy.DraftIcon(plate,slot,draftNames);
                    if(plain==0)plain=QuickBuy.DraftTexture(plate,slot,draftNames,false);
                    Assert(plain==id,"unshaded draft icon "+id+" slot "+slot);
                    ShadeDraftIcon(plate,x,y,slot,false);
                    Assert(QuickBuy.DraftTexture(plate,slot,draftNames,true)==id,
                        "gradient draft icon without a heading "+id+" slot "+slot);
                    count++;
                }
            }
            using(var g=D.Graphics.FromImage(plate))g.Clear(D.Color.DarkCyan);
            Assert(QuickBuy.DraftTexture(plate,0,draftNames,true)==0,"no texture on a flat wash");
        }
        Assert(count==(full?draftItems.Count-brokerDraftIds.Count:1)*3,"incomplete texture coverage");
        Console.WriteLine("Draft textures: {0} ordinary and {0} gradient icon fixtures",count);
    }
    // Reposition the pixels of the three offers, withholding the entire
    // title band. Only the selection cue and actual boost tags remain.
    void CheckDraftPositions(D.Bitmap crop,uint[] ids,int boosted,string item){
        if(Environment.GetEnvironmentVariable("COACH_ALL_DRAFT_CASES")!="1")return;
        var reader=new DraftReader();
        var cue=new[]{new Label("3 중 3 선택",.09,.20,.04),new Label("남은 리*2회",.5,.82,.025)};
        for(int a=0;a<3;a++)for(int b=0;b<3;b++){
            if(a==b)continue;
            int[] order={a,b,3-a-b};
            using(var plate=new D.Bitmap(1920,734)){
                using(var g=D.Graphics.FromImage(plate)){
                    g.Clear(D.Color.Black);
                    for(int slot=0;slot<3;slot++){
                        int from=order[slot],sx=534+426*from,sy=from==1?220:466;
                        int x=534+426*slot,y=slot==1?220:466;
                        foreach(var r in new[]{new D.Rectangle(-80,-80,160,160),new D.Rectangle(-92,129,184,42)}){
                            var dest=r;dest.Offset(x,y);
                            var source=r;source.Offset(sx,sy);
                            g.DrawImage(crop,dest,source,D.GraphicsUnit.Pixel);
                        }
                    }
                }
                int pos=Array.IndexOf(order,boosted);
                var read=reader.RecoverHeadings(plate,draftNames,brokerDraftIds,cue,null);
                Assert(read!=null&&read.Covered<0&&read.Ids.SequenceEqual(order.Select(i=>ids[i]))&&
                    read.Enhanced.SequenceEqual(order.Select(i=>i==boosted))&&read.Rerolls==2,
                    item+" all headings hidden, order "+String.Join(",",order));
                var wrong=new Label(draftItems[ids[(boosted+1)%3]].Name,.5+(pos-1)*.222,pos==1?.435:.77,.04);
                read=reader.RecoverHeadings(plate,draftNames,brokerDraftIds,cue,new[]{wrong});
                Assert(read==null||read.Covered==pos,"conflicting heading cannot confirm "+item);
            }
        }
        Console.WriteLine("Draft textures: six placements without titles passed for "+item);
    }
    // Grit and Compress Cooldown both have similar silhouettes to other
    // items. Exercise their simultaneous recovery with the titles absent.
    void CheckDraftMasks(){
        if(Environment.GetEnvironmentVariable("COACH_ALL_DRAFT_CASES")!="1")return;
        var ids=new uint[]{1672893796,380806748,3144988365};
        var cue=new[]{new Label("3 중 3 선택",.09,.20,.04)};
        var reader=new DraftReader();
        int total=0;
        for(int a=0;a<3;a++)for(int b=0;b<3;b++){
            if(a==b)continue;
            var order=new[]{ids[a],ids[b],ids[3-a-b]};
            for(int mask=0;mask<8;mask++){
                using(var plate=new D.Bitmap(1920,734)){
                    for(int slot=0;slot<3;slot++){
                        int x=534+426*slot,y=slot==1?220:466;
                        ShapeFixture(plate,ShopBook.ById[order[slot].ToString()],x,y,132);
                        if((mask&(1<<slot))==0)continue;
                        ShadeDraftIcon(plate,x,y,slot,true);
                    }
                    var r=DraftReader.Parse(cue,draftNames,plate,brokerDraftIds)??
                        reader.RecoverHeadings(plate,draftNames,brokerDraftIds,cue,null);
                    Assert(r!=null&&r.Covered<0&&r.Ids.SequenceEqual(order)&&
                        r.Enhanced.SequenceEqual(Enumerable.Range(0,3).Select(i=>(mask&(1<<i))!=0)),
                        "simultaneous draft recovery "+a+"/"+b+" mask "+mask);
                    total++;
                }
            }
        }
        Console.WriteLine("Draft textures: {0} simultaneous placements and enhancement masks",total);
    }
    void CheckDraftCombinations(){
        CheckDraftPatterns();CheckDraftMasks();
        var ids=draftItems.Keys.Where(id=>!brokerDraftIds.Contains(id)).OrderBy(id=>id).ToArray();
        int n=ids.Length;
        Assert(n>=4,"draft catalog incomplete");
        var sample=ids.Take(3).ToArray();
        var first=CombinationWheel(sample,0,0);
        Assert(first!=null&&first.Arc&&first.Brawl&&first.Ids.SequenceEqual(sample),"ordered Brawl headings");
        // Counts are independent of primary identity. Verify the entire
        // 2^3 * 3^3 reward space, including collisions between nonempty keys.
        var keys=new HashSet<string>();
        for(int mask=0;mask<8;mask++)for(int code=0;code<27;code++){
            var r=CombinationWheel(sample,mask,code);
            Assert(SameChoices(r,first)&&SameDraft(r,first)==(mask==0&&code==0)&&
                SameDraft(r,CombinationWheel(sample,mask,code))&&keys.Add(r.RewardKey()),"reward identity "+mask+"/"+code);
            int value=code;
            for(int i=0;i<3;i++,value/=3)
                Assert(r.Enhanced[i]==((mask&(1<<i))!=0)&&r.ForItem(sample[i]).Length==value%3,
                    "reward slot "+i+" mask "+mask+" count code "+code);
        }
        int transitions=0;
        for(int hidden=0;hidden<3;hidden++){
            var changed=(uint[])sample.Clone();
            changed[hidden]=sample[(hidden+1)%3];
            Assert(CombinationWheel(changed,7,26)==null,"duplicate heading "+hidden);
            changed[(hidden+1)%3]=sample[hidden];
            var swapped=CombinationWheel(changed,0,0);
            Assert(swapped!=null&&!SameChoices(first,swapped),"swapped heading "+hidden);
            changed[(hidden+1)%3]=sample[(hidden+1)%3];
            changed[hidden]=ids[3];
            var next=CombinationWheel(changed,0,0);
            Assert(next!=null&&!SameChoices(first,next)&&!SameDraft(first,next),"changed heading "+hidden);
            var cover=new DraftRead{Arc=true,Covered=hidden,Ids=(uint[])sample.Clone()};
            cover.Ids[hidden]=0;
            for(int old=-1;old<=3;old++)for(int now=-1;now<=3;now++)
            for(int change=0;change<4;change++)for(int retry=0;retry<2;retry++){
                first.Rerolls=old;cover.Rerolls=now;cover.RetryTitle=retry!=0;
                int a=(hidden+1)%3,b=(hidden+2)%3;
                cover.Ids[a]=(change&1)==0?sample[a]:ids[3];
                cover.Ids[b]=(change&2)==0?sample[b]:sample[hidden];
                bool reroll=old>=0&&now>=0&&old!=now;
                Assert(cover.Rerolled(first)==reroll&&cover.Continues(first)==
                    (!reroll&&retry==0&&change==0),"covered choice continuity "+hidden);
                transitions++;
            }
        }
        // Cache isolated parse results per slot and enhancement. Use distinct
        // bonus counts 0/1/2 as tracers for incorrect item-to-slot lookups.
        var parsed=new DraftRead[6][];
        for(int k=0;k<6;k++){
            parsed[k]=new DraftRead[n];
            int slot=k/2;
            for(int j=0;j<n;j++){
                var wheel=new uint[3];
                for(int i=0;i<3;i++)wheel[(slot+i)%3]=ids[(j+i)%n];
                var r=CombinationWheel(wheel,(k%2)<<slot,21);
                Assert(r!=null&&r.Arc&&r.Ids.SequenceEqual(wheel)&&r.Enhanced[slot]==(k%2==1)&&
                    r.ForItem(ids[j]).Length==slot,"draft slot "+k+" item "+ids[j]);
                parsed[k][j]=r;
            }
        }
        bool full=Environment.GetEnvironmentVariable("COACH_ALL_DRAFT_CASES")=="1";
        int size=full?n:Math.Min(n,6);
        long total=0;
        var row=new DraftRead{Arc=true,Ids=new uint[3],Enhanced=new bool[3],Bonuses=new DraftBonus[3][]};
        // Allocation-free cross product after recognition. Exercise the lookup
        // used by PickDraft and Bundle; do not run scoring or OCR 40M times.
        for(int mask=0;mask<8;mask++){
            var left=parsed[mask&1];var top=parsed[2+((mask>>1)&1)];var right=parsed[4+(mask>>2)];
            for(int a=0;a<size;a++){
                SetCombinationSlot(row,0,left[a]);
                for(int b=0;b<size;b++){
                    if(a==b)continue;
                    SetCombinationSlot(row,1,top[b]);
                    for(int c=0;c<size;c++){
                        if(c==a||c==b)continue;
                        SetCombinationSlot(row,2,right[c]);
                        for(int i=0;i<3;i++){
                            uint id=ids[i==0?a:i==1?b:c];
                            int pos=Array.IndexOf(row.Ids,id);
                            if(pos!=i||row.Enhanced[pos]!=((mask&(1<<i))!=0)||Bundle(row,id).Length!=i)
                                throw new Exception("draft lookup "+a+"/"+b+"/"+c+" mask "+mask);
                        }
                        total++;
                    }
                }
            }
        }
        Assert(total==8L*size*(size-1)*(size-2),"incomplete draft enumeration");
        Console.WriteLine("Draft combinations: {0} slot parses, {1} ordered masks, {2} reward patterns, {3} transitions",
            6*n,total,keys.Count,transitions);
    }
    static void SetCombinationSlot(DraftRead row,int slot,DraftRead source){
        row.Ids[slot]=source.Ids[slot];
        row.Enhanced[slot]=source.Enhanced[slot];
        row.Bonuses[slot]=source.Extras(slot);
    }
 }
}
