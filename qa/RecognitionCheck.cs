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
    static int passed;
    static void VerifyRecognition(bool ok,string name){
      if(!ok)throw new Exception(name);
      Console.WriteLine("PASS "+name);passed++;
    }
    static IEnumerable<T> FindControls<T>(DependencyObject root) where T:FrameworkElement{
      if(root is T)yield return (T)root;
      for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        foreach(var item in FindControls<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    static T FindVisible<T>(Window w,string name) where T:FrameworkElement{
      w.UpdateLayout();
      return FindControls<T>(w).FirstOrDefault(x=>x.IsVisible&&
        AutomationProperties.GetName(x).StartsWith(name,StringComparison.Ordinal));
    }
    static void Push(Window w,string name){
      var button=FindVisible<Button>(w,name);
      if(button==null||!button.IsEnabled)throw new Exception("Missing button "+name);
      button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static void Pump(Window w){
      var frame=new DispatcherFrame();
      var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
      tick.Tick+=delegate{tick.Stop();frame.Continue=false;};
      tick.Start();Dispatcher.PushFrame(frame);w.UpdateLayout();
    }
    static void Shot(Window w,string name){
      w.UpdateLayout();
      var image=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),
        96,96,PixelFormats.Pbgra32);
      image.Render((FrameworkElement)w.Content);
      var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
      using(var f=File.Create(name+".png"))encoder.Save(f);
    }
    static string VisibleTime(Window w){
      var day=FindVisible<TextBox>(w,"日期");
      var clock=FindVisible<TextBox>(w,"24 小时");
      if(day==null&&clock==null)return "";
      if(day==null||clock==null)throw new Exception("Incomplete date and time controls");
      return day.Text+" "+clock.Text+":00";
    }
    static string TomorrowAt(int hour){
      return Logic.Stamp(DateTime.Today.AddDays(1).AddHours(hour));
    }
    void CheckEditor(Todo item,Action<Window,TextBox> inspect){
      bool ran=false;Exception error=null;
      var work=Dispatcher.BeginInvoke(new Action(delegate{
        var w=panel;
        try{
          if(w==null||!w.IsVisible)throw new Exception("Expected a visible task editor");
          ran=true;
          var title=FindVisible<TextBox>(w,"待办内容");
          if(title==null)throw new Exception("Missing task title");
          inspect(w,title);
          if(w.IsVisible)throw new Exception("Editor did not close on submit");
        }catch(Exception ex){error=ex;}
        finally{if(w!=null&&w.IsVisible)w.Close();}
      }),DispatcherPriority.ApplicationIdle);
      try{Edit(item);}finally{work.Abort();}
      if(error!=null)throw error;
      if(!ran)throw new Exception("Task editor was never shown");
    }
    // Exercise the same persistence, dispatch, retry, and editor paths with an isolated
    // store. Every transport in this suite completes synchronously and stays offline.
    static Board TestBoard(string dir){
      var db=new Store(dir);var data=db.Load();
      data.Pinned=false;data.Positioned=true;data.Left=90;data.Top=60;data.AutoWidth=false;data.Width=402;
      var board=new Board(db,data,true){ShowActivated=false,ShowInTaskbar=false};
      board.enableTestTime=true;
      board.resolveTime=(r,c)=>{throw new Exception("Unexpected recognition request");};
      board.Show();board.UpdateLayout();return board;
    }
    static TimeDecision At(string stamp){return new TimeDecision{Kind="time",Reminder=stamp};}
    void RunQueue(){
      var work=ProcessTime();
      if(!work.IsCompleted)throw new Exception("A test transport tried to leave the synchronous offline harness");
      work.GetAwaiter().GetResult();
    }
    TimeRequest Answer(TimeDecision result){
      TimeRequest seen=null;
      resolveTime=(input,token)=>{seen=input;return Task.FromResult(result);};
      RunQueue();
      if(seen==null)throw new Exception("No pending request for "+result.Kind);
      return seen;
    }
    void EditFields(Todo task,string text,string memo,string shot=null){
      CheckEditor(task,(w,title)=>{
        if(text!=null)title.Text=text;
        if(memo!=null)FindVisible<TextBox>(w,"备注").Text=memo;
        if(shot!=null){
          Pump(w);
          VerifyRecognition(VisibleTime(w)=="","no guessed local reminder "+shot);
          Shot(w,shot);
        }
        Push(w,task==null?"添加":"保存");
      });
    }
    void Renote(Todo task,string note){
      Logic.Put(m,task,task.Text,note,task.Reminder,Logic.Now());
      ScheduleTime(task);
    }
    void ReminderChecks(){
      const string sample="明天下午三点开会";
      EditFields(null,sample,"准备展览资料","auto-light");
      var first=m.Tasks.Single();
      VerifyRecognition(first.Text==sample&&first.TimeState=="pending"&&first.Reminder=="",
        "title is committed before the first API result");
      var submitted=Answer(At(TomorrowAt(15)));
      VerifyRecognition(submitted.Title==sample&&submitted.Note=="准备展览资料"&&first.Reminder==TomorrowAt(15)&&
        !TimeJobs.Pending(first)&&first.TimeState=="","title and description reach the same request");
      EditFields(first,"明天下午四点开会",null);
      VerifyRecognition(TimeJobs.Pending(first)&&!Logic.Due(m,TomorrowAt(23)).Contains(first),
        "editing a scheduled title suspends obsolete reminder");
      var retimed=Answer(At(TomorrowAt(16)));
      VerifyRecognition(retimed.PreviousTitle==sample&&retimed.PreviousReminder==TomorrowAt(15)&&
        first.Reminder==TomorrowAt(16)&&m.Tasks.Count==1,"title edit reschedules original item");
      m.Dark=true;RenderOptions();Refresh();
      EditFields(null,"整理现场录音","明天上午九点联系剪辑师。","auto-dark");
      var memo=m.Tasks.Last();
      VerifyRecognition(memo.TimeState=="pending"&&memo.Reminder=="","description alone queues recognition");
      var fromNote=Answer(At(TomorrowAt(9)));
      VerifyRecognition(fromNote.Title==memo.Text&&fromNote.Note==memo.Note&&memo.Reminder==TomorrowAt(9),
        "description provides time without changing title");
      var oldNote=memo.Note;
      EditFields(memo,null,"改到明天下午五点联系剪辑师。");
      var edit=Answer(At(TomorrowAt(17)));
      VerifyRecognition(edit.PreviousNote==oldNote&&edit.Note==memo.Note&&edit.PreviousReminder==TomorrowAt(9)&&
        memo.Reminder==TomorrowAt(17),"note-only edit re-evaluates previous time");
      EditFields(memo,null,"联系剪辑师。");
      Answer(new TimeDecision{Kind="none"});
      VerifyRecognition(memo.Reminder==""&&!TimeJobs.Pending(memo)&&memo.TimeState=="",
        "explicit no-time decision clears removed reminder");
      EditFields(first,null,"另一个通知写明天上午十点，尚未确定。");
      Answer(new TimeDecision{Kind="conflict",Reason="两个时间冲突"});
      VerifyRecognition(first.TimeState=="conflict"&&first.Reminder==""&&TimeTip(first).Contains("冲突")&&
        !Logic.Due(m,TomorrowAt(23)).Contains(first),"conflicting times stay visible without firing");
      EditFields(first,null,"另一个通知写明天上午十点，选后者。");
      VerifyRecognition(TimeJobs.Pending(first),"conflict resolution with unchanged time tokens is reconsidered");
      Answer(new TimeDecision{Kind="conflict",Reason="需确认"});
      CheckEditor(first,(w,title)=>{Push(w,"明早 9 点");Push(w,"保存");});
      VerifyRecognition(first.Reminder==TomorrowAt(9)&&first.TimeState==""&&first.TimeMode=="manual",
        "manual selection resolves conflict");
      CheckEditor(first,(w,title)=>{
        Push(w,"打开或取消提醒");
        FindVisible<TextBox>(w,"备注").Text="改到明天上午十一点";
        Push(w,"保存");
      });
      VerifyRecognition(first.TimeMode=="manual"&&first.Reminder==""&&!TimeJobs.Pending(first),
        "explicit cancellation overrides a new time in the same edit");
      CheckEditor(null,(w,title)=>{title.Text=sample;Push(w,"明早 9 点");Push(w,"添加");});
      var explicitTask=m.Tasks.Last();
      VerifyRecognition(explicitTask.Reminder==TomorrowAt(9)&&!TimeJobs.Pending(explicitTask)&&
        explicitTask.TimeMode=="manual","manual time wins over same-save content");
      EditFields(null,"整理投影片","检查拼写");
      var plain=m.Tasks.Last();
      VerifyRecognition(plain.TimeState==""&&!TimeJobs.Pending(plain)&&plain.Reminder=="",
        "plain task saved without network");
      RecheckTime(plain);
      VerifyRecognition(TimeJobs.Pending(plain),"manual recheck bypasses hints");
      Answer(new TimeDecision{Kind="none"});
      enableTestTime=false;
      EditFields(null,"明天下午两点看样张","");
      VerifyRecognition(!TimeJobs.Pending(m.Tasks.Last())&&m.Tasks.Last().Reminder=="",
        "disabled auto mode does not infer a local time");
      enableTestTime=true;
    }
    string RetryChecks(){
      EditFields(null,"v3样册校对明天晚上7.30结束","核对输出日志");
      var parent=m.Tasks.Single();
      EditFields(null,"v3样册校对的下游","");
      var child=m.Tasks.Last();
      VerifyRecognition(TimeJobs.Pending(parent)&&TimeJobs.Pending(child),"upstream and dependent both queue");
      Shot(this,"board-pending");
      int calls=0;
      string reference=parent.TimeRef;
      resolveTime=(input,token)=>{
        calls++;
        var fail=new TaskCompletionSource<TimeDecision>();
        fail.SetException(new OperationCanceledException("timeout"));return fail.Task;
      };
      RunQueue();
      VerifyRecognition(parent.TimeState=="retry"&&parent.TimeTry==1&&String.CompareOrdinal(parent.TimeNext,Logic.Now())>0&&
        parent.TimeRef==reference&&parent.Reminder==""&&child.Reminder=="","timeout records a future retry without inventing a time");
      RunQueue();
      VerifyRecognition(calls==1&&child.TimeState=="pending","dependent waits through upstream backoff");
      Shot(this,"board-retry");
      return reference;
    }
    void FollowChecks(string dir,string reference){
      var parent=m.Tasks[0];var child=m.Tasks[1];
      VerifyRecognition(parent.TimeState=="retry"&&parent.TimeTry==1&&parent.TimeRef==reference&&
        TimeJobs.Pending(parent)&&TimeJobs.Pending(child),"queued job and retry counter survive restart");
      parent.TimeNext=Logic.Now();
      string first=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(19).AddMinutes(30));
      var answered=Answer(At(first));
      VerifyRecognition(Logic.Stamp(answered.Reference)==reference&&answered.Title==parent.Text&&
        parent.Reminder==first&&parent.TimeTry==0&&parent.TimeNext=="","retry keeps the original reference time");
      var related=Answer(new TimeDecision{Kind="inherit",Source="p1"});
      VerifyRecognition(related.Title==child.Text&&related.Peers.Any(p=>p.Id=="p1"&&p.Title==parent.Text&&p.Reminder==first)&&
        child.TimeSource==parent.Id&&child.Reminder==first,"dependent inherits time by validated ordinal");
      EditFields(null,"整理下游输出","跟随第2项的提醒");
      var last=m.Tasks.Last();
      var third=Answer(new TimeDecision{Kind="inherit",Source="p2"});
      VerifyRecognition(third.Peers.Any(p=>p.Id=="p2"&&p.Title==child.Text)&&last.TimeSource==child.Id&&
        last.Reminder==first,"description reference creates a two-hop link");
      Shot(this,"board-follow");
      Commit(delegate{Logic.Move(m,last.Id,0);});
      EditFields(parent,"v3样册校对明天晚上8.30结束",null);
      VerifyRecognition(child.TimeState=="waiting"&&last.TimeState=="waiting"&&
        !Logic.Due(m,TomorrowAt(23)).Any(),"pending parent suppresses obsolete alerts throughout chain");
      string changed=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(20).AddMinutes(30));
      Answer(At(changed));
      VerifyRecognition(child.Reminder==changed&&last.Reminder==changed&&last.TimeState==""&&child.TimeState==""&&
        shownNumbers[last.Id]=="1","source edits propagate across reordered chain");
      var disk=new Store(dir).Load();
      VerifyRecognition(disk.Tasks.Single(t=>t.Id==last.Id).TimeSource==child.Id&&
        disk.Tasks.All(t=>t.Reminder==changed),"links and sync persist without relying on order");
      EditFields(last,null,"跟随第2项的提醒，保存输出");
      var again=Answer(new TimeDecision{Kind="keep"});
      VerifyRecognition(again.PreviousSource=="p3"&&last.TimeSource==child.Id&&last.Reminder==child.Reminder,
        "reordered linked task retains its original source on keep");
      CheckEditor(child,(w,title)=>{Push(w,"明早 9 点");Push(w,"保存");});
      VerifyRecognition(child.TimeSource==""&&child.Reminder==TomorrowAt(9)&&last.Reminder==TomorrowAt(9)&&
        parent.Reminder==changed,"manual override detaches a follower and updates its descendants");
      EditFields(parent,"v3样册校对明天晚上九点结束",null);Answer(At(TomorrowAt(21)));
      VerifyRecognition(parent.Reminder==TomorrowAt(21)&&child.Reminder==TomorrowAt(9)&&last.Reminder==TomorrowAt(9),
        "detached task ignores later upstream changes");
      Commit(delegate{Logic.Change(m,child,"删除",Logic.Now());});
      VerifyRecognition(last.TimeSource==""&&last.Reminder=="","deleted source cannot leave an inherited alert");
    }
    void RewriteChecks(string path){
      EditFields(null,"v3样册校对","晚上7.30结束");
      var first=m.Tasks.Single();
      first.Starred=true;
      string originalId=first.Id,at=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(19.5));
      Answer(new TimeDecision{Kind="time",Reminder=at,Title="v3 样册校对结束",Note=""});
      var loaded=new Store(path).Load();
      VerifyRecognition(first.Id==originalId&&first.Starred&&first.Text=="v3 样册校对结束"&&
        first.ActiveNote=="晚上7.30结束"&&first.Note.Contains("v3样册校对")&&first.Reminder==at&&loaded.Tasks.Single().Text==first.Text&&
        loaded.Events.Any(e=>e.Text=="v3样册校对"&&e.Note=="晚上7.30结束")&&loaded.Events.Last().Action=="AI 整理",
        "atomic rewrite, reminder, full original history, ID and favourite persist");
      EditFields(first,null,first.Note+"\r\n核实日志");
      VerifyRecognition(!TimeJobs.Pending(first)&&first.Reminder==at,"simple edit after extraction keeps time");
      EditFields(null,"v3样册校对的下游","");
      var second=m.Tasks.Last();
      var sent=Answer(new TimeDecision{Kind="inherit",Source="p1",Title="v3 样册校对的下游任务",Note=""});
      VerifyRecognition(sent.Peers.Single().Title==first.Text&&second.TimeSource==first.Id&&second.Reminder==at&&
        second.Text=="v3 样册校对的下游任务","rewritten parent remains eligible and child is also rewritten");
      Shot(this,"board-rewrite");
      EditFields(first,null,"改到明天晚上八点");
      Answer(new TimeDecision{Kind="time",Title="v3 样册校对结束",Note="",Reminder=TomorrowAt(20)});
      VerifyRecognition(first.Reminder==TomorrowAt(20)&&second.Reminder==first.Reminder,
        "times change through description after extraction");
      EditFields(second,null,"跟第1项一致");
      resolveTime=(input,token)=>{throw new SmartFailure("timeout",true);};RunQueue();
      EditFields(null,"准备通知","跟第2项一致");
      var third=m.Tasks.Last();
      VerifyRecognition(WaitForParent(third),"explicit link to another retrying dependent waits");
      second.TimeNext=Logic.Now();Answer(new TimeDecision{Kind="inherit",Source="p1"});
      Answer(new TimeDecision{Kind="inherit",Source="p2"});
      VerifyRecognition(third.TimeSource==second.Id&&third.Reminder==first.Reminder,"dependent resumes after parent retry");
      EditFields(first,null,"明天九点或十点");
      Answer(new TimeDecision{Kind="conflict",Title="不应该替换",Note="错误示例"});
      VerifyRecognition(first.Text=="v3 样册校对结束"&&first.Note=="明天九点或十点"&&first.TimeState=="conflict",
        "no rewrite on conflict");
    }
    void NotebookRewriteChecks(){
      var w=NBWindow(new Rect(0,0,1366,768));
      w.Show();w.UpdateLayout();NBNew();
      NB.Title.Text="核对校样";NB.Body.Text="明天上午9点提醒，检查封面。";
      VerifyRecognition(NBSave(true)&&TimeJobs.Pending(NBCurrent()),"notebook edit schedules a description");
      Answer(new TimeDecision{Kind="time",Title="核对封面校样",Note="检查封面。",Reminder=TomorrowAt(9)});
      VerifyRecognition(NB.Title.Text=="核对封面校样"&&NB.Body.Text.Contains("核对校样")&&NB.Body.Text.EndsWith("明天上午9点提醒，检查封面。")&&
        !NB.Dirty&&NBCurrent().Reminder==TomorrowAt(9),"clean notebook adopts confirmed rewrite without re-saving");
      NB.Body.Text="改到明天下午3点";NBSave(true);
      resolveTime=(input,token)=>{
        NB.Body.Text="改到明天下午5点，保留草稿";
        return Task.FromResult(new TimeDecision{Kind="time",Title="旧结果",Note="",Reminder=TomorrowAt(15)});
      };
      RunQueue();
      VerifyRecognition(NB.Dirty&&NB.Body.Text.EndsWith("保留草稿")&&NBCurrent().Text!="旧结果",
        "typing during recognition protects the newer draft");
      NBSave(true);Answer(new TimeDecision{Kind="time",Title="核对封面校样",Note="保留草稿",Reminder=TomorrowAt(17)});
      VerifyRecognition(NB.Body.Text=="改到明天下午5点，保留草稿"&&NBCurrent().Reminder==TomorrowAt(17),"superseding draft resolves");
      w.Close();NB=null;
    }
    void MeetingChecks(string dir){
      var stamp=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(17.5));
      EditFields(null,"核对清单","");
      EditFields(null,"准备样品","");
      EditFields(null,"明天17:30开例会","");
      Answer(new TimeDecision{Kind="time",Title="开会",Note="不应写入",Reminder=stamp});
      var parent=m.Tasks.Last();
      const string original="开完会展位表通过邮件发给志愿者";
      EditFields(null,original,"");
      var child=m.Tasks.Last();
      VerifyRecognition(child.TimeState=="pending","meeting completion is a dependency cue even without time");
      var input=Answer(new TimeDecision{Kind="inherit",Source="p3",Title="会后把展位表发给志愿者",Note=""});
      VerifyRecognition(input.Peers.Single().Id=="p3"&&child.TimeSource==parent.Id&&child.Reminder==stamp&&
        child.Note==original&&parent.Note=="明天17:30开例会"&&parent.ActiveNote=="","real meeting phrase follows and retains the raw titles");
      Shot(this,"meeting-follow");
      EditFields(parent,null,parent.Note+"\r\n改到明天18:20");
      string changed=Logic.Stamp(DateTime.Today.AddDays(1).AddHours(18).AddMinutes(20));
      var next=Answer(new TimeDecision{Kind="time",Title="参加会议",Note="不要替换",Reminder=changed});
      VerifyRecognition(!next.Note.Contains("17:30")&&!next.PreviousNote.Contains("17:30")&&next.Note.Contains("18:20")&&
        child.Reminder==changed&&parent.Note=="明天17:30开例会\r\n改到明天18:20","kept old clock cannot mask an edited clock or accumulate AI titles");
      RecheckTime(child);
      var again=Answer(new TimeDecision{Kind="inherit",Source="p3",Title="会后寄出展位表",Note=""});
      VerifyRecognition(again.Note==""&&child.Note==original&&child.OriginalChars==original.Length,"repeated recognition is idempotent for originals");
      var loaded=new Store(dir).Load();
      VerifyRecognition(loaded.Tasks[3].TimeSource==loaded.Tasks[2].Id&&loaded.Tasks[3].ActiveNote==""&&
        loaded.Tasks[2].ActiveNote.Contains("18:20"),"source and active note survive restart");
    }
    void PreserveChecks(){
      string body="## 印刷安排\r\n- 保留首版  \r\n### 明细\r\n#项目\r\n\r\n[说明](https://example.org)";
      string title="明天下午三点核对印刷清单";
      EditFields(null,title,body);var task=m.Tasks.Last();
      Answer(new TimeDecision{Kind="time",Title="核对印刷清单",Note="错误的模型改写",Reminder=TomorrowAt(15)});
      VerifyRecognition(task.Note=="# "+title+"\r\n\r\n"+body&&task.ActiveNote==body,"prepend one higher heading and preserve every original body character");
      var w=NBWindow(new Rect(0,0,1366,768));w.Show();w.UpdateLayout();NBPick(task.Id);NBPreview();Pump(w);
      Shot(w,"original-in-note");
      var blocks=NB.Preview.Children.OfType<TextBlock>().ToList();
      var titles=blocks.SelectMany(b=>b.Inlines.OfType<System.Windows.Documents.Run>()).Select(inline=>inline.Text).ToList();
      VerifyRecognition(titles.Contains(title)&&titles.Contains("明细")&&blocks[0].FontSize>blocks[2].FontSize,"notebook preview renders heading levels");
      w.Close();NB=null;
      var fenced=new Todo{Note="~~~\n# skipped\n~~~\n#### 标题\n### 主节\n##sub"};
      OriginalContent.Preserve(fenced,"原本标题");
      VerifyRecognition(fenced.Note.StartsWith("## 原本标题\r\n\r\n~~~"),"ignore tags and code fences, inspect all headings");
      var flat=new Todo{Note="正文说明"};OriginalContent.Preserve(flat,"保留");
      var top=new Todo{Note="# 章"};OriginalContent.Preserve(top,"保留");
      VerifyRecognition(flat.Note=="# 保留\r\n\r\n正文说明"&&top.Note=="# 保留\r\n\r\n# 章","plain text and level one retain their text");
    }
    void OfflineChecks(){
      enableTestTime=false;enableTestLocal=true;
      EditFields(null,"整理资料","明天上午9点\n带纸样","local-hint");
      var item=m.Tasks.Last();
      VerifyRecognition(item.Reminder==TomorrowAt(9)&&item.TimeMode=="offline"&&!TimeJobs.Pending(item)&&
        item.Note.Contains("带纸样")&&item.Text=="整理资料","no-key mode recognizes locally without rewriting");
      EditFields(item,null,"明天下午四点");VerifyRecognition(item.Reminder==TomorrowAt(16),"local description reschedules");
      EditFields(item,null,"移去时刻");VerifyRecognition(item.Reminder==""&&!TimeJobs.Pending(item),"remove local reminder");
      EditFields(null,"明天17:30开例会","");
      EditFields(null,"开完会发邮件","");var last=m.Tasks.Last();
      VerifyRecognition(last.Reminder==""&&last.TimeSource==""&&!TimeJobs.Pending(last),"offline never associates tasks");
      CheckEditor(last,(w,title)=>{title.Text="明天下午6点发邮件";Push(w,"明早 9 点");Push(w,"保存");});
      VerifyRecognition(last.Reminder==TomorrowAt(9)&&last.TimeMode=="manual","manual time overrides local extraction");
      EditFields(null,"20分钟后检查","");var relative=m.Tasks.Last();
      string original=relative.Reminder;EditFields(relative,null,"核对进度");
      VerifyRecognition(original!=""&&original==relative.Reminder,"local relative time does not drift on other edits");
      enableTestTime=true;
      EditFields(null,"明天下午三点开会","");var online=m.Tasks.Last();
      resolveTime=(r,token)=>{throw new SmartFailure("请求超时",true);};RunQueue();
      VerifyRecognition(online.TimeState=="retry"&&online.Reminder=="","timeout stays queued with local option enabled");
    }
    void LateResultChecks(){
      EditFields(null,"确认版本","明早九点");
      var task=m.Tasks.Single();
      bool cancelled=false;
      string oldJob=task.TimeJob;
      resolveTime=(input,token)=>{
        // Interleave an edit after dispatch but before the old completion is observed.
        Commit(delegate{Renote(task,"明天下午四点");});
        cancelled=token.IsCancellationRequested;
        return Task.FromResult(At(TomorrowAt(9)));
      };
      RunQueue();
      VerifyRecognition(cancelled&&task.TimeJob!=oldJob&&TimeJobs.Pending(task)&&task.Reminder=="",
        "a superseded response cannot overwrite the newer description");
      Answer(At(TomorrowAt(16)));
      VerifyRecognition(task.Reminder==TomorrowAt(16),"replacement job alone commits");
      EditFields(task,null,"明天下午五点");
      resolveTime=(input,token)=>{throw new SmartFailure("检查设置",false);};
      RunQueue();
      VerifyRecognition(task.TimeState=="blocked"&&task.TimeNext==""&&!Logic.Due(m,TomorrowAt(23)).Contains(task),
        "credential failure pauses instead of looping");
      RecheckTime(task);
      Answer(At(TomorrowAt(17)));
      VerifyRecognition(task.TimeState==""&&task.Reminder==TomorrowAt(17),"manual retry clears blocked state");
      EditFields(task,null,"明天下午六点");
      resolveTime=(input,token)=>{
        Commit(delegate{Logic.Change(m,task,"完成",Logic.Now());});
        cancelled=token.IsCancellationRequested;
        return Task.FromResult(At(TomorrowAt(18)));
      };
      cancelled=false;RunQueue();
      VerifyRecognition(cancelled&&Logic.Completed(task)&&!TimeJobs.Pending(task)&&task.Reminder!=TomorrowAt(18)&&
        !Logic.Due(m,TomorrowAt(23)).Contains(task),"completion cancels in-flight reminders");
      EditFields(task,null,"完成后的备注改到明早八点");
      VerifyRecognition(!TimeJobs.Pending(task)&&Logic.Completed(task),"completed item edits never schedule reminders");
    }
    [STAThread]public static void Main(){
      using(var guard=new System.Threading.Timer(_=>{Console.Error.WriteLine("Recognition test timeout");Environment.Exit(1);},null,45000,-1)){
        try{
          var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
          string dir="recognition-"+Guid.NewGuid().ToString("N");
          var board=TestBoard(dir);board.ReminderChecks();board.Close();
          dir="chain-"+Guid.NewGuid().ToString("N");
          board=TestBoard(dir);string reference=board.RetryChecks();board.Close();
          board=TestBoard(dir);board.FollowChecks(dir,reference);board.Close();
          dir="rewrite-"+Guid.NewGuid().ToString("N");
          board=TestBoard(dir);board.RewriteChecks(dir);board.Close();
          board=TestBoard("nb-time-"+Guid.NewGuid().ToString("N"));board.NotebookRewriteChecks();board.Close();
          dir="meeting-"+Guid.NewGuid().ToString("N");
          board=TestBoard(dir);board.MeetingChecks(dir);board.Close();
          board=TestBoard("keep-"+Guid.NewGuid().ToString("N"));board.PreserveChecks();board.Close();
          board=TestBoard("offline-"+Guid.NewGuid().ToString("N"));board.OfflineChecks();board.Close();
          board=TestBoard("late-"+Guid.NewGuid().ToString("N"));board.LateResultChecks();board.Close();
          app.Shutdown();
          Console.WriteLine("PASS "+passed+" recognition queue checks");
        }catch(Exception ex){Console.Error.WriteLine(ex);Environment.Exit(1);}
      }
    }
  }
}
