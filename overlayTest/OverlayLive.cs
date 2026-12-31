using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace PinTask {
  internal static class OverlayLive {
    [StructLayout(LayoutKind.Sequential)] struct Pixel {
      public int X,Y;
    }
    [DllImport("user32.dll",ExactSpelling=true)] static extern int GetWindowLongW(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Pixel p);

    static readonly Point Center=new Point(42,32);
    static readonly Color Lime=Color.FromRgb(0,255,0);
    static Window swatch,board;
    static IntPtr upper,lower;
    static int before;
    static Window MakeWindow(bool isOverlay){
      var area=SystemParameters.WorkArea;
      return new Window{
        Width=isOverlay?84:112,Height=isOverlay?64:92,
        Left=area.Left+(isOverlay?40:26),Top=area.Bottom-(isOverlay?100:114),
        Title="PinTask synthetic "+(isOverlay?"overlay":"swatch"),
        WindowStyle=WindowStyle.None,WindowStartupLocation=WindowStartupLocation.Manual,
        ShowInTaskbar=false,ShowActivated=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
        AllowsTransparency=isOverlay,Background=isOverlay?new SolidColorBrush(Color.FromArgb(4,255,255,255)):Brushes.Black
      };
    }
    static void Require(bool ok,string message){
      if(!ok)throw new InvalidOperationException(message);
    }
    static void ExpectHit(bool through){
      var screen=board.PointToScreen(Center);
      var point=new Pixel{X=(int)Math.Round(screen.X),Y=(int)Math.Round(screen.Y)};
      Require(swatch.IsVisible&&board.IsVisible&&swatch.IsLoaded&&board.IsLoaded&&
        new Rect(10,10,92,72).Contains(swatch.PointFromScreen(screen)),"Misaligned test windows");
      // Verify the destination of a hit without moving the cursor or sending input.
      Require(WindowFromPoint(point)==(through?lower:upper),
        through?"Expected the swatch to receive hits":"Expected overlay to receive hits");
    }
    static void CheckSwatch(string label,Color expected,double opacity){
      // At zero opacity, the swatch HWND must be the actual hit target.
      if(opacity==0)ExpectHit(true);
      var ink=Overlay.Contrast(board,new[]{Center,new Point(42,40),new Point(42,22)},Colors.White,opacity);
      Require(ink.Length==3&&ink[0]==expected&&ink[1]==expected&&ink[2]==expected,label+" did not yield the expected foreground");
      Console.WriteLine("PASS: "+label);
    }
    [STAThread] public static int Main(){
      var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
      var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};
      int stage=0;
      try{
        swatch=MakeWindow(false);swatch.Show();lower=new WindowInteropHelper(swatch).Handle;
        board=MakeWindow(true);board.Owner=swatch;board.Show();upper=new WindowInteropHelper(board).Handle;
        timer.Tick+=async delegate{
          try{
            switch(stage++){
              case 0:
                before=GetWindowLongW(upper,-20);
                Require((before&0x80020)==0x80000,"Unexpected initial WPF EXSTYLE");
                ExpectHit(false);
                Require(Overlay.PassThrough(board,true)&&Overlay.PassThrough(board,true),"Enable pass-through");
                break;
              case 1:
                Require(GetWindowLongW(upper,-20)==(before|0x20),"Enable must preserve EXSTYLE");
                ExpectHit(true);
                Console.WriteLine("PASS: WS_EX_TRANSPARENT and hit routing to lower window");
                Require(Overlay.PassThrough(board,false)&&Overlay.PassThrough(board,false),"Restore mouse");
                break;
              case 2:
                Require(GetWindowLongW(upper,-20)==before,"Restore must preserve EXSTYLE");
                ExpectHit(false);
                Console.WriteLine("PASS: exact EXSTYLE restoration and hits to upper window");
                Require(Overlay.PassThrough(board,true),"Enable for swatches");
                board.Background=Brushes.Transparent;break;
              case 3:
                CheckSwatch("transparent overlay over black",Colors.White,0);
                swatch.Background=Brushes.White;break;
              case 4:
                CheckSwatch("transparent overlay over white",Overlay.Ink(Colors.White),0);
                swatch.Background=new SolidColorBrush(Lime);break;
              case 5:
                CheckSwatch("transparent overlay over green",Overlay.Ink(Lime),0);
                swatch.Background=Brushes.Black;
                board.Background=new SolidColorBrush(Color.FromArgb(160,255,255,255));break;
              case 6:
                ExpectHit(true);
                CheckSwatch("white 63% over black (composited light background)",Overlay.Ink(Color.FromRgb(160,160,160)),160/255d);
                board.Background=new SolidColorBrush(Color.FromArgb(80,255,255,255));break;
              case 7:
                timer.Stop();
                ExpectHit(true);
                CheckSwatch("white 31% over black (composited dark background)",Colors.White,80/255d);
                var samples=new Point[12];
                for(int i=0;i<samples.Length;i++)samples[i]=new Point(42,10+4*i);
                var elapsed=Stopwatch.StartNew();
                var pending=Overlay.ContrastAsync(board,samples,Colors.White,80/255d);
                double preparation=elapsed.Elapsed.TotalMilliseconds;
                var colors=await pending;
                elapsed.Stop();
                Require(board.CheckAccess(),"Async dispatch must return to WPF");
                foreach(var value in colors)Require(value==Colors.White,"Batch consistency");
                Console.WriteLine("PASS: 12 synthetic row samples, {0:F2} ms on caller, {1:F2} ms total",preparation,elapsed.Elapsed.TotalMilliseconds);
                var bands=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
                bands.GradientStops.Add(new GradientStop(Colors.Black,.36));
                bands.GradientStops.Add(new GradientStop(Lime,.36));
                bands.GradientStops.Add(new GradientStop(Lime,.64));
                bands.GradientStops.Add(new GradientStop(Colors.White,.64));
                swatch.Background=bands;board.Background=Brushes.Transparent;
                timer.Start();break;
              case 8:
                timer.Stop();ExpectHit(true);
                var mixed=await Overlay.ContrastAsync(board,new[]{new Point(40,54),Center,new Point(42,12),
                    new Point(42,54),new Point(42,32)},Colors.White,0);
                Require(mixed[0]==Overlay.Ink(Colors.White)&&mixed[1]==Overlay.Ink(Lime)&&mixed[2]==Colors.White&&
                    mixed[3]==mixed[0]&&mixed[4]==mixed[1],"Mixed swatches or duplicate/outlying points");
                Console.WriteLine("PASS: clipped column, mixed swatches, duplicate and outlying positions");
                app.Shutdown(0);break;
            }
          }catch(Exception ex){Console.Error.WriteLine("FAIL stage "+(stage-1)+": "+ex.Message);timer.Stop();app.Shutdown(1);}
        };
        timer.Start();
        return app.Run();
      }catch(Exception ex){Console.Error.WriteLine(ex.Message);return 1;}
      finally{
        timer.Stop();
        if(board!=null&&board.IsVisible)board.Close();
        if(swatch!=null&&swatch.IsVisible)swatch.Close();
      }
    }
  }
}
