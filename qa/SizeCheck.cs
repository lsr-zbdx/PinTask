using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PinTask {
 public partial class Board {
   static int checks;
   static void AssertSize(bool ok,string name){
     if(!ok)throw new Exception(name);
     checks++;Console.WriteLine("PASS "+name);
   }
   static bool Near(double a,double b){return Math.Abs(a-b)<=1.1;}
   static void Settle(){
     var frame=new DispatcherFrame();
     Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>frame.Continue=false),DispatcherPriority.ApplicationIdle);
     Dispatcher.PushFrame(frame);
   }
   static double Advance(DrawingGroup mesh){
     if(mesh!=null)foreach(var d in mesh.Children){
       var row=d as GlyphRunDrawing;
       if(row!=null&&row.GlyphRun.AdvanceWidths.Count>0)return row.GlyphRun.AdvanceWidths[0];
       var child=Advance(d as DrawingGroup);if(child>0)return child;
     }
     return 0;
   }
   void BoardShot(string label){
     UpdateLayout();
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth),(int)Math.Ceiling(ActualHeight),96,96,PixelFormats.Pbgra32);
     bmp.Render(surface);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
     using(var s=File.Create("resize-"+label+".png"))png.Save(s);
   }
   void DragBy(double dx,double dy){
     var mat=sizing.ToDip;mat.Invert();
     TrackBoardResize(sizing.Pointer+mat.Transform(new Vector(dx,dy)));
     UpdateLayout();Settle();
   }
   void ResizeCases(string path){
     BoardShot("normal");
     double pitch=Advance(VisualTreeHelper.GetDrawing(labels[0].Title));
     double height=taskRows[0].ActualHeight;
     double inset=labels[0].Title.TranslatePoint(new Point(),taskRows[0]).X;
     var ids=m.Tasks.Select(t=>t.Id).ToArray();
     var area=WorkArea();
     foreach(var g in grips){
       string label="grip ("+g.X+","+g.Y+")";
       Point at=g.TranslatePoint(new Point(g.ActualWidth*.5,g.ActualHeight*.5),this);
       AssertSize(InputHitTest(at)==g,label+" hit");
       BeginBoardResize(g);
       AssertSize(SizingBoard&&g.IsMouseCaptured,label+" capture");
       Rect start=sizing.Original;
       DragBy(g.X*64,g.Y*29);
       double k=BoardZoom;
       AssertSize(g.Corner?k>1&&Near(ActualWidth,k*start.Width)&&Near(ActualHeight,k*start.Height):
         k==1&&Near(ActualWidth,start.Width+Math.Abs(g.X)*64)&&Near(ActualHeight,start.Height+Math.Abs(g.Y)*29),label+" expansion");
       var pt=labels[0].Title;
       var dy=pt.TranslatePoint(new Point(0,20),this).Y-pt.TranslatePoint(new Point(),this).Y;
       AssertSize(Math.Abs(dy-20*k)<.01,label+" rendered text scale");
       AssertSize(Near(g.X<0?Left+ActualWidth:Left,g.X<0?start.Right:start.Left)&&
         Near(g.Y<0?Top+ActualHeight:Top,g.Y<0?start.Bottom:start.Top),label+" anchored opposite side");
       DragBy(-g.X*52,-g.Y*26);
       AssertSize(g.Corner?BoardZoom<1&&Near(ActualWidth,BoardZoom*start.Width)&&Near(ActualHeight,BoardZoom*start.Height):
         BoardZoom==1&&Near(ActualWidth,start.Width-Math.Abs(g.X)*52)&&Near(ActualHeight,start.Height-Math.Abs(g.Y)*26),label+" reverse");
       EndBoardResize(false);Settle();ShowBoardTools(false);Settle();
       AssertSize(!SizingBoard&&!g.IsMouseCaptured&&Near(ActualWidth,start.Width)&&Near(ActualHeight,start.Height)&&
         Near(Left,start.Left)&&Near(Top,start.Top)&&BoardZoom==1,label+" cancel");
     }
     AssertSize(!Directory.Exists(path),"no write until release");
     var corner=grips.First(g=>g.X==1&&g.Y==1);
     BeginBoardResize(corner);DragBy(-4000,-5000);
     AssertSize(Near(ActualWidth,300)&&Near(ActualHeight,172)&&BoardZoom==MinZoom,"min uniform scale");
     DragBy(4000,5000);
     AssertSize(BoardZoom<=MaxZoom&&Near(ActualHeight,286*BoardZoom)&&Near(ActualWidth,500*BoardZoom)&&
       Left+ActualWidth<=area.Right+7&&Top+ActualHeight<=area.Bottom+7,"zoom clamp by available work area");
     corner.ReleaseMouseCapture();ShowBoardTools(false);Settle();
     AssertSize(!SizingBoard&&BoardZoom==1&&!Directory.Exists(path),"capture loss restores");
     BeginBoardResize(corner);DragBy(-124,-71);
     EndBoardResize(true);Settle();ShowBoardTools(false);Settle();
     BoardShot("small");
     var smallPitch=Advance(VisualTreeHelper.GetDrawing(labels[0].Title));
     AssertSize(smallPitch>0&&smallPitch<=pitch&&TextOptions.GetTextFormattingMode(labels[0].Title)==TextFormattingMode.Ideal,
        "compact glyph advances "+pitch+" -> "+smallPitch);
     AssertSize(taskRows[0].ActualHeight<height&&labels[0].Title.TranslatePoint(new Point(),taskRows[0]).X<inset&&
        labels[0].Title.LineHeight<Theme.LineHeight,"smaller row spacing, gutter and line height");
     var fromFile=new Store(path).Load();
     AssertSize(Near(ActualWidth,376)&&Near(ActualHeight,215)&&Near(fromFile.Width,376)&&Near(fromFile.BoardHeight,215)&&
       Math.Abs(fromFile.BoardScale-.752)<.001&&fromFile.Tasks.Select(t=>t.Id).SequenceEqual(ids)&&fromFile.Events.Count==6,
       "scale and dimensions persisted, order and history unchanged");
     AssertSize(list.ComputedVerticalScrollBarVisibility!=Visibility.Visible&&list.ScrollableHeight==0,"no rounding-only scrollbar for six rows "+list.ScrollableHeight);
     double previous=BoardZoom;
     Refresh();Settle();
     AssertSize(Near(ActualWidth,376)&&Near(ActualHeight,215)&&BoardZoom==previous,"survives refresh");
     var side=grips.First(g=>g.X==1&&g.Y==0);
     BeginBoardResize(side);DragBy(-75,50);EndBoardResize(true);Settle();
     AssertSize(Near(ActualWidth,301)&&Near(ActualHeight,215)&&BoardZoom==previous,"width-only after scaling");
     BeginBoardResize(grips.First(g=>g.Y==1&&g.X==0));DragBy(35,-68);EndBoardResize(true);Settle();
     AssertSize(Near(ActualWidth,301)&&Near(ActualHeight,147)&&BoardZoom==previous&&list.ScrollableHeight>0,
       "height-only after scaling with overflow");
     ShowBoardTools(true);Settle();list.ScrollToEnd();Settle();
     AssertSize(toolsStrip.IsVisible&&Near(ActualHeight,147)&&list.VerticalOffset>0,"fixed height and scroll to end");
     BoardShot("short");
     ShowBoardTools(false);Settle();
     BeginBoardResize(grips[0]);DragBy(16,16);
     RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),120,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
     AssertSize(!SizingBoard&&Near(Width,301)&&BoardZoom==previous,"Escape restores");
     m.Dark=true;m.BoardHeight=0;m.AutoWidth=true;m.BoardScale=1.5;RenderOptions();
     Refresh();Settle();ShowBoardTools(false);Settle();
     AssertSize(double.IsNaN(surface.Height)&&Near(Width,BaseWidth*1.5)&&Near(ActualHeight,286*1.5),"automatic sized dark board at 150 percent");
     ShowBoardTools(true);Settle();BoardShot("large");
     AssertSize(Near(ActualHeight,330*1.5),"scaled toolbar reveals without clipping");
     var mesh=grips[0];
     var popup=ActionsMenu();popup.Items.Add(new MenuItem{Header="菜单"});popup.PlacementTarget=taskRows[0];popup.IsOpen=true;Settle();
     var down=new MouseButtonEventArgs(Mouse.PrimaryDevice,124,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent};
     mesh.RaiseEvent(down);Settle();
     AssertSize(down.Handled&&!popup.IsOpen&&!SizingBoard,"cancel menu without resizing");
     m.PassClicks=true;Refresh();Settle();
     AssertSize(grips.All(g=>!g.IsHitTestVisible),"mouse pass-through disables handles");
     m.PassClicks=false;m.BoardScale=1;m.BoardHeight=76;Refresh();Settle();
     ShowBoardTools(true);Settle();AssertSize(list.ActualHeight>=55&&toolsStrip.IsVisible,"one-row minimum with accessible actions");
     ShowBoardTools(false);Settle();AssertSize(Near(ActualHeight,76),"one-row returns to chosen height");
     m.BoardHeight=0;m.BoardScale=.6;m.Dark=false;m.Width=240;m.AutoWidth=false;RenderOptions();
     m.Tasks[0].Text="确认会议提纲 · Design Review";
     m.Tasks[1].Text="整理本周项目资料并确认交付时间，更新客户沟通记录";
     m.Tasks[2].Text="校对 v2.3 的输出结果";m.Tasks[2].Reminder=Logic.Stamp(DateTime.Today.AddHours(15));
     Refresh();Settle();ShowBoardTools(false);Settle();list.ScrollToTop();Settle();BoardShot("60");
     AssertSize(labels[1].Title.ActualHeight>=2*labels[1].Title.LineHeight-.1&&taskRows[2].ActualHeight>taskRows[0].ActualHeight,
        "compact mixed Chinese, wrapping and reminders");
     m.BoardScale=.75;m.Width=300;PreviewBoardSize();Settle();ShowBoardTools(false);Settle();BoardShot("75");
     m.BoardScale=1;m.Width=400;PreviewBoardSize();Settle();ShowBoardTools(false);Settle();BoardShot("100");
     AssertSize(taskRows[0].ActualHeight==height&&labels[0].Title.LineHeight==Theme.LineHeight&&
       TextOptions.GetTextFormattingMode(labels[0].Title)==TextFormattingMode.Display,"normal spacing restored");
     m.Tasks.RemoveRange(1,5);m.BoardScale=.6;Refresh();Settle();ShowBoardTools(false);Settle();
     AssertSize(Near(ActualHeight,76*.6),"single task compact corner start");
   }
   [STAThread]public static void Main(){
     try{
       var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
       var area=SystemParameters.WorkArea;
       var m=new Model{AutoWidth=false,Pinned=false,Positioned=true,Left=area.Left+104,Top=area.Top+85,Width=500,Opacity=1};
       foreach(var line in new[]{"确认会议提纲","整理项目资料","复核演示稿","同步交付清单","校对输出","关闭实验环境"})Logic.Put(m,null,line,"","",Logic.Now());
       string path="geom-"+Guid.NewGuid();
       var b=new Board(new Store(path),m,true){ShowActivated=false,Title="浮窗尺寸检查"};
       b.Show();b.UpdateLayout();Settle();b.ShowBoardTools(false);Settle();
       AssertSize(Near(b.ActualHeight,286),"auto layout baseline "+b.ActualHeight);
       b.ResizeCases(path);
       b.Close();app.Shutdown();Console.WriteLine("PASS "+checks+" resize checks");
     }catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
   }
 }
}
