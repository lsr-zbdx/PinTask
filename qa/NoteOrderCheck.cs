using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PinTask {
  public partial class Board {
    static IEnumerable<TextBlock> Texts(DependencyObject node){
      if(node is TextBlock)yield return (TextBlock)node;
      for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
        foreach(var t in Texts(VisualTreeHelper.GetChild(node,i)))yield return t;
    }
    static void Require(bool ok,string error){
      if(!ok)throw new Exception(error);
    }
    void CheckRows(string stage,params Todo[] expected){
      var p=NB;
      p.Root.Measure(new Size(1200,730));
      p.Root.Arrange(new Rect(0,0,1200,730));
      p.Root.UpdateLayout();
      Require(p.Shown.Select(t=>t.Id).SequenceEqual(expected.Select(t=>t.Id)),stage+" keyboard order");
      var active=m.Tasks.Where(Logic.Live).ToList();
      int i=0;
      string section="";
      foreach(var task in expected){
        string group=Logic.Live(task)?"未完成":Logic.Completed(task)?"已完成":"旧版存档";
        if(p.Filter==""&&group!=section){
          var header=p.Rows.Children[i++];
          Require(!(header is Button)&&Texts(header).Any(t=>t.Text==group),stage+" heading "+group);
          section=group;
        }
        var row=p.Rows.Children[i++] as Button;
        Require(row!=null,stage+" expected note button");
        var texts=Texts((DependencyObject)row.Content).Select(t=>t.Text).ToList();
        Require(texts.Contains(ListTitle(task)),stage+" visual title "+ListTitle(task));
        var numbers=texts.Where(t=>t.Length>0&&t.All(Char.IsDigit)).ToArray();
        if(Logic.Live(task)){
          string position=(active.IndexOf(task)+1).ToString();
          Require(numbers.Length==1&&numbers[0]==position&&shownNumbers[task.Id]==position,
            stage+" desktop number "+position);
        }else Require(numbers.Length==0&&!shownNumbers.ContainsKey(task.Id),stage+" non-pending number");
      }
      Require(i==p.Rows.Children.Count,stage+" extra rows");
      Console.WriteLine("PASS "+stage);
    }
    void SearchNotes(string term){
      NB.Search.Text=term;NB.SearchTimer.Stop();NBBrowse(false);
    }
    [STAThread] public static void Main(){
      try{
        var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var store=new Store("order-"+Guid.NewGuid().ToString("N"));
        var data=new Model{Pinned=false};
        var day=DateTime.Today.AddDays(-3);
        Func<int,string> at=h=>Logic.Stamp(day.AddHours(h));
        var a=Logic.Put(data,null,"1. 复核报价","","",at(8));
        var done=Logic.Put(data,null,"2. 复核合同","","",at(9));
        Logic.Change(data,done,"完成",at(17));
        var b=Logic.Put(data,null,"准备发票","复核材料","",at(10));
        var c=Logic.Put(data,null,"预约会议室","","",at(11));
        var old=Logic.Put(data,null,"旧资料","","",at(18));old.Archived=at(18);
        var trash=Logic.Put(data,null,"复核废稿","","",at(19));
        Logic.Change(data,trash,"删除",at(19));
        Logic.Move(data,c.Id,0);
        store.Save(data);
        var board=new Board(store,data,true);
        var window=board.NBWindow(new Rect(0,0,1366,768));
        var p=board.NB;
        Require(p.Id==c.Id,"initial selection is first pending task");
        board.CheckRows("manual order before newer completed and archived items",c,a,b,done,old);
        board.NBPick(b.Id);p.Body.Text="复核材料和日期";
        Require(board.NBSave(true)&&p.Id==b.Id,"pending edit keeps selection");
        board.CheckRows("edit does not promote pending note",c,a,b,done,old);
        board.SearchNotes("复核");
        board.CheckRows("search keeps desktop numbers 2 and 3, completed last",a,b,done);
        board.SearchNotes("合同");
        board.CheckRows("completed-only search has no pending heading or number",done);
        board.NBRoute("todo");board.CheckRows("pending filter follows manual order",c,a,b);
        board.NBRoute("");board.NBPick(a.Id);board.NBChange(false);
        board.CheckRows("completion moves below pending and closes numbering gap",c,b,a,done,old);
        board.NBPick(a.Id);p.Body.Text="已核对";
        Require(board.NBSave(true)&&Logic.Completed(a),"completed note remains editable and completed");
        board.CheckRows("completed edit stays below pending",c,b,a,done,old);
        board.NBChange(false);
        board.CheckRows("restore reclaims original slot and renumbers",c,a,b,done,old);
        board.NBPick(b.Id);p.Title.Text="1. 准备发票";
        Require(board.NBSave(true),"explicit position save");
        board.CheckRows("typed ordinal updates visible positions",b,c,a,done,old);
        window.Close();board.Close();
        var saved=store.Load();
        Require(saved.Tasks.Where(Logic.Live).Select(t=>t.Id).SequenceEqual(new[]{b.Id,c.Id,a.Id}),
          "manual order survives reload");
        Console.WriteLine("PASS persisted desktop order");
        app.Shutdown();
      }catch(Exception e){Console.Error.WriteLine(e);Environment.ExitCode=1;}
    }
  }
}
