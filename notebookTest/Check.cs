using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Threading;
using System.Web.Script.Serialization;
namespace PinTask {
 public partial class Board {
   static int tested;
   static void Verify(bool value,string reason){if(!value)throw new Exception(reason);Console.WriteLine("PASS "+reason);tested++;}
   static void Pump(int millis){
     var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(millis)};
     timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
   }
   static Model Demo(bool dark){
     var m=new Model{Dark=dark};
     string day=DateTime.Today.ToString("yyyy-MM-dd");
     string[] titles={"1. 春季展览的空间安排","周会前的几个问题","读书笔记 · 城市与人","和印刷厂确认打样时间","工作室物品清单","周六的散步路线","上月项目复盘","联系装帧设计师","归档上一版合同"};
     string[] notes={"这次展览想从一条河开始讲起。沿着入口的长墙铺开旧地图，把不同年代的照片放在它们曾经发生的位置。\r\n\r\n一楼的光线\r\n靠窗的位置留给手稿，观众可以坐下来慢慢读。下午三点以后阳光会落在最西边的展柜上，记得试试半透明的帘子。\r\n\r\n周五去现场要确认的事\r\n·  量一下入口展板与楼梯之间的距离\r\n·  试放两段采访录音，听听声音会不会串到隔壁\r\n·  带上纸样，比较两种纸在自然光下的效果\r\n\r\n#展览 #工作","先确认拍摄场地，周三再约摄影师。 #工作","走路是认识城市最好的办法。 #阅读","需要三款不同厚度的样纸 #展览","订书钉、软尺、遮光布 #工作","穿过小巷，沿河走到桥边。 #生活","把评审意见和现场记录重新整理。 #工作","确认封面尺寸和内页纸张","寄出合同，记录快递单号"};
     for(int i=0;i<titles.Length;i++){
       var t=Logic.Put(m,null,titles[i],notes[i],"",day+" "+(17-i).ToString("00")+":20:00");
       if(i==0||i==2)t.Starred=true;
       if(i==6||i==7)Logic.Change(m,t,"完成",day+" 11:42:00");
       if(i==8)Logic.Change(m,t,"删除",day+" 09:05:00");
     }
     return m;
   }
   static void ShotNB(Board b,int w,int h,string name){
     var p=b.NB;p.Win.Width=w;p.Win.Height=h;b.NBSize();var root=p.Root;
     root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
     var bm=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bm.Render(root);
     var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bm));using(var f=File.Create(name+".png"))png.Save(f);
     if(w>=1920){
       var preview=new TransformedBitmap(bm,new ScaleTransform(.5,.5));var small=new PngBitmapEncoder();
       small.Frames.Add(BitmapFrame.Create(preview));using(var f=File.Create(name+"-half.png"))small.Save(f);
     }
     Console.WriteLine(name+" editor width="+p.Editor.ActualWidth+" body="+p.Body.ActualWidth+"x"+p.Body.ActualHeight);
     Verify(p.Editor.ActualWidth<=749&&p.Editor.ActualWidth>=340&&p.Body.ActualHeight>130,"editor fits "+name);
   }
   static void RunMode(bool dark){
     var path="scratch-"+Guid.NewGuid().ToString("N");var db=new Store(path);var m=Demo(dark);
     var before=new JavaScriptSerializer().Serialize(m);
     var b=new Board(db,m,true);var w=b.NBWindow(new Rect(0,0,1366,768));var p=b.NB;
     var mode=dark?"dark":"light";
     Verify(w.Width<=1366&&w.Height<=768&&w.Width==1200,"window fits work area");
     ShotNB(b,(int)w.Width,(int)w.Height,mode+"-default");
     var completed=p.Shown.First(Logic.Completed);
     b.NBPick(completed.Id);ShotNB(b,1200,730,mode+"-done-selection");
     Verify(p.SaveState.Text=="已完成"&&!p.Title.IsReadOnly&&p.Shown[0]==m.Tasks.First(Logic.Live),"completed row stays grouped and editable");
     b.NBRoute("");
     ShotNB(b,1366,768,mode+"-1366");ShotNB(b,1920,1080,mode+"-1920");ShotNB(b,2560,1440,mode+"-2560");
     p.Body.Select(0,6);
     Verify(p.Formats.Visibility==Visibility.Visible,"selection opens toolbar");
     ShotNB(b,1200,730,mode+"-selected");
     p.Body.Select(0,0);
     Verify(p.Formats.Visibility==Visibility.Collapsed,"clearing selection closes toolbar");
     p.FormatToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     Verify(p.Formats.Visibility==Visibility.Visible,"format toggle pins toolbar");
     ShotNB(b,800,525,mode+"-compact");
     p.FormatToggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     b.NBCollapse();ShotNB(b,746,470,mode+"-narrow");
     Verify(!p.Compact,"narrow sidebar can be reopened");
     b.NBFocus();ShotNB(b,1366,768,mode+"-focus");b.NBFocus();
     Verify(before==new JavaScriptSerializer().Serialize(m)&&!Directory.Exists(path),"launch and sizing do not change data");
     p.Root.Measure(new Size(1366,768));p.Root.Arrange(new Rect(0,0,1366,768));p.Root.UpdateLayout();
     var previousWidth=p.Root.ColumnDefinitions[1].Width.Value;
     p.DividerB.RaiseEvent(new DragDeltaEventArgs(23,0){RoutedEvent=Thumb.DragDeltaEvent});
     Verify(p.Root.ColumnDefinitions[1].Width.Value>previousWidth,"column resize event");
     b.NBSwitchTheme();Verify(m.Dark!=dark&&p.Title.Text=="春季展览的空间安排","live theme switch retains current title");b.NBSwitchTheme();
     Verify(p.Title.Text=="春季展览的空间安排"&&p.Body.Text.Contains("#展览"),"source title stripped for display");
     b.NBRoute("#展览");Verify(p.Shown.Count==2,"tag matches category");
     b.NBNew();b.NBRoute("");Verify(m.Tasks.Count==9,"untouched pre-tagged draft does not create a task");
     b.NBRoute("star");Verify(p.Shown.Count==2,"star count");
     b.NBStar();Verify(p.Shown.Count==1,"star toggle");
     b.NBRoute("");p.Search.Text="河边";p.SearchTimer.Stop();b.NBBrowse(false);
     Verify(p.Shown.Count==0&&p.EmptyLabel.Text=="清除搜索","no matches");
     ShotNB(b,1200,730,mode+"-empty");
     p.EmptyAction.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Verify(p.Search.Text=="","clear empty search");
     p.Search.Text="手稿";p.SearchTimer.Stop();b.NBBrowse(false);Verify(p.Shown.Count==1,"full body search");
     b.NBRoute("");var original=b.NBCurrent();
     p.Body.Text="  前导空格与末尾保留。\r\n  ";Verify(b.NBSave(true),"save");
     Verify(original.Text=="1. 春季展览的空间安排"&&original.Note==p.Body.Text,"body-only edit preserves source title and whitespace");
     b.NBNew();p.Title.Text="5.";Verify(!b.NBSave(false)&&m.Tasks.Count==9,"partial ordinal defers autosave");
     p.Title.Text="5. 本周计划";p.Body.Text="甲乙丙\r\n丁";Verify(b.NBSave(true)&&p.Title.Text=="本周计划","normalized title after save");
     var saved=b.NBCurrent();Verify(m.Tasks.Where(Logic.Live).ToList().IndexOf(saved)==4,"new row placed at position 5");
     Logic.Move(m,saved.Id,0);p.Body.Text+="\r\n内容";b.NBSave(true);Verify(m.Tasks[0]==saved,"body edit preserves manual order");
     p.Title.Text="5. 本周计划";b.NBSave(true);
     Verify(m.Tasks.Where(Logic.Live).ToList().IndexOf(saved)==4,"repeated explicit ordinal overrides manual reorder");
     p.Body.Select(0,3);b.NBFormat("**");Verify(p.Body.Text.StartsWith("**甲乙丙**"),"bold command");
     b.NBPreview();Verify(p.Preview.Children.Count==3,"preview renders all lines");
     b.NBRoute("todo");Verify(((FrameworkElement)p.Body.Parent).Visibility==Visibility.Visible,"switching note from preview restores text");
     b.NBPick(saved.Id);b.NBSave(true);
     b.NBChange(true);Verify(saved.Deleted!="","soft deletion");
     b.NBRoute("trash");b.NBPick(saved.Id);b.NBChange(false);Verify(Logic.Live(saved),"restore");
     b.NBRoute("todo");b.NBPick(saved.Id);b.NBChange(false);Verify(saved.Done!="","complete");
     b.NBRoute("done");b.NBPick(saved.Id);b.NBStar();
     Verify(!b.NBRowMenu(saved).Items.OfType<MenuItem>().Any(x=>AutomationProperties.GetName(x).Contains("置底")),
       "completed notes have no bottom action");
     var disk=new Store(path).Load();var stored=disk.Tasks.Single(t=>t.Id==saved.Id);
     Verify(stored.Starred&&stored.Note==saved.Note&&stored.Done==saved.Done,"star, note, state persisted on restart");
     b.NBNew();p.Body.Text="只写正文";Pump(1750);
     Verify(b.NBCurrent().Note=="只写正文"&&b.NBCurrent().Text=="未命名笔记","body-only draft autosaves");
     p.Search.Text="正文";Pump(300);
     Verify(p.Shown.Count==1&&p.Shown[0].Note=="只写正文","debounced search");
     b.NBNew();p.Title.Text="长文测试";p.Body.Text=String.Join("\r\n",Enumerable.Repeat("可滚动的正文。",900));
     ShotNB(b,1200,705,mode+"-long");
     Verify(p.Body.ExtentHeight>p.Body.ViewportHeight,"900-line scrolling");
     b.NBRoute("");
     Verify(new Store(path).Load().Tasks.Any(t=>t.Text=="长文测试"&&t.Note.Split('\n').Length==900),"autosave on category switch");
     var plain=new Model{Dark=dark};
     int j=0;
     foreach(var title in new[]{"和制作团队核对下周二演示版本的插画与字体，确认全部共享素材已经存放到正确目录","周三前联系工作室","阅读随记","试印第二批样稿，检查骑马钉是否居中","确定现场展柜的尺寸并同步给灯光组","出发前最后核对一遍现场装箱清单"}){
       Logic.Put(plain,null,title,"","",Logic.Stamp(DateTime.Now.AddHours(-j++)));
     }
     var clean=new Board(new Store(path+"qa"),plain,true);var blank=clean.NBWindow(new Rect(0,0,1200,730));
     ShotNB(clean,1200,730,mode+"-titles");
     ShotNB(clean,746,460,mode+"-titles-small");
     Verify(clean.NB.Title.FontSize<=27&&clean.NB.Title.ExtentHeight<=clean.NB.Title.ViewportHeight,"three-line compact title visible");
     var menu=clean.NBRowMenu(plain.Tasks[1]);
     var actions=menu.Items.OfType<MenuItem>().ToList();
     var expected=new[]{"专注模式","AI 识别时间","AI 拆分待办","收藏","始终置底","标为完成","移到已删除"};
     Verify(expected.All(name=>actions.Count(x=>AutomationProperties.GetName(x)==name)==1),"right-click actions on live item");
     actions.Single(x=>AutomationProperties.GetName(x)=="收藏").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
     Verify(plain.Tasks[1].Starred&&clean.NBCurrent()==plain.Tasks[1],"context action on another item");
     clean.NBNew();ShotNB(clean,1200,730,mode+"-new");
     blank.Close();
     b.NBNew();p.Title.Text="关闭前保存";p.Body.Text="最后一行";
     w.Close();Verify(new Store(path).Load().Tasks.Any(t=>t.Text=="关闭前保存"&&t.Note=="最后一行"),"closing flushes draft");
   }
   [STAThread] public static void Main(){
     try{var app=new App();RunMode(false);RunMode(true);Console.WriteLine("Tests: "+tested);}
     catch(Exception ex){Console.Error.WriteLine(ex.ToString());Environment.ExitCode=1;}
   }
 }
}
