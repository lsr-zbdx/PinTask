using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Reflection;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("轻记待办")]
[assembly:AssemblyProduct("轻记待办")]
[assembly:AssemblyVersion("3.5.0.0")]
namespace PinTask {
  public class App : Application {
    public const string NameCN="轻记待办";
    public static readonly string Exe=Assembly.GetExecutingAssembly().Location;
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PinTask");
    static Mutex unique;
    static EventWaitHandle wake;
    static RegisteredWaitHandle listener;
    [STAThread] public static void Main(string[] args){
      try {
        if(args.Length==1&&args[0]=="--licenses"){ShowLicenses();return;}
        bool first;
        unique=new Mutex(true,@"Local\PinTask_Standard_Desktop_1",out first);
        wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\PinTask_Show_Desktop_1");
        if(!first){wake.Set();return;}
        var app=new App{ShutdownMode=ShutdownMode.OnMainWindowClose};
        var store=new Store(Home);var model=store.Load();
        var host=new Board(store,model);
        app.MainWindow=host;
        listener=ThreadPool.RegisterWaitForSingleObject(wake,delegate(object o,bool timed){host.Dispatcher.BeginInvoke(new Action(host.Reveal));},null,-1,false);
        app.DispatcherUnhandledException+=(o,e)=>{e.Handled=true;MessageBox.Show("操作未完成，请检查后重试。\n"+e.Exception.Message,NameCN,MessageBoxButton.OK,MessageBoxImage.Warning);};
        host.Loaded+=delegate{if(!string.IsNullOrEmpty(store.Warning))MessageBox.Show(host,store.Warning,NameCN);};
        app.Run(host);
        listener.Unregister(null);wake.Dispose();unique.ReleaseMutex();
      } catch(Exception ex){MessageBox.Show("无法打开轻记待办。\n"+ex.Message+"\n\n本机文件夹："+Home,NameCN,MessageBoxButton.OK,MessageBoxImage.Error);}
    }
    // The standalone download has no accompanying files. Keep notices readable offline.
    static void ShowLicenses(){
      var assembly=Assembly.GetExecutingAssembly();
      var sections=new List<string>();
      foreach(var name in new[]{"LICENSE","Lucide-LICENSE.txt","Feather-LICENSE.txt"}){
        using(var text=new StreamReader(assembly.GetManifestResourceStream(name)))
          sections.Add(text.ReadToEnd().TrimEnd());
      }
      var content=new System.Windows.Controls.TextBox{
        IsReadOnly=true,Text=string.Join("\n\n",sections),TextWrapping=TextWrapping.Wrap,
        VerticalScrollBarVisibility=System.Windows.Controls.ScrollBarVisibility.Auto,
        FontSize=15,Padding=new Thickness(24),BorderThickness=new Thickness(0)
      };
      new Window{Title=NameCN+" · 使用许可",Content=content,Width=720,Height=560,
        MaxHeight=SystemParameters.WorkArea.Height,MaxWidth=SystemParameters.WorkArea.Width,
        WindowStartupLocation=WindowStartupLocation.CenterScreen}.ShowDialog();
    }
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool AutoStart(){
      using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key!=null&&string.Equals((key.GetValue("PinTask") as string??"").Trim('"'),Exe,StringComparison.OrdinalIgnoreCase);
    }
    public static void AutoStart(bool on){
      using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
        if(on)key.SetValue("PinTask","\""+Exe+"\"");
        else if(AutoStart())key.DeleteValue("PinTask",false);
      }
    }
  }
  public static class Logic {
    public const string Format="yyyy-MM-dd HH:mm:ss";
    public static string Stamp(DateTime t){return t.ToString(Format,CultureInfo.InvariantCulture);}
    public static string Now(){return Stamp(DateTime.Now);}
    public static bool CanEdit(Todo t){return t!=null&&t.Deleted==""&&t.Archived=="";}
    public static bool Live(Todo t){return CanEdit(t)&&t.Done=="";}
    public static bool Completed(Todo t){return CanEdit(t)&&t.Done!="";}
    public static string Status(Todo t){return t.Deleted!=""?"已删除":t.Archived!=""?"旧版存档":t.Done!=""?"已完成":"待办";}
    public static string Last(Todo t){return t.Deleted!=""?t.Deleted:t.Archived!=""?t.Archived:t.Done!=""?t.Done:t.Updated;}
    public static bool Contains(string s,string term){return (s??"").IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0;}
    public static bool Match(string text,string note,string day,string term){return Contains(text,term)||Contains(note,term)||Contains(day,term);}
    public static string ShortTime(string stamp){return stamp.Length>=16?stamp.Substring(0,16):stamp;}
    public static string ReminderLabel(string stamp) {
      if(stamp.Length<16)return "";
      var d=stamp.Substring(0,10);var today=DateTime.Today;
      var day=d==Stamp(today).Substring(0,10)?"今天":d==Stamp(today.AddDays(1)).Substring(0,10)?"明天":stamp.Substring(5,5).Replace("-","/");
      return day+" "+stamp.Substring(11,5);
    }
    public static void Record(Model m,Todo t,string action,string now){
      t.Updated=now;
      m.Events.Add(new Entry{Id=t.Id,Time=now,Action=action,Text=t.Text,Note=t.Note,OriginalChars=t.OriginalChars,Reminder=t.Reminder});
    }
    static readonly Regex prefixPattern=new Regex(@"^\s*(?<mark>(?:第[零〇一二三四五六七八九十百\d]+[项条个]|[（(【\[]\s*[\d零〇一二三四五六七八九十百]+\s*[)）】\]]|[①-⑳]|#[0-9]+(?:[.、．:：)]|(?=\s))|[0-9]{1,6}(?:[、)）。]|[.．:：](?!\d)|(?=\s)|[-](?=\s))|[一二三四五六七八九十百]+[.、．:：)）]))\s*(?=\S)",RegexOptions.Compiled);
    static readonly Regex legacyPrefix=new Regex(@"^\s*(?<mark>[0-9]{1,3}[.])(?=\d{1,3}[BbKkMmGg](?![A-Za-z]))",RegexOptions.Compiled);
    internal static string WrittenNumber(string title,bool legacy=false){
      var match=prefixPattern.Match(title);if(!match.Success&&legacy)match=legacyPrefix.Match(title);
      return match.Success?match.Groups["mark"].Value:"";
    }
    internal static int Digit(string mark){
      var n=Regex.Match(mark,@"\d+");int v;
      if(n.Success&&int.TryParse(n.Value,out v))return v;
      if(mark.Length>0&&mark[0]>='①'&&mark[0]<='⑳')return 1+mark[0]-'①';
      var h=Regex.Match(mark,@"[一二三四五六七八九十]+").Value;
      const string digits="〇一二三四五六七八九十";
      if(h.Length==1)return digits.IndexOf(h[0]);
      int ten=h.IndexOf('十');
      if(ten>=0&&ten<=1&&h.Length-ten<=2)return (ten==0?1:digits.IndexOf(h[0]))*10+(ten==h.Length-1?0:digits.IndexOf(h[ten+1]));
      return -1;
    }
    public static string Title(string raw,bool legacy=false){
      string mark=WrittenNumber(raw,legacy);
      return mark==""?raw:raw.TrimStart().Substring(mark.Length).TrimStart();
    }
    public static int Position(string text){
      var mark=WrittenNumber(text);
      return mark==""?-1:Digit(mark);
    }
    public static Todo Put(Model m,Todo old,string text,string note,string reminder,string now,bool positionRequested=false,int? originalChars=null){
      if(string.IsNullOrWhiteSpace(text))throw new ArgumentException("请填写待办内容。");
      var t=old??new Todo{Id=Guid.NewGuid().ToString("N"),Created=now};
      int position=old==null||positionRequested||old.Text!=text.Trim()?Position(text):-1;
      if(old==null){m.Tasks.Add(t);KeepBottom(m);}
      if(t.Reminder!=reminder)t.Notified="";
      t.OriginalChars=originalChars??t.RetainedChars(note);
      t.Text=text.Trim();t.Note=note;t.Reminder=reminder;
      if(position>0&&Live(t))Move(m,t.Id,Math.Min(position,m.Tasks.Count(Live))-1);
      Record(m,t,old==null?"新建":"修改",now);return t;
    }
    public static void SetBottom(Model model,Todo task){
      if(task!=null&&!Live(task))throw new ArgumentException("只能置底未完成的待办。");
      model.BottomTaskId=task==null?"":task.Id;
      KeepBottom(model);
    }
    // Completion temporarily releases the last slot. Restoring an item can
    // reopen a slot past the lock, so normalize all open rows on restore too.
    static void KeepBottom(Model model){
      if(model.BottomTaskId=="")return;
      var active=model.Tasks.Where(Live).ToList();
      int index=active.FindIndex(t=>t.Id==model.BottomTaskId);
      if(index>=0)MoveLive(model,active,index,active.Count-1);
    }
    public static void Move(Model model, string id, int target){
      if(id==model.BottomTaskId)return;
      var active=model.Tasks.Where(Live).ToList();
      if(target<0||target>=active.Count)return;
      if(active[active.Count-1].Id==model.BottomTaskId)target=Math.Min(target,active.Count-2);
      MoveLive(model,active,active.FindIndex(t=>t.Id==id),target);
    }
    static void MoveLive(Model model,List<Todo> active,int index,int target){
      if(index<0||index==target)return;
      var item=active[index];
      active.RemoveAt(index);active.Insert(target,item);
      int k=0;
      for(int i=0;i<model.Tasks.Count;i++)if(Live(model.Tasks[i])) model.Tasks[i]=active[k++];
    }
    public static void Change(Model m,Todo t,string action,string now){
      switch(action) {
        case "完成":t.Done=now;break;
        case "删除":t.Deleted=now;break;
        case "恢复":t.Deleted=t.Archived=t.Done="";KeepBottom(m);break;
        default:throw new ArgumentException("未知的状态变更");
      }
      TimeJobs.Clear(t);
      Record(m,t,action,now);
    }
    public static IEnumerable<Todo> Due(Model m,string now){
      return m.Tasks.Where(t=>Live(t)&&t.TimeState==""&&t.Reminder!=""&&t.Notified==""&&string.CompareOrdinal(t.Reminder,now)<=0);
    }
    public static Model Copy(Model m){
      var j=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
      return j.Deserialize<Model>(j.Serialize(m));
    }
  }
  public partial class Board:Window {
    readonly Store store;
    Model m;
    Forms.NotifyIcon tray;
    DispatcherTimer timer;
    bool testing;
    bool realExit=false;
    string today=DateTime.Today.ToString("yyyy-MM-dd");
    Window panel;
    string recent="";
    public Board(Store storage,Model data,bool test=false){
      m=data;store=storage;testing=test;InitRecognition();
      Title=App.NameCN;
      WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
      ShowInTaskbar=false;AllowsTransparency=true;Background=System.Windows.Media.Brushes.Transparent;
      WindowStartupLocation=WindowStartupLocation.Manual;
      SizeToContent=SizeToContent.Height;UseLayoutRounding=true;
      RenderOptions();
      SetupBoardTools();
      SetupBoardMove();
      SetupBoardResize();
      Loaded+=delegate{
        Fit(false);
        if(!testing){InitTray();StartOverlay();timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};timer.Tick+=delegate{CheckClock();};timer.Start();
          Dispatcher.BeginInvoke(new Action(CheckClock),DispatcherPriority.ApplicationIdle);}
      };
      Closing+=(o,e)=>{if(!realExit&&!testing){e.Cancel=true;if(panel==null)Hide();else RestoreWindow(panel);}};
      Closed+=delegate{StopBoardTools();StopOverlay();CloseReminders();if(timer!=null)timer.Stop();if(tray!=null){tray.Visible=false;tray.Dispose();}};
      PreviewKeyDown+=(o,e)=>{
        if(panel==null||!panel.IsVisible)return;
        e.Handled=true;
        if(e.Key==System.Windows.Input.Key.Escape)panel.Close();else RestoreWindow(panel);
      };
      PreviewMouseDown+=(o,e)=>{if(panel!=null&&panel.IsVisible){e.Handled=true;RestoreWindow(panel);}};
      KeyDown+=(o,e)=>{
        if(panel!=null){e.Handled=true;RestoreWindow(panel);return;}
        var k=System.Windows.Input.Keyboard.Modifiers;
        if(dragRow!=null){if(e.Key==System.Windows.Input.Key.Escape)EndReorder(false);e.Handled=true;return;}if(k==System.Windows.Input.ModifierKeys.Control){
          if(e.Key==System.Windows.Input.Key.OemComma){e.Handled=true;Settings();}
          if(e.Key==System.Windows.Input.Key.N){e.Handled=true;Edit(null);}
          if(e.Key==System.Windows.Input.Key.B){e.Handled=true;Notebook();}
          if(e.Key==System.Windows.Input.Key.H){e.Handled=true;History();}
          if(e.Key==System.Windows.Input.Key.Z&&recent!=""){e.Handled=true;Undo();}
        }
      };
      Draw();
    }
    bool Commit(Action change){
      var snapshot=Logic.Copy(m);
      try{
        change();TimeJobs.Sync(m);store.Save(m);
      }
      catch(Exception e){m=snapshot;Dispatcher.BeginInvoke(new Action(Refresh));MessageBox.Show(panel??this,"没有保存更改。原数据已保留。\n"+e.Message,"保存失败",MessageBoxButton.OK,MessageBoxImage.Warning);return false;}
      if(timeRequest!=null&&!m.Tasks.Any(t=>t.TimeJob==runningTimeId)){
        try{timeRequest.Cancel();}catch(AggregateException){}
      }
      if(m.Tasks.Any(t=>t.TimeJob!=""&&t.TimeNext!=""))KickTimeQueue();
      return true;
    }
    void InitTray(){
      tray=new Forms.NotifyIcon{Text=App.NameCN,Icon=System.Drawing.Icon.ExtractAssociatedIcon(App.Exe)};
      var menu=new Forms.ContextMenuStrip();
      Action<string,Action> add=(caption,act)=>{menu.Items.Add(caption,null,delegate{Dispatcher.BeginInvoke(act);});};
      add("显示待办",Reveal);add("新增待办",delegate{if(panel==null){Reveal();Edit(null);}else Reveal();});
      add("打开笔记",delegate{if(panel==null){Reveal();Notebook();}else Reveal();});
      add("历史记录",delegate{if(panel==null){Reveal();History();}else Reveal();});
      add("设置",delegate{if(panel==null){Reveal();Settings();}else Reveal();});
      var through=new Forms.ToolStripMenuItem("鼠标穿透");
      menu.Opening+=delegate{through.Checked=m.PassClicks;through.Enabled=panel==null;through.Text=m.PassClicks?"恢复点击":"鼠标穿透";};
      through.Click+=delegate{Dispatcher.BeginInvoke(new Action(TogglePass));};
      menu.Items.Add(through);
      menu.Items.Add(new Forms.ToolStripSeparator());add("退出",Quit);
      tray.ContextMenuStrip=menu;
      tray.MouseClick+=(sender,e)=>{if(e.Button==Forms.MouseButtons.Left)Reveal();};
      tray.BalloonTipClicked+=delegate{Reveal();};
      tray.Visible=true;
    }
    void Quit(){if(panel!=null){RestoreWindow(panel);return;}realExit=true;Close();}
    void RestoreWindow(Window window){
      if(window.WindowState==WindowState.Minimized)
        window.WindowState=NB!=null&&NB.Win==window?NB.BeforeMinimize:WindowState.Normal;
      window.Activate();
    }
    public void Reveal(){if(!IsVisible)Show();if(m.PassClicks&&panel==null)SetPass(false);if(panel!=null){RestoreWindow(panel);return;}WindowState=WindowState.Normal;Activate();Fit(true);}
    void CheckClock(){
      if(!testing&&m.Tasks.Any(t=>t.TimeJob!=""))PumpTime();
      string now=Logic.Now(),day=now.Substring(0,10);
      bool redraw=day!=today;today=day;
      var due=Logic.Due(m,now).ToList();
      if(due.Count>0&&tray!=null){
        if(Commit(delegate{foreach(var t in due)t.Notified=now;})){
          ShowReminders(due);redraw=true;
        }
      }
      if(redraw||timeViewDeferred)RefreshTimeBoard();
    }
    void SetStatus(Todo t,string action){
      t=m.Tasks.Single(r=>r.Id==t.Id);if(Commit(delegate{Logic.Change(m,t,action,Logic.Now());})){
        recent=action=="恢复"?"":t.Id;Refresh();
        if(recent!="")Notice(action=="完成"?"已完成，已收进历史":"已移入已删除",Undo);
      } else Refresh();
    }
    void Undo(){
      var t=m.Tasks.FirstOrDefault(i=>i.Id==recent&&!Logic.Live(i));
      if(t!=null)SetStatus(t,"恢复");recent="";
    }
    void ToggleBottom(Todo task){
      if(NB!=null&&!NBSave(true))return;
      var live=m.Tasks.FirstOrDefault(t=>t.Id==task.Id&&Logic.Live(t));
      if(live==null)return;
      bool release=m.BottomTaskId==live.Id;
      if(!Commit(delegate{Logic.SetBottom(m,release?null:live);}))return;
      Refresh();RevealTask(live.Id);
      if(NB!=null)NBUpdateIndex(true);
    }
    void RevealTask(string id){
      string number;int position;
      if(!shownNumbers.TryGetValue(id,out number)||!int.TryParse(number,out position))return;
      list.UpdateLayout();taskRows[position-1].BringIntoView();
    }
    void MoveTask(Todo t,int dir){
      var active=m.Tasks.Where(Logic.Live).ToList();
      int from=active.IndexOf(t),to=dir==0?0:from+dir;
      if(from==to||from<0||t.Id==m.BottomTaskId||to<0||to>=MovableCount)return;

      Commit(delegate{Logic.Move(m,t.Id,to);});
      Refresh();
    }
  }
}
