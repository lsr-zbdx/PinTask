using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PinTask {
  public partial class Board {
    sealed class SizingEdge : Border {
      internal int X,Y;
      internal bool Corner{get{return X!=0&&Y!=0;}}
    }
    sealed class SizeDrag {
      internal SizingEdge Handle;
      internal Rect Original,Target,Area;
      internal Matrix ToDip;
      internal Point Pointer;
      internal double Zoom,NextZoom,HeightSetting,Scroll;
      internal bool Changed,Ending;
    }
    SizeDrag sizing;
    bool SizingBoard{get{return sizing!=null;}}
    readonly SizingEdge[] grips=new SizingEdge[8];

    void SetupBoardResize(){
      PreviewKeyDown+=(o,e)=>{
        if(!SizingBoard)return;
        e.Handled=true;
        if(e.Key==Key.Escape)EndBoardResize(false);
      };
      PreviewMouseDown+=(o,e)=>{if(SizingBoard)e.Handled=true;};
      Deactivated+=delegate{EndBoardResize(false);};
      IsVisibleChanged+=delegate{if(!IsVisible)EndBoardResize(false);};
      Closed+=delegate{EndBoardResize(false);};
    }
    void AddGrips(){
      int i=0;
      // A fully transparent pixel can be click-through in a layered window.
      var hit=new SolidColorBrush(Color.FromArgb(1,128,128,128));hit.Freeze();
      for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
        if(x==0&&y==0)continue;
        var edge=new SizingEdge{X=x,Y=y,Background=hit,IsHitTestVisible=!Look.PassClicks,
          HorizontalAlignment=x<0?HorizontalAlignment.Left:x>0?HorizontalAlignment.Right:HorizontalAlignment.Stretch,
          VerticalAlignment=y<0?VerticalAlignment.Top:y>0?VerticalAlignment.Bottom:VerticalAlignment.Stretch,
          Cursor=x==0?Cursors.SizeNS:y==0?Cursors.SizeWE:x==y?Cursors.SizeNWSE:Cursors.SizeNESW};
        Hint(edge,edge.Corner?"等比缩放窗口和文字":x!=0?"调整窗口宽度":"调整窗口高度");
        ToolTipService.SetPlacement(edge,System.Windows.Controls.Primitives.PlacementMode.Mouse);
        edge.MouseLeftButtonDown+=(o,e)=>{
          e.Handled=true;
          BeginBoardResize(edge);
        };
        edge.MouseMove+=(o,e)=>{
          if(!SizingBoard||sizing.Handle!=edge||e.LeftButton!=MouseButtonState.Pressed)return;
          e.Handled=true;TrackBoardResize(PointToScreen(e.GetPosition(this)));
        };
        edge.MouseLeftButtonUp+=(o,e)=>{
          if(!SizingBoard||sizing.Handle!=edge)return;
          e.Handled=true;TrackBoardResize(PointToScreen(e.GetPosition(this)));EndBoardResize(true);
        };
        edge.LostMouseCapture+=delegate{if(SizingBoard&&sizing.Handle==edge)EndBoardResize(false);};
        grips[i++]=edge;
        surface.Children.Add(edge);
      }
    }
    void SizeGrips(){
      double edge=9*BoardZoom+3,corner=Math.Max(15,9*BoardZoom+6);
      foreach(var g in grips){
        if(g.X!=0)g.Width=g.Corner?corner:edge;
        if(g.Y!=0)g.Height=g.Corner?corner:edge;
        if(!g.Corner)g.Margin=g.X==0?M(corner,0,corner):M(0,corner,0,corner);
      }
    }
    void BeginBoardResize(SizingEdge handle){
      if(SizingBoard||rightHeld||dragRow!=null||panel!=null||menuRow!=null||Look.PassClicks||
        Mouse.Captured!=null||!IsLoaded)return;
      var source=PresentationSource.FromVisual(this);
      if(source==null||!handle.CaptureMouse())return;
      toolsExit.Stop();
      var start=new Rect(Left,Top,ActualWidth,ActualHeight);
      sizing=new SizeDrag{Handle=handle,Original=start,Target=start,Area=WorkArea(),
        Pointer=PointToScreen(Mouse.GetPosition(this)),ToDip=source.CompositionTarget.TransformFromDevice,
        Zoom=BoardZoom,NextZoom=BoardZoom,HeightSetting=chosenHeight,Scroll=list.VerticalOffset};
      ToolTipService.SetIsEnabled(handle,false);
    }
    // Project the pointer onto the starting diagonal. Always calculate from the
    // original rectangle, so reversing direction does not accumulate rounding.
    static Rect SizeFromDrag(SizeDrag s,Vector delta,double minHeight,out double zoom){
      var r=s.Original;var a=s.Area;int x=s.Handle.X,y=s.Handle.Y;
      var maxW=Math.Min(a.Width-14,x<0?r.Right-a.Left+6:a.Right-r.Left+6);
      var maxH=Math.Min(a.Height,y<0?r.Bottom-a.Top+6:a.Bottom-r.Top+6);
      var w=r.Width;var h=r.Height;zoom=s.Zoom;
      if(s.Handle.Corner){
        double k=1+(delta.X*x*w+delta.Y*y*h)/(w*w+h*h);
        double upper=Math.Max(1,Math.Min(MaxZoom/zoom,Math.Min(maxW/w,maxH/h)));
        k=Math.Max(MinZoom/zoom,Math.Min(upper,k));
        w*=k;h*=k;zoom=Math.Max(MinZoom,Math.Min(MaxZoom,zoom*k));
      }else if(x!=0)w=Math.Max(BaseWidth*zoom,Math.Min(maxW,w+x*delta.X));
      else h=Math.Max(minHeight*zoom,Math.Min(maxH,h+y*delta.Y));
      return new Rect(x<0?r.Right-w:r.Left,y<0?r.Bottom-h:r.Top,w,h);
    }
    void TrackBoardResize(Point screen){
      var s=sizing;if(s==null)return;
      Vector delta=s.ToDip.Transform(screen-s.Pointer);
      if(!s.Changed&&Math.Abs(delta.X*s.Handle.X)<2&&Math.Abs(delta.Y*s.Handle.Y)<2)return;
      var min=BaseHeight+(toolsStrip.Visibility==Visibility.Visible?Theme.ToolsHeight:0);
      double z;
      var rect=SizeFromDrag(s,delta,min,out z);
      if(rect==s.Target)return;
      s.Target=rect;s.NextZoom=z;s.Changed=true;
      ApplyBoardSize(s.Area,rect.Width,rect.Height,z);
      Left=rect.Left;Top=rect.Top;
    }
    void EndBoardResize(bool accept){
      var s=sizing;if(s==null)return;
      if(s.Ending)return;
      s.Ending=true;
      if(s.Handle.IsMouseCaptured)s.Handle.ReleaseMouseCapture();
      sizing=null;
      ToolTipService.SetIsEnabled(s.Handle,true);
      if(!IsMouseOver)toolsExit.Start();
      if(!s.Changed)return;
      if(accept&&s.Target!=s.Original){
        RightAnchor=Left+Width;
        if(Commit(delegate{
          m.Left=Left;m.Top=Top;m.Positioned=true;
          if(s.Handle.X!=0){m.AutoWidth=false;m.Width=Width;}
          m.BoardHeight=chosenHeight;m.BoardScale=s.NextZoom;
        })){QueueInk();return;}
      }
      ApplyBoardSize(s.Area,s.Original.Width,s.HeightSetting,s.Zoom);
      Left=s.Original.Left;Top=s.Original.Top;RightAnchor=Left+Width;
      list.ScrollToVerticalOffset(s.Scroll);QueueInk();
    }
  }
}
