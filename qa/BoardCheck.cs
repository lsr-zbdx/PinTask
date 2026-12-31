using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
namespace PinTask {
 public partial class Board {
   static int n;
   static void Expect(bool match,string test){if(!match)throw new Exception(test);n++;}
   static IEnumerable<FrameworkElement> Walk(DependencyObject root){
     for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
       var child=VisualTreeHelper.GetChild(root,i);
       if(child is FrameworkElement)yield return (FrameworkElement)child;
       foreach(var next in Walk(child))yield return next;
     }
   }
   void Render(string file){
     var root=(FrameworkElement)Content;
     root.Measure(new Size(Width,double.PositiveInfinity));root.Arrange(new Rect(0,0,Width,root.DesiredSize.Height));root.UpdateLayout();
     if(file=="")return;
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(Width),(int)Math.Ceiling(root.DesiredSize.Height),96,96,PixelFormats.Pbgra32);
     bmp.Render(root);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
     using(var s=File.Create("board-"+file+".png"))enc.Save(s);
   }
   [STAThread]public static void Main(){
     try{RunBoards();}catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
   }
   static void RunBoards(){
     var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     var store=new Store("fake-"+Guid.NewGuid());
     var m=store.Load();m.AutoWidth=false;
     foreach(string line in new[]{"整理今天的访谈笔记","和团队确认下一版发布计划","核对合同金额与交付时间，发出最后一轮修改意见","社区分享会 · 确认场地和录音设备","完成产品体验报告","检查交付清单","把手稿发给编辑"})
      Logic.Put(m,null,line,"","",Logic.Now());
     m.Tasks[1].Reminder=Logic.Stamp(DateTime.Today.AddHours(15).AddMinutes(15));
     var b=new Board(store,m,true);
     foreach(bool dark in new[]{false,true}){
       m.Dark=dark;b.RenderOptions();
       foreach(var width in new[]{268,340,352,430,569,720}){
         string name=(dark?"dark":"light")+width;m.Width=width;
         b.Draw();b.Render(name);
         Expect(b.toolsStrip.Visibility==Visibility.Collapsed,name+" quiet");
         var pos=b.labels.Select(t=>t.Title.TranslatePoint(new Point(),b.surface)).ToList();
         double h=b.surface.ActualHeight;var lines=b.labels.Select(t=>t.Title.ActualHeight).ToArray();
         b.ShowBoardTools(true);b.Render(name+"-open");
         Expect(b.toolsStrip.Visibility==Visibility.Visible,name+" reveal");
         Expect(b.surface.ActualHeight-h==Theme.ToolsHeight,name+" tool height "+(b.surface.ActualHeight-h));
         Expect(b.labels.Select(t=>t.Title.ActualHeight).SequenceEqual(lines)&&pos.SequenceEqual(b.labels.Select(t=>t.Title.TranslatePoint(new Point(),b.surface))),name+" no reflow");
         var controls=Walk(b.toolsStrip).OfType<Button>().Where(c=>c.Visibility==Visibility.Visible).ToArray();
         Expect(controls.Length==5,name+" five actions");
         var edges=controls.Select(c=>c.TranslatePoint(new Point(c.ActualWidth,0),b.surface).X).ToArray();
         Expect(edges.All(right=>right<=width-9)&&controls.All(c=>c.ActualWidth>22),name+" toolbar fits");
         b.ShowBoardTools(false);b.Render("");Expect(h==b.surface.ActualHeight,name+" settled");
       }
     }
     m.Width=569;m.PassClicks=true;b.Draw();b.ShowBoardTools(true);b.Render("pass");
     Expect(b.toolsStrip.Visibility==Visibility.Collapsed,"pass hides actions");
     Console.WriteLine("PASS "+n+" layout checks");
   }
 }
}
