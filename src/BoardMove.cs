using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PinTask {
  public partial class Board {
    const int HoldToMoveMs=220;
    readonly DispatcherTimer moveDelay=new DispatcherTimer(DispatcherPriority.Input);
    Point initialWindow,pressInWindow,pressScreen;
    bool rightHeld,positionChanged;
    TaskLine pressedLine;

    void SetupBoardMove(){
      // A dismissal takes precedence over a new right-button gesture.
      MenuDismissal.Attach(this);
      moveDelay.Interval=TimeSpan.FromMilliseconds(HoldToMoveMs);
      moveDelay.Tick+=delegate{
        moveDelay.Stop();
        if(!rightHeld)return;
        if(IsMouseCaptured&&Mouse.RightButton==MouseButtonState.Pressed)ArmBoardMove();
        else EndBoardMove(false);
      };
      PreviewMouseDown+=(o,e)=>{
        if(rightHeld||SizingBoard){e.Handled=true;return;}
        if(e.ChangedButton!=MouseButton.Right||panel!=null||Look.PassClicks||menuRow!=null||
           dragRow!=null||Mouse.Captured!=null||e.LeftButton==MouseButtonState.Pressed)return;
        e.Handled=true;
        var node=e.OriginalSource as DependencyObject;
        while(node is Visual&&!(node is TaskLine)&&node!=this)node=VisualTreeHelper.GetParent(node);
        BeginBoardMove(node as TaskLine);
      };
      PreviewMouseMove+=(o,e)=>{
        if(!rightHeld||e.RightButton!=MouseButtonState.Pressed)return;
        e.Handled=true;
        TrackBoardMove(PointToScreen(e.GetPosition(this)));
      };
      PreviewMouseUp+=(o,e)=>{
        if(!rightHeld||e.ChangedButton!=MouseButton.Right)return;
        e.Handled=true;
        TrackBoardMove(PointToScreen(e.GetPosition(this)));
        EndBoardMove(true);
      };
      PreviewKeyDown+=(o,e)=>{
        if(!rightHeld)return;
        e.Handled=true;
        if(e.Key==Key.Escape)EndBoardMove(false);
      };
      LostMouseCapture+=delegate{if(rightHeld&&!IsMouseCaptured)EndBoardMove(false);};
      Deactivated+=delegate{EndBoardMove(false);};
      IsVisibleChanged+=delegate{if(!IsVisible)EndBoardMove(false);};
      Closed+=delegate{EndBoardMove(false);};
    }
    void BeginBoardMove(TaskLine line){
      if(!Mouse.Capture(this,CaptureMode.SubTree))return;
      rightHeld=true;pressedLine=line;positionChanged=false;
      initialWindow=new Point(Left,Top);pressInWindow=Mouse.GetPosition(this);pressScreen=PointToScreen(pressInWindow);
      moveDelay.Start();
    }
    void ArmBoardMove(){
      if(!rightHeld||movingBoard)return;
      moveDelay.Stop();movingBoard=true;toolsExit.Stop();
      Cursor=Cursors.SizeAll;ForceCursor=true;
    }
    void TrackBoardMove(Point screen){
      if(!rightHeld)return;
      var source=PresentationSource.FromVisual(this);
      if(source==null){EndBoardMove(false);return;}
      // Keep the original grab point in logical units across monitor DPI changes.
      var toLogical=source.CompositionTarget.TransformFromDevice;
      if(!positionChanged){
        var delta=toLogical.Transform(screen-pressScreen);
        if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&
           Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;
        ArmBoardMove();positionChanged=true;
      }
      Point cursor=toLogical.Transform(screen);
      Left=cursor.X-pressInWindow.X;
      Top=cursor.Y-pressInWindow.Y;
    }
    void EndBoardMove(bool accept){
      if(!rightHeld)return;
      moveDelay.Stop();
      var click=accept&&!movingBoard?pressedLine:null;
      bool moved=positionChanged;
      rightHeld=movingBoard=positionChanged=false;pressedLine=null;
      ForceCursor=false;ClearValue(CursorProperty);
      if(IsMouseCaptured)ReleaseMouseCapture();
      if(!IsMouseOver)toolsExit.Start();
      if(moved){
        if(accept){
          Fit(true);
          if((Left!=initialWindow.X||Top!=initialWindow.Y)&&
             !Commit(delegate{m.Left=Left;m.Top=Top;m.Positioned=true;}))accept=false;
        }
        if(!accept){Left=initialWindow.X;Top=initialWindow.Y;RightAnchor=Left+Width;}
        QueueInk();
      }
      if(click!=null&&click.IsVisible&&panel==null&&!Look.PassClicks)click.OpenActions();
    }
  }
}
