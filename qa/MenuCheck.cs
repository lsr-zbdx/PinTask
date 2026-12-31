using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
namespace PinTask {
 public partial class Board {
   [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr hwnd,int index);
   [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint command);
   static void NoTaskButton(Window win){
     var handle=new WindowInteropHelper(win).Handle;
     int flags=GetWindowLongW(handle,-20);
     AssertMenu(!win.ShowInTaskbar&&(flags&0x40000)==0&&
       ((flags&0x80)!=0||GetWindow(handle,4)!=IntPtr.Zero),"no independent taskbar button for "+win.Title);
   }
   static int passed;
   static ContextMenu current;
   static void AssertMenu(bool ok,string msg){
     if(!ok)throw new Exception(msg);
     passed++;Console.WriteLine("PASS "+msg);
   }
   static IEnumerable<T> ControlsOf<T>(DependencyObject item) where T:DependencyObject{
     if(item is T)yield return (T)item;
     for(int j=0;j<VisualTreeHelper.GetChildrenCount(item);j++)
       foreach(var node in ControlsOf<T>(VisualTreeHelper.GetChild(item,j)))yield return node;
   }
   static Button In(DependencyObject container,string key){
     return ControlsOf<Button>(container).First(b=>AutomationProperties.GetName(b).StartsWith(key));
   }
   static void Flush(){
     var frame=new DispatcherFrame();
     Dispatcher.CurrentDispatcher.BeginInvoke(new Action(()=>frame.Continue=false),DispatcherPriority.ApplicationIdle);
     Dispatcher.PushFrame(frame);
   }
   static DependencyObject Hit(Window w,FrameworkElement element){
     w.UpdateLayout();
     var at=element.TranslatePoint(new Point(element.ActualWidth*.5,element.ActualHeight*.5),w);
     return w.InputHitTest(at) as DependencyObject;
   }
   static bool Shielded(Window window,FrameworkElement element){
     var hit=Hit(window,element) as Border;
     return hit!=null&&hit.Parent==window.Content&&Panel.GetZIndex(hit)==int.MaxValue;
   }
   static bool Route(UIElement target,RoutedEvent name,MouseButton button,int stamp){
     var evt=new MouseButtonEventArgs(Mouse.PrimaryDevice,stamp,button){RoutedEvent=name};
     target.RaiseEvent(evt);return evt.Handled;
   }
   static bool Down(UIElement target,MouseButton button,int stamp){return Route(target,Mouse.PreviewMouseDownEvent,button,stamp);}
   static bool Up(UIElement target,MouseButton button,int stamp){return Route(target,Mouse.PreviewMouseUpEvent,button,stamp);}
   void MenuAt(int ix,bool pointer=false){
     current=null;var row=taskRows[ix];
     if(pointer){Down(row,MouseButton.Right,76);Up(row,MouseButton.Right,77);}
     else In(row,"更多操作").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     Flush();
     AssertMenu(current!=null&&current.IsOpen&&menuRow==row,(pointer?"right click":"ellipsis")+" selects row "+(ix+1));
   }
   static MenuItem CommandNamed(string name){
     return current.Items.OfType<MenuItem>().Single(item=>AutomationProperties.GetName(item)==name);
   }
   static void ClickCommand(string name){
     var item=CommandNamed(name);
     AssertMenu(current.IsOpen&&item.IsEnabled,"menu command available: "+name);
     item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
     current.IsOpen=false;Flush();
   }
   void TestBottomMenus(string dir){
     var tasks=m.Tasks.Where(Logic.Live).ToArray();
     var pinned=tasks[1];var replacement=tasks[2];
     MenuAt(1);ClickCommand("始终置底");
     var saved=new Store(dir).Load();
     AssertMenu(saved.BottomTaskId==pinned.Id&&saved.Tasks.Where(Logic.Live).Select(t=>t.Id)
       .SequenceEqual(new[]{tasks[0].Id,replacement.Id,tasks[3].Id,pinned.Id}),
       "bottom selection and remaining order persist");
     AssertMenu(shownNumbers[pinned.Id]=="4"&&shownNumbers[replacement.Id]=="2","board renumbers on pin");
     CaptureFrame(this,"bottom-board.png");
     MenuAt(3,true);
     CaptureFrame(current,"bottom-menu.png");
     AssertMenu(CommandNamed("取消置底").IsEnabled&&!CommandNamed("上移").IsEnabled&&
       !CommandNamed("下移").IsEnabled&&!CommandNamed("移到最上面").IsEnabled,"pinned row cannot move");
     current.IsOpen=false;Flush();
     MenuAt(2);
     AssertMenu(!CommandNamed("下移").IsEnabled,"ordinary row cannot cross bottom selection");
     current.IsOpen=false;Flush();

     var win=NBWindow(new Rect(0,0,1366,768));
     win.ShowActivated=false;win.Show();Flush();
     var rows=NB.Rows.Children.OfType<Button>().ToArray();
     AssertMenu(NB.Shown.Last().Id==pinned.Id,"notebook opens with desktop bottom selection");
     NBMenu(rows[1],NB.Shown[1],false);Flush();ClickCommand("始终置底");
     saved=new Store(dir).Load();
     AssertMenu(saved.BottomTaskId==replacement.Id&&saved.Tasks.Where(Logic.Live).Last().Id==replacement.Id,
       "choosing another note replaces the previous pin on disk");
     rows=NB.Rows.Children.OfType<Button>().ToArray();
     AssertMenu(NB.Shown.Last().Id==replacement.Id&&NB.Shown.Select(t=>t.Id)
       .SequenceEqual(saved.Tasks.Where(Logic.Live).Select(t=>t.Id)),"notebook updates its list immediately");
     for(int i=0;i<NB.Shown.Count;i++){
       string number=(i+1).ToString();
       var labels=ControlsOf<TextBlock>((DependencyObject)rows[i].Content).Select(t=>t.Text).ToList();
       AssertMenu(labels.Contains(number)&&labels.Contains(ListTitle(NB.Shown[i]))&&shownNumbers[NB.Shown[i].Id]==number,
         "notebook and desktop agree on row "+number);
     }
     NBMenu(rows.Last(),NB.Shown.Last(),false);Flush();ClickCommand("取消置底");
     AssertMenu(m.BottomTaskId==""&&new Store(dir).Load().BottomTaskId=="","unpin from notebook survives reload");
     win.Close();NB=null;Flush();
     MenuAt(3);
     AssertMenu(CommandNamed("上移").IsEnabled&&CommandNamed("移到最上面").IsEnabled,
       "ordinary movement available again after unpin");
     ClickCommand("始终置底");
     MenuAt(3);ClickCommand("取消置底");
     AssertMenu(new Store(dir).Load().BottomTaskId==""&&m.Events.Count==4,"desktop unpin keeps activity history intact");
   }
   static void CaptureFrame(FrameworkElement w,string file){
     w.UpdateLayout();
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);
     bmp.Render(w is Window?(FrameworkElement)((Window)w).Content:w);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
     using(var stream=File.Create(file))enc.Save(stream);
   }
   [STAThread]public static void Main(){
     try{TestMenu();}catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
   }
   void TestMoving(string dir,ref int tick){
     var initial=new Point(Left,Top);
     var first=taskRows[0];var title=In(first,"编辑 ");var right=MouseButton.Right;
     Func<double,double,Point> slide=(x,y)=>pressScreen+
       PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.Transform(new Vector(x,y));
     AssertMenu(Down(title,right,++tick)&&rightHeld&&IsMouseCaptured&&moveDelay.IsEnabled&&pressedLine==first,
       "right button on text captures original row");
     TrackBoardMove(slide(1,1));
     AssertMenu(!movingBoard&&new Point(Left,Top)==initial,"slight jitter ignored");
     ArmBoardMove();
     AssertMenu(ForceCursor&&Cursor==Cursors.SizeAll&&movingBoard&&!moveDelay.IsEnabled,"long press shows move cursor");
     EndBoardMove(true);
     AssertMenu(menuRow==null&&!rightHeld&&!IsMouseCaptured&&!Directory.Exists(dir),"stationary hold without menu or write");
     Down((Border)first.Tag,right,++tick);TrackBoardMove(slide(42,18));
     AssertMenu(dragRow==null&&movingBoard&&Math.Abs(Left-initial.X-42)<1.1&&Math.Abs(Top-initial.Y-18)<1.1,
       "right drag on number moves board without sorting");
     RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),++tick,Key.Escape){
       RoutedEvent=Keyboard.PreviewKeyDownEvent});
     Up(first,right,++tick);
     AssertMenu(!movingBoard&&!rightHeld&&menuRow==null&&new Point(Left,Top)==initial&&
       !Directory.Exists(dir)&&!ForceCursor,"Escape restores position without opening menu");
     Down(first,right,++tick);TrackBoardMove(slide(27,16));ReleaseMouseCapture();
     AssertMenu(!rightHeld&&new Point(Left,Top)==initial&&!Directory.Exists(dir),"capture loss rolls back drag");
     var ids=m.Tasks.Select(t=>t.Id).ToArray();
     Down(title,right,++tick);ArmBoardMove();TrackBoardMove(slide(34,27));TrackBoardMove(slide(62,33));
     AssertMenu(!Directory.Exists(dir)&&movingBoard&&m.Events.Count==4,"no intermediate writes");
     EndBoardMove(true);Flush();
     var read=new Store(dir).Load();
     AssertMenu(read.Positioned&&read.Left==Left&&read.Top==Top&&Math.Abs(Left-initial.X-62)<1.1&&
       Math.Abs(Top-initial.Y-33)<1.1,"saved drop is final position and survives reload");
     AssertMenu(m.Events.Count==4&&read.Events.Count==4&&read.Tasks.Select(t=>t.Id).SequenceEqual(ids)&&
       !rightHeld&&!movingBoard&&!moveDelay.IsEnabled&&!IsMouseCaptured&&menuRow==null,"no history, edits, sorting or stray menu");
     ShowBoardTools(true);UpdateLayout();
     AssertMenu(Down(In(toolsStrip,"新增待办"),right,++tick)&&rightHeld,"can also grab over toolbar");
     TrackBoardMove(slide(23,12));EndBoardMove(false);
     AssertMenu(panel==null&&Left==read.Left&&Top==read.Top,"toolbar action never fired");
     MenuAt(1);Down(first,right,++tick);
     AssertMenu(!rightHeld&&!moveDelay.IsEnabled&&!movingBoard,"menu dismissal wins over movement");
     Up(first,right,++tick);Flush();
     Down(title,right,++tick);TrackBoardMove(slide(16,14));Refresh();Up(taskRows[0],right,++tick);
     AssertMenu(!rightHeld&&menuRow==null&&Left==read.Left&&Top==read.Top,"redraw ends drag cleanly");
     m.PassClicks=true;Down(taskRows[0],right,++tick);Up(taskRows[0],right,++tick);
     AssertMenu(!rightHeld&&!movingBoard&&menuRow==null,"pass-through cannot move the board");
     m.PassClicks=false;Refresh();
   }
   static void TestMenu(){
     var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     var m=new Model{Pinned=false,Positioned=true,Left=115,Top=110,AutoWidth=false,Width=450,Opacity=1};
     foreach(string title in new[]{"确认会议提纲","整理项目资料","复核演示稿","同步交付清单"})
       Logic.Put(m,null,title,"","",Logic.Now());
     string dir="demo-"+Guid.NewGuid();
     var b=new Board(new Store(dir),m,true){Title="菜单取消检查",ShowActivated=false};
     EventManager.RegisterClassHandler(typeof(ContextMenu),ContextMenu.OpenedEvent,
       new RoutedEventHandler((o,e)=>current=(ContextMenu)o),true);
     b.Show();b.UpdateLayout();b.ShowBoardTools(true);Flush();
     NoTaskButton(b);
     var first=b.taskRows[0];var title1=In(first,"编辑 ");
     var done=In(first,"标为完成");var grip=(Border)first.Tag;
     int tick=100;
     var left=MouseButton.Left;var right=MouseButton.Right;
     foreach(var target in new FrameworkElement[]{title1,done,grip,b.lane,In(first,"更多操作"),In(b.toolsStrip,"新增待办")}){
       b.MenuAt(1);
       if(target==title1){
         CaptureFrame(b,"menu-selected.png");
         AssertMenu(Shielded(b,title1)&&Shielded(b,grip)&&Shielded(b,b.toolsStrip),"real content hit test blocks edits, drags and toolbar");
       }
       AssertMenu(Down(target,left,++tick),"owner blocks dismissal on "+target.GetType().Name);
       AssertMenu(Up(target,left,++tick),"matching release is consumed");
       Flush();
       AssertMenu(!current.IsOpen&&b.menuRow==null&&b.panel==null&&b.dragRow==null,"cancel clears menu without starting action");
       AssertMenu(!Shielded(b,title1)&&!Down(title1,left,++tick)&&!Up(title1,left,++tick),"immediate next press reaches title");
     }
     b.MenuAt(1,true);
     Route(current,Mouse.PreviewMouseDownOutsideCapturedElementEvent,left,++tick);
     current.IsOpen=false;
     AssertMenu(b.menuRow==null,"row indicator clears before fade-out");
     AssertMenu(Down(title1,left,++tick)&&Up(title1,left,++tick),"promoted input in same dispatch is consumed");
     Flush();
     b.MenuAt(1,true);
     var prior=current;
     AssertMenu(Down(first,right,++tick)&&Up(first,right,++tick),"right down/up do not reopen neighbour");
     Flush();AssertMenu(current==prior&&!current.IsOpen,"no replacement menu");
     b.MenuAt(1,true);
     int stamp=++tick;
     current.AddHandler(Mouse.PreviewMouseDownOutsideCapturedElementEvent,new MouseButtonEventHandler((o,e)=>stamp=e.Timestamp),true);
     Route(current,Mouse.PreviewMouseDownOutsideCapturedElementEvent,left,stamp);
     current.IsOpen=false;Flush();
     AssertMenu(Down(title1,left,stamp)&&Up(title1,left,++tick),"same timestamp replay blocked after native close");
     b.MenuAt(1);
     Route(current,Mouse.PreviewMouseDownOutsideCapturedElementEvent,right,++tick);
     current.IsOpen=false;Flush();
     AssertMenu(Up(first,right,++tick)&&b.menuRow==null,"release alone never reopens menu");
     b.MenuAt(1);
     Route(current,Mouse.PreviewMouseDownOutsideCapturedElementEvent,left,++tick);
     current.IsOpen=false;Flush();
     AssertMenu(!Down(b.lane,left,++tick)&&!Up(b.lane,left,++tick),"release outside app does not eat a future click");
     b.MenuAt(1);current.IsOpen=false;Flush();
     AssertMenu(!Down(b.lane,left,++tick),"keyboard dismissal lets the next click through");
     AssertMenu(!Directory.Exists(dir)&&m.Events.Count==4&&m.Tasks.All(Logic.Live),"cancel never writes or edits tasks");
     var nb=b.NBWindow(new Rect(0,0,1366,768));
     nb.ShowActivated=false;nb.Show();Flush();NoTaskButton(nb);
     var noteRows=b.NB.Rows.Children.OfType<Button>().ToArray();var firstNote=noteRows[0];var secondNote=noteRows[1];
     var id=b.NB.Id;
     b.NBMenu(secondNote,b.NB.Shown[1],false);Flush();
     AssertMenu(Shielded(nb,firstNote)&&Shielded(nb,b.NB.Body),"notebook hit test protects list and editor");
     AssertMenu(current.IsOpen&&Down(firstNote,left,++tick)&&Up(firstNote,left,++tick),"notebook menu consumes cancellation");
     Flush();
     AssertMenu(!current.IsOpen&&b.NB.Id==id&&!b.NB.Dirty&&!Shielded(nb,firstNote),"active note unchanged");
     b.panel=nb;nb.WindowState=WindowState.Minimized;Flush();
     b.Reveal();Flush();AssertMenu(nb.WindowState==WindowState.Normal,"restore notebook via tray reveal");
     b.panel=null;nb.Close();b.NB=null;
     Flush();
     b.TestMoving(dir,ref tick);

     b.MenuAt(1);
     var original=m.Tasks[1].Id;
     var move=current.Items.OfType<MenuItem>().First(item=>AutomationProperties.GetName(item)=="上移");
     move.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));current.IsOpen=false;Flush();
     AssertMenu(m.Tasks[0].Id==original&&m.Events.Count==4,"menu command still operates once on its own row");
     b.TestBottomMenus(dir);
     b.Close();app.Shutdown();Console.WriteLine("PASS "+passed+" menu checks");
   }
 }
}
