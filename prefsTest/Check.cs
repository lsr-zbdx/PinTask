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
   static int checks,area;
   static void Require(bool ok,string message){if(!ok)throw new Exception(message);checks++;Console.WriteLine("PASS "+message);}
   static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
     if(root is T)yield return (T)root;
     for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)
       foreach(var node in Find<T>(VisualTreeHelper.GetChild(root,j)))yield return node;
   }
   static T Named<T>(Window w,string name) where T:FrameworkElement{
     var b=Find<T>((FrameworkElement)w.Content).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith(name));
     if(b==null)throw new Exception("Missing "+name);return b;
   }
   static void Push(Window w,string name){Named<Button>(w,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   static void Photo(Window window,string name){
     var visual=(FrameworkElement)window.Content;
     visual.Measure(new Size(window.Width,double.PositiveInfinity));
     var size=new Size(window.Width,visual.DesiredSize.Height);visual.Arrange(new Rect(size));visual.UpdateLayout();
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(size.Width),(int)Math.Ceiling(size.Height),96,96,PixelFormats.Pbgra32);
     bmp.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
     using(var f=File.Create((area==728?"":"small-")+name+".png"))png.Save(f);
     Console.WriteLine("Shot "+name+" "+size);
     Require(size.Height<area&&Find<ScrollViewer>(visual).First().ScrollableHeight==0,"footer fits 1366x"+area);
   }
   int pass;
   void Capture(Window w){
     if(pass++==0){
       Photo(w,"light");
       Named<Slider>(w,"窗口宽度").Value=540;Named<Slider>(w,"背景不透明度").Value=42;
       Require(preview.Width==540&&Math.Abs(preview.Opacity-.42)<.001&&!preview.AutoWidth,"live slider updates");
       Named<TextBox>(w,"窗口高度").Text="300";
       Named<TextBox>(w,"整体缩放").Text="75";
       Require(preview.BoardScale==.75&&preview.Width==405&&preview.BoardHeight==225,"scale both dimensions");
       Push(w,"高度跟随内容");Require(preview.BoardHeight==0&&!preview.AutoWidth,"auto height independent");
       Push(w,"宽度跟随内容");Require(preview.AutoWidth&&preview.BoardHeight==0,"auto width restored");
       Named<Slider>(w,"整体缩放").Value=100;
       Require(preview.AutoWidth&&preview.BoardHeight==0&&preview.BoardScale==1,"scale preserves fit choices");
       Named<TextBox>(w,"窗口宽度").Text="1100";
       Require(preview.Width==1100&&!preview.AutoWidth,"four digit width");
       Named<TextBox>(w,"窗口宽度").Text="569";
       Require(preview.Width==569,"manual width");
       Push(w,"背景不透明度增加 1");Require(preview.Opacity==.43,"opacity step");
       Push(w,"鼠标穿透");Push(w,"使用深色");Photo(w,"dark");
       Require(preview.Dark&&preview.Width==569&&preview.PassClicks,"theme retains settings");
       Push(w,"取消");
     }else{
       Photo(w,"reset");Push(w,"使用深色");Photo(w,"save");
       Named<Slider>(w,"窗口高度").Value=250;
       Named<Slider>(w,"整体缩放").Value=80;
       Require(preview.AutoWidth&&preview.BoardHeight==200&&preview.BoardScale==.8,"manual height with auto width");
       Push(w,"确定");
     }
   }
   [STAThread]public static void Main(string[] args){
     try{
       area=Int32.Parse(args[0]);
       var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
       var m=new Model{Width=336,AutoWidth=true,Opacity=.92};
       var db=new Store("sandbox-"+Guid.NewGuid().ToString("N"));
       db.Load();var board=new Board(db,m,true);board.Settings();
       Require(m.AutoWidth&&!m.Dark&&!m.PassClicks&&m.BoardHeight==0&&m.BoardScale==1,"cancel restored");
       board.Settings();var loaded=db.Load();Require(loaded.Dark,"dark mode persisted");
       Require(loaded.AutoWidth&&loaded.BoardScale==.8&&loaded.BoardHeight==200,"persisted scale and height");
       Console.WriteLine("PASS "+checks);
     }catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
   }
 }
}
