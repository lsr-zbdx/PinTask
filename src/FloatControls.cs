using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
namespace PinTask {
  public partial class Board {
    [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    const int passKeyId=0x5110;
    HwndSource source;
    bool hotkey;
    DispatcherTimer contrastClock;
    sealed class InkRow {
      public TextBlock Title;
      public Action<double> SetSpacing;
      public SolidColorBrush Text,Number,Meta,Tick;
      public Brush DefaultMeta,DefaultTick;
      public Color? Last;
      public void Restore(Brush normal,Brush secondary){
        Text.Color=((SolidColorBrush)normal).Color;Number.Color=((SolidColorBrush)secondary).Color;
        Meta.Color=((SolidColorBrush)DefaultMeta).Color;Tick.Color=((SolidColorBrush)DefaultTick).Color;
        Last=null;
      }
    }
    readonly List<InkRow> labels=new List<InkRow>();
    void StartOverlay(){
      source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
      source.AddHook(ReceiveKey);
      hotkey=RegisterHotKey(source.Handle,passKeyId,0x4003,0x54);
      contrastClock=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(660)};
      contrastClock.Tick+=delegate{Recolor();};
      IsVisibleChanged+=delegate{if(IsVisible)ApplyPass();UpdateOverlay();};
      StateChanged+=delegate{UpdateOverlay();};
      ApplyPass();UpdateOverlay();
    }
    void StopOverlay(){
      if(contrastClock!=null){contrastClock.Stop();contrastClock=null;}
      if(source!=null&&!source.IsDisposed){
        if(hotkey)UnregisterHotKey(source.Handle,passKeyId);
        source.RemoveHook(ReceiveKey);
      }
    }
    IntPtr ReceiveKey(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
      if(msg==0x312&&w.ToInt32()==passKeyId){
        handled=true;Dispatcher.BeginInvoke(new Action(TogglePass));
      }
      return IntPtr.Zero;
    }
    string PassHint(){return hotkey||testing?"Ctrl + Alt + T 或单击托盘图标恢复点击":"单击托盘图标或双击桌面快捷方式恢复点击";}
    void TogglePass(){
      if(panel!=null){RestoreWindow(panel);return;}
      if(!IsVisible){Reveal();return;}
      SetPass(!m.PassClicks);
    }
    void SetPass(bool enable){
      if(enable==m.PassClicks)return;
      EndBoardResize(false);EndBoardMove(false);
      if(!Commit(delegate{m.PassClicks=enable;}))return;
      ApplyPass();Refresh();
    }
    void ApplyPass(){
      if(testing||!IsLoaded)return;
      if(!Overlay.PassThrough(this,m.PassClicks)&&m.PassClicks){
        m.PassClicks=false;Overlay.PassThrough(this,false);
        Dispatcher.BeginInvoke(new Action(Refresh));
      }
      if(tray!=null)tray.Text=m.PassClicks?"轻记待办 · 点击恢复操作":"轻记待办";
    }
    bool Adaptive{get{return Look.AdaptiveInk&&Look.Opacity<.85;}}
    bool inkQueued,inkBusy,inkAgain;
    void QueueInk(){
      if(!Adaptive||inkQueued||contrastClock==null||!IsVisible)return;
      inkQueued=true;
      Dispatcher.BeginInvoke(new Action(delegate{inkQueued=false;Recolor();}),DispatcherPriority.ContextIdle);
    }
    void UpdateOverlay(){
      var frame=surface.Children[0] as Border;
      if(frame!=null){
        var brush=((SolidColorBrush)paper).Clone();brush.Opacity=Look.PassClicks?Look.Opacity:Math.Max(.005,Look.Opacity);
        frame.Background=brush;var rim=((SolidColorBrush)line).Clone();
        rim.Opacity=Look.Opacity<.58?0:Look.Opacity<.9?.26:.8;frame.BorderBrush=rim;
        if(frameShadow!=null)((System.Windows.Media.Effects.DropShadowEffect)frameShadow).Opacity=Look.Opacity<.58?0:.085;
      }
      if(contrastClock==null)return;
      if(Adaptive&&IsVisible&&WindowState!=WindowState.Minimized){contrastClock.Start();QueueInk();}
      else {
        contrastClock.Stop();
        foreach(var row in labels)if(row.Last.HasValue)row.Restore(ink,muted);
      }
    }
    bool CanReadInk(){
      return contrastClock!=null&&Adaptive&&IsLoaded&&IsVisible&&WindowState!=WindowState.Minimized&&
        !SizingBoard&&!movingBoard&&dragRow==null&&list.IsArrangeValid&&labels.Count>0&&labels.Count==taskRows.Count;
    }
    async void Recolor(){
      if(!CanReadInk())return;
      if(inkBusy){inkAgain=true;return;}
      var view=surface;
      var offset=list.VerticalOffset;
      var origin=PointToScreen(new Point());
      var size=RenderSize;
      var opacity=Look.Opacity;
      var visible=new List<int>();var positions=new List<Point>();
      var scrollTop=list.TranslatePoint(new Point(),this).Y;
      var scrollBottom=list.TranslatePoint(new Point(0,list.ActualHeight),this).Y;
      var zoom=BoardZoom;
      for(int i=0;i<labels.Count;i++){
        var row=labels[i];if(!row.Title.IsVisible)continue;
        var point=row.Title.TranslatePoint(new Point(Math.Min(48,row.Title.ActualWidth*.5),-4),this);
        if(point.Y+(row.Title.ActualHeight+5)*zoom<scrollTop)continue;
        if(point.Y>=scrollBottom)break;
        if((menuRow==taskRows[i]||taskRows[i].IsMouseOver||keyboardNav&&taskRows[i].IsKeyboardFocusWithin)&&!Look.PassClicks){if(row.Last.HasValue)row.Restore(ink,muted);continue;}
        if(point.Y<scrollTop+3*zoom)point=new Point(row.Title.TranslatePoint(new Point(-4,0),this).X,scrollTop+6*zoom);
        positions.Add(point);visible.Add(i);
      }
      if(positions.Count==0)return;
      // At most one worker plus a single coalesced refresh. Never apply a stale
      // result after close, relayout, scroll, a new theme or a hover transition.
      inkBusy=true;
      try{
        var colors=await Overlay.ContrastAsync(this,positions.ToArray(),((SolidColorBrush)paper).Color,opacity);
        if(!CanReadInk()||BoardZoom!=zoom||surface!=view||list.VerticalOffset!=offset||Look.Opacity!=opacity||
           RenderSize!=size||PointToScreen(new Point())!=origin)return;
        for(int i=0;i<colors.Length;i++){
          int index=visible[i];
          if(index>=labels.Count)continue;
          var r=labels[index];var c=colors[i];
          if((menuRow==taskRows[index]||taskRows[index].IsMouseOver||keyboardNav&&taskRows[index].IsKeyboardFocusWithin)&&!Look.PassClicks){if(r.Last.HasValue)r.Restore(ink,muted);continue;}
          if(r.Last.HasValue&&r.Last.Value==c)continue;
          r.Last=c;r.Text.Color=c;
          // Preserve secondary text hierarchy on gently translucent neutral paper.
          if(opacity>=.68){
            r.Number.Color=Look.Dark?Color.FromRgb(190,195,206):Color.FromRgb(65,74,89);
            r.Meta.Color=r.Number.Color;
          }else r.Number.Color=r.Meta.Color=c;
        }
      }finally{
        inkBusy=false;
        if(inkAgain){inkAgain=false;QueueInk();}
      }
    }
  }
}
