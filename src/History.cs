using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using W=System.Windows;

namespace PinTask {
  // The creation date stays fixed when a task moves, is edited or is restored.
  internal static class HistoryIndex {
    internal static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    internal static readonly CultureInfo Zh=CultureInfo.GetCultureInfo("zh-CN");
    internal static string DateKey(DateTime d){return d.ToString("yyyy-MM-dd",Inv);}
    internal static string Day(string stamp){return stamp!=null&&stamp.Length>=10?stamp.Substring(0,10):"";}
    internal static DateTime Monday(DateTime day){return day.Date.AddDays(-(((int)day.DayOfWeek+6)%7));}
    internal static DateTime Start(DateTime day,int unit){
      return unit==1?Monday(day):unit==2?new DateTime(day.Year,day.Month,1):day.Date;
    }
    internal static DateTime End(DateTime day,int unit){
      var s=Start(day,unit);
      int span=unit==1?6:unit==2?DateTime.DaysInMonth(s.Year,s.Month)-1:0;
      return s.AddDays(Math.Min(span,(DateTime.MaxValue.Date-s).Days));
    }
    internal static DateTime Move(DateTime day,int unit,int step){
      try {return unit==2?day.AddMonths(step):day.AddDays(unit==1?step*7:step);}
      catch(ArgumentOutOfRangeException){return step<0?DateTime.MinValue.Date:DateTime.MaxValue.Date;}
    }
    internal static string Caption(DateTime day,int unit){
      var s=Start(day,unit);var e=End(day,unit);
      if(unit==2)return s.ToString("yyyy年M月",Inv);
      if(unit==0)return s.ToString("yyyy年M月d日  ddd",Zh);
      return s.ToString("yyyy年M月d日",Inv)+" – "+e.ToString(s.Year!=e.Year?"yyyy年M月d日":s.Month!=e.Month?"M月d日":"d日",Inv);
    }
    internal sealed class Row {
      internal string Stamp,Text,Note,Status,Reminder;
      internal Todo Task;
      internal int Order,Number,OriginalChars;
    }
    internal static List<Row> Query(Model m,int tab,int unit,DateTime anchor,bool allDates,string term){
      string first=DateKey(Start(anchor,unit)),last=DateKey(End(anchor,unit));
      Func<string,bool> within=stamp=>{
        string day=Day(stamp);
        return allDates||(String.CompareOrdinal(day,first)>=0&&String.CompareOrdinal(day,last)<=0);
      };
      var rows=new List<Row>();
      if(tab==4){
        // Entries are appended in operation order. Do not invent times for date-only legacy changes.
        foreach(var e in m.Events)
          if(within(e.Time)&&(term==""||Logic.Match(e.Text,e.Note,e.Time,term)||Logic.Contains(e.Action,term)||Logic.Contains(e.Reminder,term)))
            rows.Add(new Row{Stamp=e.Time,Text=e.Text,Note=e.Note,OriginalChars=e.OriginalChars,Reminder=e.Reminder,Status=e.Action});
        return rows;
      }
      var created=new Dictionary<string,int>(StringComparer.Ordinal);
      for(int i=0;i<m.Events.Count;i++){
        var e=m.Events[i];
        if(e.Action=="新建"&&!created.ContainsKey(e.Id))created.Add(e.Id,i);
      }
      var pending=new List<Row>();
      int position=0;
      foreach(var t in m.Tasks){
        bool live=Logic.Live(t),done=Logic.Completed(t);
        // Count before filtering so a day, month or search never renumbers the desktop.
        int number=live?++position:0;
        if((tab==1&&!live)||(tab==2&&!done)||(tab==3&&t.Deleted==""))continue;
        int order;
        if(!created.TryGetValue(t.Id,out order))order=Int32.MaxValue;
        string stamp=t.Created!=""?t.Created:order==Int32.MaxValue?"":m.Events[order].Time;
        string state=live?"未完成":Logic.Status(t);
        if(!within(stamp))continue;
        if(term!=""&&!Logic.Match(t.Text,t.Note,stamp,term)&&!Logic.Contains(t.Reminder,term)&&!Logic.Contains(state,term))continue;
        var row=new Row{Stamp=stamp,Text=t.Text,Note=t.Note,Reminder=t.Reminder,Status=state,
          Task=t,Order=order,Number=number};
        if(live)pending.Add(row);else rows.Add(row);
      }
      // Keep the manual order across date boundaries. Only the historical tail is chronological.
      pending.AddRange(rows.OrderBy(r=>r.Stamp=="").ThenBy(r=>r.Stamp,StringComparer.Ordinal).ThenBy(r=>r.Order));
      return pending;
    }
  }

