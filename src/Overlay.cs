using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PinTask {
  public static class Overlay {
    const int ExStyle=-20, Layered=0x80000, Transparent=0x20;
    const uint Previous=3, NoMonitor=0, Cloaked=14;
    const uint NoSize=1, NoMove=2, NoZOrder=4, NoActivate=0x10, FrameChanged=0x20;
    [StructLayout(LayoutKind.Sequential)] struct Pixel {
      public int X,Y;
      public Pixel(Point p){X=(int)Math.Round(p.X);Y=(int)Math.Round(p.Y);}
    }
    [StructLayout(LayoutKind.Sequential)] struct Bounds {
      public int Left,Top,Right,Bottom;
      public bool Covers(Pixel p){return Left<=p.X&&p.X<Right&&Top<=p.Y&&p.Y<Bottom;}
    }

    // GWL_EXSTYLE is a 32-bit flag set on both x86 and x64.
    [DllImport("user32.dll",ExactSpelling=true)] static extern int GetWindowLongW(IntPtr hwnd,int index);
    [DllImport("user32.dll",ExactSpelling=true)] static extern int SetWindowLongW(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd,uint command);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,uint attribute,out int value,int size);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Pixel point,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);

    internal static int WithPassThrough(int style,bool enabled){
      return enabled?style|Transparent:style&~Transparent;
    }

    // Only the board's existing layered HWND receives the flag. WPF still owns
    // per-pixel alpha, and its dialogs retain normal mouse and focus handling.
    public static bool PassThrough(Window window,bool enabled){
      if(window==null||!window.CheckAccess())return false;
      var hwnd=new WindowInteropHelper(window).Handle;
      if(hwnd==IntPtr.Zero)return false;
      int current=GetWindowLongW(hwnd,ExStyle);
      if((current&Layered)==0)return false;
      int target=WithPassThrough(current,enabled);
      if(current!=target){
        if(SetWindowLongW(hwnd,ExStyle,target)==0)return false;
        SetWindowPos(hwnd,IntPtr.Zero,0,0,0,0,NoSize|NoMove|NoZOrder|NoActivate|FrameChanged);
      }
      return (GetWindowLongW(hwnd,ExStyle)&(Layered|Transparent))==(target&(Layered|Transparent));
    }

    static readonly double[] Linear=BuildLinear();
    static double[] BuildLinear(){
      var values=new double[256];
      for(int i=0;i<values.Length;i++){
        double s=i/255.0;
        values[i]=s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);
      }
      return values;
    }
    static double Luminance(Color c){
      return .2126*Linear[c.R]+.7152*Linear[c.G]+.0722*Linear[c.B];
    }
    static double Ratio(double a,double b){return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);}
    static Color Mix(Color from,Color to,int weight){
      int other=255-weight;
      return Color.FromRgb((byte)((other*from.R+weight*to.R)/255),
                           (byte)((other*from.G+weight*to.G)/255),
                           (byte)((other*from.B+weight*to.B)/255));
    }

    internal static Color Ink(Color background){
      double y=Luminance(background);
      bool lightInk=Ratio(y,1)>Ratio(y,0);
      Color end=lightInk?Colors.White:Colors.Black;
      int high=Math.Max(background.R,Math.Max(background.G,background.B));
      int low=Math.Min(background.R,Math.Min(background.G,background.B));
      if(high-low<112){
        var charcoal=Color.FromRgb(16,17,20);
        return !lightInk&&Ratio(y,Luminance(charcoal))>=5?charcoal:end;
      }
      // On saturated surfaces favour the complementary hue. Find the smallest
      // adjustment toward white/black that meets the contrast target (WCAG).
      var inverse=Color.FromRgb((byte)(255-background.R),(byte)(255-background.G),(byte)(255-background.B));
      double goal=Math.Min(5,Ratio(y,Luminance(end)));
      if(Ratio(y,Luminance(inverse))>=goal)return inverse;
      int left=0,right=255;
      while(right-left>1){
        int middle=(left+right)/2;
        if(Ratio(y,Luminance(Mix(inverse,end,middle)))>=goal)right=middle;
        else left=middle;
      }
      return Mix(inverse,end,right);
    }

    internal static Color ScreenInk(uint colorRef,Color fallback){
      // GetPixel returns the visible composite in COLORREF order (00BBGGRR).
      // Applying the window opacity again would misclassify translucent rows.
      return colorRef==UInt32.MaxValue?fallback:
        Ink(Color.FromRgb((byte)colorRef,(byte)(colorRef>>8),(byte)(colorRef>>16)));
    }

    internal static bool NeedsSample(Color paper,double opacity,Color ink){
      if(!(opacity>=0&&opacity<=1))return false;
      double alpha=paper.A*opacity;
      if(alpha<.85*255)return true;
      // On an almost opaque theme, skip even the single pixel read when
      // both extremes of the possible composite are on the same safe side.
      double y=Luminance(ink);
      var darkest=Mix(Colors.Black,paper,(int)alpha);
      var lightest=Mix(Colors.White,paper,(int)alpha);
      return (Luminance(darkest)+.05)/(y+.05)<4.5 &&
             (y+.05)/(Luminance(lightest)+.05)<4.5;
    }


    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dest,IntPtr a,IntPtr b,int op);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SelectClipRgn(IntPtr dc,IntPtr clip);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint mode);
    // Most text rows align to one x coordinate. A single 1-pixel-wide GDI
    // transfer avoids a GPU round trip per row. The destination clip region
    // contains ONLY the requested points; the temporary bitmap is freed here.
    // Any outliers or failed transfers fall back to individual pixel reads.
    static void ReadColumn(IntPtr dc,Pixel?[] points,Color[] result,Color fallback){
      const int RegionUnion=2;
      const uint CopyColor=0x00CC0020;
      int column=0,top=int.MaxValue,bottom=int.MinValue,count=0;
      for(int i=points.Length-1;i>=0;i--)if(points[i].HasValue){
        var p=points[i].Value;
        if(count==0)column=p.X;
        if(p.X!=column)continue;
        count++;top=Math.Min(top,p.Y);bottom=Math.Max(bottom,p.Y);
      }
      if(count<3||bottom-top>8192)return;
      int height=bottom-top+1;
      IntPtr mem=CreateCompatibleDC(dc),bitmap=IntPtr.Zero,old=IntPtr.Zero,clip=IntPtr.Zero;
      if(mem==IntPtr.Zero)return;
      try{
        bitmap=CreateCompatibleBitmap(dc,1,height);
        if(bitmap==IntPtr.Zero)return;
        old=SelectObject(mem,bitmap);
        if(old==IntPtr.Zero)return;
        clip=CreateRectRgn(0,0,0,0);
        if(clip==IntPtr.Zero)return;
        foreach(var pt in points)if(pt.HasValue&&pt.Value.X==column){
          int y=pt.Value.Y-top;
          var dot=CreateRectRgn(0,y,1,y+1);
          if(dot==IntPtr.Zero)return;
          try{if(CombineRgn(clip,clip,dot,RegionUnion)==0)return;}
          finally{DeleteObject(dot);}
        }
        if(SelectClipRgn(mem,clip)==0||
           !BitBlt(mem,0,0,1,height,dc,column,top,CopyColor))return;
        for(int i=0;i<points.Length;i++)if(points[i].HasValue&&points[i].Value.X==column){
          var rgb=GetPixel(mem,0,points[i].Value.Y-top);
          if(rgb!=UInt32.MaxValue){
            result[i]=ScreenInk(rgb,fallback);points[i]=null;
          }
        }
      }finally{
        if(old!=IntPtr.Zero)SelectObject(mem,old);
        if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
        if(clip!=IntPtr.Zero)DeleteObject(clip);
        DeleteDC(mem);
      }
    }

    static bool Hidden(IntPtr hwnd){
      int state;
      return !IsWindowVisible(hwnd)||IsIconic(hwnd)||
        (DwmGetWindowAttribute(hwnd,Cloaked,out state,sizeof(int))==0&&state!=0);
    }

    // WindowFromPoint looks through a click-through HWND. Instead, exclude
    // points covered by visible windows above it, including our own dialogs.
    static void ExcludeCovered(IntPtr board,Pixel?[] points){
      IntPtr other=board;
      for(int count=0;count<128;count++){
        other=GetWindow(other,Previous);
        if(other==IntPtr.Zero||other==board)break;
        Bounds box;
        if(!IsWindowVisible(other)||!GetWindowRect(other,out box))continue;
        bool checkedWindow=false;
        for(int i=0;i<points.Length;i++){
          if(!points[i].HasValue||!box.Covers(points[i].Value))continue;
          if(!checkedWindow&&Hidden(other))break;
          checkedWindow=true;
          points[i]=null;
        }
      }
    }

    // Only this preparation step uses dispatcher-bound WPF objects. Positions
    // are text-free points inside visible rows, in WPF device-independent units.
    static Func<Color[]> Prepare(Window window,Point[] positions,Color paper,double opacity,out Color[] result){
      result=new Color[positions==null?0:positions.Length];
      if(result.Length==0)return null;
      var fallback=Ink(paper);
      for(int i=0;i<result.Length;i++)result[i]=fallback;
      if(!NeedsSample(paper,opacity,fallback)||
         window==null||!window.CheckAccess()||!window.IsLoaded||!window.IsVisible)return null;
      var hwnd=new WindowInteropHelper(window).Handle;
      if(hwnd==IntPtr.Zero||PresentationSource.FromVisual(window)==null)return null;
      var points=new Pixel?[result.Length];
      for(int i=0;i<points.Length;i++){
        Point p=positions[i];
        if(!(p.X>=0&&p.Y>=0&&p.X<window.ActualWidth&&p.Y<window.ActualHeight))continue;
        // PointToScreen incorporates monitor origin (including negatives) and DPI.
        points[i]=new Pixel(window.PointToScreen(p));
      }
      var colors=result;
      return ()=>Read(hwnd,points,colors,fallback);
    }

    static Color[] Read(IntPtr hwnd,Pixel?[] points,Color[] result,Color fallback){
      Bounds board;
      if(Hidden(hwnd)||!GetWindowRect(hwnd,out board))return result;
      for(int i=0;i<points.Length;i++){
        if(!points[i].HasValue)continue;
        var p=points[i].Value;
        if(!board.Covers(p)||MonitorFromPoint(p,NoMonitor)==IntPtr.Zero)points[i]=null;
      }
      ExcludeCovered(hwnd,points);
      var dc=IntPtr.Zero;
      try{
        for(int i=0;i<points.Length;i++){
          if(!points[i].HasValue)continue;
          if(dc==IntPtr.Zero){
            dc=GetDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)break;
            ReadColumn(dc,points,result,fallback);
            if(!points[i].HasValue)continue;
          }
          var p=points[i].Value;
          result[i]=ScreenInk(GetPixel(dc,p.X,p.Y),fallback);
        }
      }finally{if(dc!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,dc);}
      return result;
    }

    public static Color[] Contrast(Window window,Point[] positions,Color paper,double opacity){
      Color[] result;
      var read=Prepare(window,positions,paper,opacity,out result);
      return read==null?result:read();
    }
    public static Task<Color[]> ContrastAsync(Window window,Point[] positions,Color paper,double opacity){
      Color[] result;
      var read=Prepare(window,positions,paper,opacity,out result);
      return read==null?Task.FromResult(result):Task.Run(read);
    }
  }
}
