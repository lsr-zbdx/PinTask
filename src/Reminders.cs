using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using W=System.Windows;

namespace PinTask {
  // NotifyIcon has no public quiet option. Use its existing identity, never a second tray icon.
  internal static class QuietBalloon {
    const uint NIM_MODIFY=1,NIF_INFO=0x10,NIIF_NOSOUND=0x10,NIIF_INFO=1;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    internal struct Payload {
      public uint Size;
      public IntPtr Window;
      public uint Id,Flags,Callback;
      public IntPtr Icon;
      [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string Tip;
      public uint State,StateMask;
      [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string Info;
      public uint Timeout;
      [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string Title;
      public uint InfoFlags;
      public Guid Guid;
      public IntPtr BalloonIcon;
    }
    [DllImport("shell32.dll",EntryPoint="Shell_NotifyIconW",ExactSpelling=true,CharSet=CharSet.Unicode)]
    static extern bool Notify(uint operation,ref Payload data);
    internal static Payload Build(IntPtr window,int id,string title,string message){
      if(message.Length>245)message=message.Substring(0,char.IsHighSurrogate(message[243])?243:244)+"…";
      return new Payload{Size=(uint)Marshal.SizeOf(typeof(Payload)),Window=window,Id=(uint)id,Flags=NIF_INFO,
        Tip="",Title=title,Info=message,Timeout=9000,InfoFlags=NIIF_NOSOUND|NIIF_INFO};
    }
    internal static bool Send(Forms.NotifyIcon tray,string title,string body){
      if(tray==null||!tray.Visible)return false;
      try{
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var type=typeof(Forms.NotifyIcon);
        var owner=type.GetField("window",flags);
        var id=type.GetField("id",flags);
        if(owner==null||id==null)return false;
        var native=owner.GetValue(tray) as Forms.NativeWindow;
        if(native==null||native.Handle==IntPtr.Zero)return false;
        var data=Build(native.Handle,(int)id.GetValue(tray),title,body);
        return Notify(NIM_MODIFY,ref data);
      }catch{return false;} // The caller uses a silent WPF card if the shell is unavailable.
    }
  }

  // A notification is tied to one scheduled occurrence, never to a mutable list position.
  internal sealed class ReminderTicket {
    internal readonly string Id,Time,Text;
    readonly string notified,created,updated,note;
    readonly bool legacy;
    internal string Title { get { return Logic.Title(Text,legacy); } }
    internal ReminderTicket(Todo task){
      Id=task.Id;Time=task.Reminder;Text=task.Text;legacy=task.Origin=="旧版";
      notified=task.Notified;created=task.Created;updated=task.Updated;note=task.Note;
    }
    internal bool Matches(Todo task){
      return task!=null&&Logic.Live(task)&&task.TimeState==""&&Id==task.Id&&created==task.Created&&Time!=""&&
        Time==task.Reminder&&notified==task.Notified&&string.CompareOrdinal(Time,notified)<=0;
    }
    internal bool Current(Todo task){
      return Matches(task)&&Text==task.Text&&updated==task.Updated&&note==task.Note;
    }
    internal bool Apply(Model model,DateTime now,bool snooze){
      var task=model.Tasks.FirstOrDefault(t=>t.Id==Id);
      if(!Current(task))return false;
      var stamp=Logic.Stamp(now);
      if(snooze){
        TimeJobs.Clear(task,"manual");task.Reminder=Logic.Stamp(now.AddMinutes(10));task.Notified="";
        Logic.Record(model,task,"推迟 10 分钟",stamp);
      }else Logic.Change(model,task,"完成",stamp);
      return true;
    }
  }

  public partial class Board {
    readonly List<ReminderTicket> reminderCards=new List<ReminderTicket>();
    readonly Dictionary<string,ReminderTicket> delivered=new Dictionary<string,ReminderTicket>(StringComparer.Ordinal);
    Window reminderHost,reminderSample;
    DispatcherTimer reminderWatch,sampleWatch;
    ScrollViewer reminderScroll;
    bool reminderBlocked,reminderBusy,reminderClosed;

    string ReminderSummary(){
      var channels=new List<string>();
      if(m.NotifyPopup)channels.Add("桌面卡片");
      if(m.NotifyTray)channels.Add("Windows 通知");
      return channels.Count==0?"桌面卡片":string.Join(" · ",channels);
    }

    void ReminderSettings(Window owner){
      var page=V();var w=Dialog("提醒方式",442,page,owner);
      ReminderOptions(w,page);
      Display(w);
    }

    void ReminderOptions(Window w,StackPanel page){
      var enabled=new[]{m.NotifyPopup,m.NotifyTray};
      if(!enabled.Any(x=>x))enabled[0]=true;
      var saved=ActionKey("保存",delegate{
        if(!enabled.Any(x=>x))return;
        if((enabled[0]!=m.NotifyPopup||enabled[1]!=m.NotifyTray)&&
          !Commit(delegate{m.NotifyPopup=enabled[0];m.NotifyTray=enabled[1];}))return;
        if(preview!=null){preview.NotifyPopup=m.NotifyPopup;preview.NotifyTray=m.NotifyTray;}
        w.Close();
      });
      var help=Txt("",12.5,muted);help.LineHeight=19;help.MinHeight=38;help.Margin=M(0,15,0,16);
      Action<string> explain=text=>{
        help.Foreground=text==""?muted:danger;
        help.Text=text==""?"保持应用运行即可提醒。电脑休眠或应用退出时错过的提醒，会在恢复运行后补发。":text;
      };
      explain("");
      var names=new[]{"桌面卡片","Windows 通知"};
      var icons=new[]{"bell","message-square"};
      var details=new[]{"在屏幕右下方静默显示，可推迟 10 分钟或标为完成。","向系统发送静默通知，横幅受勿扰模式影响。"};
      for(int i=0;i<names.Length;i++){
        int index=i;
        Action<bool> reflect=null;
        var toggle=ToggleRow(names[i],enabled[i],value=>{
          enabled[index]=value;
          if(!enabled.Any(x=>x)){
            enabled[index]=true;reflect(true);explain("至少保留一种提醒方式。");Arrive(help,3,170);
          }else explain("");
        },out reflect);
        var icon=Glyph(icons[i],17,muted);icon.Margin=M(0,0,11);icon.VerticalAlignment=VerticalAlignment.Center;
        var row=Bar(Dock(icon,W.Controls.Dock.Left),toggle);
        var hint=Txt(details[i],12.5,muted);hint.LineHeight=19;hint.Margin=M(28,0,3,12);
        if(i!=0){var split=Line(28);split.Margin=M(28,0,0,6);page.Children.Add(split);}
        page.Children.Add(V(row,hint));
      }
      var play=Glyph("play",14,accent);play.Margin=M(0,0,7);
      var tryNow=Btn(H(play,Txt("立即测试",13,accent,true)),delegate{
        explain("");CloseReminderSample();
        bool ok=testing||!enabled[1]||QuietBalloon.Send(tray,"提醒测试","这是一条示例提醒。");
        if(enabled[0]||!ok)ShowReminderSample(enabled[1]&&ok);
        if(!ok)explain("系统通知暂不可用，已改用桌面卡片。");
        else{help.Foreground=green;help.Text="已测试所选方式，不会添加待办。";Arrive(help,3,165);}
      },"测试已选择的提醒方式",soft,hover,11,35);
      var cancel=Link("取消",w.Close);cancel.Margin=M(0,0,6);
      var footer=Bar(Dock(saved,W.Controls.Dock.Right),Dock(cancel,W.Controls.Dock.Right),H(tryNow));
      page.Children.Add(Line());page.Children.Add(help);page.Children.Add(footer);
      w.Closed+=delegate{CloseReminderSample();};
    }

    void ShowReminders(List<Todo> due){
      if(reminderClosed||due==null||due.Count==0)return;
      var additions=new List<ReminderTicket>();
      var current=m.Tasks.ToDictionary(t=>t.Id,StringComparer.Ordinal);
      foreach(var item in due.OrderBy(t=>t.Reminder,StringComparer.Ordinal)){
        Todo task;ReminderTicket prior;
        if(!current.TryGetValue(item.Id,out task)||!new ReminderTicket(item).Matches(task))continue;
        if(delivered.TryGetValue(task.Id,out prior)&&prior.Matches(task))continue;
        var ticket=new ReminderTicket(task);delivered[task.Id]=ticket;additions.Add(ticket);
      }
      if(additions.Count==0)return;
      bool ok=m.NotifyTray&&(testing||QuietBalloon.Send(tray,additions.Count==1?"待办提醒":additions.Count+" 项待办到时间了",
        string.Join("\n",additions.Take(4).Select(t=>t.Title))+(additions.Count>4?"\n另有 "+(additions.Count-4)+" 项，点击查看。":"")));
      if(!m.NotifyPopup&&ok)return;
      CloseReminderSample();
      reminderCards.AddRange(additions);
      SyncReminders(true);
    }

    bool ReminderLocked(){return panel!=null||dragRow!=null;}

    // Poll only while a card is open. An edit or rollback can replace the model.
    void SyncReminders(bool redraw){
      if(reminderClosed||reminderBusy)return;
      var current=m.Tasks.ToDictionary(t=>t.Id,StringComparer.Ordinal);
      for(int i=reminderCards.Count-1;i>=0;i--){
        var ticket=reminderCards[i];Todo task;
        if(!current.TryGetValue(ticket.Id,out task)||!ticket.Matches(task)){
          reminderCards.RemoveAt(i);redraw=true;
        }else if(!ticket.Current(task)){
          reminderCards[i]=new ReminderTicket(task);redraw=true;
        }
      }
      if(reminderCards.Count==0){
        if(reminderWatch!=null)reminderWatch.Stop();
        if(reminderHost!=null)reminderHost.Close();
        return;
      }
      bool blocked=ReminderLocked();
      if(!redraw&&blocked==reminderBlocked)return;
      reminderBlocked=blocked;
      if(testing)return;
      bool first=reminderHost==null;
      double offset=reminderScroll==null?0:reminderScroll.VerticalOffset;
      if(first){
        reminderHost=ReminderShell("待办提醒",m.NotifyTray);
        reminderHost.Closed+=delegate{
          reminderHost=null;reminderScroll=null;reminderCards.Clear();
          if(reminderWatch!=null)reminderWatch.Stop();
        };
      }
      var content=ReminderBody(reminderCards,false,blocked);
      reminderHost.Content=content;
      if(first){
        reminderHost.Show();Arrive(content,8,200);
        if(reminderWatch==null){
          reminderWatch=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(750)};
          reminderWatch.Tick+=delegate{SyncReminders(false);};
        }
        reminderWatch.Start();
      }else reminderScroll.ScrollToVerticalOffset(offset);
    }

    void Respond(ReminderTicket ticket,int action){
      if(reminderClosed||reminderBusy||!reminderCards.Contains(ticket))return;
      if(action==0){reminderCards.Remove(ticket);SyncReminders(true);return;}
      if(ReminderLocked()){SyncReminders(true);return;}
      bool applied=false;
      reminderBusy=true;
      try{
        if(ticket.Current(m.Tasks.FirstOrDefault(t=>t.Id==ticket.Id))&&
          Commit(delegate{applied=ticket.Apply(m,DateTime.Now,action==1);})&&applied){
          recent=action==2?ticket.Id:"";
          if(!testing)Refresh();
        }
      }finally{reminderBusy=false;SyncReminders(true);}
    }

    Window ReminderShell(string title,bool withSystem=false){
      var area=WorkArea();
      var w=new Window{Title=title,ShowActivated=false,Topmost=true,ShowInTaskbar=false,
        Width=Math.Min(394,area.Width-8),SizeToContent=SizeToContent.Height,
        WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,
        Background=Brushes.Transparent,UseLayoutRounding=true,FontFamily=FontFamily,
        WindowStartupLocation=WindowStartupLocation.Manual};
      TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
      w.Left=area.Right-w.Width-9;w.Top=area.Bottom-195;
      w.SizeChanged+=delegate{
        double bottom=area.Bottom-w.ActualHeight-8;
        if(withSystem&&bottom>area.Top+163)bottom-=155;
        w.Left=area.Right-w.Width-9;
        foreach(var avoid in new[]{reminderHost,panel}){
          if(avoid==null||avoid==w||!avoid.IsVisible)continue;
          if(avoid.Left+avoid.ActualWidth>w.Left&&avoid.Left<w.Left+w.Width&&avoid.Top<bottom+w.ActualHeight&&avoid.Top+avoid.ActualHeight>bottom){
            if(avoid.Left-w.Width>=area.Left)w.Left=avoid.Left-w.Width;
            else if(avoid.Top-w.ActualHeight>area.Top)bottom=avoid.Top-w.ActualHeight;
          }
        }
        w.Top=Math.Max(area.Top,bottom);
      };
      w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;w.Close();}};
      return w;
    }