  public partial class Board {
    void HistoryTransition(FrameworkElement element,int direction){
      if(!MotionOK||testing)return;
      var prior=element.RenderTransform as TranslateTransform;
      // Keep the visible offset if a second gesture arrives during a transition.
      bool interrupted=prior!=null&&element.Opacity<.99;
      var motion=interrupted?prior:new TranslateTransform(direction*10,direction==0?5:0);
      element.RenderTransform=motion;
      Animate(motion,TranslateTransform.XProperty,0,195);
      Animate(motion,TranslateTransform.YProperty,0,195);
      if(!interrupted)element.Opacity=.36;
      Fade(element,1,170);
    }

    Border HistoryField(TextBox field,UIElement start,UIElement end,string placeholder){
      field.BorderThickness=new Thickness(0);field.Background=Brushes.Transparent;
      field.Padding=M(1,0,2);field.MinHeight=0;field.Height=31;field.FontSize=13.5;
      field.VerticalScrollBarVisibility=ScrollBarVisibility.Hidden;
      var host=new FrameworkElementFactory(typeof(ScrollViewer),"PART_ContentHost");
      host.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
      host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Hidden);
      field.Template=new ControlTemplate(typeof(TextBox)){VisualTree=host};
      var hint=Txt(placeholder,13,muted);hint.IsHitTestVisible=false;
      hint.TextWrapping=TextWrapping.NoWrap;hint.TextTrimming=TextTrimming.CharacterEllipsis;
      var stack=new Grid();stack.Children.Add(field);stack.Children.Add(hint);
      hint.Visibility=field.Text==""?Visibility.Visible:Visibility.Collapsed;
      field.TextChanged+=delegate{hint.Visibility=field.Text==""?Visibility.Visible:Visibility.Collapsed;};
      var stroke=((SolidColorBrush)line).Clone();var outline=new Border{CornerRadius=new CornerRadius(8),BorderBrush=stroke,BorderThickness=new Thickness(1),
        Padding=M(3,1,3,1),Background=card,Child=Bar(Dock(start,W.Controls.Dock.Left),Dock(end,W.Controls.Dock.Right),stack)};
      field.GotKeyboardFocus+=delegate{Tint(stroke,accent,140);};
      field.LostKeyboardFocus+=delegate{Tint(stroke,line,150);};
      return outline;
    }

