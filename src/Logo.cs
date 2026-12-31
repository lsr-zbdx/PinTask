using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Collections.Generic;
public class DrawLogo {
  public static void Main(string[] args) {
    int[] sizes={16,20,24,32,40,48,64,128,256};var all=new List<byte[]>();
    foreach(int n in sizes) using(var bmp=new Bitmap(n,n,PixelFormat.Format32bppArgb)) using(var g=Graphics.FromImage(bmp)) {
      g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(n/64f,n/64f);
      using(var p=new GraphicsPath()) {
        p.AddArc(1,1,30,30,180,90);p.AddArc(33,1,30,30,270,90);p.AddArc(33,33,30,30,0,90);p.AddArc(1,33,30,30,90,90);p.CloseFigure();
        using(var b=new SolidBrush(Color.FromArgb(68,91,154)))g.FillPath(b,p);
      }
      using(var pen=new Pen(Color.White,n<24?6.6f:5.4f)){
        pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
        g.DrawLines(pen,new Point[]{new Point(15,21),new Point(21,27),new Point(31,16)});
        g.DrawLine(pen,39,23,49,23);
        g.DrawLine(pen,17,42,18,42);g.DrawLine(pen,29,42,49,42);
      }
      using(var st=new MemoryStream()){bmp.Save(st,ImageFormat.Png);all.Add(st.ToArray());}
    }
    using(var wr=new BinaryWriter(File.Create(args[0]))){wr.Write((short)0);wr.Write((short)1);wr.Write((short)all.Count);int offset=6+16*all.Count;
      for(int i=0;i<all.Count;i++){wr.Write((byte)sizes[i]);wr.Write((byte)sizes[i]);wr.Write((short)0);wr.Write((short)1);wr.Write((short)32);wr.Write(all[i].Length);wr.Write(offset);offset+=all[i].Length;}
      foreach(var b in all)wr.Write(b);
    }
  }
}