    Border ReminderBody(List<ReminderTicket> tickets,bool sample,bool blocked){
      var bell=Glyph("bell",17,accent);bell.Margin=M(0,0,8);
      var head=H(bell,Txt(sample?"提醒预览":"待办提醒",14,ink,true));
      var label=Txt(tickets.Count==1?Logic.ReminderLabel(tickets[0].Time):tickets.Count+" 项",12.5,muted);
      var top=Bar(Dock(label,W.Controls.Dock.Right),head);top.Margin=M(0,0,0,11);
      var rows=V();int i=0;
      foreach(var ticket in tickets){
        if(i++>0){var separator=Line();separator.Margin=M(0,14,0,12);rows.Children.Add(separator);}
        if(tickets.Count>1){
          var clock=Txt(Logic.ReminderLabel(ticket.Time),12,muted);
          clock.Margin=M(0,0,0,4);rows.Children.Add(clock);
        }
        var text=Txt(ticket.Title,15.5,ink,true);text.LineHeight=23;
        rows.Children.Add(text);
        Action<int> respond=k=>{if(sample)CloseReminderSample();else Respond(ticket,k);};
        var later=Btn(Txt("10 分钟后",13,accent,true),delegate{respond(1);},"10 分钟后再提醒",soft,hover,11,33);
        var done=Btn(Txt("标为完成",13,ink),delegate{respond(2);},"标为完成",hover,soft,11,33);
        done.Margin=M(7,0,0);
        later.IsEnabled=done.IsEnabled=!blocked;
        var ack=Link("知道了",delegate{respond(0);},muted);Hint(ack,"关闭这条提醒，待办仍保留");
        // The next row can occupy the same pixels immediately after the first click.
        foreach(var button in new[]{later,done,ack})
          button.PreviewMouseLeftButtonDown+=(s,e)=>{if(e.ClickCount>1)e.Handled=true;};
        var buttons=Bar(Dock(ack,W.Controls.Dock.Right),H(later,done));buttons.Margin=M(0,12);
        rows.Children.Add(buttons);
      }
      var scroll=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(110,WorkArea().Height*.55-86)};
      NBScrollStyle(scroll);
      if(!sample)reminderScroll=scroll;
      var root=V(top,scroll);
      if(blocked){
        var hint=Txt("关闭当前对话框后可推迟或完成。",12,muted);
        hint.Margin=M(0,10);root.Children.Add(hint);
      }
      root.Margin=M(19,16,18,16);
      var frame=Frame(root);frame.CornerRadius=new CornerRadius(12);frame.Background=card;
      return frame;
    }

    void ShowReminderSample(bool withSystem){
      if(testing||reminderClosed)return;
      var ticket=new ReminderTicket(new Todo{Text="整理本周的工作计划",Reminder=Logic.Now()});
      var w=ReminderShell("提醒预览",withSystem);reminderSample=w;
      var content=ReminderBody(new List<ReminderTicket>{ticket},true,false);
      w.Content=content;
      w.Closed+=delegate{if(reminderSample==w){reminderSample=null;if(sampleWatch!=null)sampleWatch.Stop();}};
      if(sampleWatch==null){
        sampleWatch=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
        sampleWatch.Tick+=delegate{CloseReminderSample();};
      }
      w.Show();Arrive(content,8,200);sampleWatch.Start();
    }

    void CloseReminderSample(){
      if(sampleWatch!=null)sampleWatch.Stop();
      if(reminderSample!=null)reminderSample.Close();
    }
    void CloseReminders(){
      reminderClosed=true;CloseReminderSample();
      if(reminderWatch!=null)reminderWatch.Stop();
      if(reminderHost!=null)reminderHost.Close();
      reminderCards.Clear();delivered.Clear();
    }
  }
}