    // The calendar uses the same type, palette and controls as the rest of the application.
    DateTime? HistoryCalendar(Window owner,DateTime selected){
      var body=V();var w=Dialog("跳转到日期",354,body,owner);
      var month=HistoryIndex.Start(selected,2);
      DateTime? result=null;
      Action<DateTime> pick=d=>{result=d;w.Close();};
      var title=Txt("",16,ink,true);title.HorizontalAlignment=HorizontalAlignment.Center;
      var prev=Btn(Ico("\uE76B",13),null,"上个月");
      var next=Btn(Ico("\uE76C",13),null,"下个月");
      var weeks=new UniformGrid{Columns=7,Rows=1,Margin=M(0,8,0,4)};
      foreach(char c in "一二三四五六日"){
        var h=Txt(c.ToString(),12,muted);h.HorizontalAlignment=HorizontalAlignment.Center;weeks.Children.Add(h);
      }
      var cells=new UniformGrid{Columns=7,Rows=6,Height=198};
      var dayInput=Field(HistoryIndex.DateKey(selected));dayInput.FontFamily=Theme.Mono;
      Hint(dayInput,"输入具体日期，例如 2026-12-29");
      var bad=Txt("",12,danger);bad.Visibility=Visibility.Collapsed;bad.Margin=M(1,5);
      Action jump=delegate{
        DateTime parsed;
        if(DateTime.TryParseExact(dayInput.Text.Trim().Replace('/','-').Replace('.','-'),new[]{"yyyy-M-d","yyyyMMdd"},HistoryIndex.Inv,DateTimeStyles.None,out parsed)){
          pick(parsed);return;
        }
        bad.Text="请填写有效日期，例如 2026-12-29。";bad.Visibility=Visibility.Visible;dayInput.Focus();
      };
      var icon=Ico("\uE787",14);icon.Margin=M(6,0,9);
      var field=HistoryField(dayInput,icon,Link("跳转",jump,accent),"年-月-日");
      field.Margin=M(0,10);
      dayInput.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;jump();}};
      dayInput.TextChanged+=delegate{bad.Visibility=Visibility.Collapsed;};
      Action draw=delegate{
        title.Text=month.ToString("yyyy年M月",HistoryIndex.Inv);
        prev.IsEnabled=month.Year!=1||month.Month!=1;
        next.IsEnabled=month.Year!=9999||month.Month!=12;
        cells.Children.Clear();
        var first=HistoryIndex.Monday(month);
        for(int i=0;i<42;i++){
          if((DateTime.MaxValue.Date-first).Days<i){cells.Children.Add(new Border());continue;}
          DateTime d=first.AddDays(i);
          bool current=d==DateTime.Today,active=d==selected;
          var label=Txt(d.Day.ToString(),13.5,active?paper:current?accent:d.Month==month.Month?ink:muted,current||active);
          var cell=Btn(label,delegate{pick(d);},HistoryIndex.DateKey(d),active?ink:current?soft:null,active?ink:hover,1,29);
          cell.Margin=M(2,1,2,1);cells.Children.Add(cell);
        }
      };
      prev.Click+=delegate{month=month.AddMonths(-1);draw();HistoryTransition(cells,-1);};
      next.Click+=delegate{month=month.AddMonths(1);draw();HistoryTransition(cells,1);};
      body.Children.Add(Bar(Dock(prev,W.Controls.Dock.Left),Dock(next,W.Controls.Dock.Right),title));
      body.Children.Add(weeks);body.Children.Add(cells);body.Children.Add(field);body.Children.Add(bad);
      draw();w.Loaded+=delegate{dayInput.Focus();dayInput.SelectAll();};
      Display(w);return result;
    }

    void History(){Display(HistoryWindow());}
    Window HistoryWindow(){
      Rect area=WorkArea();
      var contents=V();double width=Math.Min(680,area.Width-8);
      bool tight=width<580,shortScreen=area.Height<675;
      var w=Dialog("历史记录",width,null);
      DateTime anchor=DateTime.Today;
      int unit=0,tab=0,limit=60;
      bool global=false,updating=false;
      var units=new[]{"日","周","月"};var resetNames=new[]{"今天","本周","本月"};
      var labels=new[]{"全部","未完成","已完成","已删除","变更记录"};
      var segments=H();
      var segmentBox=new Border{Background=hover,CornerRadius=new CornerRadius(10),Padding=new Thickness(3),Child=segments};
      var search=Field("");Hint(search,"搜索所有日期的标题、备注或日期  Ctrl + F");
      var glass=Btn(Ico("\uE721",14),null,"查看全部日期  Ctrl + F",null,null,8,30);
      var clear=Btn(Ico("\uE711",11),null,"清空搜索并返回",null,null,8,28);
      var query=HistoryField(search,glass,clear,tight?"跨日期搜索":"搜索所有日期的待办、备注");
      query.Width=tight?Math.Max(146,width-212):262;
      var close=Btn(Glyph("x",16),w.Close,"关闭  Esc",null,null,8,32);close.Margin=M(9,0);
      var headingIcon=Glyph("history",18,accent);headingIcon.Margin=M(0,0,9);
      var caption=Bar(Dock(headingIcon,W.Controls.Dock.Left),Txt("历史记录",17,ink,true));
      caption.Background=Brushes.Transparent;MakeDrag(caption,w);
      var toolbar=Bar(Dock(close,W.Controls.Dock.Right),Dock(query,W.Controls.Dock.Right),caption);
      toolbar.Margin=M(1,0,0,shortScreen?12:23);
      var navigation=V();
      var periodBar=Bar(Dock(segmentBox,W.Controls.Dock.Right),navigation);
      periodBar.Margin=M(0,0,0,shortScreen?9:14);
      var tabs=H();var total=Txt("",12.5,muted);total.Margin=M(0,0,4);
      var filter=Bar(Dock(total,W.Controls.Dock.Right),tabs);
      var rows=V();rows.Margin=M(0,0,4,4);
      var scroll=new ScrollViewer{
        Content=rows,Height=Math.Max(98,Math.Min(456,area.Height-(shortScreen?226:258))),
        VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
        PanningMode=PanningMode.VerticalOnly
      };
      NBScrollStyle(scroll);
      foreach(var item in new UIElement[]{toolbar,periodBar,filter,Line(),scroll})contents.Children.Add(item);
      contents.Margin=M(25,20,25,14);
      w.Content=Frame(contents);
      string revealId=null;
      Action<int,bool> render=null;
      Action<int> reset=dir=>{limit=60;scroll.ScrollToTop();render(dir,true);};
      Action leaveSearch=delegate{updating=true;search.Clear();updating=false;global=false;};
      Action back=delegate{leaveSearch();reset(-1);};
      Action showAll=delegate{global=true;reset(0);search.Focus();search.SelectAll();};
      Action jump=delegate{
        var result=HistoryCalendar(w,anchor);if(!result.HasValue)return;
        leaveSearch();int dir=result.Value.CompareTo(anchor);anchor=result.Value;reset(dir);
      };
      Action<int> step=dir=>{anchor=HistoryIndex.Move(anchor,unit,dir);reset(dir);};
      Action paintHeader=delegate{
        segments.Children.Clear();navigation.Children.Clear();tabs.Children.Clear();
        clear.Visibility=global?Visibility.Visible:Visibility.Collapsed;
        for(int i=0;i<units.Length;i++){
          int k=i;bool active=i==unit&&!global;
          var item=Btn(Txt(units[i],13.5,active?ink:muted,active),delegate{
            int dir=k.CompareTo(unit);leaveSearch();unit=k;reset(dir);
          },"按"+units[i]+"查看",active?card:null,card,0,30);
          item.Width=tight?39:48;segments.Children.Add(item);
        }
        if(global){
          var ret=Link("返回"+new[]{"日","周","月"}[unit]+"视图",back,accent);
          var heading=Txt("全部日期",19,ink,true);heading.Margin=M(3,0);
          var wrap=Bar(Dock(ret,W.Controls.Dock.Right),heading);wrap.Height=36;navigation.Children.Add(wrap);
        } else {
          var prev=Btn(Ico("\uE76B",13),delegate{step(-1);},new[]{"前一天","上一周","上个月"}[unit],null,null,7,30);
          var next=Btn(Ico("\uE76C",13),delegate{step(1);},new[]{"后一天","下一周","下个月"}[unit],null,null,7,30);
          prev.IsEnabled=HistoryIndex.Start(anchor,unit)!=DateTime.MinValue.Date;
          next.IsEnabled=HistoryIndex.End(anchor,unit)!=DateTime.MaxValue.Date;
          var now=Link(resetNames[unit],delegate{int dir=DateTime.Today.CompareTo(anchor);anchor=DateTime.Today;reset(dir);},accent);
          now.Margin=M(2,0,4,0);
          var chevron=Ico("\uE70D",11);chevron.Margin=M(8,2,1);
          var heading=Txt(HistoryIndex.Caption(anchor,unit),tight?15.5:unit==1?17.5:22,ink,true);
          var period=Btn(Bar(Dock(chevron,W.Controls.Dock.Right),heading),jump,"跳转到日期  Ctrl + G",null,null,3,double.NaN);
          ToolTipService.SetPlacement(period,PlacementMode.Top);
          period.HorizontalAlignment=HorizontalAlignment.Left;period.MinHeight=36;
          var steps=H(prev,now,next);steps.Margin=M(6,0,14);
          navigation.Children.Add(Bar(Dock(steps,W.Controls.Dock.Right),period));
        }
        for(int i=0;i<labels.Length;i++){
          int k=i;bool active=k==tab;
          var label=Btn(Txt(labels[k],13.5,active?accent:muted,active),delegate{int dir=k.CompareTo(tab);tab=k;reset(dir);},labels[k],null,null,tight?4:9,35);
          var cell=new Border{BorderThickness=M(0,0,0,2),BorderBrush=active?accent:Brushes.Transparent,Child=label,Margin=M(0,0,tight?1:6)};
          tabs.Children.Add(cell);
        }
      };
      render=(dir,animate)=>{
        paintHeader();
        var result=HistoryIndex.Query(m,tab,unit,anchor,global,search.Text.Trim());
        rows.Children.Clear();
        total.Text=tight?"":result.Count+(tab==4?" 条记录":" 项");
        Hint(total,tab==0?"未完成项置顶，顺序和编号与桌面一致。其余按首次提交时间排列。":
          tab==1?"顺序和编号与桌面一致。":tab==4?"按操作顺序排列，另存时不沿用提醒。":"按首次提交时间从早到晚排列。");
        bool multiDay=global||unit!=0;
        int pendingCount=result.TakeWhile(r=>r.Number>0).Count();
        double gutter=78;
        if(pendingCount>0){
          int digits=result[pendingCount-1].Number.ToString().Length;
          gutter=HistoryDateWidth(global)+Math.Max(22,8+digits*9)+10;
        }
        int reveal=revealId==null?-1:result.FindIndex(r=>r.Task!=null&&r.Task.Id==revealId);
        revealId=null;
        if(reveal>=limit)limit=(reveal/60+1)*60;
        FrameworkElement target=null;
        HistoryIndex.Row previous=null;
        foreach(var item in result.Take(limit)){
          bool pending=item.Number>0;
          var key=HistoryIndex.Day(item.Stamp);
          if(pending&&previous==null&&tab==0)
            rows.Children.Add(HistoryHeading("未完成",accent));
          else if(!pending&&multiDay&&(previous==null||previous.Number>0||key!=HistoryIndex.Day(previous.Stamp))){
            var label=HistoryDay(key,global?"yyyy年M月d日  ddd":"M月d日  ddd");
            rows.Children.Add(HistoryHeading(label,ink));
          }else if(!pending&&previous!=null&&previous.Number>0){
            var states=result.Skip(pendingCount).Select(r=>r.Status).Distinct().ToList();
            string label=String.Join(" · ",states.OrderBy(name=>name=="已完成"?0:name=="已删除"?1:2));
            rows.Children.Add(HistoryHeading(label,label=="已完成"?green:muted));
          }else if(previous!=null)rows.Children.Add(Line(gutter));
          previous=item;
          var t=item.Task;FrameworkElement action;
          if(t==null){
            action=Link("另存",delegate{
              Todo copy=null;
              if(Commit(delegate{copy=Logic.Put(m,null,Logic.Title(item.Text),item.Note,"",Logic.Now(),false,item.OriginalChars);TimeJobs.Clear(copy,"manual");})){
                recent="";Refresh();list.ScrollToBottom();leaveSearch();anchor=DateTime.Today;tab=0;
                revealId=copy.Id;reset(0);
              }
            },accent);
            Hint(action,"另存为新待办，保留正文和备注，提醒需重新设置");
          }else if(Logic.Live(t)){
            action=Link("编辑",delegate{w.Close();Edit(t);},muted);
          }else{
            var restore=Link("恢复",delegate{
              var current=m.Tasks.Single(x=>x.Id==t.Id);
              if(Commit(delegate{
                var now=Logic.Now();
                if(current.Reminder!=""&&String.CompareOrdinal(current.Reminder,now)<=0)current.Notified=now;
                Logic.Change(m,current,"恢复",now);
              })){recent="";Refresh();tab=0;revealId=current.Id;reset(0);}
            },Logic.Completed(t)?muted:accent);
            action=restore;
            if(Logic.Completed(t)){
              var edit=Link("编辑",delegate{
                var offset=scroll.VerticalOffset;
                int revision=m.Events.Count;
                Edit(t,w);
                if(revision==m.Events.Count)return;
                // Maintain the same calendar, search, filter, and scroll position.
                render(0,false);scroll.ScrollToVerticalOffset(offset);
              },accent);
              restore.Margin=M(0,0,5);
              restore.ToolTip="恢复到未完成清单";
              edit.ToolTip="修改标题和备注，保留完成时间";
              action=H(restore,edit);
            }
          }
          var row=HistoryRow(item,action,multiDay,global,gutter);
          rows.Children.Add(row);
          if(reveal>=0&&item==result[reveal])target=row;
        }
        if(result.Count==0){
          var none=Txt(global?"没有匹配的记录":tab==4?"这段时间没有操作记录":"这段时间没有"+(tab==0?"待办":labels[tab]+"的待办"),14,muted);
          var emptyIcon=Glyph(global?"search-x":"calendar-days",24,muted);emptyIcon.Margin=M(0,0,0,14);
          var empty=V(emptyIcon,none);none.HorizontalAlignment=HorizontalAlignment.Center;
          if(!global){
            var all=Link("查看全部日期",showAll,accent);all.HorizontalAlignment=HorizontalAlignment.Center;all.Margin=M(0,6);
            empty.Children.Add(all);
          }
          empty.Margin=M(0,Math.Min(115,scroll.Height*.27));rows.Children.Add(empty);
        }
        if(result.Count>limit){
          var more=Link("显示更多",delegate{limit+=60;render(0,false);},accent);
          more.HorizontalAlignment=HorizontalAlignment.Center;more.Margin=M(0,9);rows.Children.Add(more);
        }
        if(target!=null&&reveal>0)target.BringIntoView();
        if(animate&&w.IsLoaded){HistoryTransition(rows,dir);HistoryTransition(navigation,dir);}
      };
      search.TextChanged+=delegate{
        if(updating)return;
        bool changed=global!=(search.Text.Trim()!="");
        global=search.Text.Trim()!="";limit=60;scroll.ScrollToTop();render(0,changed);
      };
      clear.Click+=delegate{back();};glass.Click+=delegate{showAll();};
      w.PreviewKeyDown+=(s,e)=>{
        if(Keyboard.Modifiers!=ModifierKeys.Control)return;
        if(e.Key==Key.F){e.Handled=true;showAll();}
        else if(e.Key==Key.G){e.Handled=true;jump();}
      };
      render(0,false);return w;
    }

    static double HistoryDateWidth(bool global){return global?80:67;}
    static string HistoryDay(string key,string format){
      DateTime date;
      return DateTime.TryParseExact(key,"yyyy-MM-dd",HistoryIndex.Inv,DateTimeStyles.None,out date)
        ?date.ToString(format,HistoryIndex.Zh):"日期未知";
    }

    FrameworkElement HistoryHeading(string text,Brush color){
      var label=Txt(text,13,color,true);label.Margin=M(3,0,12);
      var rule=Line();rule.VerticalAlignment=VerticalAlignment.Center;
      var group=Bar(Dock(label,W.Controls.Dock.Left),rule);group.Margin=M(0,17,0,3);
      return group;
    }

    FrameworkElement HistoryMarker(HistoryIndex.Row item,Brush color,bool multiDay,bool global,double gutter){
      bool numbered=item.Number>0;
      string time=item.Stamp.Length>=16?item.Stamp.Substring(11,5):"--:--";
      TextBlock first,second;
      if(numbered&&multiDay){
        string day=HistoryDay(HistoryIndex.Day(item.Stamp),global?"yyyy/M/d":"M月d日");
        first=Txt(day,global?12:12.5,muted);
        second=Txt(time,13,muted);second.FontFamily=Theme.Mono;
      }else{
        first=Txt(time,14,muted);first.FontFamily=Theme.Mono;
        second=Txt(item.Status,12,color,true);
      }
      first.Margin=M(0,1,0,4);
      var clock=V(first,second);
      clock.Margin=M(5,1,0,0);
      var marker=new Grid{Width=gutter,VerticalAlignment=VerticalAlignment.Top};
      marker.Children.Add(clock);
      if(numbered){
        var digit=Txt(item.Number.ToString(),13.5,accent,true);digit.FontFamily=Theme.Mono;
        digit.TextAlignment=TextAlignment.Center;digit.TextWrapping=TextWrapping.NoWrap;
        var position=new Border{Child=digit,Background=soft,CornerRadius=new CornerRadius(5),Height=22,
          Margin=M(HistoryDateWidth(global),0,10,0),VerticalAlignment=VerticalAlignment.Top};
        marker.Children.Add(position);
        Hint(marker,"桌面第 "+digit.Text+" 项　"+item.Stamp);
      }
      return marker;
    }

    Border HistoryRow(HistoryIndex.Row item,FrameworkElement action,bool multiDay,bool global,double gutter){
      bool done=item.Status=="已完成"||item.Status=="完成";
      bool dim=item.Status=="已删除"||item.Status=="删除"||item.Status=="旧版存档";
      bool live=item.Status=="未完成";
      Brush color=done?green:dim?muted:live?accent:ink;
      var clock=HistoryMarker(item,color,multiDay,global,gutter);
      var main=Txt(item.Task==null?Logic.Title(item.Text):ListTitle(item.Task),15,dim?muted:done?green:ink);
      main.LineHeight=23;main.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
      var content=V(main);content.Margin=M(0,0,10);
      if(item.Note!=""){
        var note=Txt(item.Note,13,muted);note.Margin=M(0,3);note.LineHeight=21;
        // Let long entries expand without burying all subsequent records below the fold.
        if(item.Note.Length>118||item.Note.Count(c=>c=='\n')>=2){
          note.MaxHeight=44;note.TextTrimming=TextTrimming.CharacterEllipsis;
          bool expanded=false;var label=Txt("展开正文",12,accent);
          var fold=Btn(label,delegate{
            expanded=!expanded;note.MaxHeight=expanded?double.PositiveInfinity:44;
            label.Text=expanded?"收起":"展开正文";
          },"切换完整正文",null,null,5,26);fold.HorizontalAlignment=HorizontalAlignment.Left;fold.Margin=M(-5,2);
          content.Children.Add(note);content.Children.Add(fold);
        }else content.Children.Add(note);
      }
      if(item.Task!=null&&item.Task.TimeState!=""){
        var pending=Txt(TimeStatus(item.Task),12,accent);pending.Margin=M(0,5);
        pending.ToolTip=TimeTip(item.Task);content.Children.Add(pending);
      }else if(item.Reminder!=""){
        var alarm=H(Ico("\uE823",12,muted),Txt("  "+Logic.ShortTime(item.Reminder),12,muted));
        alarm.Margin=M(0,5);content.Children.Add(alarm);
      }
      action.VerticalAlignment=VerticalAlignment.Top;action.Margin=M(0,-3,0,0);
      var tint=new SolidColorBrush(Colors.Transparent);
      var row=new Border{Padding=M(0,14,0,13),CornerRadius=new CornerRadius(7),Background=tint,
        Child=Bar(Dock(clock,W.Controls.Dock.Left),Dock(action,W.Controls.Dock.Right),content)};
      row.MouseEnter+=delegate{Tint(tint,paper,125);};row.MouseLeave+=delegate{Tint(tint,Brushes.Transparent,135);};
      return row;
    }
  }
}
