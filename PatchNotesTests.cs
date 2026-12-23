using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Controls;

namespace LaneCoach {
 partial class Coach {
    void CheckPatchNotes(){
        string local=ResourceText("patches.tsv");
        var baseRows=KoPatch.Read(local,null);
        Assert(baseRows.Count>=7&&baseRows.All(x=>x.Changes.All(c=>c.Split('|').Length==2)),"Korean patch summaries");
        string sample="<rss><channel><item><title>패치</title><description>&lt;p&gt;영웅 조정&lt;/p&gt;&lt;p&gt;새 공지&lt;/p&gt;</description>"+
          "<link>https://store.steampowered.com/news/app/1422450/view/448834719639929802</link>"+
          "<pubDate>Sat, 19 Dec 2026 21:00:00 +0000</pubDate></item></channel></rss>";
        var data=KoPatch.Read(local,Encoding.UTF8.GetBytes(sample));
        var item=data.Single(x=>x.Id=="448834719639929802");
        Assert(data.Count==baseRows.Count&&item.Date=="2026.12.20"&&item.Body=="영웅 조정\n새 공지"&&item.Advice!="","merge official RSS, Korean date and paragraphs");
        bool invalid=false;
        try{KoPatch.Read(local,Encoding.UTF8.GetBytes(sample.Replace("store.steampowered.com","example.org")));}
        catch(InvalidDataException){invalid=true;}
        Assert(invalid,"reject external news links");
        Assert(KoPatch.Read(local,Encoding.UTF8.GetBytes(sample.Replace("영웅 조정","English").Replace("새 공지","News"))).All(x=>x.Body==""),"do not label English as Korean");
        OpenPatches();Shot("patch-notes");
        Assert(patchList.Children.Count>=7&&Get<StackPanel>("PatchPane").ActualHeight<=750,"news layout");
        patchQuery.Text="세라핌";
        Assert(patch!=null&&patch.Id==item.Id,"item lookup");
        notes=data;patchQuery.Text="새 공지";
        Assert(patch==item&&patchFull&&patchText.Children.OfType<TextBlock>().Last().Text=="새 공지","official article with a search");
        patchQuery.Text="012345670000";
        Assert(patch==null&&patchList.Children.Count==0,"empty patch search");
        notes=baseRows;patchQuery.Clear();ClosePanel();
        Console.WriteLine("Steam Korean feed, event links, search and local patch summaries passed");
    }
 }
}
