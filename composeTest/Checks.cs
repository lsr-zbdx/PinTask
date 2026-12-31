using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Collections.Generic;
using System.IO;
namespace PinTask {
 public partial class Board {
   static IEnumerable<T> Find<T>(DependencyObject root) where T:DependencyObject{
     if(root is T)yield return (T)root;
     for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)
       foreach(var node in Find<T>(VisualTreeHelper.GetChild(root,j)))yield return node;
   }
   static Button Named(Window w,string name){
     var b=Find<Button>((DependencyObject)w.Content).FirstOrDefault(x=>AutomationProperties.GetName(x).StartsWith(name));
     if(b==null)throw new Exception("Missing button "+name);return b;
   }
   static void Push(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   static void Shot(Window w,string name){
     FrameworkElement el=(FrameworkElement)w.Content;
     el.Measure(new Size(w.Width,double.PositiveInfinity));el.Arrange(new Rect(0,0,w.Width,el.DesiredSize.Height));el.UpdateLayout();
     var bmp=new RenderTargetBitmap((int)w.Width,(int)Math.Ceiling(el.DesiredSize.Height),96,96,PixelFormats.Pbgra32);
     bmp.Render(el);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
     using(var f=File.Create(name+".png"))png.Save(f);
   }
   void Review(Window w){
     string mode=m.Dark?"dark-":"light-";
     if(w.Title=="编辑待办"){Shot(w,mode+"edit");return;}
     Shot(w,mode+"new");
     var boxes=Find<TextBox>((DependencyObject)w.Content).ToArray();
     var input=boxes.Single(x=>AutomationProperties.GetName(x)=="待办内容");
     var pos=boxes.Single(x=>AutomationProperties.GetName(x).StartsWith("填写插入位置"));
     var note=boxes.Single(x=>AutomationProperties.GetName(x)=="备注");
     input.Text="5. 预留资料整理时间";if(pos.Text!="5")throw new Exception("wrong position");
     Push(Named(w,"1 小时后"));Shot(w,mode+"quick");
     note.Text="提前打印两份会签单。";
     input.Text="5. 整理春季展览的安排与管线测试报告，并确定周五现场确认时间";
     Shot(w,mode+"long");double width=w.Width;w.Width=380;Shot(w,mode+"narrow");w.Width=width;
     Push(Named(w,"打开或取消提醒"));Shot(w,mode+"off");
     input.Text=new string('长',300);note.Text=new string('详',500);Shot(w,mode+"overflow");note.Text="";input.Text="";Push(Named(w,"添加"));Shot(w,mode+"error");
   }
   [STAThread] public static void Main(){
     var app=new App();var m=new Model();var db=new Store("fake");
     for(int i=0;i<7;i++)Logic.Put(m,null,"与设计师确认出图时间","附上新展厅的尺寸和现场照片。",Logic.Stamp(DateTime.Now.AddHours(3)),Logic.Now());
     foreach(bool dark in new[]{false,true}){m.Dark=dark;var board=new Board(db,m,true);board.Edit(null);board.Edit(m.Tasks[3]);}
     Console.WriteLine("PASS");
   }
 }
}
