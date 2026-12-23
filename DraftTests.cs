using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckDraft(){
        var c=new Coach();c.Init(false);
        c.OpenDraft();
        c.draftHero.SelectedIndex=c.draftHero.Items.Count-1;
        Assert(c.DraftHeroId==0,"manual all heroes option");
        c.draftHero.SelectedIndex=builds.FindIndex(h=>h.Korean=="헤이즈")+1;
        Assert(c.draftItems.Count==239&&c.draftItems.Values.Count(i=>i.Tier==5)==17&&c.DraftHeroId==13,"draft roster and legendaries");
        const uint burst=2739107182,toxic=3696726732,spirit=2163598980;
        var a=c.draftStats.Stat(13,burst,false);var b=c.draftStats.Stat(13,burst,true);
        Assert(a!=null&&b!=null&&a.Count>b.Count&&a.Count!=c.draftStats.Stat(0,burst,false).Count,"separate upgrade, global, hero samples");
        c.draftQuery.Text="burst fire";Assert(c.draftList.Children.Count==1,"search English");
        c.draftQuery.Clear();c.draftTabs[5].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(c.draftList.Children.Count==17,"legendary filter");
        c.draftTabs[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var sample=new DraftRead{Ids=new[]{burst,toxic,spirit},Enhanced=new[]{true,false,false}};
        c.AcceptDraft(sample,1);c.AcceptDraft(sample,2);Assert(c.liveDraft==null,"no shop false positive without draft header");
        sample.Brawl=sample.Specific=true;c.AcceptDraft(sample,3);Assert(c.liveDraft==null,"require two reads");
        c.AcceptDraft(sample,3.7);Assert(c.liveDraft!=null&&c.DraftActive&&c.draftChoices.Count==3&&c.draftUp.Contains(burst),"three live choices");
        c.UpdateDraft(false,System.Drawing.Rectangle.Empty,c.Now);
        Assert(c.liveDraft==null&&c.draftHeld&&c.draftChoices.Count==3,"keep labelled prior choices on alt-tab");
        c.AcceptDraft(sample,4);c.AcceptDraft(sample,4.4);
        Assert(!c.draftHeld&&c.liveDraft!=null,"refresh after focus change");
        c.counterFocus=(int)Threat.Heal;c.PaintDraft();c.Shot("draft");
        Assert(c.BestDraft(c.draftChoices,c.draftUp.Contains,13)==toxic&&c.Get<StackPanel>("DraftPane").ActualHeight<785,"counterfit preferred and layout fits");
        var preview=c.DraftLayer(sample,13);c.RenderShot(preview,960,128,"draft-overlay");
        var more=new DraftRead{Ids=new[]{toxic,burst,spirit,c.brokerItems[0].Id},Enhanced=new[]{false,false,false,false},Brawl=true,Specific=true};
        c.AcceptDraft(more,4.4);Assert(c.liveDraft==null&&c.draftChoices.Count==0,"reroll removes old hints immediately");
        c.AcceptDraft(more,5.2);Assert(c.draftChoices.Count==4&&!c.draftUp.Contains(burst),"four offer refresh");
        c.Shot("draft-four");c.ChangeDraft(toxic);c.ClearLiveDraft();
        Assert(c.draftEditing&&c.draftChoices.Count==3,"manual choice preserved on signal loss");
        c.draftMode.SelectedIndex=1;sample.Brawl=false;c.AcceptDraft(sample,6);c.AcceptDraft(sample,7);
        Assert(c.liveDraft!=null&&!c.draftEditing&&c.draftChoices.Contains(toxic),"new offers supersede earlier manual comparison");
        c.draftMode.SelectedIndex=2;Assert(!c.DraftActive&&c.liveDraft==null,"normal mode resumes");
        c.ResetDraft();c.ResetCounters();
        Assert(!c.draftEditing&&c.draftChoices.Count==0&&c.DraftHeroId==0,"match reset");
        bool invalid=false;
        try{new DraftBook("D1\t1797994800\n13\t2739107182\t0\t15\t16",c.builds,c.draftItems);}
        catch(InvalidDataException){invalid=true;}
        Assert(invalid,"malformed draft cache rejected");
        c.win.Close();Console.WriteLine("Draft stats, OCR debounce, rerolls, counter synergy, enhanced items and overlay passed");
    }
 }
}
