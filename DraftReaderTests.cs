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
        Assert(a!=null&&!a.Arc&&a.Brawl&&a.Ids.SequenceEqual(new uint[]{1,2,4,6})&&
            a.Enhanced.SequenceEqual(new[]{false,true,false,false}),"four drafts, exact Korean name, wrapped English");
        Assert(DraftReader.Parse(four.Take(4),names)==null,"miscentred partial row");
        var arc=new[]{
            new Label("3 중 1 선택",.09,.18,.04),new Label("강화",.5,.21,.037),
            new Label("대형 탄창",.722,.77,.038),new Label("독성탄",.50,.433,.04),
            new Label("급속 사격",.278,.77,.04)};
        var wheel=DraftReader.Parse(arc,names);
        Assert(wheel!=null&&wheel.Arc&&wheel.Brawl&&wheel.Specific&&wheel.Ids.SequenceEqual(new uint[]{1,2,6})&&
            wheel.Enhanced.SequenceEqual(new[]{false,true,false}),"brawl wheel left, top, right");
        arc[0]=new Label("Cholce 3 0f 3",.09,.18,.04);
        Assert(DraftReader.Parse(arc,names).Specific,"OCR variants of Choice 3 of 3");
        arc[0]=new Label("Select Items",.16,.07,.07);
        Assert(!DraftReader.Parse(arc,names).Specific,"generic header cannot switch mode");
        Assert(DraftReader.Parse(arc.Take(4),names)==null,"incomplete wheel");
        Assert(DraftReader.Parse(arc.Concat(new[]{new Label("브로커",.8,.35,.04)}),names)==null,"reject Broker");
        Assert(DraftReader.Parse(arc.Concat(new[]{new Label("마법 저항",.5,.43,.038)}),names)==null,"ambiguous wheel title");
        CheckWheelIcons();
        if(Environment.GetEnvironmentVariable("COACH_OCR_TESTS")=="1"){
            using(var image=new D.Bitmap(3840,1468)){
                using(var g=D.Graphics.FromImage(image))
                using(var font=new D.Font("Malgun Gothic",64,D.FontStyle.Bold,D.GraphicsUnit.Pixel))
                using(var center=new D.StringFormat{Alignment=D.StringAlignment.Center}){
                    g.Clear(D.Color.FromArgb(26,38,43));
                    g.DrawString("3 중 2 선택",font,D.Brushes.White,348,220,center);
                    g.DrawString("급속 사격",font,D.Brushes.White,1068,1090,center);
                    g.DrawString("독성탄",font,D.Brushes.White,1920,598,center);
                    g.DrawString("대형 탄창",font,D.Brushes.White,2772,1090,center);
                    g.DrawString("다시 굴리기 횟수 사용",font,D.Brushes.White,1920,1035,center);
                }
                var draft=reader.Image(image,draftNames);
                Assert(draft!=null&&draft.Arc&&draft.Specific&&draft.Ids.SequenceEqual(new uint[]{2739107182,3696726732,2356412290}),
                    "4K Korean draft wheel OCR");
            }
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
    void CheckWheelIcons(){
        var ids=new uint[]{1113837674,3812615317,2226497419};
        var labels=new[]{new Label("Round begins in...",.88,.05,.03),
            new Label("Silencer",.278,.77,.04),new Label("Spiritual Overflow",.448,.478,.035)};
        using(var crop=new D.Bitmap(1920,734)){
            ShapeFixture(crop,ShopBook.ById[ids[0].ToString()],534,466,132);
            ShapeFixture(crop,ShopBook.ById[ids[2].ToString()],1386,466,132);
            Assert(DraftReader.Parse(labels,draftNames,crop)==null,"hover tooltip cannot replace hidden item");
            ShapeFixture(crop,ShopBook.ById[ids[1].ToString()],960,220,132);
            var read=DraftReader.Parse(labels,draftNames,crop);
            Assert(read!=null&&read.Arc&&read.Specific&&read.Ids.SequenceEqual(ids),"wheel fallback under a tooltip");
            var silent=DraftReader.Parse(new Label[0],draftNames,crop);
            Assert(silent!=null&&!silent.Specific&&!silent.Brawl&&silent.Ids.SequenceEqual(ids),"unanchored icons require prior brawl confirmation");
            labels[1]=new Label("급속 사격",.278,.77,.04);
            Assert(DraftReader.Parse(labels,draftNames,crop)==null,"conflicting wheel icon and label");
        }
    }
 }
}
