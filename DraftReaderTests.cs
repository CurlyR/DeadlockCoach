using System;
using System.Collections.Generic;
using System.Linq;
using D=System.Drawing;
using Label=LaneCoach.DraftReader.Label;

namespace LaneCoach {
 partial class Coach {
    void CheckDraftRead(){
        var names=new Dictionary<string,uint>{{"급속사격",1},{"burstfire",1},{"독성탄",2},{"toxicbullets",2},
            {"마법저항",3},{"spiritresilience",3},{"강화탄창",4},{"탄창",5},{"대형탄창",6},{"titanicmagazine",6}};
        var reader=new DraftReader();
        var examples=new List<Label>{
            new Label("마법 저항",.77,.48,.037),new Label("강화",.51,.30,.036),
            new Label("급속 사격",.23,.48,.037),new Label("독성탄",.5,.50,.036)};
        var match=DraftReader.Parse(examples,names);
        Assert(match!=null&&!match.Brawl&&match.Ids.SequenceEqual(new uint[]{1,2,3})&&
            match.Enhanced.SequenceEqual(new[]{false,true,false}),"unanchored row must not trigger auto mode");
        examples.Add(new Label("다시 굴리기 횟수 사용",.5,.77,.034));
        Assert(DraftReader.Parse(examples,names).Brawl,"specific KR draft anchor");
        examples.Add(new Label("All Items",.5,.14,.046));
        Assert(DraftReader.Parse(examples,names)==null,"exclude shop");
        examples.RemoveAt(examples.Count-1);
        examples[0]=new Label("마법 저항 증가",.77,.48,.037);
        Assert(DraftReader.Parse(examples,names)==null,"no substring inference");
        examples[0]=new Label("대형 탄창",.77,.74,.037);
        Assert(DraftReader.Parse(examples,names)==null,"not a single row");
        examples[0]=new Label("급속 사격",.77,.48,.037);
        Assert(DraftReader.Parse(examples,names)==null,"no duplicates");
        var four=new[]{
            new Label("Choice 2 of 3",.5,.12,.037),new Label("Burst Fire",.17,.46,.041),
            new Label("Enhanced Toxic Bullets",.39,.46,.035),new Label("강화 탄창",.61,.45,.036),
            new Label("Titanic",.83,.46,.034),new Label("Magazine",.83,.505,.033)};
        var a=DraftReader.Parse(four,names);
        Assert(a!=null&&a.Brawl&&a.Ids.SequenceEqual(new uint[]{1,2,4,6})&&
            a.Enhanced.SequenceEqual(new[]{false,true,false,false}),"four drafts, exact Korean name, wrapped English");
        Assert(DraftReader.Parse(four.Take(4),names)==null,"miscentred partial row");
        if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1"){
            using(var image=new D.Bitmap(1440,660)){
                using(var g=D.Graphics.FromImage(image))
                using(var font=new D.Font("Arial",36,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                using(var center=new D.StringFormat{Alignment=D.StringAlignment.Center}){
                    g.Clear(D.Color.FromArgb(26,38,43));
                    g.DrawString("SELECT ITEMS",font,D.Brushes.White,720,48,center);
                    g.DrawString("Burst Fire",font,D.Brushes.White,295,294,center);
                    g.DrawString("Toxic Bullets",font,D.Brushes.White,720,294,center);
                    g.DrawString("Titanic Magazine",font,D.Brushes.White,1145,294,center);
                    g.DrawString("Use Re-Roll",font,D.Brushes.White,720,530,center);
                }
                var draft=reader.Image(image,names);
                Assert(draft!=null&&draft.Brawl&&draft.Ids.SequenceEqual(new uint[]{1,2,6}),"Windows draft OCR");
            }
            using(var image=new D.Bitmap(1440,660)){
                using(var g=D.Graphics.FromImage(image))
                using(var font=new D.Font("Malgun Gothic",36,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                using(var center=new D.StringFormat{Alignment=D.StringAlignment.Center}){
                    g.Clear(D.Color.FromArgb(26,38,43));
                    g.DrawString("아이템 선택",font,D.Brushes.White,720,48,center);
                    g.DrawString("급속 사격",font,D.Brushes.White,295,294,center);
                    g.DrawString("독성탄",font,D.Brushes.White,720,294,center);
                    g.DrawString("대형 탄창",font,D.Brushes.White,1145,294,center);
                    g.DrawString("다시 굴리기 횟수 사용",font,D.Brushes.White,720,530,center);
                }
                var draft=reader.Image(image,draftNames);
                Assert(draft!=null&&draft.Brawl&&draft.Ids.SequenceEqual(new uint[]{2739107182,3696726732,2356412290}),"Windows Korean draft OCR");
            }
            Console.WriteLine("Windows OCR Korean and English draft rows passed");
        }
        Console.WriteLine("Draft headings, anchors, alignment, enhancement and ambiguity checks passed");
    }
 }
}
