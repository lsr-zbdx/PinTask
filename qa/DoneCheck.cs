using System;
using System.Collections.Generic;
using System.IO;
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
    void CheckCompleted(string dir,Todo done,Todo deleted){
      string file=Path.Combine(dir,"tasks.json"),before=File.ReadAllText(file);
      string id=done.Id,completed=done.Done,created=done.Created,alarm=done.Reminder,notified=done.Notified;
      int revisions=m.Events.Count;
      var order=m.Tasks.Select(x=>x.Id).ToArray();
      var live=m.Tasks.Where(Logic.Live).Select(x=>x.Id).ToArray();
      string title="确认季度方案与交付日期",note="已发送会议纪要，周五交付。";
      Modal(History,h=>{
        Click(h,"已完成");
        Expect(Named<Button>(h,"编辑")!=null&&Named<Button>(h,"恢复")!=null,"completed tab offers both actions");
        Capture(h,"done-history");
        Modal(()=>Click(h,"编辑"),w=>{
          Expect(w.Owner==h&&h.IsVisible,"edit opens over history");
          var name=Named<TextBox>(w,"待办内容");var body=Named<TextBox>(w,"备注");
          Expect(name!=null&&body!=null&&name.Text==ListTitle(done)&&body.Text==done.Note,"prefill completed entry");
          Expect(!name.IsReadOnly&&!body.IsReadOnly&&Nodes<TextBox>(w).Count(x=>x.IsVisible&&!x.IsReadOnly)==2,
            "title and note editable without position or reminder inputs");
          Capture(w,"done-edit");
          name.Text="临时标题";body.Text="不保存";Click(w,"取消");
        });
        Expect(File.ReadAllText(file)==before&&m.Events.Count==revisions&&panel==h,"cancel leaves storage and history unchanged");
        Modal(()=>Click(h,"编辑"),w=>{
          Named<TextBox>(w,"待办内容").Text=title;Named<TextBox>(w,"备注").Text=note;
          Click(w,"保存");Expect(!w.IsVisible,"save closes editor");
        });
        h.UpdateLayout();
        Expect(h.IsVisible&&panel==h&&Nodes<TextBlock>(h).Any(v=>v.Text==title)&&
          Nodes<TextBlock>(h).Any(v=>v.Text==note)&&!Nodes<TextBlock>(h).Any(v=>v.Text=="跟进样品"),
          "same completed view refreshes in place");
        var model=new Store(dir).Load();var saved=model.Tasks.Single(t=>t.Id==id);
        Expect(saved.Text==title&&saved.Note==note&&saved.Done==completed&&saved.Created==created&&saved.Starred,
          "saved content, identity, completion date and favorite survive reload");
        Expect(saved.Reminder==alarm&&saved.Notified==notified&&!Logic.Due(model,Logic.Stamp(DateTime.Today.AddDays(1))).Any(),
          "no reminder rearmed");
        Expect(order.SequenceEqual(model.Tasks.Select(t=>t.Id))&&live.SequenceEqual(model.Tasks.Where(Logic.Live).Select(t=>t.Id))&&
          !shownNumbers.ContainsKey(id),"no new active task or renumbering");
        var last=model.Events.Last();
        Expect(model.Events.Count==revisions+1&&last.Id==id&&last.Action=="修改"&&last.Text==title&&last.Note==note&&
          model.Events.Any(e=>e.Id==id&&e.Action=="完成"&&e.Text=="确认季度方案"),"one new revision, completion snapshot intact");
        Click(h,"已删除");
        Expect(Named<Button>(h,"编辑")==null&&Named<Button>(h,"恢复")!=null,"deleted item cannot be edited in history");
      });
      Modal(Notebook,w=>{
        NBRoute("done");
        Expect(NB.Id==id&&!NB.Title.IsReadOnly&&!NB.Body.IsReadOnly&&NB.Title.Text==title,"completed notebook item editable");
        NB.Body.Text="笔记补充内容";Expect(NBSave(true),"notebook save");
        var saved=new Store(dir).Load().Tasks.Single(t=>t.Id==id);
        Expect(saved.Note==NB.Body.Text&&saved.Done==completed&&saved.Notified==notified,"notebook preserves completion");
        NBRoute("trash");
        Expect(NB.Id==deleted.Id&&NB.Title.IsReadOnly&&NB.Body.IsReadOnly,"deleted notebook item stays read-only");
      });
      Modal(History,h=>{
        Click(h,"已完成");Click(h,"恢复");
        Expect(Logic.Live(m.Tasks.Single(t=>t.Id==id))&&shownNumbers.ContainsKey(id),"explicit restore works after edit");
      });
    }
    void CheckOnlyDone(string dir){
      var t=m.Tasks.Single();
      var now=m.Events.Count;
      var file=Path.Combine(dir,"tasks.json");
      var original=File.ReadAllText(file);
      Modal(History,h=>{
        Click(h,"按月查看");
        var search=Nodes<TextBox>(h).Single();
        search.Text="跨月核对";
        h.UpdateLayout();
        Expect(Named<Button>(h,"编辑")!=null&&Nodes<TextBlock>(h).Any(v=>v.Text=="全部日期"),"past completion editable in global search");
        Modal(()=>Click(h,"编辑"),w=>{
          var name=Named<TextBox>(w,"待办内容");name.Text=" ";
          Click(w,"保存");w.UpdateLayout();
          Expect(w.IsVisible&&Nodes<TextBlock>(w).Any(v=>v.IsVisible&&v.Text=="请先填写待办内容。"),"empty title keeps editor open");
          name.Text=ListTitle(t);Click(w,"保存");
        });
        Expect(m.Events.Count==now&&File.ReadAllText(file)==original,"unchanged item has no new revision");
        Modal(()=>Click(h,"编辑"),w=>{
          Named<TextBox>(w,"备注").Text="保留原编号和提醒";
          Capture(w,"done-edit-dark");Click(w,"保存");
        });
        h.UpdateLayout();
        var saved=new Store(dir).Load().Tasks.Single();
        Expect(shownNumbers.Count==0&&Logic.Completed(saved)&&saved.Text=="5. 跨月核对"&&saved.Note=="保留原编号和提醒"&&
          saved.Reminder!=""&&saved.Notified==""&&!Logic.Due(m,Logic.Stamp(DateTime.Today.AddDays(7))).Any(),
          "note-only edit with no pending tasks preserves prefix and silent reminder");
        Expect(search.Text=="跨月核对"&&Named<Button>(h,"返回月视图")!=null&&Nodes<TextBlock>(h).Any(v=>v.Text==saved.Note),
          "global search keeps query, active view and results");
        Click(h,"变更记录");
        Expect(Named<Button>(h,"编辑")==null&&Named<Button>(h,"恢复")==null,"event snapshots cannot be edited");
      });
    }
    void CheckHistoryPages(){
      Modal(History,h=>{
        Func<string,bool> has=value=>Nodes<TextBlock>(h).Any(n=>n.Text==value);
        Expect(has("60")&&!has("61")&&!has("已归档的样张")&&Named<Button>(h,"显示更多")!=null,
          "whole-period sort precedes page slicing");
        Click(h,"显示更多");h.UpdateLayout();
        var stamps=Nodes<TextBlock>(h).Select(n=>n.Text).ToList();
        Expect(stamps.IndexOf("61")>=0&&stamps.IndexOf("61")<stamps.IndexOf("已归档的样张")&&
          stamps.IndexOf("已归档的样张")<stamps.IndexOf("待恢复的样张"),"page two retains status split and submission order");
        Click(h,"已完成");Click(h,"恢复");
        h.UpdateLayout();
        Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
        h.UpdateLayout();
        var label=Nodes<TextBlock>(h).Single(n=>n.Text=="待恢复的样张");
        var scroll=Nodes<ScrollViewer>(h).Single(x=>x.Content is StackPanel);
        double y=label.TranslatePoint(new Point(),scroll).Y;
        Expect(has("62")&&shownNumbers[m.Tasks.Last().Id]=="62"&&y>=0&&y+label.ActualHeight<=scroll.ActualHeight+1,
          "restoration into second page scrolls to the matching desktop number");
      });
    }
    [STAThread]public static void Main(){
      using(var timeout=new System.Threading.Timer(_=>{Console.Error.WriteLine("Timed out in completed-task test");Environment.Exit(1);},null,30000,-1)){
        try{
          var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
          string dir="done-"+Guid.NewGuid().ToString("N");var store=new Store(dir);var data=store.Load();
          data.Pinned=false;data.Positioned=true;data.Left=90;data.Top=60;
          string start=Logic.Stamp(DateTime.Today.AddHours(8)),time=Logic.Stamp(DateTime.Today.AddHours(9));
          Logic.Put(data,null,"跟进样品","","",start);
          var done=Logic.Put(data,null,"确认季度方案","和设计团队核对最后一版。",time,start);
          done.Notified=time;done.Starred=true;Logic.Change(data,done,"完成",Logic.Stamp(DateTime.Today.AddHours(10)));
          Logic.Put(data,null,"整理访谈笔记","","",start);
          var deleted=Logic.Put(data,null,"旧版清单","","",start);
          Logic.Change(data,deleted,"完成",time);Logic.Change(data,deleted,"删除",time);
          store.Save(data);
          var board=new Board(store,data,true){ShowActivated=false,ShowInTaskbar=false};
          board.Show();board.UpdateLayout();board.CheckCompleted(dir,done,deleted);board.Close();
          dir="single-"+Guid.NewGuid().ToString("N");store=new Store(dir);data=store.Load();data.Dark=true;data.Pinned=false;
          string past=Logic.Stamp(DateTime.Today.AddMonths(-2));
          done=Logic.Put(data,null,"5. 跨月核对","上月备注",Logic.Stamp(DateTime.Today.AddDays(1)),past);
          Logic.Change(data,done,"完成",past);store.Save(data);
          board=new Board(store,data,true){ShowActivated=false,ShowInTaskbar=false};
          board.Show();board.UpdateLayout();board.CheckOnlyDone(dir);board.Close();
          store=new Store("pages-"+Guid.NewGuid().ToString("N"));data=store.Load();data.Pinned=false;
          var archived=Logic.Put(data,null,"已归档的样张","","",start);archived.Archived=time;
          for(int i=1;i<=61;i++)Logic.Put(data,null,"新样张 "+i,"","",time);
          done=Logic.Put(data,null,"待恢复的样张","","",time);
          Logic.Change(data,done,"完成",time);store.Save(data);
          board=new Board(store,data,true){ShowActivated=false,ShowInTaskbar=false};
          board.Show();board.UpdateLayout();board.CheckHistoryPages();board.Close();app.Shutdown();
          Console.WriteLine("PASS "+checks+" completed-task checks");
        }catch(Exception e){Console.Error.WriteLine(e);Environment.Exit(1);}
      }
    }
  }
}
