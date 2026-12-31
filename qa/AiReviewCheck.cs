using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PinTask {
  public partial class Board {
    static int checks;
    static void Expect(bool ok,string name){
      if(!ok)throw new Exception(name);
      checks++;Console.WriteLine("PASS "+name);
    }
    static IEnumerable<T> Nodes<T>(DependencyObject root) where T:FrameworkElement{
      if(root is T)yield return (T)root;
      for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        foreach(var item in Nodes<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    static T Named<T>(Window win,string label) where T:FrameworkElement{
      win.UpdateLayout();
      return Nodes<T>(win).FirstOrDefault(x=>x.IsVisible&&AutomationProperties.GetName(x)==label);
    }
    static void Click(Window win,string label){
      var b=Named<Button>(win,label);
      if(b==null||!b.IsEnabled)throw new Exception("Missing action "+label);
      b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void Modal(Action open,Action<Window> check){
      var parent=panel;Exception failure=null;bool visited=false;
      var action=Dispatcher.BeginInvoke(new Action(delegate{
        var w=panel;
        try{
          if(w==null||w==parent)throw new Exception("Expected a new modal window");
          visited=true;w.UpdateLayout();check(w);
        }catch(Exception e){failure=e;}
        finally{if(w!=null&&w!=parent&&w.IsVisible)w.Close();}
      }),DispatcherPriority.ApplicationIdle);
      try{open();}finally{action.Abort();}
      if(failure!=null)throw failure;
      if(!visited)throw new Exception("Dialog did not open");
    }
    static void Capture(Window w,string name){
      w.UpdateLayout();
      var image=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);
      image.Render((FrameworkElement)w.Content);
      var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
      using(var file=File.Create(name+".png"))encoder.Save(file);
    }
    void ReviewCases(string path){
      var old=m.Tasks[0];var middle=m.Tasks[1];
      string title=ListTitle(middle);
      var original=m.Tasks.Select(x=>x.Id).ToArray();
      string existing=middle.Reminder,firstTime=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(15));
      string nextTime=Logic.Stamp(DateTime.Today.AddDays(2).AddHours(9));
      var saved=File.ReadAllText(Path.Combine(path,"tasks.json"));
      int calls=0;
      canRecognize=()=>true;
      recognitionModel=()=>"测试模型";
      recognizeTitle=(value,now,token)=>{
        calls++;
        var parsed=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(value);
        if(parsed["title"]!=title||parsed["note"]!="核对纸样"||parsed.Count!=2)throw new Exception("not the selected title and note");
        return Task.FromResult(new List<Suggestion>{
          new Suggestion{Text="整理展览资料",Reminder=firstTime},
          new Suggestion{Text="联系印刷厂",Reminder=nextTime}
        });
      };
      Modal(()=>RecognizeSaved(this,middle),w=>{
        Expect(calls==0&&w.Title=="AI 识别","opening review sends nothing");
        Capture(w,"ai-title");
        Click(w,"发送并拆分");w.UpdateLayout();
        Expect(calls==1&&Named<Button>(w,"确认更新")!=null,"process current title and note and show update action");
        Capture(w,"ai-review");
        Click(w,"取消全选");
        Expect(!Named<Button>(w,"确认更新").IsEnabled,"cannot confirm empty selection");
        Click(w,"取消");
      });
      Expect(saved==File.ReadAllText(Path.Combine(path,"tasks.json")),"cancel leaves original bytes intact");
      Modal(()=>RecognizeSaved(this,middle),w=>{
        Click(w,"发送并拆分");
        Click(w,"确认更新");
      });
      var persisted=new Store(path).Load();
      Expect(persisted.Tasks.Count==4&&persisted.Tasks[0].Id==original[0]&&persisted.Tasks[1].Id==original[1]&&
        persisted.Tasks[3].Id==original[2],"update reuses original, inserts second result adjacent");
      Expect(persisted.Tasks[1].Starred&&persisted.Tasks[1].ActiveNote=="核对纸样"&&persisted.Tasks[1].Note.Contains(title)&&persisted.Tasks[2].Note==persisted.Tasks[1].Note&&persisted.Tasks[1].Reminder==existing&&
        persisted.Tasks[2].Reminder==nextTime&&persisted.Tasks[2].Text=="联系印刷厂","local note, favourite and existing reminder preserved");
      Expect(shownNumbers[middle.Id]=="2"&&shownNumbers[m.Tasks[2].Id]=="3","no duplicate or reordered neighbours");
      recognizeTitle=(value,now,token)=>{
        calls++;
        return Task.FromResult(new List<Suggestion>{new Suggestion{Text="会后寄出样品",Reminder=firstTime}});
      };
      Modal(()=>Edit(middle),editor=>{
        Modal(()=>Click(editor,"AI 识别"),w=>{
          Click(w,"发送并拆分");w.UpdateLayout();
          var keep=Nodes<CheckBox>(w).Single(c=>c.IsVisible&&AutomationProperties.GetName(c).StartsWith("首项沿用"));
          keep.IsChecked=false;Click(w,"确认更新");
        });
        Expect(!editor.IsVisible,"edit commits once and closes");
      });
      Expect(m.Tasks.Count==4&&middle.Reminder==firstTime&&middle.Text=="会后寄出样品","explicitly apply replacement time");
      string pendingTitle="2. 交接样品";
      Modal(()=>Edit(null),editor=>{
        Named<TextBox>(editor,"待办内容").Text=pendingTitle;
        Named<TextBox>(editor,"备注").Text="尺寸待核对";
        Modal(()=>Click(editor,"AI 识别"),w=>{Click(w,"发送并拆分");Click(w,"确认添加");});
      });
      Expect(m.Tasks.Count==5&&m.Tasks[1].ActiveNote=="尺寸待核对"&&m.Tasks[1].Note.Contains(pendingTitle)&&m.Tasks[1].Reminder==firstTime,"new item obeys manual insertion point");
      canRecognize=()=>false;
      Modal(()=>RecognizeSaved(this,old),w=>{
        Expect(!Named<Button>(w,"发送并拆分").IsEnabled,"no key disables the network action");
        Click(w,"取消");
      });
      Expect(old.Reminder==""&&calls==4,"no local fallback or hidden request");
      canRecognize=()=>true;
      recognizeTitle=(value,now,token)=>{throw new InvalidOperationException("请检查模型 ID。");};
      Modal(()=>RecognizeSaved(this,old),w=>{
        Click(w,"发送并拆分");w.UpdateLayout();
        Expect(Nodes<TextBlock>(w).Any(t=>t.Text=="请检查模型 ID。")&&Named<Button>(w,"发送并拆分").IsEnabled,
          "API errors keep the title available for retry");
        Click(w,"取消");
      });
      var never=new TaskCompletionSource<List<Suggestion>>();
      var resultCount=m.Events.Count;
      bool cancelled=false;
      recognizeTitle=(value,now,token)=>{token.Register(()=>{cancelled=true;});return never.Task;};
      Modal(()=>RecognizeSaved(this,old),w=>{
        Click(w,"发送并拆分");
        Expect(!Named<Button>(w,"发送并拆分").IsEnabled,"double sends blocked");
        Click(w,"取消");
      });
      never.SetResult(new List<Suggestion>{new Suggestion{Text="过期响应"}});
      Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
      Expect(cancelled&&m.Events.Count==resultCount,"close cancels in-flight request and ignores late results");
      Modal(()=>RecognizeSaved(this,old),review=>Click(review,"识别并整理"));
      Expect(old.TimeState=="pending"&&old.Reminder=="","manual AI-only command queues a time request");
    }
    [STAThread] public static void Main(){
      try{
        var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        string path="ai-"+Guid.NewGuid().ToString("N");
        var store=new Store(path);var data=store.Load();data.Pinned=false;
        string now=Logic.Now();
        Logic.Put(data,null,"明天下午三点归还资料","","",now);
        var middle=Logic.Put(data,null,"明天下午三点整理展览资料，后天上午九点联系印刷厂","核对纸样",
          Logic.Stamp(DateTime.Today.AddDays(1).AddHours(14)),now);
        middle.Starred=true;
        Logic.Put(data,null,"最后一项","","",now);
        store.Save(data);
        var b=new Board(store,data,true){ShowActivated=false};
        b.Show();b.UpdateLayout();b.ReviewCases(path);b.Close();app.Shutdown();
        Console.WriteLine("PASS "+checks+" offline AI review checks");
      }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
    }
  }
}
