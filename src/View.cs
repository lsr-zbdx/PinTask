using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Interop;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Linq;
using System.Windows.Automation;
using Forms=System.Windows.Forms;
using W=System.Windows;
namespace PinTask {
  public partial class Board {
    Brush ink,muted,accent,hover,line,paper,card,danger,soft,green,rail;
    Model preview;
    Model Look{get{return preview??m;}}
    ScrollViewer list;
    Grid surface;
    DispatcherTimer tipClock;
    Popup tip;
    static SolidColorBrush B(string hex){
      var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();return b;
    }
    void RenderOptions(){
      FontFamily=Theme.UI;FontSize=14;
      TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
      bool d=Look.Dark;menuStyle=null;focusRing=null;rail=B(d?"16181C":"F2F3F5");
      ink=B(d?"EBEDF2":"202329");muted=B(d?"A9AFBA":"656B76");accent=B(d?"A9BBF6":"435C9D");
      paper=B(d?"1B1D21":"FAFAFA");card=B(d?"212429":"FFFFFF");
      line=B(d?"34383F":"E4E6E9");hover=B(d?"2A2D33":"EFF1F4");soft=B(d?"2B3651":"E9EEF9");
      danger=B(d?"FF9D95":"B43E36");green=B(d?"87CFAC":"247354");Topmost=Look.Pinned;
      Resources[typeof(ToolTip)]=ToolStyle();
    }
    static Thickness M(double a,double b=0,double c=0,double d=0){return new Thickness(a,b,c,d);}
    TextBlock Txt(string value,double size=14,Brush color=null,bool bold=false){
      return new TextBlock{Text=value,FontSize=size,Foreground=color??ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
        TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
    }
    FrameworkElement Ico(string code,double size=15,Brush color=null){
      string name; return Glyph(Theme.Symbols.TryGetValue(code,out name)?name:code,size,color);
    }
    StackPanel H(params UIElement[] children){
      var box=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
      foreach(var c in children)box.Children.Add(c);return box;
    }
    StackPanel V(params UIElement[] children){
      var box=new StackPanel();foreach(var c in children)box.Children.Add(c);return box;
    }
    static T Dock<T>(T item,Dock side) where T:UIElement{DockPanel.SetDock(item,side);return item;}
    DockPanel Bar(params UIElement[] children){
      var b=new DockPanel{LastChildFill=true};foreach(var c in children)b.Children.Add(c);return b;
    }
    Border Line(double left=0){return new Border{Height=1,Background=line,Margin=M(left)};}
    static void Hint(FrameworkElement v,string label){
      v.ToolTip=label;AutomationProperties.SetName(v,label);
      ToolTipService.SetInitialShowDelay(v,720);ToolTipService.SetBetweenShowDelay(v,65);
      ToolTipService.SetShowDuration(v,2600);ToolTipService.SetShowsToolTipOnKeyboardFocus(v,false);
    }
    static ControlTemplate buttonChrome;
    static ControlTemplate ButtonChrome(){
      if(buttonChrome!=null)return buttonChrome;
      var f=new FrameworkElementFactory(typeof(Border));f.SetValue(Border.CornerRadiusProperty,new CornerRadius(Theme.Radius));
      f.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
      f.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
      var p=new FrameworkElementFactory(typeof(ContentPresenter));p.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
      p.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
      f.AppendChild(p);
      return buttonChrome=new ControlTemplate(typeof(Button)){VisualTree=f};
    }
    Button Btn(UIElement content,Action act,string hint=null,Brush bg=null,Brush over=null,double padding=8,double height=32){
      var b=new Button{Content=content,Padding=M(padding,0,padding),Background=bg??Brushes.Transparent,BorderThickness=new Thickness(0),Height=height,Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,Template=ButtonChrome()};
      b.FocusVisualStyle=KeyboardRing();
      var fill=new SolidColorBrush(((SolidColorBrush)(bg??Brushes.Transparent)).Color);b.Background=fill;
      b.MouseEnter+=delegate{Tint(fill,over??hover);};b.MouseLeave+=delegate{Tint(fill,bg??Brushes.Transparent);};
      var pressure=new ScaleTransform(1,1);
      b.RenderTransformOrigin=new Point(.5,.5);b.RenderTransform=pressure;
      Action<double> press=q=>{if(b.ActualWidth>180)return;Animate(pressure,ScaleTransform.ScaleXProperty,q,q<1?90:140);Animate(pressure,ScaleTransform.ScaleYProperty,q,q<1?90:140);};
      b.PreviewMouseLeftButtonDown+=delegate{press(.96);};
      b.LostMouseCapture+=delegate{press(1);};b.PreviewMouseLeftButtonUp+=delegate{press(1);};b.MouseLeave+=delegate{press(1);};
      b.IsEnabledChanged+=delegate{b.Opacity=b.IsEnabled?1:0.46;};
      if(hint!=null){
        Hint(b,hint);var label=content as TextBlock;
        if(label!=null&&label.Text==hint)b.ToolTip=null;
      }
      if(act!=null)b.Click+=delegate{act();};
      return b;
    }
    Button ActionKey(string label,Action act){return Btn(Txt(label,13,Brushes.White,true),act,label,Theme.Primary,Theme.Pressed,20,38);}
    Button Link(string label,Action act,Brush color=null){return Btn(Txt(label,13,color??muted),act,label);}
    Button WithIcon(string code,string label,Action act,string help,bool active=false){
      var col=active?accent:muted;var a=Ico(code,14,col);a.Margin=M(0,0,6);
      return Btn(H(a,Txt(label,13,col,true)),act,help,active?soft:null,hover,9,30);
    }
    Border Frame(UIElement child,bool floating=false){
      var bg=((SolidColorBrush)(floating?paper:card)).Clone();bg.Opacity=floating?Math.Max(.005,Look.Opacity):1;
      return new Border{Margin=new Thickness(9),Child=child,Background=bg,BorderBrush=line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(floating?11:12),
        Effect=new DropShadowEffect{BlurRadius=14,ShadowDepth=2,Direction=270,Color=Color.FromRgb(16,20,32),Opacity=0.13}};
    }
    void MakeDrag(FrameworkElement element,Window win){
      element.Cursor=Cursors.SizeAll;
      element.MouseLeftButtonDown+=(o,e)=>{
        if(e.ButtonState!=MouseButtonState.Pressed||!win.IsVisible)return;
        e.Handled=true;
        try{win.DragMove();}catch(InvalidOperationException){}
      };
    }
    DateTime lastTick=DateTime.MinValue; double RightAnchor=double.NaN;
    Rect WorkArea(){
      var ps=PresentationSource.FromVisual(this);
      if(ps==null || !m.Positioned&&!IsLoaded)return SystemParameters.WorkArea;
      var mat=ps.CompositionTarget.TransformToDevice;
      var r=Forms.Screen.FromPoint(new System.Drawing.Point((int)((Left+Width/2)*mat.M11),(int)((Top+40)*mat.M22))).WorkingArea;
      return new Rect(r.Left/mat.M11,r.Top/mat.M22,r.Width/mat.M11,r.Height/mat.M22);
    }
    void Fit(bool loaded){
      var a=WorkArea();
      if(!loaded&&!m.Positioned){
        var ps=PresentationSource.FromVisual(this);
        if(ps!=null){
          var mat=ps.CompositionTarget.TransformToDevice;
          var screen=Forms.Screen.AllScreens.OrderByDescending(sc=>sc.WorkingArea.Right).First().WorkingArea;
          a=new Rect(screen.Left/mat.M11,screen.Top/mat.M22,screen.Width/mat.M11,screen.Height/mat.M22);
        }
        Left=a.Right-Width-12;Top=a.Top+58;
      }
      if(!loaded)ApplyBoardSize(a,Look.AutoWidth?NaturalWidth()*Look.BoardScale:Look.Width,Look.BoardHeight,Look.BoardScale);
      else if(Width>MaxBoardWidth(a))Width=MaxBoardWidth(a);
      SetBoardHeights(a);
      UpdateLayout();
      double reserve=ReserveForTools();
      Left=Math.Max(a.Left-6,Math.Min(Left,a.Right-Width+6));
      Top=Math.Max(a.Top-6,Math.Min(Top,a.Bottom-ActualHeight-reserve+6));RightAnchor=Left+Width;
    }
    void Refresh(){
      EndBoardResize(false);
      EndBoardMove(false);
      if(tip!=null)tip.IsOpen=false;
      EndReorder(false);
      var offset=list==null?0:list.VerticalOffset;
      Draw();Fit(true);list.ScrollToVerticalOffset(offset);
    }
    void Draw(){
      ReadNumbers();taskRows.Clear();labels.Clear();var active=m.Tasks.Where(Logic.Live).ToList();
      var current=IsLoaded?WorkArea():SystemParameters.WorkArea;
      bool keepRight=IsLoaded&&Left+Width/2>current.Left+current.Width/2;
      var rows=V();lane=rows;int k=0;
      foreach(var todo in active){
        var row=Row(todo,k++);taskRows.Add(row);rows.Children.Add(row);
      }
      if(active.Count==0){
        var all=m.Tasks.Any(t=>t.Done!=""&&t.Deleted=="");
        var dot=Glyph(all?"circle-check":"list-todo",18,all?green:accent);dot.Margin=M(0,0,9);
        var empty=H(dot,Txt(all?"全部完成":"写下第一件事",14,ink,true));
        var choice=Btn(empty,delegate{Edit(null);},"新增待办  Ctrl + N",null,hover,12,45);
        if(!Look.PassClicks)rows.Children.Add(choice);
        else {empty=H(Glyph("circle-check",16,green),Txt("  暂无待办",14,ink));empty.Margin=new Thickness(10);rows.Children.Add(empty);}
      }
      list=new ScrollViewer{Content=rows,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MinHeight=BaseHeight-20,Padding=M(6,7,6,7),Focusable=false,PanningMode=PanningMode.VerticalOnly};
      NBScrollStyle(list);list.ScrollChanged+=delegate{QueueInk();};
      BuildBoardFrame();
      if(!IsLoaded){Left=m.Positioned?m.Left:current.Right-Width-16;Top=m.Positioned?m.Top:current.Top+58;}
      else if(keepRight&&!double.IsNaN(RightAnchor))Left=RightAnchor-Width;
      Content=surface;UpdateOverlay();
    }
    double TextExtent(TextBlock title){
      var measure=Txt(title.Text,title.FontSize);measure.FontFamily=FontFamily;
      TextOptions.SetTextFormattingMode(measure,TextOptions.GetTextFormattingMode(title));
      measure.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      return Math.Ceiling(measure.DesiredSize.Width);
    }
    sealed class TaskLine : Border { internal Action OpenActions; }
    Border menuRow;
    Border Row(Todo t,int ix){
      bool fixedLast=t.Id==m.BottomTaskId;
      var type=new InkRow{DefaultMeta=t.Notified==""?accent:muted,DefaultTick=B(Look.Dark?"989DA8":"8B909B")};
      type.Text=((SolidColorBrush)ink).Clone();type.Number=((SolidColorBrush)muted).Clone();
      type.Meta=((SolidColorBrush)type.DefaultMeta).Clone();type.Tick=((SolidColorBrush)type.DefaultTick).Clone();
      labels.Add(type);
      var check=new Ellipse{Height=18,Width=18,Stroke=type.Tick,StrokeThickness=1.35,Fill=Brushes.Transparent};
      var tick=Glyph("check",12,green);tick.Opacity=.85;var icon=new Grid();
      icon.Children.Add(check);icon.Children.Add(tick);
      var done=Btn(icon,delegate{if((DateTime.UtcNow-lastTick).TotalMilliseconds<300)return;lastTick=DateTime.UtcNow;SetStatus(t,"完成");},"标为完成，之后可在历史中恢复",null,Brushes.Transparent,8,34);
      done.VerticalAlignment=VerticalAlignment.Top;done.Margin=M(0,3,1);done.Opacity=0;done.IsHitTestVisible=false;
      done.MouseEnter+=delegate{check.Stroke=green;check.Fill=card;Fade(tick,1,125);};
      done.MouseLeave+=delegate{check.Stroke=type.Tick;check.Fill=Brushes.Transparent;Fade(tick,.85,130);};
      var title=type.Title=Txt(ListTitle(t),Theme.BoardText,type.Text);
      title.LineHeight=Theme.LineHeight;title.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
      var body=V(title);body.Margin=M(5,7,0,8);body.VerticalAlignment=VerticalAlignment.Center;
      StackPanel info=null;
      if(BoardTime(t)!=""){
        info=H(Glyph(t.TimeState!=""?"sparkles":"bell",12.5,type.Meta),Txt("  "+BoardTime(t),12,type.Meta));
        info.Margin=M(0,4);body.Children.Add(info);
      }
      var edit=Btn(body,delegate{Edit(t);},null,null,Brushes.Transparent,0,double.NaN);
      edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;edit.MinHeight=Theme.RowHeight-2;
      var summary=t.Note.Length>180?t.Note.Substring(0,180)+"…":t.Note;
      Hint(edit,"编辑 "+ListTitle(t));
      if(TimeTip(t)!="")summary=TimeTip(t)+(summary==""?"":"\n"+summary);
      if(fixedLast)summary="始终置底  ·  右键可取消置底"+(summary==""?"":"\n"+summary);
      edit.ToolTip=summary!=""?summary:null;
      ToolTipService.SetPlacement(edit,PlacementMode.Top);
      var dots=Btn(Glyph("ellipsis",16),null,"更多操作",null,line,4,26);
      dots.Opacity=0;dots.Margin=M(0,0,0);dots.VerticalAlignment=VerticalAlignment.Center;
      var hand=MakeGrip(t,ix,type.Number);hand.VerticalAlignment=VerticalAlignment.Top;
      if(Look.PassClicks){done.Visibility=dots.Visibility=Visibility.Collapsed;hand.Focusable=false;}
      type.SetSpacing=amount=>{
        var height=Theme.RowHeight-10*amount;
        // Fractional advances preserve the font's own spacing. Display-mode
        // rounding inserts an extra half pixel for every Han character at 15.5.
        TextOptions.SetTextFormattingMode(body,amount>0?TextFormattingMode.Ideal:TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(body,amount>0?TextRenderingMode.Grayscale:TextRenderingMode.Auto);
        TextOptions.SetTextHintingMode(body,amount>0?TextHintingMode.Animated:TextHintingMode.Fixed);
        title.LineHeight=Theme.LineHeight-4*amount;
        body.Margin=M(5-3*amount,7-2.5*amount,0,8-2.5*amount);
        if(info!=null)info.Margin=M(0,4-2*amount);
        hand.Width=gripWidth-4*amount;hand.Height=height;
        edit.MinHeight=height-2;
        done.Height=34-7*amount;done.Margin=M(0,3-1.5*amount,1);
      };
      var content=Bar(Dock(hand,W.Controls.Dock.Left),Dock(done,W.Controls.Dock.Right),edit);
      var tile=new Grid();tile.Children.Add(content);
      // The overflow button only occupies unused space. A right-click always opens the same menu.
      dots.HorizontalAlignment=HorizontalAlignment.Right;dots.Margin=M(0,0,36);
      dots.IsHitTestVisible=false;dots.IsTabStop=false;dots.Visibility=Visibility.Collapsed;
      tile.Children.Add(dots);
      var bg=new SolidColorBrush(Colors.Transparent);
      var row=new TaskLine{Tag=hand,RenderTransform=new TranslateTransform(),CornerRadius=new CornerRadius(7),Background=bg,BorderThickness=new Thickness(1),BorderBrush=Brushes.Transparent,Child=tile};
      Action update=null;
      Action<FrameworkElement,bool> open=(target,pointer)=>{
        var menu=ActionsMenu();
        Action<string,string,Action,bool> entry=(s,symbol,a,enable)=>{
          var color=s=="移到已删除"?danger:ink;
          var mark=Glyph(symbol,15,color);mark.Margin=M(0,0,10);
          var item=new MenuItem{Header=H(mark,Txt(s,13,color)),IsEnabled=enable,Foreground=color};
          AutomationProperties.SetName(item,s);
          item.Click+=delegate{a();};menu.Items.Add(item);
        };
        entry("编辑与提醒","pencil",delegate{Edit(t);},true);
        entry("AI 识别时间","clock-3",delegate{RecheckTime(t);},true);
        entry("AI 拆分待办","sparkles",delegate{RecognizeSaved(this,t);},true);
        entry("标为完成","circle-check",delegate{SetStatus(t,"完成");},true);
        menu.Items.Add(new Separator());
        entry(fixedLast?"取消置底":"始终置底","arrow-down-to-line",delegate{ToggleBottom(t);},true);
        entry("移到最上面","arrow-up-to-line",delegate{MoveTask(t,0);list.ScrollToTop();},!fixedLast&&ix>0);
        entry("上移","arrow-up",delegate{MoveTask(t,-1);},!fixedLast&&ix>0);
        entry("下移","arrow-down",delegate{MoveTask(t,1);},ix<MovableCount-1);
        menu.Items.Add(new Separator());entry("移到已删除","trash-2",delegate{SetStatus(t,"删除");},true);
        menu.Opened+=delegate{menuRow=row;row.BorderBrush=accent;update();};
        menu.Dismissed+=delegate{
          if(menuRow!=row)return;
          menuRow=null;row.BorderBrush=Brushes.Transparent;update();
          if(!IsMouseOver)toolsExit.Start();
        };
        menu.PlacementTarget=target;menu.Placement=pointer?PlacementMode.MousePoint:PlacementMode.Bottom;menu.IsOpen=true;
      };
      row.OpenActions=delegate{open(row,true);};
      dots.Click+=delegate{open(dots,false);};
      update=delegate{
        if(dragRow!=null||Look.PassClicks)return;
        bool selected=menuRow==row;
        bool active=selected||menuRow==null&&(row.IsMouseOver||keyboardNav&&row.IsKeyboardFocusWithin);
        if(active){
          type.Restore(ink,muted);
          bool spare=title.ActualHeight<=title.LineHeight+1&&title.ActualWidth>150&&
            TextExtent(title)<title.ActualWidth-31;
          dots.Visibility=spare?Visibility.Visible:Visibility.Collapsed;
        }
        Tint(bg,selected?soft:active?hover:Brushes.Transparent,active?125:150);
        dots.IsHitTestVisible=done.IsHitTestVisible=active;
        Fade(done,active?1:0,130);Fade(dots,active?1:0,135);
      };
      row.MouseEnter+=delegate{update();};row.MouseLeave+=delegate{update();};
      row.IsKeyboardFocusWithinChanged+=delegate{update();};
      row.KeyDown+=(o,e)=>{
        if(e.Key==Key.Apps||e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift){e.Handled=true;open(edit,false);}
      };
      return row;
    }
    void Notice(string value,Action undo){
      if(testing)return;
      if(tipClock!=null)tipClock.Stop();if(tip!=null)tip.IsOpen=false;
      var content=H(Txt(value,12,Brushes.White),Btn(Txt("撤销",12,B("BBC6FF"),true),delegate{tip.IsOpen=false;undo();},"撤销  Ctrl + Z",null,B("43454C"),8,26));
      tip=new Popup{PlacementTarget=surface,Placement=PlacementMode.Bottom,HorizontalOffset=12,VerticalOffset=-6,
        StaysOpen=true,AllowsTransparency=true,Child=new Border{Background=B("292B32"),CornerRadius=new CornerRadius(8),Padding=M(11,3,4,3),Child=content}};
      tip.IsOpen=true;tipClock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};tipClock.Tick+=delegate{tipClock.Stop();tip.IsOpen=false;};tipClock.Start();
    }
  }
}
