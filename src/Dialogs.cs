using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Globalization;
using System.Linq;
using W=System.Windows;
namespace PinTask {
  public partial class Board {
    Window Dialog(string title,double width,StackPanel body,Window owner=null){
      var a=WorkArea();
      var w=new Window{Owner=owner??this,Title=title,Width=Math.Min(width,a.Width-8),SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
        AllowsTransparency=true,Background=Brushes.Transparent,Topmost=Look.Pinned,FontFamily=FontFamily,ShowInTaskbar=false,UseLayoutRounding=true,
        WindowStartupLocation=WindowStartupLocation.Manual};
      TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
      if(body!=null)Dress(w,body);else w.Resources[typeof(ToolTip)]=ToolStyle();
      w.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape&&!e.Handled){e.Handled=true;w.Close();}};
      double center=owner==null?Left+Width/2:owner.Left+owner.Width/2;
      w.Left=Math.Max(a.Left,Math.Min(a.Right-w.Width,center-w.Width/2));w.Top=Math.Max(a.Top,owner==null?Top:owner.Top+12);
      w.SizeChanged+=delegate{w.Top=Math.Max(a.Top,Math.Min(w.Top,a.Bottom-w.ActualHeight));};
      w.Loaded+=delegate{Arrive((UIElement)w.Content,10,230);};
      return w;
    }
    void Dress(Window w,StackPanel body){
      var x=Btn(Glyph("x",16),w.Close,"关闭  Esc",null,null,8,32);
      x.Margin=M(0,0,-4);
      string symbol=w.Title=="设置"?"settings-2":w.Title=="提醒方式"?"alarm-clock":w.Title=="跳转到日期"?"calendar-days":
        w.Title=="AI 服务与识别"||w.Title=="AI 识别"?"sparkles":"circle-alert";
      var glyph=Glyph(symbol,18,accent);glyph.Margin=M(0,0,9);
      var head=Bar(Dock(glyph,W.Controls.Dock.Left),Txt(w.Title,17.5,ink,true));
      head.Background=Brushes.Transparent;MakeDrag(head,w);
      var top=Bar(Dock(x,W.Controls.Dock.Right),head);top.Margin=M(1,0,0,16);
      var a=WorkArea();body.Margin=M(1,0,1,1);
      var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(130,a.Height-140)};
      NBScrollStyle(scroll);w.Resources[typeof(ToolTip)]=ToolStyle();
      var root=V(top,scroll);root.Margin=M(25,17,25,21);w.Content=Frame(root);
    }
    bool Confirm(Window owner,string title,string detail,string action){
      bool accepted=false;
      var body=V();var prompt=Dialog(title,444,body,owner);
      var text=Txt(detail,14,muted);text.LineHeight=23;text.Margin=M(0,0,0,24);
      var no=Link("取消",prompt.Close);no.Margin=M(0,0,12);
      var yes=Btn(Txt(action,13,Brushes.White,true),delegate{accepted=true;prompt.Close();},action,B("B83E3C"),B("992C29"),16,36);
      body.Children.Add(text);
      body.Children.Add(Bar(Dock(yes,W.Controls.Dock.Right),Dock(no,W.Controls.Dock.Right),new Border()));
      prompt.Loaded+=delegate{no.Focus();};
      Display(prompt);return accepted;
    }
    void Display(Window w){
      if(tip!=null)tip.IsOpen=false;
      var old=panel;panel=w;
      w.Closed+=delegate{if(panel==w)panel=old;};
      try{w.ShowDialog();}finally{panel=old;}
    }
    TextBox Field(string text,int lines=1){
      var b=new TextBox{Text=text,MinHeight=lines*21+17,Padding=M(11,7,11,7),FontFamily=FontFamily,FontSize=14,Foreground=ink,
        Background=card,BorderBrush=line,BorderThickness=new Thickness(1),VerticalContentAlignment=lines>1?VerticalAlignment.Top:VerticalAlignment.Center,
        TextWrapping=lines==1?TextWrapping.NoWrap:TextWrapping.Wrap,AcceptsReturn=lines>1,VerticalScrollBarVisibility=lines>1?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,MaxHeight=lines*21+130,CaretBrush=ink};
      var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
      foreach(var dp in new[]{Border.BackgroundProperty,Border.BorderBrushProperty,Border.BorderThicknessProperty,Border.PaddingProperty}){
        var source=dp==Border.BackgroundProperty?Control.BackgroundProperty:dp==Border.BorderBrushProperty?Control.BorderBrushProperty:dp==Border.BorderThicknessProperty?Control.BorderThicknessProperty:Control.PaddingProperty;
        border.SetValue(dp,new TemplateBindingExtension(source));
      }
      var sv=new FrameworkElementFactory(typeof(ScrollViewer),"PART_ContentHost");
      sv.SetValue(FrameworkElement.VerticalAlignmentProperty,new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
      border.AppendChild(sv);b.Template=new ControlTemplate(typeof(TextBox)){VisualTree=border};
      b.SelectionBrush=accent;b.SelectionOpacity=.23;
      b.GotKeyboardFocus+=delegate{b.BorderBrush=accent;};b.LostKeyboardFocus+=delegate{b.BorderBrush=line;};
      if(lines>1)NBScrollStyle(b);
      return b;
    }
    TextBlock Label(string text){
      var v=Txt(text,13,muted,true);v.Margin=M(0,10,0,6);return v;
    }
    Grid Prompt(TextBox field,string hint,double size){
      var ph=Txt(hint,size,muted);ph.IsHitTestVisible=false;ph.VerticalAlignment=VerticalAlignment.Top;ph.Margin=M(1,3,3,0);ph.Opacity=.82;
      var box=new Grid();box.Children.Add(field);box.Children.Add(ph);
      Action shown=delegate{ph.Visibility=field.Text.Length!=0?Visibility.Collapsed:Visibility.Visible;};shown();
      field.TextChanged+=delegate{shown();};
      return box;
    }
    Button Pill(string label,Action action){
      return Btn(Txt(label,12.5,ink),action,label,hover,soft,11,31);
    }
    // A quiet caption keeps the task itself as the strongest line on the page.
    void ComposeLayout(Window w,TextBox position,StackPanel body,UIElement actions,string done){
      var close=Btn(Glyph("x",16),w.Close,"关闭  Esc",null,null,7,30);
      var icon=done==""?Glyph("list-todo",17,accent):Glyph("circle-check",17,green);icon.Margin=M(0,0,9);
      var drag=Bar(Dock(icon,W.Controls.Dock.Left),Txt(w.Title,13.5,muted,true));
      drag.Background=Brushes.Transparent;MakeDrag(drag,w);
      StackPanel order;
      if(done!="")order=H(Txt("完成于  "+Logic.ShortTime(done),12.5,green));
      else if(position!=null)order=H(Txt("第",12.5,muted),position,Txt("位",12.5,muted));
      else{
        var arrow=Glyph("arrow-down-to-line",14,accent);arrow.Margin=M(0,0,5);
        order=H(arrow,Txt("始终置底",12.5,accent));
        Hint(order,"要调整位置，请在清单中右键选择「取消置底」");
      }
      order.Margin=M(0,0,12);
      var top=Bar(Dock(close,W.Controls.Dock.Right),Dock(order,W.Controls.Dock.Right),drag);
      top.Margin=M(0,0,-6,16);
      var scroll=NBScroll(body);
      scroll.MaxHeight=Math.Max(116,WorkArea().Height-183);
      var page=V(top,scroll,actions);page.Margin=M(26,16,26,20);
      w.Content=Frame(page);
    }
    Grid ComposeLine(TextBox box,string placeholder,bool title){
      box.Background=Brushes.Transparent;box.BorderThickness=new Thickness(0);
      box.Padding=M(0,1,0,1);box.CaretBrush=accent;
      box.VerticalContentAlignment=VerticalAlignment.Top;
      box.FontWeight=title?FontWeights.SemiBold:FontWeights.Normal;
      box.FontSize=title?23:15;box.MinHeight=title?39:59;box.MaxHeight=title?143:159;
      TextBlock.SetLineHeight(box,title?34:26);
      TextBlock.SetLineStackingStrategy(box,LineStackingStrategy.BlockLineHeight);
      var ghost=Txt(placeholder,box.FontSize,muted,title);ghost.IsHitTestVisible=false;
      ghost.LineHeight=title?34:26;ghost.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
      ghost.Margin=M(2,1);ghost.Opacity=title?.82:.8;
      ghost.VerticalAlignment=VerticalAlignment.Top;
      var host=new Grid();host.Margin=title?M(-2,0,0,5):M(-2,0,0,10);
      host.Children.Add(box);host.Children.Add(ghost);
      Action sync=delegate{ghost.Visibility=box.Text.Length>0?Visibility.Collapsed:Visibility.Visible;};
      box.TextChanged+=delegate{sync();};sync();return host;
    }
    void Edit(Todo t,Window owner=null){
      if(t!=null&&!Logic.CanEdit(t))return;
      bool completed=Logic.Completed(t);
      var body=V();var w=Dialog(t==null?"新增待办":completed?"编辑已完成待办":"编辑待办",520,null,owner);
      var input=Field(t==null?"":ListTitle(t),2);Hint(input,"待办内容");
      var note=Field(t==null?"":t.Note,2);Hint(note,"备注");
      input.ToolTip=note.ToolTip=null;
      System.Windows.Automation.AutomationProperties.SetHelpText(input,"Enter 保存，Shift + Enter 换行");
      var heading=ComposeLine(input,"想做什么？",true);
      var detail=ComposeLine(note,"添加备注…",false);
      bool composing=false;
      foreach(var box in new[]{input,note}){
        TextCompositionManager.AddPreviewTextInputStartHandler(box,delegate{composing=true;});
        TextCompositionManager.AddPreviewTextInputHandler(box,delegate{composing=false;});
        box.LostKeyboardFocus+=delegate{composing=false;};
      }
      var error=Txt("",12.5,danger);error.Visibility=Visibility.Collapsed;error.Margin=M(0,10,0,2);
      Action<string> warn=msg=>{error.Text=msg;error.Visibility=Visibility.Visible;Arrive(error,3,170);};
      input.TextChanged+=delegate{error.Visibility=Visibility.Collapsed;};
      body.Children.Add(heading);body.Children.Add(detail);
      Action<TextBox,Action,FrameworkElement> present=(position,apply,extra)=>{
        var enter=Glyph("corner-down-left",14,Brushes.White);enter.Margin=M(8,0,0,0);
        string command=t==null?"添加":"保存";
        var submit=Btn(H(Txt(command,13.5,Brushes.White,true),enter),apply,command,Theme.Primary,Theme.Pressed,16,36);
        submit.ToolTip=command+"  Enter    ·    换行  Shift + Enter";
        var cancel=Link("取消",w.Close);cancel.Margin=M(0,0,12);
        var controls=Bar(Dock(submit,W.Controls.Dock.Right),Dock(cancel,W.Controls.Dock.Right),extra==null?new StackPanel():H(extra));
        controls.Margin=M(0,17,0,0);
        var divider=Line();divider.Margin=M(0,16,0,0);
        body.Children.Add(error);
        ComposeLayout(w,position,body,V(divider,controls),completed?t.Done:"");
        w.Loaded+=delegate{input.Focus();input.CaretIndex=input.Text.Length;};
        w.PreviewKeyDown+=(o,e)=>{
          if(e.Key==Key.ImeProcessed||composing)return;
          if(e.Key==Key.Enter&&!Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)&&Keyboard.FocusedElement is TextBox){e.Handled=true;apply();}
        };
        Display(w);
      };
      if(completed){
        // A completed item can be corrected without re-entering the live queue.
        // Its reminder, notification state and original completion stamp stay intact.
        string priorTitle=input.Text,priorNote=note.Text;
        present(null,delegate{
          if(string.IsNullOrWhiteSpace(input.Text)){warn("请先填写待办内容。");input.Focus();return;}
          var current=m.Tasks.FirstOrDefault(r=>r.Id==t.Id);
          if(!Logic.Completed(current)){warn("状态已更改，请重新打开这条记录。");return;}
          string title=input.Text.Trim()==priorTitle.Trim()?current.Text:input.Text.Trim();
          string memo=note.Text==priorNote?current.Note:note.Text;
          if(title==current.Text&&memo==current.Note){w.Close();return;}
          if(!Commit(delegate{Logic.Put(m,current,title,memo,current.Reminder,Logic.Now());}))return;
          w.Close();
        },null);
        return;
      }
      bool fixedLast=t!=null&&t.Id==m.BottomTaskId;
      int max=fixedLast?shownNumbers.Count:MovableCount+(t==null?1:0);
      int initial=t==null?max:m.Tasks.Where(Logic.Live).TakeWhile(x=>x.Id!=t.Id).Count()+1;
      var pos=Field(initial.ToString());pos.MinHeight=26;pos.Height=26;pos.MinWidth=32;pos.MaxWidth=74;
      pos.FontSize=13;pos.Background=hover;pos.BorderBrush=Brushes.Transparent;
      pos.Padding=M(4,1,4,1);pos.FontFamily=Theme.Mono;pos.TextAlignment=TextAlignment.Center;
      pos.Margin=M(5,0,5);pos.MaxLength=6;
      Hint(pos,"填写插入位置，或用 ↑ ↓ 调整。标题以「5. 」开头会插到第 5 位");
      int manual=initial,lastPrefix=-1;bool syncing=false;
      pos.GotKeyboardFocus+=delegate{pos.SelectAll();};
      pos.PreviewMouseLeftButtonDown+=(s,e)=>{if(!pos.IsKeyboardFocusWithin){pos.Focus();pos.SelectAll();e.Handled=true;}};
      pos.LostKeyboardFocus+=delegate{pos.BorderBrush=Brushes.Transparent;};
      pos.PreviewKeyDown+=(s,e)=>{
        if(e.Key!=Key.Up&&e.Key!=Key.Down)return;
        int n;if(!int.TryParse(pos.Text,out n))n=initial;
        pos.Text=Math.Max(1,Math.Min(max,n+(e.Key==Key.Up?-1:1))).ToString();
        pos.SelectAll();e.Handled=true;
      };
      pos.TextChanged+=delegate{int i;if(!syncing&&int.TryParse(pos.Text,out i))manual=i;};
      input.TextChanged+=delegate{
        if(fixedLast)return;
        int position=Logic.Position(input.Text);
        if(lastPrefix==position)return;
        lastPrefix=position;syncing=true;
        pos.Text=(position>0?Math.Min(max,position):manual).ToString();
        syncing=false;
      };
      bool on=t!=null&&t.Reminder!="";
      bool manualTime=false,forceTime=false;
      string originalInput=input.Text;
      DateTime clock=on?DateTime.ParseExact(t.Reminder,Logic.Format,CultureInfo.InvariantCulture):DateTime.Now.AddMinutes(30);
      var date=Field(clock.ToString("yyyy-MM-dd"));date.Width=126;Hint(date,"日期，例如 2026-12-30");
      var hh=Field(clock.ToString("HH:mm"));hh.Width=78;hh.Margin=M(7,0,10);Hint(hh,"24 小时时间，例如 14:30");
      foreach(var field in new[]{date,hh}){
        field.FontFamily=Theme.Mono;field.FontSize=14;field.MinHeight=34;
        field.TextAlignment=TextAlignment.Center;field.Padding=M(6,4,6,4);
        field.GotKeyboardFocus+=delegate{field.SelectAll();};
      }
      DateTime parsed;
      var cal=Btn(Glyph("calendar-days",16,accent),delegate{
        var selected=HistoryCalendar(w,DateTime.TryParse(date.Text,out parsed)?parsed:DateTime.Today);
        if(selected.HasValue)date.Text=selected.Value.ToString("yyyy-MM-dd");
      },"选择日期",hover,soft,10,34);cal.Margin=M(0,0,7);
      var today=Link("今天",delegate{date.Text=Logic.Now().Substring(0,10);});
      var tomorrow=Link("明天",delegate{date.Text=Logic.Stamp(DateTime.Now.AddDays(1)).Substring(0,10);});
      var when=new WrapPanel{Margin=M(0,12,0,0)};
      if(w.Width>=480){date.Width=160;hh.Width=94;today.Width=tomorrow.Width=52;}
      foreach(var child in new UIElement[]{H(cal,date),hh,H(today,tomorrow)})when.Children.Add(child);
      var clockIcon=Glyph("bell",16,muted);clockIcon.Margin=M(0,0,8);
      var channel=Txt(ReminderSummary(),12.5,muted);channel.Margin=M(0,0,4);
      channel.TextWrapping=TextWrapping.NoWrap;channel.TextTrimming=TextTrimming.CharacterEllipsis;
      channel.MaxWidth=Math.Max(64,w.Width-298);
      var methods=Btn(H(channel,Glyph("chevron-right",14,muted)),delegate{ReminderSettings(w);channel.Text=ReminderSummary();},"选择或测试提醒方式",null,hover,6,29);
      methods.Margin=M(0,0,-7);
      var clear=Btn(Txt("取消提醒",12.5,accent),null,"打开或取消提醒",null,hover,7,28);
      clear.ToolTip="取消提醒，保留待办";
      clear.Margin=M(6,0);
      var autoLabel=Txt("",12,accent,true);autoLabel.Margin=M(9,0);autoLabel.Visibility=Visibility.Collapsed;
      var remrow=Bar(Dock(methods,W.Controls.Dock.Right),H(clockIcon,Txt("提醒",14,ink,true),autoLabel,clear));
      remrow.Margin=M(0,12,0,6);
      int columns=w.Width>=434?4:2;
      var quick=new System.Windows.Controls.Primitives.UniformGrid{Columns=columns,Margin=M(-4,-3,-4,-3)};
      var choices=new[]{"15 分钟后","1 小时后","明早 9 点","自定义"};
      var buttons=new Button[choices.Length];
      var fills=new SolidColorBrush[choices.Length];
      var labels=new TextBlock[choices.Length];
      Action<int> mark=selected=>{
        for(int i=0;i<choices.Length;i++){
          bool current=i==selected;
          labels[i].Foreground=current?accent:ink;
          labels[i].FontWeight=current?FontWeights.SemiBold:FontWeights.Normal;
          fills[i].Color=((SolidColorBrush)(current?soft:hover)).Color;
          var brush=(SolidColorBrush)buttons[i].Background;
          if(testing)brush.Color=fills[i].Color;else Tint(brush,fills[i],140);
        }
      };
      Action manualChange=delegate{
        manualTime=true;autoLabel.Visibility=Visibility.Collapsed;
      };
      Action<int> choose=index=>{
        manualChange();
        bool show=index>=0,expanded=show&&!on;on=show;
        error.Visibility=Visibility.Collapsed;
        when.Visibility=clear.Visibility=on?Visibility.Visible:Visibility.Collapsed;
        if(index>=0&&index<3){
          var target=index==0?DateTime.Now.AddMinutes(15):index==1?DateTime.Now.AddHours(1):DateTime.Today.AddDays(1).AddHours(9);
          date.Text=target.ToString("yyyy-MM-dd");hh.Text=target.ToString("HH:mm");
        }
        mark(index);if(expanded)Arrive(when,5,170);
        if(index==3){hh.Focus();hh.SelectAll();}
      };
      for(int i=0;i<choices.Length;i++){
        int index=i;fills[i]=((SolidColorBrush)hover).Clone();
        labels[i]=Txt(choices[i],13,ink);
        UIElement content=labels[i];
        if(index==3){
          var calendar=Glyph("calendar-clock",14,muted);calendar.Margin=M(0,0,6);
          content=H(calendar,labels[i]);
        }
        var b=buttons[i]=Btn(content,delegate{choose(index);},choices[i],fills[i],soft,6,33);
        b.Margin=M(4,3,4,3);quick.Children.Add(b);
      }
      clear.Click+=delegate{choose(-1);};
      date.TextChanged+=delegate{manualChange();mark(3);};hh.TextChanged+=delegate{manualChange();mark(3);};
      when.Visibility=clear.Visibility=on?Visibility.Visible:Visibility.Collapsed;mark(on?3:-1);
      foreach(var field in new[]{pos,date,hh})field.TextChanged+=delegate{error.Visibility=Visibility.Collapsed;};
      var originalNote=note.Text;
      bool useAI=TimeEnabled;
      Func<string,string> active=text=>t==null?text:t.ActivePart(text);
      Action updateHint=delegate{
        bool touched=originalInput!=input.Text||originalNote!=note.Text;
        string caption=t!=null?TimeStatus(t):"";
        string current=active(note.Text);
        bool changedTime=touched&&TimeHints.TimeChanged(originalInput,active(originalNote),input.Text,current);
        if(touched&&useAI&&(TimeHints.MayHaveTime(input.Text,current)||TimeHints.MayDepend(input.Text,current)||
            changedTime))caption="保存后 AI 识别";
        if(touched&&!useAI&&LocalEnabled&&(t==null||changedTime||t.Reminder==""&&t.TimeMode!="manual")){
          var local=OfflineClock.Detect(Logic.Title(input.Text),current,DateTime.Now);
          caption=local==""?"":"本机 · "+Logic.ReminderLabel(local);
        }
        if(!manualTime&&!on){
          clear.Visibility=caption.StartsWith("本机 · ")?Visibility.Visible:Visibility.Collapsed;
        }
        autoLabel.Text=caption;
        autoLabel.Visibility=caption==""||manualTime?Visibility.Collapsed:Visibility.Visible;
        autoLabel.ToolTip=touched?"根据标题和描述判断提醒，手动设置优先。":t==null?"":TimeTip(t);
      };
      input.TextChanged+=delegate{updateHint();};note.TextChanged+=delegate{updateHint();};
      updateHint();
      Func<string> selectedTime=delegate{
        if(!manualTime&&t!=null)return t.Reminder;
        if(!on)return "";
        DateTime dt;
        if(!DateTime.TryParseExact(date.Text.Trim()+" "+hh.Text.Trim().Replace('：',':'),new[]{"yyyy-M-d H:mm","yyyy-MM-dd HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out dt)){
          warn("请检查日期和时间，例如 2027-01-08 和 14:30。");return null;
        }
        var tm=Logic.Stamp(dt);
        if(t!=null&&t.Reminder!=""&&Logic.ShortTime(t.Reminder)==Logic.ShortTime(tm))return t.Reminder;
        if(dt<=DateTime.Now){warn("提醒时间已过，请重新选择时间或取消提醒。");return null;}
        return tm;
      };
      Action save=delegate{
        if(string.IsNullOrWhiteSpace(input.Text)){warn("请先填写待办内容。");input.Focus();return;}
        int index;
        if(!int.TryParse(pos.Text,out index)||index<=0){warn("位置从 1 开始，请填写正整数。");pos.Focus();return;}
        index=Math.Min(max,index);
        var tm=selectedTime();if(tm==null)return;
        var old=t==null?null:m.Tasks.Single(r=>r.Id==t.Id);
        bool unchanged=old!=null&&input.Text.Trim()==ListTitle(old).Trim()&&note.Text==old.Note&&tm==old.Reminder;
        if(unchanged&&index==initial&&!forceTime&&!manualTime){w.Close();return;}
        if(!Commit(delegate{
          bool sameTitle=old!=null&&input.Text.Trim()==ListTitle(old).Trim();
          var task=unchanged?old:Logic.Put(m,old,sameTitle?old.Text:input.Text,note.Text,tm,Logic.Now(),!sameTitle);
          Logic.Move(m,task.Id,index-1);
          if(!unchanged||manualTime||forceTime)ScheduleTime(task,manualTime&&!forceTime,forceTime);
        }))return;
        recent="";w.Close();Refresh();list.UpdateLayout();
        if(index<=taskRows.Count){
          var edited=taskRows[index-1];edited.BringIntoView();
          Arrive(edited.Child,5,185);
        }
      };
      var del=WithIcon("trash-2","删除",delegate{var live=m.Tasks.Single(r=>r.Id==t.Id);w.Close();SetStatus(live,"删除");},"移到已删除，可从历史恢复");
      Action review=delegate{
        if(string.IsNullOrWhiteSpace(input.Text)){warn("先输入待办标题，可包含多件事和时间。");input.Focus();return;}
        int index;
        if(!int.TryParse(pos.Text,out index)||index<=0){warn("位置从 1 开始，请填写正整数。");pos.Focus();return;}
        var tm=selectedTime();if(tm==null)return;
        SmartSplit(w,input.Text,items=>{
          if(SaveRecognition(t,input.Text,note.Text,Math.Min(index,max)-1,items))w.Close();
        },t!=null,manualTime||tm!=""?tm:null,delegate{forceTime=true;save();forceTime=false;},active(note.Text));
        useAI=TimeEnabled;updateHint();
      };
      Action smart=review;
      var ai=WithIcon("sparkles","AI 识别",smart,"AI 识别时间与拆分待办  Ctrl + I",true);
      System.Windows.Automation.AutomationProperties.SetName(ai,"AI 识别");
      ai.Margin=M(0,0,5);
      var secondary=t==null?H(ai):H(ai,del);
      w.PreviewKeyDown+=(sender,e)=>{
        if(!composing&&e.Key==Key.I&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;smart();}
      };
      foreach(var c in new UIElement[]{Line(),remrow,quick,when})body.Children.Add(c);
      openTimeEditor=t==null?"":t.Id;
      try{present(fixedLast?null:pos,save,secondary);}
      finally{openTimeEditor="";KickTimeQueue();}
    }
  }
}
