using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace PinTask {
  public partial class Board {
    // These transitions use the value that is visible at interruption, not the previous endpoint.
    static bool MotionOK {get{return SystemParameters.ClientAreaAnimation;}}
    static KeySpline Curve(){ return new KeySpline(.22,1,.36,1); }
    static void Animate(Animatable a,DependencyProperty prop,double dest,int millis) {
      double src=(double)a.GetValue(prop); a.BeginAnimation(prop,null);a.SetValue(prop,dest);
      if(!MotionOK||Math.Abs(src-dest)<.01)return;
      var frames=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
      frames.KeyFrames.Add(new LinearDoubleKeyFrame(src,KeyTime.FromTimeSpan(TimeSpan.Zero)));
      frames.KeyFrames.Add(new SplineDoubleKeyFrame(dest,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(millis)),Curve()));
      a.BeginAnimation(prop,frames,HandoffBehavior.SnapshotAndReplace);
    }
    static void Fade(UIElement target,double to,int ms=160){
      double start=target.Opacity;target.BeginAnimation(OpacityProperty,null);target.Opacity=to;
      if(!MotionOK||Math.Abs(start-to)<.01)return;
      target.BeginAnimation(OpacityProperty,new DoubleAnimation(start,to,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop},HandoffBehavior.SnapshotAndReplace);
    }
    static void Tint(SolidColorBrush brush,Brush other,int ms=160){
      var target=other as SolidColorBrush;if(target==null||brush.IsFrozen)return;
      var from=brush.Color;var end=target.Color;
      if(end.A==0)end=Color.FromArgb(0,from.R,from.G,from.B);
      if(from.A==0)from=Color.FromArgb(0,end.R,end.G,end.B);
      brush.BeginAnimation(SolidColorBrush.ColorProperty,null);brush.Color=end;
      if(!MotionOK||from==end)return;
      brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from,end,TimeSpan.FromMilliseconds(ms)){FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
    }
    void Arrive(UIElement target,int distance=9,int ms=210){
      if(testing||!MotionOK)return;
      var t=new TranslateTransform(0,distance);target.RenderTransform=t;
      Animate(t,TranslateTransform.YProperty,0,ms);target.Opacity=0.15;Fade(target,1,Math.Max(150,ms-40));
    }
    // Numbering is presentation only. Neither dragging nor renumbering edits the original text.
    double gripWidth;
    readonly Dictionary<string,string> shownNumbers=new Dictionary<string,string>();
    int MovableCount{get{return shownNumbers.Count-(shownNumbers.ContainsKey(m.BottomTaskId)?1:0);}}
    internal static string WrittenNumber(string title,bool legacy=false){return Logic.WrittenNumber(title,legacy);}
    void ReadNumbers(){
      shownNumbers.Clear();
      int i=0;
      foreach(var t in m.Tasks.Where(Logic.Live))shownNumbers[t.Id]=(++i).ToString();
      gripWidth=28+Math.Max(0,i.ToString().Length-2)*8;
    }
    string DisplayText(Todo t){return ListTitle(t);}
    string ListTitle(Todo t){return Logic.Title(t.Text,t.Origin=="旧版");}
    readonly List<Border> taskRows=new List<Border>();
    StackPanel lane;
    Border dragRow;
    FrameworkElement grip;
    int startIndex,dropIndex;
    double startY,scrollAtStart;
    bool sliding=false;
    DispatcherTimer edge;
    FrameworkElement MakeGrip(Todo task,int ix,Brush numberColor){
      bool fixedLast=task.Id==m.BottomTaskId;
      var num=Txt(shownNumbers[task.Id],13.5,numberColor);
      num.FontFamily=Theme.Mono;num.Margin=M(0,1,0);num.TextWrapping=TextWrapping.NoWrap;
      num.TextAlignment=TextAlignment.Center;num.VerticalAlignment=VerticalAlignment.Center;
      var drag=Glyph(fixedLast?"arrow-down-to-line":"grip-vertical",16,accent);drag.Opacity=0;
      var glyph=new Grid();glyph.Children.Add(num);glyph.Children.Add(drag);
      var hit=new Border{Background=Brushes.Transparent,Child=glyph,Width=gripWidth,Height=Theme.RowHeight,CornerRadius=new CornerRadius(7),Cursor=Cursors.SizeNS,Focusable=true};
      hit.FocusVisualStyle=KeyboardRing();
      Hint(hit,fixedLast?"始终置底  ·  右键可取消置底":"拖动编号调整位置  ·  Alt + ↑ / ↓");
      ToolTipService.SetPlacement(hit,System.Windows.Controls.Primitives.PlacementMode.Top);
      hit.MouseEnter+=delegate{Fade(num,0,120);Fade(drag,1,135);};
      hit.MouseLeave+=delegate{Fade(num,1,125);Fade(drag,0,125);};
      if(fixedLast){
        num.TextDecorations=TextDecorations.Underline;
        hit.Cursor=Cursors.Arrow;
        return hit;
      }
      hit.KeyDown+=(s,e)=>{
        var k=e.Key==Key.System?e.SystemKey:e.Key;
        if((Keyboard.Modifiers&ModifierKeys.Alt)==0||k!=Key.Up&&k!=Key.Down)return;
        e.Handled=true;int dest=ix+(k==Key.Up?-1:1);
        if(dest<0||dest>=MovableCount)return;
        MoveTask(task,dest-ix);var next=(FrameworkElement)taskRows[dest].Tag;next.Focus();next.BringIntoView();
      };
      hit.MouseLeftButtonDown+=(s,e)=>{
        e.Handled=true;if(dragRow!=null||ix>=taskRows.Count)return;hit.Focus();
        if(!hit.CaptureMouse())return;
        grip=hit;startIndex=dropIndex=ix;dragRow=taskRows[ix];startY=e.GetPosition(list).Y;scrollAtStart=list.VerticalOffset;sliding=false;
      };
      hit.MouseMove+=(s,e)=>{if(grip==hit){if(e.LeftButton==MouseButtonState.Released)EndReorder(false);else DragAt(e.GetPosition(list).Y);}};
      hit.MouseLeftButtonUp+=(s,e)=>{if(grip==hit){e.Handled=true;DragAt(e.GetPosition(list).Y);EndReorder(true);}};
      hit.LostMouseCapture+=delegate{if(grip==hit)EndReorder(false);};
      return hit;
    }
    void DragAt(double y){
      if(dragRow==null)return;
      double delta=y-startY+list.VerticalOffset-scrollAtStart;
      if(!sliding){
        if(Math.Abs(delta)<4)return;
        sliding=true;Panel.SetZIndex(dragRow,10);
        Tint((SolidColorBrush)dragRow.Background,soft);
        dragRow.BorderBrush=accent;dragRow.Cursor=Cursors.SizeNS;
        if(edge==null){
          edge=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(24)};
          edge.Tick+=delegate{
            if(grip==null||!grip.IsMouseCaptured||Mouse.LeftButton!=MouseButtonState.Pressed){EndReorder(false);return;}
            double yy=Mouse.GetPosition(list).Y;
            int d=yy<24?-1:yy>list.ActualHeight-24?1:0;
            if(d!=0&&list.ScrollableHeight>0){list.ScrollToVerticalOffset(list.VerticalOffset+10*d);DragAt(yy);}
          };
        }edge.Start();
      }
      double home=VisualTreeHelper.GetOffset(dragRow).Y;
      int count=MovableCount;
      double end=count==taskRows.Count?lane.ActualHeight:VisualTreeHelper.GetOffset(taskRows[count]).Y;
      double dy=Math.Max(-home,Math.Min(end-home-dragRow.ActualHeight,delta));
      var tr=(TranslateTransform)dragRow.RenderTransform;
      tr.BeginAnimation(TranslateTransform.YProperty,null);tr.Y=dy;
      int pos=startIndex;
      for(int i=0;i<count;i++){
        var r=taskRows[i];double mid=VisualTreeHelper.GetOffset(r).Y+r.ActualHeight/2;
        if(i<startIndex&&home+dy<mid)pos=Math.Min(pos,i);
        if(i>startIndex&&home+dy+dragRow.ActualHeight>mid)pos=i;
      }
      if(pos==dropIndex)return;
      dropIndex=pos;
      for(int i=0;i<taskRows.Count;i++){
        if(i==startIndex)continue;
        double nudge=i>startIndex&&i<=dropIndex?-dragRow.ActualHeight:i<startIndex&&i>=dropIndex?dragRow.ActualHeight:0;
        Animate((TranslateTransform)taskRows[i].RenderTransform,TranslateTransform.YProperty,nudge,185);
      }
    }
    void EndReorder(bool accept){
      if(edge!=null)edge.Stop();
      if(dragRow==null)return;
      var row=dragRow;var sender=grip;dragRow=null;grip=null;
      if(sender.IsMouseCaptured)sender.ReleaseMouseCapture();
      row.Cursor=null;row.BorderBrush=Brushes.Transparent;
      if(!sliding)return;
      sliding=false;
      Panel.SetZIndex(row,0);Tint((SolidColorBrush)row.Background,Brushes.Transparent);
      if(!accept||startIndex==dropIndex){
        foreach(var r in taskRows)Animate((TranslateTransform)r.RenderTransform,TranslateTransform.YProperty,0,200);
        return;
      }
      var active=m.Tasks.Where(Logic.Live).ToList();
      var before=new Dictionary<string,double>();
      for(int i=0;i<taskRows.Count;i++)before[active[i].Id]=taskRows[i].TranslatePoint(new Point(),lane).Y;
      if(!Commit(delegate{Logic.Move(m,active[startIndex].Id,dropIndex);})){Refresh();return;}
      Refresh();list.UpdateLayout();
      var ordered=m.Tasks.Where(Logic.Live).ToList();
      for(int i=0;i<taskRows.Count;i++){
        var move=(TranslateTransform)taskRows[i].RenderTransform;
        move.Y=before[ordered[i].Id]-VisualTreeHelper.GetOffset(taskRows[i]).Y;
        Animate(move,TranslateTransform.YProperty,0,210);
      }
    }
  }
}
