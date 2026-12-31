using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Threading;
namespace PinTask {
 public partial class Board {
   static int assertions;
   static void RequireUI(bool ok,string message){if(!ok)throw new Exception(message);assertions++;Console.WriteLine("PASS "+message);}
   static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
     if(root is T)yield return (T)root;
     for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)
       foreach(var node in Find<T>(VisualTreeHelper.GetChild(root,j)))yield return node;
   }
   static Button Named(Window w,string name){
     var b=Find<Button>(w).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith(name));
     if(b==null)throw new Exception("Missing button "+name);return b;
   }
   static void Push(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   void Modal(Action start,Action<Window> then){
     Exception failure=null;
     Dispatcher.BeginInvoke(new Action(delegate{
       var win=panel;
       try{if(win==null)throw new Exception("Dialog didn't open");win.UpdateLayout();then(win);}
       catch(Exception ex){failure=ex;}
       finally{if(win!=null&&win.IsVisible)win.Close();}
     }),DispatcherPriority.ApplicationIdle);
     start();if(failure!=null)throw failure;
   }
   static void RenderCheck(Window window,string name){
     window.UpdateLayout();
     var visual=(FrameworkElement)window.Content;
     var bmp=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),(int)Math.Ceiling(window.ActualHeight),96,96,PixelFormats.Pbgra32);
     bmp.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
     using(var f=File.Create(name+".png"))png.Save(f);
   }
   [STAThread] public static void Main(){
     try{RunSmoke();}catch(Exception ex){Console.WriteLine(ex);Environment.Exit(1);}
   }
   static void RunSmoke(){
     var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     var m=new Model{Positioned=true,Left=85,Top=60,Width=480,AutoWidth=false,Pinned=false};
     string stamp=Logic.Stamp(DateTime.Today.AddHours(8));
     foreach(string text in new[]{"1. 核对会议纪要","3. 检查第 3 版排期","2. 联系设计师","4. 复核下周交付日期","5. 准备例会","6. 安排回访","7. 定稿","8.7B 展板设计"}){
       var t=Logic.Put(m,null,"普通条目","正文","","2026-12-28 08:30:00");t.Text=text;t.Origin="旧版";
     }
     Logic.Change(m,m.Tasks[0],"完成",stamp);
     var json=new JavaScriptSerializer();
     var prior=(Dictionary<string,object>)json.DeserializeObject(json.Serialize(m));
     foreach(string key in new[]{"NotifyPopup","NotifyTray","PassClicks","AdaptiveInk","BoardScale","BoardHeight","BottomTaskId"})prior.Remove(key);
     foreach(Dictionary<string,object> task in (object[])prior["Tasks"])task.Remove("Starred");
     string path="fake-"+Guid.NewGuid();Directory.CreateDirectory(path);
     string file=Path.Combine(path,"tasks.json");
     string before=json.Serialize(prior);File.WriteAllText(file,before);
     var store=new Store(path);m=store.Load();
     RequireUI(m.BoardScale==1&&m.BoardHeight==0,"old sizes load with original zoom and auto height");
     RequireUI(m.NotifyPopup&&!m.NotifyTray&&m.AdaptiveInk&&!m.PassClicks&&m.Tasks.All(t=>!t.Starred)&&File.ReadAllText(file)==before,"v2.0.1 read with no write or sound");
     var board=new Board(store,m,true){Title="轻记界面自测",ShowActivated=false,ShowInTaskbar=false};
     foreach(string key in vectors.Keys)board.Glyph(key);
     RequireUI(icons.Count==vectors.Count,"all vector paths parse");
     board.Show();board.UpdateLayout();
     RequireUI(board.shownNumbers.Count==7&&board.shownNumbers[m.Tasks[1].Id]=="1"&&board.ListTitle(m.Tasks.Last())=="7B 展板设计","v2 mixed positions normalized");
     board.keyboardNav=true;board.ShowBoardTools(true);board.UpdateLayout();
     RequireUI(board.toolsStrip.IsVisible&&Named(board,"打开笔记").IsVisible,"keyboard reveal exposes tools in the native window");
     var first=(FrameworkElement)board.taskRows[0].Tag;
     first.Focus();board.UpdateLayout();
     RequireUI(Find<Button>(board.taskRows[0]).First(x=>AutomationProperties.GetName(x).StartsWith("标为完成")).IsHitTestVisible,"row actions become usable on keyboard focus");
     board.keyboardNav=false;board.ShowBoardTools(false);board.UpdateLayout();
     RequireUI(!board.toolsStrip.IsVisible,"escape leaves no toolbar hit area");
     board.Modal(delegate{board.Edit(null);},w=>{
       var boxes=Find<TextBox>(w).ToList();
       var title=boxes.Single(x=>AutomationProperties.GetName(x)=="待办内容");
       var pos=boxes.Single(x=>AutomationProperties.GetName(x).StartsWith("填写插入位置"));
       title.Text="5. 预留资料整理时间";RequireUI(pos.Text=="5","edit preview shows the insertion point");
       Push(Named(w,"1 小时后"));RenderCheck(w,"create");
       Push(Named(w,"添加"));
     });
     RequireUI(m.Tasks[5].Text.StartsWith("5. 预留")&&m.Tasks[6].Text=="6. 安排回访"&&m.Tasks[5].Reminder!="","new item inserts at position five and original item shifts");
     var saved=m.Tasks[5];board.MoveTask(saved,-1);
     board.Modal(delegate{board.Edit(saved);},w=>{
       var note=Find<TextBox>(w).First(x=>AutomationProperties.GetName(x)=="备注");
       note.Text="临时备注";Push(Named(w,"保存"));
     });
     RequireUI(m.Tasks[4]==saved&&saved.Note=="临时备注","editing notes after manual reorder does not move item back");
     board.Modal(delegate{board.Edit(saved);},w=>{
       Find<TextBox>(w).First(x=>AutomationProperties.GetName(x).StartsWith("填写插入位置")).Text="1";
       Push(Named(w,"保存"));
     });
     RequireUI(m.Tasks[1]==saved,"explicit position field changes position alone");
     board.SetStatus(saved,"完成");RequireUI(board.shownNumbers.Count==7&&board.shownNumbers[m.Tasks[2].Id]=="1","completion drops number from view");
     board.Undo();RequireUI(board.shownNumbers.Count==8&&m.Tasks[1]==saved,"undo restores live slot");
     RenderCheck(board,"board");
     board.Modal(board.Settings,w=>{
       Func<string,Slider> slider=name=>Find<Slider>(w).Single(s=>AutomationProperties.GetName(s).StartsWith(name));
       slider("背景不透明度").Value=0;slider("窗口宽度").Value=280;
       RequireUI(board.Width==280&&board.Look.Opacity==0,"width and opacity preview live");
       slider("窗口高度").Value=240;slider("整体缩放").Value=75;board.UpdateLayout();
       RequireUI(board.Width==210&&Math.Abs(board.ActualHeight-180)<2&&board.BoardZoom==.75,"height and scale preview live");
       Push(Named(w,"鼠标穿透"));RequireUI(board.Look.PassClicks,"pass through preview enabled");
       Push(Named(w,"使用深色"));w.UpdateLayout();RenderCheck(w,"preferences-dark");
       RequireUI(board.Look.Dark,"dark theme preview");
       Push(Named(w,"取消"));
     });
     RequireUI(!board.Look.PassClicks&&!board.Look.Dark&&board.Width==480&&board.BoardZoom==1&&board.chosenHeight==0,
       "cancel restores click, theme, width, height and zoom");
     board.Modal(board.Settings,w=>{
       Push(Named(w,"使用深色"));w.UpdateLayout();Push(Named(w,"确定"));
     });
     RequireUI(new Store(path).Load().Dark,"settings confirm and reload");
     board.Modal(board.History,w=>RenderCheck(w,"journal-dark"));
     board.Modal(board.Notebook,w=>{RequireUI(board.NB.Shown.Count==9,"real notebook window uses the same data");board.NBFocus();w.UpdateLayout();});
     board.Modal(delegate{board.ReminderSettings(board);},w=>{RenderCheck(w,"alerts-dark");});
     var menu=board.ActionsMenu();menu.Items.Add(new MenuItem{Header="测试"});menu.Items.Add(new Separator());menu.Items.Add(new MenuItem{Header="下一行",IsEnabled=false});menu.PlacementTarget=board;menu.IsOpen=true;menu.UpdateLayout();menu.IsOpen=false;
     RequireUI(menu.Items.Count==3,"context menu opens with separators and disabled items");
     board.SetPass(true);RequireUI(new Store(path).Load().PassClicks,"pass preference persisted");
     board.Reveal();RequireUI(!new Store(path).Load().PassClicks,"relaunch action returns the list to interactive mode");
     board.CheckBottomEditor();
     board.testing=false;
     board.tray=new System.Windows.Forms.NotifyIcon();
     m.NotifyTray=false;m.NotifyPopup=true;
     var pending=Logic.Put(m,null,"测试到期卡片","","2020-03-01 14:20:00",stamp);
     board.CheckClock();board.CheckClock();
     RequireUI(board.reminderHost!=null&&board.reminderHost.IsVisible&&board.reminderCards.Count==1&&pending.Notified!="","real due reminder window visible, no repeat alert");
     RenderCheck(board.reminderHost,"alert");
     Push(Named(board.reminderHost,"10 分钟后"));
     RequireUI(board.reminderHost==null&&pending.Notified==""&&Logic.Due(m,Logic.Now()).Count()==0,"snooze closes card and reschedules once");
     board.testing=true;
     board.Close();app.Shutdown();
     Console.WriteLine("PASS "+assertions+" integrated checks");
   }
   void CheckBottomEditor(){
     var item=m.Tasks.First(Logic.Live);
     Modal(Notebook,w=>{
       var action=NBRowMenu(item).Items.OfType<MenuItem>().FirstOrDefault(x=>AutomationProperties.GetName(x)=="始终置底");
       RequireUI(action!=null,"open tasks offer a bottom lock");
       action.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
     });
     int count=m.Tasks.Count(Logic.Live);
     Modal(delegate{Edit(item);},w=>{
       RequireUI(Find<TextBlock>(w).Any(x=>x.Text=="始终置底"),"editor explains locked position");
       RenderCheck(w,"bottom-editor");
       Find<TextBox>(w).First(x=>AutomationProperties.GetName(x)=="待办内容").Text="1. 固定收尾";
       Push(Named(w,"保存"));
     });
     RequireUI(m.Tasks.Last(Logic.Live)==item&&ListTitle(item)=="固定收尾","editing a locked title cannot move it");
     Modal(delegate{Edit(null);},w=>{
       var pos=Find<TextBox>(w).Single(x=>AutomationProperties.GetName(x).StartsWith("填写插入位置"));
       RequireUI(pos.Text==count.ToString(),"create previews the slot just before the last task");
       Find<TextBox>(w).First(x=>AutomationProperties.GetName(x)=="待办内容").Text="999. 核对附件";
       RequireUI(pos.Text==count.ToString(),"typed position respects the reserved last slot");
       Push(Named(w,"添加"));
     });
     RequireUI(shownNumbers[item.Id]==(count+1).ToString()&&ListTitle(m.Tasks.Where(Logic.Live).ElementAt(count-1))=="核对附件",
       "new item slots above the bottom lock");
   }
 }
}
