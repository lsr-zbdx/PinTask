using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
using System.Threading;
namespace PinTask {
 public partial class Board {
   static int count=0;
   static void Assert(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);count++;}
   public static void Shot(Window w,string name){
     FrameworkElement content=(FrameworkElement)w.Content;
     content.Measure(new Size(w.Width,double.PositiveInfinity));
     content.Arrange(new Rect(0,0,w.Width,content.DesiredSize.Height));
     content.UpdateLayout();
     var bm=new RenderTargetBitmap((int)Math.Ceiling(w.Width),(int)Math.Ceiling(content.DesiredSize.Height),96,96,PixelFormats.Pbgra32);
     bm.Render(content);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bm));
     using(var f=File.Create("test/"+name+".png"))png.Save(f);
   }
   [STAThread] public static void Main(){
     var app=new App();var path="test/"+Guid.NewGuid();var testDb=new Store(path);var data=testDb.Load();
     string d1="2026-12-28 22:05:00",d2="2026-12-29 09:00:00",d3="2026-12-30 14:15:02";
     var t=Logic.Put(data,null,"明天   15:00 测试","详情🪴",d2,d1);
     testDb.Save(data);data=new Store(path).Load();t=data.Tasks.Single();
     Assert(t.Text=="明天   15:00 测试"&&t.Note=="详情🪴"&&t.Created==d1,"title is literal and note round-trips");
     Assert(Logic.Due(data,d1).Count()==0&&Logic.Due(data,d2).Single()==t&&Logic.Due(data,d3).Single()==t,"reminders fire on time or on resume");
     t.Notified=d2;Assert(Logic.Due(data,d3).Count()==0&&Logic.Live(t),"notified tasks remain across days");
     Logic.Put(data,t,"调整内容","",d3,d2);Assert(data.Events[0].Text.Contains("测试")&&data.Events[1].Text=="调整内容"&&t.Notified=="","versions and reminder reset");
     Logic.Change(data,t,"完成",d2);testDb.Save(data);
     Assert(!Logic.Live(t)&&Logic.Status(t)=="已完成"&&Logic.Due(data,d3).Count()==0,"completion is retained");
     Logic.Change(data,t,"恢复",d2);Logic.Change(data,t,"删除",d2);
     testDb.Save(data);Assert(new Store(path).Load().Tasks.Single().Deleted==d2,"soft delete");
     Logic.Change(data,t,"恢复",d3);testDb.Save(data);
     Assert(data.Events.Count==6&&Logic.Live(t)&&Logic.Match(t.Text,t.Note,t.Updated,"12-30"),"restore and date search");
     var sample=new Model();var b=new Board(testDb,sample,true);
     Shot(b,"empty");double least=b.surface.ActualHeight,minW=b.Width;
     Logic.Put(sample,null,"整理设计稿","","",d1);b.Draw();Shot(b,"short");var shortH=b.surface.ActualHeight;
     Logic.Put(sample,null,"确认会议纪要及下一轮测试计划","备注","","2026-12-29 09:30:00");
     Logic.Put(sample,null,"同步今天的测试结果，核对修改前后的交付时间","",d3,d2);
     b.Draw();Shot(b,"main");var longH=b.surface.ActualHeight;
     Assert(b.Width>minW&&longH>shortH&&least>0&&b.Topmost,"content sizing, topmost");
     b.Edit(null);b.History();b.Settings();b.ApiSettings(b);b.SmartSplit(b,"明天下午三点整理会议纪要，周五确认交付时间",x=>{});
     sample.Dark=true;b.RenderOptions();b.Draw();Shot(b,"dark");
     for(int i=0;i<90;i++)Logic.Put(sample,null,"测试项目 "+i+" abcdefghijklmnopqrstuvwxyz","","",d3);
     b.Draw();Shot(b,"scroll");Assert(b.surface.ActualHeight<SystemParameters.WorkArea.Height&&b.list.ScrollableHeight>0,"long lists scroll");
     var prod=new Model();for(int i=0;i<8;i++)Logic.Put(prod,null,"测试 "+i,"","",d1);Logic.Change(prod,prod.Tasks[0],"完成",d2);for(int i=0;i<9;i++)Logic.Put(prod,prod.Tasks[1],"编辑 "+i,"","",d3);
     var c=new Board(testDb,prod,true);Shot(c,"sample");c.History();
     Assert(prod.Tasks.Count==8&&prod.Tasks.Count(Logic.Live)==7&&prod.Events.Count==18,"historical counts");
     Console.WriteLine("Tests OK: "+count);
   }
 }
}
