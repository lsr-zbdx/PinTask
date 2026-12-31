using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
namespace PinTask {
 public partial class Board {
   [STAThread] public static void Main(){
     var app=new App();var store=new Store("fake-"+Guid.NewGuid());
     foreach(int n in new[]{7,80}){
       var m=store.Load();m.Tasks.Clear();m.Events.Clear();
       for(int i=0;i<n;i++)Logic.Put(m,null,"整理并核对下一轮演示资料 "+i,"test #安排","","2026-12-29 09:00:00");
       var b=new Board(store,m,true);var ts=new long[9];
       for(int i=-2;i<9;i++){
         var sw=Stopwatch.StartNew();
         b.Draw();
         var content=(FrameworkElement)b.Content;
         content.Measure(new Size(b.Width,double.PositiveInfinity));
         content.Arrange(new Rect(0,0,b.Width,content.DesiredSize.Height));
         content.UpdateLayout();sw.Stop();
         if(i>=0)ts[i]=sw.ElapsedTicks;
       }
       Array.Sort(ts);
       Console.WriteLine("Render {0} rows, median {1:F1} ms, max {2:F1} ms",n,1000d*ts[4]/Stopwatch.Frequency,1000d*ts[8]/Stopwatch.Frequency);
     }
   }
 }
}
