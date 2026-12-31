using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace PinTask {
  // Tests use only synthetic RGB values, null windows, and 32-bit style words.
  internal static class OverlayTest {
    static double minimum=Double.MaxValue;
    static int cases;
    static void Require(bool success,string label){
      if(!success)throw new Exception(label);
    }
    static double Channel(byte value){
      double srgb=value/255d;
      return srgb>.04045?Math.Pow((srgb+.055)/1.055,2.4):srgb/12.92;
    }
    static double Light(Color c){
      return .05+.2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);
    }
    static double Ratio(Color a,Color b){
      double q=Light(a)/Light(b);
      return Math.Max(q,1/q);
    }
    static void Check(Color background){
      var foreground=Overlay.Ink(background);
      var ratio=Ratio(foreground,background);
      if(ratio<4.5||foreground.A!=255)
        throw new Exception(String.Format("Unreadable pair {0} {1}, {2:F4}",foreground,background,ratio));
      minimum=Math.Min(minimum,ratio);
      cases++;
    }
    public static void Main(string[] args){
      CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
      var white=Colors.White;
      var black=Colors.Black;
      var green=Color.FromRgb(0,255,0);
      var magenta=Overlay.Ink(green);
      Require(Overlay.Ink(black)==white,"Black background should have white text");
      Require(Light(Overlay.Ink(white))<.06,"White background should have near-black text");
      Require(magenta.R==magenta.B&&magenta.G==0&&magenta.R>128,"Bright green should have a magenta complement");
      Require(Ratio(green,magenta)>=5,"Magenta should be dark enough to read on green");
      Require(Overlay.ScreenInk(0x00FF0000u,black)==Overlay.Ink(Colors.Blue),"COLORREF red/blue order");
      Require(Overlay.ScreenInk(0x000000FFu,white)==Overlay.Ink(Colors.Red),"COLORREF red/blue order");
      Require(Overlay.ScreenInk(0x0000FF00u,black)==magenta,"COLORREF green");
      Require(Overlay.ScreenInk(0xFFFFFFFFu,white)==white,"GetPixel failure should preserve the theme fallback");
      Require(Overlay.ScreenInk(0x00747474u,black)==white,"Already composited pixels must not be blended twice");
      Require(!Overlay.NeedsSample(white,.92,Overlay.Ink(white)),"No screen reads needed for normal light theme");
      Require(!Overlay.NeedsSample(black,.92,Overlay.Ink(black)),"No screen reads needed for normal dark theme");
      Require(Overlay.NeedsSample(white,0,black)&&Overlay.NeedsSample(black,.5,white),"Transparent theme");
      var gray=Color.FromRgb(117,117,117);
      Require(Overlay.NeedsSample(gray,.9,Overlay.Ink(gray)),"Borderline gray still needs actual contrast");
      bool exhaustive=Array.IndexOf(args,"--exhaustive")>=0;
      int step=exhaustive?1:5;
      if(!exhaustive)for(int k=0;k<256;k++)Check(Color.FromRgb((byte)k,(byte)k,(byte)k));
      for(int r=0;r<256;r+=step)
        for(int g=0;g<256;g+=step)
          for(int b=0;b<256;b+=step)
            Check(Color.FromRgb((byte)r,(byte)g,(byte)b));
      var random=new Random(112);
      for(int i=0;i<100000;i++){
        int rgb=random.Next(0x1000000);
        if(!exhaustive)Check(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
        int style=random.Next()|0x80000|Int32.MinValue;
        int on=Overlay.WithPassThrough(style,true),off=Overlay.WithPassThrough(on,false);
        Require(on==(style|0x20)&&off==(style&~0x20),"Only WS_EX_TRANSPARENT may change");
        Require(Overlay.WithPassThrough(on,true)==on&&Overlay.WithPassThrough(off,false)==off,"Idempotence");
      }
      Require(!Overlay.PassThrough(null,true)&&!Overlay.PassThrough(null,false),"Missing HWND should never report success");
      Require(Overlay.Contrast(null,null,black,.25).Length==0,"No samples");
      Point[] xy={new Point(-1,-2),new Point(double.NaN,1)};
      foreach(double alpha in new[]{double.NaN,-1,0,.1,.5,.85,1,1.5}){
        Color[] result=Overlay.Contrast(null,xy,black,alpha);
        Require(result.Length==xy.Length&&result[0]==white&&result[1]==white,"Unavailable host fallback and length");
      }
      Console.WriteLine("PASS: {0} synthetic sRGB backgrounds; minimum contrast {1:F4}:1.",cases,minimum);
      Console.WriteLine("Green -> {0}, contrast {1:F3}:1.",magenta,Ratio(green,magenta));
      Console.WriteLine("PASS: 100000 EXSTYLE words, no-HWND fallback, composite and COLORREF checks.");
    }
  }
}
