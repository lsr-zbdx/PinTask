using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Controls;
namespace PinTask {
 public partial class Board {
   static int observed;
   static void Observe(bool ok,string message){
     if(ok)CheckHistory(ok,message);
     else{observed++;Console.WriteLine("REVIEW "+message);}
   }
   static string OrderOf(Model m){return String.Concat(m.Tasks.Select(i=>i.Text));}
   static string WriteV1(Model model){
     string dir="synthetic-"+Guid.NewGuid().ToString("N"); Directory.CreateDirectory(dir);
     var json=new JavaScriptSerializer();
     var v1=(Dictionary<string,object>)json.DeserializeObject(json.Serialize(model));
     v1.Remove("Ordered");
     File.WriteAllText(Path.Combine(dir,"tasks.json"),json.Serialize(v1),new UTF8Encoding(false));
     return dir;
   }
   static void OrderTests(){
     var seed=new Model();
     string time="2026-12-29 10:02:30";
     var alpha=Logic.Put(seed,null,"A","a","",time);
     var beta=Logic.Put(seed,null,"B","b","",time);
     var gamma=Logic.Put(seed,null,"C","c","",time);
     var delta=Logic.Put(seed,null,"D","d","","2026-12-29 11:32:05");
     var early=Logic.Put(seed,null,"E","e","","2026-12-28 23:59:59");
     Logic.Change(seed,beta,"完成","2026-12-29 17:00:00");
     seed.Tasks.Reverse(); Logic.Change(seed,gamma,"删除","2026-12-30 05:15:00");
     Logic.Change(seed,gamma,"恢复","2026-12-30 05:15:02");
     var fake=WriteV1(seed);
     var db=new Store(fake);string main=Path.Combine(fake,"tasks.json");
     var bytes=File.ReadAllBytes(main);var m=db.Load();
     CheckHistory(OrderOf(m)=="EABCD","1.x migration oldest first and creation-event ties");
     CheckHistory(m.Ordered&&File.ReadAllBytes(main).SequenceEqual(bytes),"migration is in memory until next write");
     Logic.Move(m,delta.Id,1);
     CheckHistory(OrderOf(m)=="EDBAC"&&m.Tasks[2].Id==beta.Id&&m.Tasks[2].Done!="","move across completed row retains slot");
     int count=m.Events.Count;
     Logic.Move(m,alpha.Id,-1);Logic.Move(m,alpha.Id,10);
     CheckHistory(OrderOf(m)=="EDBAC"&&count==m.Events.Count,"out-of-range targets have no effect");
     db.Save(m);db=new Store(fake);m=db.Load();
     CheckHistory(OrderOf(m)=="EDBAC"&&m.Ordered&&File.ReadAllBytes(main+".bak").SequenceEqual(bytes),"manual order survives restart and legacy backup matches");
     Logic.Put(m,null,"F","","","2025-01-01 04:00:00");
     db.Save(m);db=new Store(fake);m=db.Load();
     CheckHistory(OrderOf(m)=="EDBACF","new submissions append despite backwards clock");
     Logic.Change(m,m.Tasks[2],"恢复","2026-12-30 22:32:33");
     Logic.Move(m,early.Id,5);
     CheckHistory(OrderOf(m)=="DBACFE","restored slot remains and move to end succeeds");
     db.Save(m);m=new Store(fake).Load();
     CheckHistory(OrderOf(m)=="DBACFE","manual order survives repeated restarts");
     var old=Logic.Copy(seed);
     old.Tasks.Single(i=>i.Id==early.Id).Created="";
     old.Events.Single(i=>i.Id==early.Id).Time="2026-12-28";
     Observe(OrderOf(new Store(WriteV1(old)).Load())=="EABCD","1.x empty Created uses known earlier creation date");
     var marks=new[]{new[]{"1. 确认","1."},new[]{"01、确认","01、"},new[]{"（2）确认","（2）"},new[]{"(3) 确认","(3)"},new[]{"①确认","①"},new[]{"一、确认","一、"},new[]{"第二项 确认","第二项"},new[]{"#9 确认","#9"},new[]{"7) 确认","7)"},new[]{"  12 确认","12"}};
     CheckHistory(marks.All(p=>WrittenNumber(p[0])==p[1]),"ten common typed numbering styles recognized");
     CheckHistory(new[]{"无编号","3.14 元","0.5小时复盘","12.1.3版本","2026-12-29确认","1.",""}.All(x=>WrittenNumber(x)==""),"decimal, version and unnumbered titles remain intact");
     Observe(WrittenNumber("14:30 开会")==""&&WrittenNumber("09：30 整理")=="","clock time is not an ordinal");
     Observe(WrittenNumber("3．14 元")=="","fullwidth decimal is not an ordinal");
     var n=new Model();
     var raw=new[]{"第一项 核对说明","2. 汇总记录","准备交付","4、讨论预算","0.5小时复核","12:30 跟进回复","例会记录"};
     foreach(string s in raw)Logic.Put(n,null,s,"","",time);
     string cached=new JavaScriptSerializer().Serialize(n);
     var sandbox=new Store("numbers-"+Guid.NewGuid().ToString("N"));
     var board=new Board(sandbox,n,true);
     Layout(board,"numbers");board.Draw();
     CheckHistory(n.Tasks.Select(x=>x.Text).SequenceEqual(raw)&&cached==new JavaScriptSerializer().Serialize(n),"number rendering never modifies task or event data");
     CheckHistory(board.shownNumbers[n.Tasks[0].Id]=="1"&&board.ListTitle(n.Tasks[0])=="核对说明"&&board.shownNumbers[n.Tasks[2].Id]=="3","prefix consumed once and active positions numbered 1 to n");
     Logic.Move(n,n.Tasks.Last().Id,0);board.Draw();Layout(board,"moved");
     sandbox.Save(n);
     CheckHistory(sandbox.Load().Tasks.Select(t=>t.Text).SequenceEqual(raw.Skip(raw.Length-1).Concat(raw.Take(raw.Length-1)))&&sandbox.Load().Events.Select(e=>e.Text).SequenceEqual(raw),"post-drag saved text and history stay literal");
     var legacyNums=new Model();
     foreach(string text in new[]{"1. 第一项","2. 第二项","3. 第三项","3.14 元费用"}){var a=Logic.Put(legacyNums,null,text,"","",time);a.Origin="旧版";}
     var lboard=new Board(sandbox,legacyNums,true);
     Observe(lboard.ListTitle(legacyNums.Tasks.Last())=="3.14 元费用","legacy numbered group does not truncate a decimal amount");
     var mixed=new Model();
     foreach(string text in new[]{"A","1. 手写","B"})Logic.Put(mixed,null,text,"","",time);
     var mboard=new Board(sandbox,mixed,true);
     Console.WriteLine("Mixed auto/manual/auto display: "+String.Join(" | ",mixed.Tasks.Select(t=>mboard.shownNumbers[t.Id])));
     CheckHistory(observed==0,"no numbering edge cases failed");
     CheckHistory(String.Join(",",mixed.Tasks.Select(t=>mboard.shownNumbers[t.Id]))=="1,2,3"&&mboard.ListTitle(mixed.Tasks[0])=="手写","typed item pushes prior positions down");
     var slots=new Model();
     foreach(var s in new[]{"A","B","C","D","E","F","G"})Logic.Put(slots,null,s,"","",time);
     var fifth=Logic.Put(slots,null,"5. 插入","","",time);
     CheckHistory(slots.Tasks[4]==fifth&&slots.Tasks[5].Text=="E"&&slots.Tasks[7].Text=="G","inserting position 5 shifts the old fifth onward");
     Logic.Move(slots,fifth.Id,1);
     Logic.Put(slots,fifth,fifth.Text,"note only","2027-04-01 01:02:03",time);
     CheckHistory(slots.Tasks[1]==fifth,"editing a note or reminder never replays an old prefix");
     Logic.Put(slots,fifth,"5. 插入","note","",time,true);
     CheckHistory(slots.Tasks[4]==fifth,"explicitly retyping the same instruction moves again");
     Logic.Change(slots,slots.Tasks[0],"完成",time);
     var checkBoard=new Board(sandbox,slots,true);
     CheckHistory(!checkBoard.shownNumbers.ContainsKey(slots.Tasks[0].Id)&&checkBoard.shownNumbers[fifth.Id]=="4","completion drops the number and closes the gap");
     Logic.Put(slots,null,"99、末尾","","",time);
     var first=Logic.Put(slots,null,"（1）首位","","",time);
     checkBoard.Draw();
     CheckHistory(checkBoard.shownNumbers[first.Id]=="1"&&checkBoard.ListTitle(slots.Tasks.Last())=="末尾","typed positions clamp to the active list only");
     CheckHistory(slots.Tasks.Where(Logic.Live).Select(t=>checkBoard.shownNumbers[t.Id]).SequenceEqual(Enumerable.Range(1,9).Select(i=>i.ToString())),"1..N after mixed insert, reorder, edit and complete");
     var ordered=HistoryIndex.Query(slots,0,0,DateTime.Today,true,"");
     CheckHistory(ordered.Select(r=>r.Task).SequenceEqual(slots.Tasks.Where(Logic.Live).Concat(slots.Tasks.Where(Logic.Completed)))&&
       ordered.Select(r=>r.Number).SequenceEqual(Enumerable.Range(1,9).Concat(new[]{0})),"history follows manual positions and only live tasks receive desktop numbers");
     var changes=HistoryIndex.Query(slots,4,0,DateTime.Today,true,"");
     CheckHistory(changes.All(r=>r.Number==0)&&changes.Select(r=>r.Text).SequenceEqual(slots.Events.Select(e=>e.Text)),"numbering does not reorder the change log");
     var tasks=new Model();
     foreach(string text in new[]{"1. A","2. B","3. C","8.7B 展板设计"})Logic.Put(tasks,null,text,"","",time).Origin="旧版";
     var db2=new Store("synthetic-"+Guid.NewGuid());var drag=new Board(db2,tasks,true);
     Layout(drag,"");
     CheckHistory(drag.ListTitle(tasks.Tasks.Last())=="7B 展板设计","legacy mark before model text");
     var original=tasks.Tasks.Select(t=>t.Id).ToList();
     drag.grip=(System.Windows.FrameworkElement)drag.taskRows[0].Tag;
     drag.dragRow=drag.taskRows[0];drag.startIndex=0;drag.dropIndex=0;drag.startY=5;drag.DragAt(165);
     CheckHistory(drag.sliding&&drag.dropIndex==3,"drag handle crosses three variable height rows");
     drag.EndReorder(false);
     CheckHistory(original.SequenceEqual(tasks.Tasks.Select(t=>t.Id)),"drag cancellation preserves all rows");
     drag.grip=(System.Windows.FrameworkElement)drag.taskRows[0].Tag;
     drag.dragRow=drag.taskRows[0];drag.startIndex=0;drag.dropIndex=0;drag.startY=5;drag.DragAt(165);drag.EndReorder(true);
     CheckHistory(db2.Load().Tasks.Last().Id==original.First() && tasks.Events.Count==4,"drag drop commits once without editing old history");
   }
 }
}
