using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Automation;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    static string scratch;
    static int total;
    static void AssertAlarm(bool yes,string name){
      if(!yes)throw new Exception("FAIL "+name);
      Console.WriteLine("PASS "+name);total++;
    }
    static IEnumerable<T> Elements<T>(DependencyObject root) where T:DependencyObject {
      if(root is T)yield return (T)root;
      for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
        foreach(var el in Elements<T>(VisualTreeHelper.GetChild(root,i)))yield return el;
      }
    }
    static void Press(FrameworkElement root,string caption){
      var target=Elements<Button>(root).First(b=>AutomationProperties.GetName(b).StartsWith(caption));
      target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,target));
    }
    FrameworkElement RenderAlarm(FrameworkElement content,double w,string file){
      var host=new Border{Width=w,Background=hover,Child=content,UseLayoutRounding=true};
      TextElementSetup(host);
      host.Measure(new Size(w,double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));host.UpdateLayout();
      int h=(int)Math.Ceiling(host.ActualHeight);
      var frame=new RenderTargetBitmap((int)w,h,96,96,PixelFormats.Pbgra32);
      frame.Render(host);
      var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(frame));
      using(var output=File.Create(Path.Combine(scratch,file+".png")))encoder.Save(output);
      AssertAlarm(Elements<Button>(host).All(b=>b.ActualWidth>5&&b.ActualHeight>=20),"buttons measured "+file);
      return host;
    }
    void TextElementSetup(FrameworkElement root){
      root.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,FontFamily);
      TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
    }
    void RunAlarm(){
      AssertAlarm(!m.NotifyTray&&m.NotifyPopup&&ReminderSummary()=="桌面卡片","silent desktop by default");
      var numbered=new Todo{Text="11. 整理工作安排",Reminder="2027-01-01 15:00:00",Notified="2027-01-01 15:00:03"};
      var nt=new ReminderTicket(numbered);
      AssertAlarm(nt.Title=="整理工作安排"&&nt.Current(numbered)&&nt.Text==numbered.Text,"display title hides sequence, raw version retained");
      var shell=ReminderShell("mock");
      AssertAlarm(!shell.ShowActivated&&!shell.ShowInTaskbar&&shell.Topmost&&!shell.IsVisible,"no activation or taskbar button");
      var raw=QuietBalloon.Build(new IntPtr(123),7,"synthetic",new string('z',243)+"🙂zzz");
      AssertAlarm(raw.Size==(IntPtr.Size==8?976:956)&&raw.Id==7&&raw.Flags==16&&(raw.InfoFlags&16)==16,"NIIF_NOSOUND shell packet ABI");
      AssertAlarm(raw.Info.Length<256&&!char.IsHighSurrogate(raw.Info[raw.Info.Length-2]),"notification UTF-16 truncation");
      var nf=typeof(System.Windows.Forms.NotifyIcon);
      const BindingFlags f=BindingFlags.Instance|BindingFlags.NonPublic;
      AssertAlarm(nf.GetField("window",f)!=null&&nf.GetField("id",f)!=null,"installed runtime exposes tray reference");
      var source=new DateTime(2026,12,31,23,57,12);
      string stamp=Logic.Stamp(source);
      var a=Logic.Put(m,null,"整理项目交付清单，确认所有环节已经完成","合成测试",stamp,stamp);
      var b=Logic.Put(m,null,"同步评审结论","示例",stamp,stamp);
      var c=Logic.Put(m,null,"准备明天的周会","",stamp,stamp);
      var d=Logic.Put(m,null,"预约年度检查","",stamp,stamp);
      var e=Logic.Put(m,null,"确认会议室预订信息","",stamp,stamp);
      AssertAlarm(!Logic.Due(m,Logic.Stamp(source.AddSeconds(-1))).Any(),"not early");
      AssertAlarm(Logic.Due(m,Logic.Stamp(source.AddDays(2))).Count()==5,"catch up after suspended computer");
      ShowReminders(m.Tasks);
      AssertAlarm(reminderCards.Count==0,"only acknowledged delivery records accepted");
      foreach(var t in m.Tasks)t.Notified=stamp;
      store.Save(m);
      ShowReminders(new List<Todo>{a,b,b});ShowReminders(m.Tasks);ShowReminders(m.Tasks);
      AssertAlarm(reminderCards.Count==5,"deduplicate without losing adjacent reminders");
      AssertAlarm(!Logic.Due(new Store(scratch).Load(),Logic.Stamp(source.AddDays(1))).Any(),"restart no duplicate alert");
      var before=m.Events.Count;
      foreach(bool dark in new[]{false,true}){
        m.Dark=dark;RenderOptions();
        string suffix=dark?"-dark":"-light";
        var page=V();
        var w=new Window{Title="提醒方式",FontFamily=FontFamily};
        ReminderOptions(w,page);Dress(w,page);
        var panelContent=(FrameworkElement)w.Content;w.Content=null;
        var settings=RenderAlarm(panelContent,442,"options"+suffix);
        Press(settings,"桌面卡片");
        AssertAlarm(Elements<TextBlock>(settings).Any(x=>x.Text.Contains("至少保留"))&&m.NotifyPopup,"must keep a method"+suffix);
        Press(settings,"测试已选择");
        Press(settings,"Windows 通知");
        Press(settings,"桌面卡片");
        Press(settings,"测试已选择");
        AssertAlarm(!m.NotifyTray&&m.NotifyPopup&&m.Events.Count==before,"preview has no writes"+suffix);
        RenderAlarm(ReminderBody(reminderCards,false,false),394,"multiple"+suffix);
        RenderAlarm(ReminderBody(reminderCards.Take(1).ToList(),false,false),394,"single"+suffix);
        var blocked=RenderAlarm(ReminderBody(reminderCards.Take(1).ToList(),false,true),394,"blocked"+suffix);
        AssertAlarm(Elements<Button>(blocked).Count(x=>!x.IsEnabled)==2,"modal buttons locked"+suffix);
      }
      var old=reminderCards[0];panel=new Window();
      Respond(old,1);Respond(old,2);panel=null;
      AssertAlarm(Logic.Live(a)&&a.Notified==stamp&&before==m.Events.Count,"editor blocks stale actions");
      a.Text="已经更新，新的工作事项";
      Respond(old,2);
      AssertAlarm(Logic.Live(a)&&reminderCards[0].Text==a.Text&&m.Events.Count==before,"stale edits refresh instead of applying");
      Respond(reminderCards[0],0);ShowReminders(new List<Todo>{a});
      AssertAlarm(Logic.Live(a)&&reminderCards.Count==4&&m.Events.Count==before,"ack leaves task intact and suppresses redisplay");
      var snapshot=Logic.Copy(m);var ticket=reminderCards[0];
      AssertAlarm(ticket.Apply(snapshot,source,true)&&snapshot.Tasks[1].Reminder=="2027-01-01 00:07:12","snooze across year");
      AssertAlarm(!ticket.Apply(snapshot,source,false)&&snapshot.Tasks[1].Notified=="","snooze invalidates prior action");
      var stale=reminderCards[1];c.Reminder=Logic.Stamp(source.AddDays(1));c.Notified="";
      Respond(stale,2);
      AssertAlarm(Logic.Live(c)&&reminderCards.Count==3,"reschedule discards old card");
      d.Deleted=stamp;SyncReminders(false);
      AssertAlarm(reminderCards.Count==2,"deleted task pruned");
      m=Logic.Copy(m);
      var now=DateTime.Now;
      Respond(reminderCards[0],1);
      var postponed=m.Tasks[1];
      var read=new Store(scratch).Load();
      AssertAlarm(postponed.Reminder==read.Tasks[1].Reminder&&postponed.Notified==""&&
        Logic.Due(read,Logic.Stamp(now.AddMinutes(11))).Any(x=>x.Id==b.Id)&&
        !Logic.Due(read,Logic.Stamp(now.AddMinutes(9))).Any(x=>x.Id==b.Id),"rollback rebind and durable ten-minute snooze");
      var final=reminderCards[0];
      Respond(final,2);Respond(final,2);
      read=new Store(scratch).Load();
      AssertAlarm(!Logic.Live(read.Tasks[4])&&read.Events.Count==before+2&&reminderCards.Count==0,"complete once, persisted");
      postponed.Notified=postponed.Reminder;ShowReminders(new List<Todo>{postponed});
      AssertAlarm(reminderCards.Count==1,"snoozed reminder can fire again");
      var settingsWindow=new Window();var pageControls=V();preview=Logic.Copy(m);int unchanged=m.Events.Count;
      ReminderOptions(settingsWindow,pageControls);
      var options=RenderAlarm(pageControls,390,"save-controls");
      Press(options,"Windows 通知");Press(options,"桌面卡片");Press(options,"保存");
      read=new Store(scratch).Load();
      AssertAlarm(read.NotifyTray&&!read.NotifyPopup&&preview.NotifyTray&&!preview.NotifyPopup&&
        read.Events.Count==unchanged&&ReminderSummary()=="Windows 通知","independent settings save does not add events");
      preview=null;
      CloseReminders();ShowReminders(m.Tasks);
      AssertAlarm(reminderCards.Count==0&&reminderWatch==null&&reminderHost==null,"shutdown ignores late calls");
      Console.WriteLine("Checks "+total+" passed");
    }
    [STAThread]public static int Main(){
      try{
        scratch=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fake-"+Guid.NewGuid().ToString("N"));
        var store=new Store(scratch);
        var b=new Board(store,store.Load(),true);
        b.RunAlarm();
        return 0;
      }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
  }
}
