using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;

namespace PinTask {
  public partial class Board {
    // All draft controls belong to a single modal session and share the live, atomic Store.
    sealed class NBSession {
      public Window Win;
      public WindowState BeforeMinimize=WindowState.Normal;
      public Grid Root,Editor;
      public Border Nav,Index;
      public StackPanel Groups,Rows,Actions,Tools,Preview,Formats;
      public Button FormatToggle,Save,EmptyAction;
      public bool FormatPinned,FormatSuppressed;
      public TextBlock CategoryCount,BodyPrompt,TitlePrompt,EmptyTitle,EmptyLabel;
      public ScrollViewer Cards,Reader;
      public TextBox Search,Title,Body;
      public TextBlock Category,Meta,SaveState,Count;
      public Button Clear,Maximize;
      public FrameworkElement DividerA,DividerB,Blank;
      public DispatcherTimer SaveTimer,SearchTimer;
      public string Id="",Filter="",OriginalTitle="",OriginalNote="";
      public bool Changing,Dirty,Draft,FocusMode,ReadOnlyMode,Compact,Closed,IME,RailAdjusted,ListAdjusted;
      public int NavChoice;
      public double RailWidth=196,ListWidth=264;
      public List<Todo> Shown=new List<Todo>();
    }
    NBSession NB;
    static readonly Regex NBTagPattern=new Regex(@"(?<![\p{L}\p{N}_#])#([\p{L}\p{N}][\p{L}\p{M}\p{N}_-]{0,47})(?![\p{L}\p{M}\p{N}_-])",RegexOptions.Compiled);
    static IEnumerable<string> NBTags(Todo task){
      return NBTagPattern.Matches(task.Text+"\n"+task.Note).Cast<Match>()
        .Select(x=>x.Groups[1].Value).Distinct(StringComparer.OrdinalIgnoreCase);
    }
    static bool NBIn(Todo t,string filter){
      if(filter=="trash")return t.Deleted!="";
      if(t.Deleted!="")return false;
      if(filter=="star")return t.Starred;
      if(filter=="todo")return Logic.Live(t);
      if(filter=="done")return Logic.Completed(t);
      if(filter=="archive")return t.Archived!="";
      if(filter.StartsWith("#"))return NBTags(t).Contains(filter.Substring(1),StringComparer.OrdinalIgnoreCase);
      return true;
    }
    static string NBName(string filter){
      switch(filter){
        case "star":return "收藏";
        case "todo":return "未完成";
        case "done":return "已完成";
        case "trash":return "已删除";
        case "archive":return "旧版存档";
        case "":return "全部笔记";
        default:return filter;
      }
    }
    static string NBStamp(Todo t){return t.Updated!=""?t.Updated:t.Created;}
    static string NBTime(Todo t,bool full=false){
      var stamp=NBStamp(t);DateTime d;
      if(!DateTime.TryParseExact(stamp,new[]{"yyyy-MM-dd",Logic.Format},CultureInfo.InvariantCulture,DateTimeStyles.None,out d))
        return full?"旧版笔记":"";
      string pattern=full?"yyyy年M月d日"+(stamp.Length>10?"  HH:mm":""):
        d.Date==DateTime.Today&&stamp.Length>10?"HH:mm":d.Year==DateTime.Today.Year?"M月d日":"yyyy/M/d";
      return d.ToString(pattern,CultureInfo.InvariantCulture);
    }
    Todo NBCurrent(){return NB.Id==""?null:m.Tasks.FirstOrDefault(t=>t.Id==NB.Id);}
    void Notebook(){
      if(NB!=null){RestoreWindow(NB.Win);return;}
      try{var win=NBWindow(WorkArea());Display(win);}
      finally{if(NB!=null){NB.SaveTimer.Stop();NB.SearchTimer.Stop();NB=null;}}
    }
    Window NBWindow(Rect area){
      var p=NB=new NBSession();
      var w=p.Win=new Window{
        Title="笔记 · "+App.NameCN,ShowInTaskbar=false,WindowStyle=WindowStyle.None,
        ResizeMode=ResizeMode.CanResize,WindowStartupLocation=WindowStartupLocation.Manual,
        Width=Math.Min(1200,area.Width-36),Height=Math.Min(760,area.Height-38),
        MinWidth=Math.Min(746,area.Width-36),MinHeight=Math.Min(460,area.Height-38),
        Topmost=Look.Pinned,FontFamily=FontFamily,FontSize=14,UseLayoutRounding=true,
        Background=card,SnapsToDevicePixels=true
      };
      if(!testing)w.Owner=this;
      WindowChrome.SetWindowChrome(w,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),
        CornerRadius=new CornerRadius(0),GlassFrameThickness=new Thickness(0),UseAeroCaptionButtons=false});
      TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
      w.Left=area.Left+(area.Width-w.Width)*.5;w.Top=area.Top+(area.Height-w.Height)*.5;
      p.SaveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1500)};
      p.SearchTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(130)};
      p.SaveTimer.Tick+=delegate{
        if(p.IME||p.Closed)return;
        p.SaveTimer.Stop();NBSave(false);
      };
      p.SearchTimer.Tick+=delegate{p.SearchTimer.Stop();if(!p.Closed&&NBSave(true))NBBrowse(false);};
      NBLayout();NBBrowse(true);
      w.PreviewKeyDown+=NBKeys;
      w.SizeChanged+=delegate{if(!p.Closed)NBSize();};
      w.StateChanged+=delegate{
        if(w.WindowState!=WindowState.Minimized)p.BeforeMinimize=w.WindowState;
        if(p.Maximize!=null)p.Maximize.Content=Glyph(w.WindowState==WindowState.Maximized?"copy":"square",14,muted);
      };
      w.Closing+=(s,e)=>{
        if(!NBSave(true)&&!Confirm(w,"放弃未保存的修改？","这篇笔记还有内容没能保存。取消可返回继续编辑。","放弃并关闭")){
          e.Cancel=true;return;
        }
        p.Closed=true;p.SaveTimer.Stop();p.SearchTimer.Stop();
      };
      w.Loaded+=delegate{NBSize();Arrive(p.Root,5,190);};
      return w;
    }
    void NBKeys(object sender,KeyEventArgs e){
      var p=NB;var ctrl=Keyboard.Modifiers==ModifierKeys.Control;
      if(e.Key==Key.ImeProcessed||p.IME)return;
      if(e.Key==Key.Escape){
        if(p.ReadOnlyMode)NBPreview();
        else if(p.FocusMode)NBFocus();
        else if(p.Search.Text!="")p.Search.Clear();
        else p.Win.Close();
      }else if(e.Key==Key.F11)NBFocus();
      else if(ctrl){
        switch(e.Key){
          case Key.N:NBNew();break;
          case Key.S:NBSave(true);break;
          case Key.W:p.Win.Close();break;
          case Key.F:if(p.FocusMode)NBFocus();p.Search.Focus();p.Search.SelectAll();break;
          case Key.D:NBStar();break;
          case Key.P:NBPreview();break;
          case Key.B:NBFormat("**");break;
          case Key.I:NBFormat("*");break;
          case Key.Enter:NBChange(false);break;
          case Key.Up:case Key.Down:
            int i=p.Shown.FindIndex(t=>t.Id==p.Id)+(e.Key==Key.Down?1:-1);
            if(i>=0&&i<p.Shown.Count)NBPick(p.Shown[i].Id);break;
          default:return;
        }
      }else if(e.Key==Key.Enter&&p.Title.IsKeyboardFocusWithin&&Keyboard.Modifiers==0){
        p.Body.Focus();
      }else if(e.Key==Key.Enter&&p.Search.IsKeyboardFocusWithin){
        p.SearchTimer.Stop();if(NBSave(true)){NBBrowse(false);p.Body.Focus();}
      }else return;
      e.Handled=true;
    }
    void NBEdited(){
      var p=NB;if(p.Changing||p.Title.IsReadOnly)return;
      p.Dirty=p.Title.Text!=p.OriginalTitle||p.Body.Text!=p.OriginalNote;
      p.SaveTimer.Stop();
      if(p.Dirty)p.SaveTimer.Start();
      NBMeta();
    }
    void NBMeta(){
      var t=NBCurrent();
      NB.SaveState.Text=NB.Dirty?"保存更改":t==null?"":Logic.Live(t)?"已保存":Logic.Status(t)+(NB.Body.IsReadOnly?" · 只读":"");
      NB.SaveState.Foreground=NB.Dirty?accent:Logic.Completed(t)?green:muted;
      NB.Meta.Text=t==null?"保存后同步到桌面待办":(t.Updated==""?"创建于 ":"更新于 ")+NBTime(t,true)+(t.Reminder==""?"":"    ·    提醒 "+Logic.ShortTime(t.Reminder));
      if(t!=null&&Logic.Live(t)&&TimeStatus(t)!="")NB.Meta.Text=BoardTime(t);
      NB.Meta.ToolTip=NB.Meta.Text+(t!=null&&t.TimeWhy!=""?"\n"+t.TimeWhy:"");
      int words=NB.Body.Text.Count(c=>!Char.IsWhiteSpace(c));
      NB.Count.Text=words==0?"":"·   "+words+" 字";
      NB.Count.Visibility=words==0?Visibility.Collapsed:Visibility.Visible;
      NB.Save.Visibility=NB.SaveState.Text==""?Visibility.Collapsed:Visibility.Visible;
      NB.BodyPrompt.Text=NB.Body.IsReadOnly?"无正文":NB.Draft?"从这里开始书写…":"补充正文，或写下 #标签";
    }
    // Navigation, closing and explicit saves all pass through this synchronous write barrier.
    bool NBSave(bool final){
      var p=NB;p.SaveTimer.Stop();
      if(!p.Dirty)return true;
      var t=NBCurrent();
      string title=p.Title.Text.Trim(),body=p.Body.Text;
      // Do not consume the position prefix or rewrite a composition while its title is being entered.
      if(!final&&p.Title.Text!=p.OriginalTitle&&(p.Title.IsKeyboardFocusWithin||
         Regex.IsMatch(title,@"^\s*(?:#?\d+[.．、:：)]?|[（(]\d*[）)]?)$")))return false;
      if(t==null&&title==""&&String.IsNullOrWhiteSpace(body)){p.Dirty=false;NBMeta();return true;}
      if(title==""){
        if(t!=null){
          p.SaveState.Text="请保留标题";
          if(final)p.Title.Focus();
          return false;
        }
        if(!final&&p.Title.IsKeyboardFocusWithin)return false;
        title="未命名笔记";
      }
      bool sameTitle=t!=null&&p.Title.Text==p.OriginalTitle;
      string source=sameTitle?t.Text:title;
      string note=t!=null&&body==p.OriginalNote?t.Note:body;
      Todo saved=null;
      if(!Commit(delegate{
        saved=Logic.Put(m,t,source,note,t==null?"":t.Reminder,Logic.Now(),!sameTitle);
        if(Logic.Live(saved))ScheduleTime(saved);
      })){p.SaveState.Text="未保存";return false;}
      p.Id=saved.Id;p.Draft=false;p.Dirty=false;
      string shown=ListTitle(saved);
      if(p.Title.Text!=shown){
        p.Changing=true;p.Title.Text=shown;p.Title.CaretIndex=shown.Length;p.Changing=false;
      }
      p.OriginalTitle=p.Title.Text;p.OriginalNote=body;
      bool reveal=t==null||(!sameTitle&&Logic.Live(saved)&&Logic.Position(source)>0);
      recent="";Refresh();NBMeta();NBButtons();NBUpdateIndex(reveal);
      return true;
    }
    void NBBind(Todo t,bool draft=false){
      var p=NB;p.Changing=true;p.SaveTimer.Stop();p.IME=false;
      p.FormatSuppressed=false;
      p.Id=t==null?"":t.Id;p.Draft=draft;p.Dirty=false;p.ReadOnlyMode=false;
      p.Title.Text=t==null?"":ListTitle(t);p.Body.Text=t==null?"":t.Note;
      p.OriginalTitle=p.Title.Text;p.OriginalNote=p.Body.Text;
      foreach(var field in new[]{p.Title,p.Body}){
        field.IsUndoEnabled=false;field.IsUndoEnabled=true;field.CaretIndex=0;field.ScrollToHome();
      }
      p.Title.IsReadOnly=p.Body.IsReadOnly=t!=null&&!Logic.CanEdit(t);
      ((FrameworkElement)p.Body.Parent).Visibility=Visibility.Visible;p.Reader.Visibility=Visibility.Collapsed;
      p.Editor.Visibility=t!=null||draft?Visibility.Visible:Visibility.Hidden;
      p.Blank.Visibility=t!=null||draft?Visibility.Collapsed:Visibility.Visible;
      if(p.Blank.Visibility==Visibility.Visible){
        bool search=p.Search.Text.Trim()!="";
        p.EmptyTitle.Text=search?"没有匹配的笔记":NBName(p.Filter)+"中还没有笔记";
        p.EmptyLabel.Text=search?"清除搜索":p.Filter=="trash"||p.Filter=="done"||p.Filter=="archive"?"查看全部笔记":"新建笔记";
        Hint(p.EmptyAction,p.EmptyLabel.Text);
      }
      p.Changing=false;NBMeta();NBButtons();
      Arrive(p.Editor,6,185);
    }
    void NBPick(string id){
      if(id==NB.Id||!NBSave(true))return;
      var t=m.Tasks.FirstOrDefault(x=>x.Id==id);if(t==null)return;
      NBBind(t);NBUpdateIndex(true);
    }
    void NBNew(){
      if(!NBSave(true))return;
      var p=NB;p.Changing=true;p.Search.Clear();p.SearchTimer.Stop();p.Changing=false;
      string tag=p.Filter.StartsWith("#")?p.Filter:"";
      p.Filter="";NBBind(null,true);NBUpdateIndex(false);p.Title.Focus();
      if(tag!=""){
        p.Changing=true;p.Body.Text=tag+" ";p.Body.CaretIndex=p.Body.Text.Length;
        p.OriginalNote=p.Body.Text;p.Changing=false;NBMeta();
      }
    }
    void NBRoute(string filter){
      if(!NBSave(true))return;
      var p=NB;p.SearchTimer.Stop();p.Changing=true;p.Search.Clear();p.Changing=false;
      if(p.NavChoice==1&&p.Win.ActualWidth>0&&p.Win.ActualWidth<852){p.NavChoice=0;NBSize();}
      p.Filter=filter;NBBrowse(true);
    }
    void NBBrowse(bool first){
      var p=NB;var data=NBItems();var selected=first?null:data.FirstOrDefault(x=>x.Id==p.Id);
      var t=selected??data.FirstOrDefault();
      if(t==null||p.Id!=t.Id||first)NBBind(t,t==null&&p.Filter==""&&p.Search.Text.Trim()=="");
      NBUpdateIndex(true,data);Arrive(p.Rows,4,170);
    }
    static string NBSection(Todo t){
      return Logic.Live(t)?"todo":Logic.Completed(t)?"done":"archive";
    }
    List<Todo> NBItems(){
      string term=NB.Search.Text.Trim();
      var matches=m.Tasks.Where(t=>NBIn(t,NB.Filter)&&(term==""||Logic.Match(t.Text,t.Note,NBStamp(t),term)));
      // m.Tasks already carries the desktop's submission order and manual moves.
      if(NB.Filter=="todo")return matches.ToList();
      if(NB.Filter!="")return matches.OrderByDescending(NBStamp,StringComparer.Ordinal).ToList();
      var groups=matches.ToLookup(NBSection);
      return groups["todo"]
        .Concat(groups["done"].OrderByDescending(NBStamp,StringComparer.Ordinal))
        .Concat(groups["archive"].OrderByDescending(NBStamp,StringComparer.Ordinal)).ToList();
    }
    void NBStar(){
      if(!NBSave(true))return;var t=NBCurrent();if(t==null||t.Deleted!="")return;
      if(!Commit(delegate{t.Starred=!t.Starred;}))return;
      if(NB.Filter=="star"&&!t.Starred)NBBrowse(true);
      else {NBButtons();NBUpdateIndex(false);}
    }
    void NBChange(bool trash){
      if(!NBSave(true))return;var t=NBCurrent();if(t==null)return;
      string action=trash?"删除":Logic.Live(t)?"完成":"恢复";
      if(trash&&t.Deleted!="")return;
      if(!Commit(delegate{
        var now=Logic.Now();
        if(action=="恢复"&&t.Reminder!=""&&String.CompareOrdinal(t.Reminder,now)<=0)t.Notified=now;
        Logic.Change(m,t,action,now);
      }))return;
      recent="";Refresh();
      if(NB.FocusMode)NBFocus();
      NBBrowse(true);
    }
  }
}
