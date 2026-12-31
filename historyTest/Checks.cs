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
namespace PinTask {
 public partial class Board {
  static int assertions;
  static void CheckHistory(bool ok,string what){if(!ok)throw new Exception(what);assertions++;Console.WriteLine("PASS "+what);}
  static List<T> Walk<T>(DependencyObject root) where T:DependencyObject{
    var nodes=new List<T>();
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
      var n=VisualTreeHelper.GetChild(root,i);if(n is T)nodes.Add((T)n);nodes.AddRange(Walk<T>(n));
    }
    return nodes;
  }
  static void Layout(Window w,string name){
    var node=(FrameworkElement)w.Content;
    node.Measure(new Size(w.Width,Double.PositiveInfinity));node.Arrange(new Rect(0,0,w.Width,node.DesiredSize.Height));node.UpdateLayout();
    if(name=="")return;
    var b=new RenderTargetBitmap((int)Math.Ceiling(w.Width),(int)Math.Ceiling(node.DesiredSize.Height),96,96,PixelFormats.Pbgra32);
    b.Render(node);
    var img=new PngBitmapEncoder();img.Frames.Add(BitmapFrame.Create(b));
    using(var f=File.Create(name+".png"))img.Save(f);
  }
  static void ClickHistory(Window w,string label){
    var btn=Walk<Button>((FrameworkElement)w.Content).First(x=>AutomationProperties.GetName(x)==label&&x.Visibility==Visibility.Visible);
    btn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));Layout(w,"");
  }
  static bool LabelIn(Window w,string label){
    return Walk<TextBlock>((FrameworkElement)w.Content).Any(x=>x.Text==label);
  }
  static void MixedView(Window w,string stage,Todo[] expected,params int[] numbers){
    Layout(w,stage);
    var texts=Walk<TextBlock>((FrameworkElement)w.Content);
    var titles=texts.Where(t=>expected.Any(task=>task.Text==t.Text)).ToList();
    CheckHistory(titles.Select(t=>t.Text).SequenceEqual(expected.Select(t=>t.Text)),stage+" visual order");
    var labels=texts.Where(t=>t.Text.Length>0&&t.Text.All(Char.IsDigit)).ToList();
    CheckHistory(labels.Select(t=>t.Text).SequenceEqual(numbers.Select(n=>n.ToString())),stage+" visible desktop numbers");
    var root=(UIElement)w.Content;
    for(int i=0;i<labels.Count;i++){
      double y=labels[i].TranslatePoint(new Point(),root).Y;
      double titleY=titles[i].TranslatePoint(new Point(),root).Y;
      CheckHistory(Math.Abs(y-titleY)<22,stage+" number aligned with live title "+numbers[i]);
    }
  }
  static void MixedHistory(){
    var model=new Model();
    var monday=HistoryIndex.Monday(DateTime.Today);
    Func<int,string,string> when=(dayOffset,hm)=>HistoryIndex.DateKey(monday.AddDays(dayOffset))+" "+hm+":00";
    var older=Logic.Put(model,null,"整理上次展览的照片","","",when(-35,"12:10"));
    var done=Logic.Put(model,null,"确认展览场地","已收到场地平面图。","",when(0,"09:05"));
    var a=Logic.Put(model,null,"预约印刷厂打样","","",when(0,"11:30"));
    var deleted=Logic.Put(model,null,"旧版平面图","","",when(1,"08:10"));
    var b=Logic.Put(model,null,"校对展览手册","","",when(1,"16:25"));
    var c=Logic.Put(model,null,"核对展览用纸","带上两款不同克重的纸样。","",when(2,"10:15"));
    Logic.Change(model,deleted,"删除",when(1,"17:30"));
    Logic.Change(model,done,"完成",when(2,"15:00"));
    Logic.Move(model,older.Id,3);Logic.Move(model,c.Id,0);
    var order=model.Tasks.Select(t=>t.Id).ToArray();
    var week=HistoryIndex.Query(model,0,1,monday,false,"");
    CheckHistory(week.Select(r=>r.Task).SequenceEqual(new[]{c,a,b,done,deleted})&&week.Select(r=>r.Number).SequenceEqual(new[]{1,2,3,0,0}),"week-wide pending order, historical tail by submission");
    var day=HistoryIndex.Query(model,0,0,monday,false,"");
    CheckHistory(day.Select(r=>r.Task).SequenceEqual(new[]{a,done})&&day.Select(r=>r.Number).SequenceEqual(new[]{2,0}),"single day keeps desktop number 2");
    var month=HistoryIndex.Query(model,0,2,monday,false,"");
    string prefix=monday.ToString("yyyy-MM",HistoryIndex.Inv);
    CheckHistory(month.Select(r=>r.Number).SequenceEqual(week.Where(r=>r.Stamp.StartsWith(prefix,StringComparison.Ordinal)).Select(r=>r.Number)),"month clips the desktop sequence to the date range");
    var board=new Board(new Store("mixed-"+Guid.NewGuid()),model,true);
    new System.Windows.Interop.WindowInteropHelper(board).EnsureHandle();
    var w=board.HistoryWindow();Layout(w,"");ClickHistory(w,"按周查看");
    MixedView(w,"mixed-week",new[]{c,a,b,done,deleted},1,2,3);
    CheckHistory(LabelIn(w,"10:15")&&LabelIn(w,"11:30")&&LabelIn(w,"16:25"),"live rows preserve original times across days");
    ClickHistory(w,"未完成");MixedView(w,"mixed-live",new[]{c,a,b},1,2,3);
    ClickHistory(w,"全部");
    Walk<TextBox>((FrameworkElement)w.Content).Single().Text="展览";
    MixedView(w,"mixed-search",new[]{c,b,older,done},1,3,4);
    ClickHistory(w,"清空搜索并返回");
    CheckHistory(model.Tasks.Select(t=>t.Id).SequenceEqual(order),"date filters and search leave storage untouched");
    w.Close();model.Dark=true;board.RenderOptions();
    var dark=board.HistoryWindow();Layout(dark,"");ClickHistory(dark,"按周查看");
    MixedView(dark,"mixed-dark",new[]{c,a,b,done,deleted},1,2,3);
    dark.Close();board.Close();
  }
  [STAThread] public static void Main(){
    try {
      var app=new App(); OrderTests(); var db=new Store("temporary-"+Guid.NewGuid());
      var d=new DateTime(2027,1,1);
      CheckHistory(HistoryIndex.Start(d,1)==new DateTime(2026,12,28)&&HistoryIndex.End(d,1)==new DateTime(2027,1,3),"week crosses year");
      CheckHistory(HistoryIndex.Start(new DateTime(2027,1,3),1)==new DateTime(2026,12,28),"Sunday inclusive");
      CheckHistory(HistoryIndex.Move(d,2,-1)==new DateTime(2026,12,1)&&HistoryIndex.Move(d,0,-1)==new DateTime(2026,12,31),"previous month and day");
      CheckHistory(HistoryIndex.End(new DateTime(2028,2,1),2).Day==29,"leap year");
      CheckHistory(HistoryIndex.End(DateTime.MaxValue,1)==DateTime.MaxValue.Date&&HistoryIndex.Monday(DateTime.MinValue)==DateTime.MinValue,"date boundaries");
      var data=new Model();
      string time="2026-12-30 08:15:09";
      var a=Logic.Put(data,null,"A","","",time);
      var b=Logic.Put(data,null,"B","","",time);
      var c=Logic.Put(data,null,"C","","",time);
      Logic.Change(data,a,"完成","2027-02-03 10:00:00");
      Logic.Change(data,b,"删除","2027-02-04 12:00:00");
      data.Tasks.Add(new Todo{Id="legacy",Text="Legacy",Origin="旧版"});
      data.Events.Add(new Entry{Action="新建",Time="2026-12-31",Id="legacy",Text="Legacy"});
      data.Tasks.Add(new Todo{Id="unknown",Text="unknown"});
      var list=HistoryIndex.Query(data,0,1,d,false,"");
      CheckHistory(String.Join("",list.Select(x=>x.Text))=="CLegacyAB"&&list[1].Stamp=="2026-12-31"&&list.Select(x=>x.Number).SequenceEqual(new[]{1,2,0,0}),"pending first, date-only fallback, historical same-second tie");
      CheckHistory(HistoryIndex.Query(data,0,0,d,false,"").Count==0&&HistoryIndex.Query(data,0,2,d,false,"").Count==0,"month and day exclude previous month");
      CheckHistory(HistoryIndex.Query(data,3,1,d,false,"").Single().Task==b&&HistoryIndex.Query(data,1,1,d,false,"").First().Task==c&&HistoryIndex.Query(data,2,1,d,false,"").Single().Task==a,"deleted, pending and completed");
      CheckHistory(HistoryIndex.Query(data,0,0,d,true,"unknown").Count==1,"undated discoverable");
      CheckHistory(HistoryIndex.Query(data,4,1,d,true,"").Select(x=>x.Status).SequenceEqual(data.Events.Select(x=>x.Action)),"event sequence independent of timestamp");
      MixedHistory();
      var sample=new Model();
      var today=HistoryIndex.DateKey(DateTime.Today);
      var sample1=Logic.Put(sample,null,"把新一版平面图发给同事确认","核对蓝图中的尺寸和材料标注",today+" 10:30:00",today+" 08:03:00");
      var sample2=Logic.Put(sample,null,"记录晨会中的反馈","","",today+" 10:25:00");
      var sample3=Logic.Put(sample,null,"和印刷厂确认彩页的最终纸张与打样时间，周五前拿到两种纸型的样品","样品寄到工作室","",""+today+" 12:59:00");
      Logic.Put(sample,null,"预约会议室","","",today+" 14:32:00");
      Logic.Change(sample,sample2,"完成",today+" 12:29:00");
      Logic.Change(sample,sample3,"删除",today+" 13:15:00");
      Logic.Put(sample,null,"上次交付档案","","",HistoryIndex.DateKey(DateTime.Today.AddDays(-35))+" 12:34:00");
      var board=new Board(db,sample,true);
      new System.Windows.Interop.WindowInteropHelper(board).EnsureHandle();
      var w=board.HistoryWindow();Layout(w,"day");
      CheckHistory(LabelIn(w,"未完成")&&LabelIn(w,"08:03"),"time column and state");
      ClickHistory(w,"按周查看");Layout(w,"week");
      ClickHistory(w,"上一周");
      CheckHistory(!LabelIn(w,"08:03"),"previous week via command");
      ClickHistory(w,"本周");CheckHistory(LabelIn(w,"08:03"),"reset week");
      var field=Walk<TextBox>((FrameworkElement)w.Content).Single();
      field.Text="交付";Layout(w,"search");
      CheckHistory(LabelIn(w,"上次交付档案")&&LabelIn(w,"全部日期"),"cross-date query");
      ClickHistory(w,"清空搜索并返回");CheckHistory(LabelIn(w,"08:03")&&LabelIn(w,"本周"),"clear restores week");
      ClickHistory(w,"已删除");CheckHistory(LabelIn(w,"12:59")&&!LabelIn(w,"08:03"),"deleted filter");
      Logic.Move(sample,sample1.Id,1);
      string[] orderBefore=sample.Tasks.Select(x=>x.Id).ToArray();
      ClickHistory(w,"恢复");
      CheckHistory(Logic.Live(sample3)&&sample.Tasks.Select(x=>x.Id).SequenceEqual(orderBefore),"restore keeps order after manual changes");
      ClickHistory(w,"变更记录");Layout(w,"events");CheckHistory(LabelIn(w,"另存"),"version copy available");
      ClickHistory(w,"另存为新待办，保留正文和备注，提醒需重新设置");
      CheckHistory(sample.Tasks.Take(orderBefore.Length).Select(x=>x.Id).SequenceEqual(orderBefore)&&sample.Tasks.Last().Text==sample1.Text&&
          sample.Tasks.Last().Id!=sample1.Id&&sample.Tasks.Last().Reminder==""&&sample.Tasks.Last().Note==sample1.Note,"version copy appends and preserves note");
      CheckHistory(db.Load().Tasks.Select(x=>x.Id).SequenceEqual(sample.Tasks.Select(x=>x.Id)),"restored order persists");
      sample.Dark=true;board.RenderOptions();var dark=board.HistoryWindow();Layout(dark,"dark");
      Console.WriteLine("OK "+assertions);
    } catch(Exception ex) {Console.Error.WriteLine(ex);Environment.ExitCode=1;}
  }
 }
}
