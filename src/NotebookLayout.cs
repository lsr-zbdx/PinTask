using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    TextBlock NBLine(string text,double size=14,Brush color=null,bool strong=false){
      var t=Txt(text,size,color??ink,strong);t.TextWrapping=TextWrapping.NoWrap;
      t.TextTrimming=TextTrimming.CharacterEllipsis;return t;
    }
    Button NBIcon(string name,string tip,Action action,Brush color=null,double size=16,double width=32){
      var b=Btn(Glyph(name,size,color??muted),action,tip,null,hover,0,32);
      b.Width=width;b.Focusable=false;return b;
    }
    ScrollViewer NBScroll(FrameworkElement child){
      var s=new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,
        CanContentScroll=false,Focusable=false};
      NBScrollStyle(s);return s;
    }
    Style NBLightScroll,NBDarkScroll;
    void NBScrollStyle(FrameworkElement area){
      var cache=Look.Dark?NBDarkScroll:NBLightScroll;
      if(cache!=null){area.Resources[typeof(ScrollBar)]=cache;return;}
      string tpl=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
        <Grid Background='Transparent' Margin='1,1,2,1'><Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical' Width='5' HorizontalAlignment='Center'>
          <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
          <Track.Thumb><Thumb MinHeight='20'><Thumb.Template><ControlTemplate TargetType='Thumb'><Border x:Name='thumb' Background='"+muted+@"' CornerRadius='3'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='thumb' Property='Background' Value='{ACCENT}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
          <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
        </Track></Grid></ControlTemplate>";
      var style=new Style(typeof(ScrollBar));style.Setters.Add(new Setter(Control.TemplateProperty,TemplateFor(tpl)));
      style.Setters.Add(new Setter(FrameworkElement.WidthProperty,9.0));
      style.Setters.Add(new Setter(OpacityProperty,.35));
      var reveal=new Trigger{Property=IsMouseOverProperty,Value=true};
      reveal.Setters.Add(new Setter(OpacityProperty,1.0));style.Triggers.Add(reveal);
      if(Look.Dark)NBDarkScroll=style;else NBLightScroll=style;
      area.Resources[typeof(ScrollBar)]=style;
    }
    void NBCaption(FrameworkElement el){
      el.MouseLeftButtonDown+=(s,e)=>{
        if(e.Handled||e.ButtonState!=MouseButtonState.Pressed)return;
        if(e.OriginalSource is DependencyObject){
          var node=(DependencyObject)e.OriginalSource;
          while(node!=null&&node!=el&&node is Visual){
            if(node is ButtonBase||node is TextBox)return;
            node=VisualTreeHelper.GetParent(node);
          }
        }
        e.Handled=true;
        if(e.ClickCount==2){NBMax();return;}
        var w=NB.Win;
        if(w.WindowState==WindowState.Maximized){
          var pos=Mouse.GetPosition(w);double ratio=pos.X/Math.Max(1,w.ActualWidth);
          var screen=w.PointToScreen(pos);var src=PresentationSource.FromVisual(w);
          if(src!=null)screen=src.CompositionTarget.TransformFromDevice.Transform(screen);
          w.WindowState=WindowState.Normal;w.Left=screen.X-w.Width*ratio;w.Top=screen.Y-pos.Y;
        }
        try{w.DragMove();}catch(InvalidOperationException){}
      };
    }
    void NBMax(){var w=NB.Win;w.WindowState=w.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    FrameworkElement NBSplit(int col){
      var hit=new Thumb{Width=7,HorizontalAlignment=HorizontalAlignment.Right,Cursor=Cursors.SizeWE,Focusable=false};
      var shape=new FrameworkElementFactory(typeof(Border));
      shape.SetValue(Border.BackgroundProperty,Brushes.Transparent);
      shape.SetValue(Border.BorderThicknessProperty,M(0,0,1,0));
      var color=new SolidColorBrush(((SolidColorBrush)line).Color);
      shape.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
      hit.BorderBrush=color;hit.Template=new ControlTemplate(typeof(Thumb)){VisualTree=shape};
      Hint(hit,col==0?"拖动调整导航栏宽度":"拖动调整笔记列表宽度");
      hit.MouseEnter+=delegate{Tint(color,accent);};hit.MouseLeave+=delegate{Tint(color,line);};
      hit.DragDelta+=(s,e)=>{
        if(col==0){NB.RailAdjusted=true;NB.RailWidth=Math.Min(282,Math.Max(178,NB.Root.ColumnDefinitions[0].ActualWidth+e.HorizontalChange));}
        else {NB.ListAdjusted=true;NB.ListWidth=Math.Min(420,Math.Max(212,NB.Root.ColumnDefinitions[1].ActualWidth+e.HorizontalChange));}
        NBSize();
      };
      hit.MouseDoubleClick+=delegate{if(col==0)NB.RailAdjusted=false;else NB.ListAdjusted=false;NBSize();};
      return hit;
    }
    void NBFocus(){
      if(NB.Editor.Visibility!=Visibility.Visible&&!NB.FocusMode)return;
      NB.FocusMode=!NB.FocusMode;NBGlide();NBButtons();
      if(!NB.ReadOnlyMode)NB.Body.Focus();
    }
    void NBCollapse(){
      NB.NavChoice=NB.Compact?1:-1;NBGlide();
    }
    void NBGlide(){
      var p=NB;
      if(testing||!MotionOK||!p.Win.IsLoaded){NBSize();return;}
      var elements=new FrameworkElement[]{p.Index,p.Editor};
      var x=elements.Select(c=>c.TranslatePoint(new Point(),p.Root).X).ToArray();
      NBSize();p.Root.UpdateLayout();
      for(int i=0;i<elements.Length;i++){
        var c=elements[i];if(!c.IsVisible)continue;
        var offset=new TranslateTransform();c.RenderTransform=offset;
        offset.X=Math.Max(-90,Math.Min(90,x[i]-c.TranslatePoint(new Point(),p.Root).X));
        Animate(offset,TranslateTransform.XProperty,0,205);
        c.Opacity=.55;Fade(c,1,185);
      }
    }
    void NBSize(){
      var p=NB;if(p.Root==null)return;
      double width=p.Win.ActualWidth>0?p.Win.ActualWidth:p.Win.Width;
      if(!p.RailAdjusted)p.RailWidth=Math.Round(Math.Min(246,196+Math.Max(0,width-1200)*.042));
      if(!p.ListAdjusted)p.ListWidth=Math.Round(Math.Min(378,264+Math.Max(0,width-1200)*.104));
      bool narrow=p.NavChoice<0||(p.NavChoice==0&&width<967);
      bool changed=narrow!=p.Compact;p.Compact=narrow;
      double nav=p.FocusMode?0:narrow?64:Math.Max(178,Math.Min(p.RailWidth,width-635));
      double mid=p.FocusMode?0:Math.Max(166,Math.Min(p.ListWidth,width-nav-421));
      p.Root.ColumnDefinitions[0].Width=new GridLength(nav);
      p.Root.ColumnDefinitions[1].Width=new GridLength(mid);
      p.Nav.Visibility=p.Index.Visibility=p.DividerB.Visibility=p.FocusMode?Visibility.Collapsed:Visibility.Visible;
      p.DividerA.Visibility=p.FocusMode||p.Compact?Visibility.Collapsed:Visibility.Visible;
      double pad=Math.Max(18,Math.Min(54,(width-nav-mid)*.04));
      p.Editor.Margin=M(pad,0,pad,0);
      NBResizeTitle(width-nav-mid-2*pad);
      if(changed)NBRail();
    }
    void NBLayout(){
      var p=NB;var root=p.Root=new Grid{Background=card};
      p.Win.Resources[typeof(ToolTip)]=ToolStyle();
      root.ColumnDefinitions.Add(new ColumnDefinition());root.ColumnDefinitions.Add(new ColumnDefinition());root.ColumnDefinitions.Add(new ColumnDefinition());
      Action<FrameworkElement,int> put=(el,i)=>{Grid.SetColumn(el,i);root.Children.Add(el);};
      p.Nav=new Border{Background=rail,ClipToBounds=true};
      p.Index=new Border{Background=paper,ClipToBounds=true};
      put(p.Nav,0);put(p.Index,1);
      put(p.DividerA=NBSplit(0),0);put(p.DividerB=NBSplit(1),1);
      var label=p.Category=NBLine("",16,ink,true);label.Margin=M(2,0,4);
      var total=p.CategoryCount=NBLine("",12.5,muted);total.FontFamily=Theme.Mono;total.Margin=M(9,2,0,0);
      var top=Bar(Dock(label,W.Controls.Dock.Left),total);top.Height=64;top.Background=Brushes.Transparent;NBCaption(top);
      var search=p.Search=Field("");search.Background=Brushes.Transparent;search.Padding=M(0);search.BorderThickness=new Thickness(0);
      search.MinHeight=0;search.Height=32;search.FontSize=13;search.VerticalContentAlignment=VerticalAlignment.Center;
      Hint(search,"在当前分类中搜索  Ctrl + F");
      var ghost=NBLine("搜索笔记",13,muted);ghost.IsHitTestVisible=false;ghost.Margin=M(2,0,1);
      var glass=Glyph("search",15,muted);glass.Margin=M(10,0,7);
      var clear=p.Clear=NBIcon("x","清空搜索",delegate{search.Clear();search.Focus();},muted,13,25);
      clear.Visibility=Visibility.Collapsed;
      var iconGrid=new Grid();iconGrid.Children.Add(search);iconGrid.Children.Add(ghost);
      var rim=new SolidColorBrush(((SolidColorBrush)line).Color);
      var searchbox=new Border{Background=card,BorderBrush=rim,BorderThickness=new Thickness(1),
        Child=Bar(Dock(glass,W.Controls.Dock.Left),Dock(clear,W.Controls.Dock.Right),iconGrid),CornerRadius=new CornerRadius(8)};
      searchbox.IsKeyboardFocusWithinChanged+=delegate{Tint(rim,searchbox.IsKeyboardFocusWithin?accent:line);};
      search.TextChanged+=delegate{
        ghost.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;
        clear.Visibility=search.Text!=""?Visibility.Visible:Visibility.Collapsed;
        if(p.Changing)return;
        p.SearchTimer.Stop();p.SearchTimer.Start();
      };
      var header=V(top,searchbox);header.Margin=M(17,0,17,12);
      p.Rows=V();p.Rows.Margin=M(9,0,5,9);p.Cards=NBScroll(p.Rows);p.Cards.Margin=M(0,0,5,0);
      p.Index.Child=Bar(Dock(header,W.Controls.Dock.Top),p.Cards);
      put(NBPaper(),2);p.Win.Content=root;NBSize();
    }
    void NBRail(){
      var p=NB;bool small=p.Compact;
      var brand=new Border{Background=Theme.Primary,CornerRadius=new CornerRadius(7),Width=26,Height=26,Margin=M(1,0,9),Child=Glyph("notebook-pen",16,Brushes.White)};
      var logo=H(brand,NBLine("轻记",17,ink,true));
      var fold=NBIcon(small?"panel-left-open":"panel-left-close",small?"展开导航":"折叠导航",NBCollapse);
      var head=Bar(Dock(fold,small?W.Controls.Dock.Left:W.Controls.Dock.Right),small?(UIElement)new Grid():logo);
      head.Height=64;head.Background=Brushes.Transparent;head.Margin=small?M(6,0):M(4,0,0);NBCaption(head);
      var plus=Glyph("plus",17,accent);plus.Margin=small?M(0):M(0,0,8);
      var shortcut=NBLine("Ctrl N",11.5,muted);
      Brush bg=card;
      var newNote=Btn(small?(UIElement)plus:Bar(Dock(shortcut,W.Controls.Dock.Right),H(plus,NBLine("新建笔记",13.5,accent,true))),
         NBNew,"新建笔记  Ctrl + N",bg,soft,small?0:12,35);
      newNote.HorizontalContentAlignment=small?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
      newNote.Margin=M(0,0,0,16);
      var groups=p.Groups=V();var counts=m.Tasks.Where(t=>t.Deleted=="").SelectMany(NBTags)
         .GroupBy(tag=>tag,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).ToList();
      Action<string,string,string,int> navItem=(key,icon,label,count)=>{
        bool active=key==p.Filter;
        Brush fg=active?accent:ink;
        var g=Glyph(icon,16,active?accent:muted);
        var number=NBLine(count.ToString(),12,active?accent:muted);
        number.FontFamily=Theme.Mono;
        var caption=NBLine(label,13.5,fg,active);caption.Margin=M(10,0,7);
        var button=Btn(small?(UIElement)g:Bar(Dock(g,W.Controls.Dock.Left),Dock(number,W.Controls.Dock.Right),caption),
          delegate{NBRoute(key);},label,active?soft:null,active?soft:hover,small?0:11,36);
        button.HorizontalContentAlignment=small?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
        button.Margin=M(0,0,0,3);groups.Children.Add(button);
      };
      string[] ids={"","star","todo","done","archive","trash"},icons={"files","star","clock","circle-check","archive","trash-2"};
      for(int i=0;i<ids.Length;i++){
        int n=m.Tasks.Count(t=>NBIn(t,ids[i]));if(ids[i]=="archive"&&n==0)continue;
        navItem(ids[i],icons[i],NBName(ids[i]),n);
      }
      if(!small){

        var label=NBLine("标签",12,muted,true);label.Margin=M(11,23,0,10);groups.Children.Add(label);
        foreach(var group in counts)navItem("#"+group.Key,"hash",group.Key,group.Count());
        if(counts.Count==0){
          var how=Txt("写下 #标签 自动归类",12,muted);how.LineHeight=21;how.Margin=M(11,2,7);groups.Children.Add(how);
        }
      }
      var mode=Glyph(Look.Dark?"sun":"moon",16,muted);mode.Margin=small?M(0):M(0,0,10);
      var theme=Btn(small?(UIElement)mode:H(mode,NBLine(Look.Dark?"浅色模式":"深色模式",13,muted)),NBSwitchTheme,"切换外观",null,null,small?0:11,36);
      theme.HorizontalContentAlignment=small?HorizontalAlignment.Center:HorizontalAlignment.Left;
      var backIcon=Glyph("chevron-left",16,muted);backIcon.Margin=small?M(0):M(0,0,10);
      var back=Btn(small?(UIElement)backIcon:H(backIcon,NBLine("返回桌面待办",13,muted)),p.Win.Close,
        "保存并返回桌面待办  Ctrl + W",null,null,small?0:11,36);
      back.HorizontalContentAlignment=small?HorizontalAlignment.Center:HorizontalAlignment.Left;
      var wrap=Bar(Dock(V(head,newNote),W.Controls.Dock.Top),Dock(V(theme,back),W.Controls.Dock.Bottom),NBScroll(groups));
      wrap.Margin=small?M(10,0,10,14):M(14,0,14,14);p.Nav.Child=wrap;
    }
    void NBSwitchTheme(){
      var p=NB;
      if(!NBSave(true)||!Commit(delegate{m.Dark=!m.Dark;}))return;
      p.SearchTimer.Stop();
      var task=NBCurrent();bool draft=p.Draft;string query=p.Search.Text;bool reading=p.ReadOnlyMode;
      int caret=p.Body.CaretIndex;double scroll=p.Body.VerticalOffset;
      RenderOptions();Refresh();p.Win.Background=card;
      NBLayout();p.Changing=true;p.Search.Text=query;p.Changing=false;
      NBBind(task,draft);NBUpdateIndex(true);
      p.Body.CaretIndex=Math.Min(caret,p.Body.Text.Length);p.Body.ScrollToVerticalOffset(scroll);
      if(reading)NBPreview();
      Arrive(p.Root,3,180);
    }
    void NBMenu(Button anchor,Todo task,bool useMouse=true){
      var menu=NBRowMenu(task);
      var face=anchor.Content as Grid;
      if(face!=null){
        var ring=new Border{IsHitTestVisible=false,BorderBrush=accent,BorderThickness=new Thickness(1),
          CornerRadius=new CornerRadius(Theme.Radius)};
        menu.Opened+=delegate{face.Children.Add(ring);};
        menu.Dismissed+=delegate{face.Children.Remove(ring);};
      }
      menu.PlacementTarget=anchor;menu.Placement=useMouse?PlacementMode.MousePoint:PlacementMode.Bottom;
      menu.IsOpen=true;
    }
    ActionMenu NBRowMenu(Todo task){
      var menu=ActionsMenu();
      Action<string,string,Brush,Action> add=(symbol,label,color,apply)=>{
        var icon=Glyph(symbol,15,color);icon.Margin=M(0,0,10);
        var entry=new MenuItem{Header=H(icon,NBLine(label,13,color))};
        System.Windows.Automation.AutomationProperties.SetName(entry,label);
        entry.Click+=delegate{
          if(NB==null||NB.Closed)return;
          NBPick(task.Id);
          if(NB.Id==task.Id)apply();
        };
        menu.Items.Add(entry);
      };
      add("focus","专注模式",ink,NBFocus);
      if(Logic.Live(task))add("clock-3","AI 识别时间",accent,delegate{
        if(NBSave(true))RecheckTime(task);
      });
      if(Logic.Live(task))add("sparkles","AI 拆分待办",accent,delegate{
        if(NBSave(true))RecognizeSaved(NB.Win,task);
      });
      if(task.Deleted=="")add("star",task.Starred?"取消收藏":"收藏",ink,NBStar);
      if(Logic.Live(task))add("arrow-down-to-line",task.Id==m.BottomTaskId?"取消置底":"始终置底",ink,delegate{ToggleBottom(task);});
      add(Logic.Live(task)?"circle-check":"rotate-ccw",Logic.Live(task)?"标为完成":"恢复待办",ink,delegate{NBChange(false);});
      if(task.Deleted=="")add("trash-2","移到已删除",danger,delegate{NBChange(true);});
      return menu;
    }
    FrameworkElement NBSectionLabel(string section,bool first){
      var label=NBLine(NBName(section),12.5,section=="todo"?accent:section=="done"?green:muted,true);
      var divider=Line(10);divider.VerticalAlignment=VerticalAlignment.Center;
      var header=Bar(Dock(label,W.Controls.Dock.Left),divider);
      header.Margin=M(10,first?3:13,11,7);
      return header;
    }
    FrameworkElement NBMarker(Todo t,string number,double width){
      FrameworkElement mark;
      if(number!=null){
        var digit=NBLine(number,13.5,accent,true);
        if(t.Id==m.BottomTaskId)digit.TextDecorations=TextDecorations.Underline;
        digit.FontFamily=Theme.Mono;digit.TextAlignment=TextAlignment.Center;
        mark=digit;
      }else if(Logic.Completed(t))mark=Glyph("circle-check",15,green);
      else if(t.Deleted!="")mark=Glyph("trash-2",14,muted);
      else if(t.Archived!="")mark=Glyph("archive",14,muted);
      else return null;
      return new Border{Child=mark,Width=width,Height=22,Margin=M(0,0,8),VerticalAlignment=VerticalAlignment.Top};
    }
    void NBUpdateIndex(bool reveal,List<Todo> items=null){
      var p=NB;
      NBRail();p.Shown=items??NBItems();
      p.Category.Text=NBName(p.Filter);p.CategoryCount.Text=p.Shown.Count.ToString();
      double off=p.Cards.VerticalOffset;p.Rows.Children.Clear();FrameworkElement selected=null;
      bool all=p.Filter=="",numbered=all||p.Filter=="todo";
      string section=null;
      double gutter=Math.Max(16,shownNumbers.Count.ToString().Length*8+1);
      foreach(var item in p.Shown){
        var t=item;
        if(all&&section!=NBSection(t)){
          bool first=section==null;
          section=NBSection(t);p.Rows.Children.Add(NBSectionLabel(section,first));
        }
        bool active=t.Id==p.Id,done=Logic.Completed(t);
        string number=numbered&&Logic.Live(t)?shownNumbers[t.Id]:null;
        var plain=ListTitle(t).Replace("\r"," ").Replace("\n"," ");
        var snippet=t.Note.Length>600?t.Note.Substring(0,600):t.Note;
        if(t.OriginalChars!=0)snippet=Regex.Replace(snippet,@"^#{1,6}\s+","");
        var summary=Regex.Replace(snippet.Trim(),@"\s+"," ");
        if(t.TimeState!="")summary=TimeStatus(t);
        if(summary==""&&t.Reminder!="")summary="提醒  "+Logic.ShortTime(t.Reminder);
        var title=NBLine(plain,14.5,done?green:Logic.CanEdit(t)?ink:muted,active||(!done&&summary!=""));
        title.LineHeight=22;title.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
        if(summary==""){title.TextWrapping=TextWrapping.Wrap;title.MaxHeight=44;}
        var stamp=NBLine(NBTime(t),11.8,muted);stamp.Margin=M(8);
        var heading=Bar(title);
        if(t.Starred&&t.Deleted==""){
          var star=Glyph("star",12,accent);star.Margin=M(6,5,0,0);
          star.VerticalAlignment=VerticalAlignment.Top;
          heading.Children.Insert(0,Dock(star,W.Controls.Dock.Right));
        }
        var content=V(heading);
        if(summary!=""){
          var sub=Bar(Dock(stamp,W.Controls.Dock.Right),NBLine(summary,13,muted));
          sub.Margin=M(0,5,0,0);content.Children.Add(sub);
        }else{
          stamp.Margin=M(8,4,0,0);stamp.VerticalAlignment=VerticalAlignment.Top;
          heading.Children.Insert(0,Dock(stamp,W.Controls.Dock.Right));
        }
        var mark=NBMarker(t,number,gutter);
        FrameworkElement block=mark==null?(FrameworkElement)content:Bar(Dock(mark,W.Controls.Dock.Left),content);
        block.Margin=M(mark==null?14:10,11,11,11);
        var face=new Grid();face.Children.Add(block);
        if(active)face.Children.Add(new Border{Width=3,Height=22,CornerRadius=new CornerRadius(2),
            Background=accent,HorizontalAlignment=HorizontalAlignment.Left});
        var hit=Btn(face,delegate{NBPick(t.Id);},null,active?soft:null,active?soft:hover,0,double.NaN);
        hit.HorizontalContentAlignment=HorizontalAlignment.Stretch;hit.Margin=M(0,0,0,3);hit.MinHeight=50;
        // Leave the title readable when the list is collapsed to its narrowest width.
        var tip=plain.Length>180?plain.Substring(0,180)+"…":plain;
        content.SizeChanged+=(sender,e)=>{
          if(!e.WidthChanged)return;
          bool compact=e.NewSize.Width<(stamp.Text.Length>6?166:132);
          stamp.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
          hit.ToolTip=compact?tip+"\n"+NBTime(t,true):plain.Length>10?tip:null;
        };
        hit.PreviewMouseRightButtonUp+=(sender,e)=>{e.Handled=true;NBMenu(hit,t);};
        hit.PreviewKeyDown+=(sender,e)=>{
          if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){
            e.Handled=true;NBMenu(hit,t,false);
          }
        };
        System.Windows.Automation.AutomationProperties.SetName(hit,(number!=null?"未完成 "+number:Logic.Status(t))+"，"+plain);
        p.Rows.Children.Add(hit);if(active)selected=hit;
      }
      if(p.Shown.Count==0){
        var empty=Glyph(p.Search.Text.Trim()!=""?"search-x":"files",22,muted);empty.Opacity=.65;
        empty.HorizontalAlignment=HorizontalAlignment.Center;empty.Margin=M(0,34);p.Rows.Children.Add(empty);
      }
      if(!reveal)p.Cards.ScrollToVerticalOffset(off);
      else if(selected==null||p.Shown[0].Id==p.Id)p.Cards.ScrollToTop();
      else selected.BringIntoView();
    }
  }
}
