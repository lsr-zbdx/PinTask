using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace PinTask {
  public static partial class TimeJobs {
    internal static bool Pending(Todo t){return t.TimeJob!="";}
    internal static void Clear(Todo t,string mode=""){
      t.TimeState=t.TimeJob=t.TimeNext=t.TimeRef=t.TimeWhy=t.TimeRoute=t.TimeSource="";
      t.TimeMode=mode;t.TimeTry=0;t.TimeBase=-1;
    }
    internal static void Stop(Todo t){
      Clear(t);
      if(t.Reminder!=""){
        t.TimeState="conflict";t.TimeWhy="已停止识别，旧提醒暂停。请手动确认或取消。";
      }
    }
    internal static void Set(Todo t,string value){
      if(value!=t.Reminder){t.Reminder=value;t.Notified="";}
    }
    internal static bool DependsOn(Dictionary<string,Todo> tasks,Todo child,string ancestor){
      int guard=tasks.Count;
      while(child!=null&&child.TimeSource!=""&&guard-->0){
        if(child.TimeSource==ancestor)return true;
        tasks.TryGetValue(child.TimeSource,out child);
      }
      return guard<0;
    }
    // Each direct link is resolved once, in parent-before-child order. A pending
    // or conflicted parent never leaves its followers firing at an obsolete time.
    internal static void Sync(Model model){
      if(!model.Tasks.Any(t=>t.TimeSource!=""))return;
      var tasks=model.Tasks.ToDictionary(t=>t.Id);
      var ready=new HashSet<string>();
      foreach(var task in model.Tasks.Where(t=>t.TimeSource!="")){
        var chain=new Stack<Todo>();var path=new HashSet<string>();
        var t=task;
        while(t!=null&&t.TimeSource!=""&&!ready.Contains(t.Id)){
          if(!path.Add(t.Id)){
            Clear(t);Set(t,"");t.TimeState="conflict";t.TimeWhy="关联形成循环，请手动设置提醒。";break;
          }
          chain.Push(t);tasks.TryGetValue(t.TimeSource,out t);
        }
        while(chain.Count>0){
          var child=chain.Pop();ready.Add(child.Id);
          if(child.TimeSource==""||Pending(child))continue;
          Todo parent;
          if(!Logic.Live(child)){Clear(child);continue;}
          string before=child.Reminder;
          if(!tasks.TryGetValue(child.TimeSource,out parent)||!Logic.Live(parent)){
            Clear(child);
            if(!Logic.Completed(parent))Set(child,"");
          }else{
            bool waiting=parent.TimeState!="";
            child.TimeState=waiting?"waiting":"";
            if(!waiting)Set(child,parent.Reminder);
          }
          if(child.Reminder!=before&&child.TimeState!="waiting")
            Logic.Record(model,child,"同步提醒",Logic.Now());
        }
      }
    }
  }

  public partial class Board {
    ApiProfiles providers;
    Func<TimeRequest,CancellationToken,Task<TimeDecision>> resolveTime;
    bool enableTestTime=false,enableTestLocal=false;
    bool TimeEnabled{get{return testing?enableTestTime:providers.Enabled&&canRecognize();}}
    bool LocalEnabled{get{return testing?enableTestLocal:providers.OfflineEnabled;}}
    CancellationTokenSource timeRequest;
    string runningTimeId="";
    bool timeClosed,timeViewDeferred;
    string openTimeEditor="";
    DateTime noTimeWorkUntil=DateTime.MinValue;
    void InitRecognition(){
      providers=new ApiProfiles(testing?System.IO.Path.Combine("isolated-api",Guid.NewGuid().ToString("N")):
        System.IO.Path.Combine(App.Home,"api"),testing);
      resolveTime=providers.Resolve;
      recognizeTitle=providers.Split;
      canRecognize=()=>providers.Origin(providers.Active)!="";
      recognitionModel=()=>providers.Model(providers.Active);
      Closed+=delegate{timeClosed=true;if(timeRequest!=null)timeRequest.Cancel();};
    }
    string TimeStatus(Todo t){
      switch(t.TimeState){
        case "pending":return t.TimeJob!=runningTimeId&&WaitForParent(t)?"等待前置项":"AI 识别中";
        case "retry":return "AI 待重试"+(t.TimeNext.Length>=16?" · "+t.TimeNext.Substring(11,5):"");
        case "blocked":return "AI 暂停 · 检查设置";
        case "conflict":return "时间待确认";
        case "waiting":return "等待关联时间";
      }
      string n;
      return t.TimeSource!=""&&shownNumbers.TryGetValue(t.TimeSource,out n)?"跟随第 "+n+" 项":"";
    }
    string BoardTime(Todo t){
      var status=TimeStatus(t);
      if(t.TimeState!="")return status;
      var stamp=t.Reminder==""?"":Logic.ReminderLabel(t.Reminder)+(t.Notified!=""?"   已提醒":"");
      return stamp+(stamp!=""&&status!=""?"  ·  ":"")+status;
    }
    string TimeTip(Todo t){
      string status=TimeStatus(t);
      return status+(t.TimeWhy==""?"":(status==""?"":"\n")+t.TimeWhy);
    }
    int PriorEntry(Todo task){
      int last=m.Events.FindLastIndex(e=>e.Id==task.Id);
      return last<=0?-1:m.Events.FindLastIndex(last-1,e=>e.Id==task.Id);
    }
    // A local result is never used as a fallback for an in-flight API request.
    // Manual reminders and relative times survive ordinary spelling edits.
    void ScheduleLocal(Todo t,Entry prev,bool changed){
      if(TimeJobs.Pending(t))TimeJobs.Stop(t);
      if(!LocalEnabled)return;
      if(prev!=null&&!changed&&(t.Reminder!=""||t.TimeMode=="manual"||t.TimeSource!=""))return;
      string next=OfflineClock.Detect(ListTitle(t),t.ActiveNote,DateTime.Now);
      if(next==""&&(!changed||t.Reminder==""))return;
      string old=t.Reminder;
      TimeJobs.Clear(t,"offline");
      TimeJobs.Set(t,next);
      if(next==""&&TimeHints.MayHaveTime(t.Text,t.ActiveNote)&&
         !System.Text.RegularExpressions.Regex.IsMatch(t.Text+" "+t.ActiveNote,@"(?:取消|不用|无需|不要|关闭|不必|别).{0,5}提醒")){
        t.TimeState="conflict";t.TimeWhy="本机未找到唯一的未来时间，请手动确认。";
      }
      if(old!=next)Logic.Record(m,t,next==""?"撤回提醒":"本机提醒",Logic.Now());
    }
    // Called inside the same transaction as the actual edit. Relative times
    // keep the edit's reference clock across restarts and exponential backoff.
    void ScheduleTime(Todo t,bool manual=false,bool force=false){
      if(!Logic.Live(t))return;
      if(manual){TimeJobs.Clear(t,"manual");return;}
      int previous=TimeJobs.Pending(t)?t.TimeBase:force?-1:PriorEntry(t);
      var prev=previous<0?null:m.Events[previous];
      bool changed=prev!=null&&TimeHints.TimeChanged(prev.Text,prev.ActiveNote,t.Text,t.ActiveNote);
      if(!force&&!TimeEnabled){ScheduleLocal(t,prev,changed);return;}
      bool clues=TimeHints.MayHaveTime(t.Text,t.ActiveNote)||TimeHints.MayDepend(t.Text,t.ActiveNote);
      bool wasRelated=prev!=null&&TimeHints.MayDepend(prev.Text,prev.ActiveNote);
      if(!force&&!changed&&!TimeJobs.Pending(t)){
        if(t.TimeMode=="manual"||t.TimeMode==""&&t.Reminder!=""&&prev!=null)return;
        if(!clues&&!wasRelated)return;
        if(t.TimeMode=="ai"&&t.Reminder!=""&&t.TimeState==""&&prev!=null&&prev.Text==t.Text&&
           !wasRelated&&!TimeHints.MayDepend(t.Text,t.ActiveNote))return;
      }
      if(!force&&!clues&&!changed&&!wasRelated&&t.TimeSource==""&&t.Reminder==""){
        TimeJobs.Clear(t);return;
      }
      var stamp=Logic.Now();
      t.TimeMode=force?"requested":"auto";
      t.TimeJob=Guid.NewGuid().ToString("N");t.TimeState="pending";t.TimeWhy="";
      t.TimeTry=0;t.TimeRef=stamp;t.TimeNext=stamp;t.TimeBase=previous;t.TimeRoute=providers.Route;
    }
    void RecheckTime(Todo task){
      var current=m.Tasks.FirstOrDefault(x=>x.Id==task.Id);
      if(!Logic.Live(current))return;
      if(Commit(delegate{ScheduleTime(current,false,true);})){
        RefreshTimeViews();KickTimeQueue();
      }
    }
    void RefreshTimeBoard(){
      timeViewDeferred=dragRow!=null||rightHeld||SizingBoard||preview!=null||menuRow!=null;
      if(!timeViewDeferred)Refresh();
    }
    void RefreshTimeViews(){
      if(timeClosed)return;
      RefreshTimeBoard();
      if(NB!=null&&!NB.Closed){
        var p=NB;var live=NBCurrent();
        if(Logic.Live(live)&&!p.Dirty&&!p.IME&&
           (ListTitle(live)!=p.OriginalTitle||live.Note!=p.OriginalNote)){
          bool previewing=p.ReadOnlyMode;
          if(previewing)NBPreview();
          p.Changing=true;
          int pos=p.Title.CaretIndex,body=p.Body.CaretIndex;
          p.Title.Text=ListTitle(live);p.Body.Text=live.Note;
          p.Title.CaretIndex=Math.Min(pos,p.Title.Text.Length);
          p.Body.CaretIndex=Math.Min(body,p.Body.Text.Length);
          p.OriginalTitle=p.Title.Text;p.OriginalNote=p.Body.Text;
          p.Changing=false;
          if(previewing)NBPreview();
        }
        NBMeta();NBUpdateIndex(false);
      }
      if(reminderCards.Count!=0)SyncReminders(true);
    }
    void KickTimeQueue(){
      if(!testing&&IsLoaded&&!timeClosed)Dispatcher.BeginInvoke(new Action(PumpTime),DispatcherPriority.Background);
    }
    async void PumpTime(){
      try{await ProcessTime();}
      catch{noTimeWorkUntil=DateTime.Now.AddMinutes(1);}
    }
    List<Todo> TimeCandidates(Todo t){
      var peers=TimeHints.Related(m.Tasks,t);
      if(t.TimeSource!=""){
        var source=m.Tasks.FirstOrDefault(p=>Logic.Live(p)&&p.Id==t.TimeSource);
        if(source!=null){peers.Remove(source);peers.Insert(0,source);}
      }
      return peers.Take(6).ToList();
    }
    bool WaitForParent(Todo t){
      if(t.TimeSource==""&&!TimeHints.MayDepend(t.Text,t.ActiveNote))return false;
      var live=m.Tasks.Where(Logic.Live).ToList();
      foreach(var candidate in TimeCandidates(t)){
        if(!TimeJobs.Pending(candidate)&&candidate.TimeState!="waiting")continue;
        if(candidate.TimeSource==t.Id)continue;
        bool named=TimeHints.ExplicitSource(live,t,candidate);
        if(candidate.Id==t.TimeSource||(!TimeHints.MayDepend(candidate.Text,candidate.ActiveNote)&&candidate.TimeSource==""))return true;
        // For circular hints, resolve the earlier submission first without inventing a dependency.
        if(named&&!TimeHints.ExplicitSource(live,candidate,t)){
          // A longer circular reference cannot be resolved by waiting for every member.
          var seen=new HashSet<string>{t.Id};var link=candidate;
          while(link!=null&&seen.Add(link.Id))
            link=TimeCandidates(link).FirstOrDefault(p=>TimeJobs.Pending(p)&&TimeHints.ExplicitSource(live,link,p));
          if(link==null||link.Id!=t.Id||live.IndexOf(t)!=live.FindIndex(p=>seen.Contains(p.Id)))return true;
          continue;
        }
        if(String.CompareOrdinal(candidate.TimeRef,t.TimeRef)<0||
           candidate.TimeRef==t.TimeRef&&live.IndexOf(candidate)<live.IndexOf(t))return true;
      }
      return false;
    }
    TimeRequest TimeInput(Todo t,out Dictionary<string,Todo> peers){
      var r=new TimeRequest{Title=ListTitle(t),Note=t.ActiveNote,PreviousReminder=t.Reminder,
        Reference=DateTime.ParseExact(t.TimeRef,Logic.Format,CultureInfo.InvariantCulture)};
      if(t.TimeBase>=0&&t.TimeBase<m.Events.Count&&m.Events[t.TimeBase].Id==t.Id){
        var e=m.Events[t.TimeBase];r.PreviousTitle=Logic.Title(e.Text);r.PreviousNote=e.ActiveNote;
      }
      peers=new Dictionary<string,Todo>();
      if(t.TimeSource!=""||TimeHints.MayDepend(t.Text,t.ActiveNote)||!TimeHints.MayHaveTime(t.Text,t.ActiveNote)){
        var map=m.Tasks.ToDictionary(x=>x.Id);
        var live=m.Tasks.Where(Logic.Live).ToList();
        foreach(var related in TimeCandidates(t)){
          if(related.Reminder==""||related.TimeState!=""||TimeJobs.DependsOn(map,related,t.Id))continue;
          string key="p"+(live.IndexOf(related)+1);
          peers[key]=related;
          if(related.Id==t.TimeSource)r.PreviousSource=key;
          r.Peers.Add(new TimePeer{Id=key,Title=ListTitle(related),Reminder=related.Reminder});
        }
      }
      return r;
    }
    void RetryTime(Todo t,bool retry,string reason){
      t.TimeTry=Math.Min(20,t.TimeTry+1);
      t.TimeState=retry?"retry":"blocked";
      t.TimeWhy=reason;
      int delay=Math.Min(1800,15*(1<<Math.Min(7,t.TimeTry-1)));
      t.TimeNext=retry?Logic.Stamp(DateTime.Now.AddSeconds(delay)):"";
    }
    void FinishTime(Todo task,TimeDecision decision,Dictionary<string,Todo> peers){
      var before=task.Reminder;
      string next="",source="",state="";
      switch(decision.Kind){
        case "keep":
          next=before;
          if(task.TimeSource!=""&&peers.Values.Any(p=>p.Id==task.TimeSource))source=task.TimeSource;
          break;
        case "time":
          if(String.CompareOrdinal(decision.Reminder,task.TimeRef)<=0)state="conflict";
          else next=decision.Reminder;
          break;
        case "inherit":
          Todo candidate;
          if(!peers.TryGetValue(decision.Source,out candidate)||!Logic.Live(candidate)||candidate.Reminder==""||
            candidate.TimeState!=""||TimeJobs.DependsOn(m.Tasks.ToDictionary(x=>x.Id),candidate,task.Id))state="conflict";
          else if(String.CompareOrdinal(candidate.Reminder,task.TimeRef)<=0&&task.TimeSource!=candidate.Id){
            state="conflict";decision.Reason="前置项时间已过，请确认新时间。";
          }else{source=candidate.Id;next=candidate.Reminder;}
          break;
        case "none":break;
        default:state="conflict";break;
      }
      // The reminder and the accepted rewrite are a single change. Existing versions stay in Events.
      bool rewrite=false;
      if(state==""&&next!=""&&(decision.Kind=="time"||decision.Kind=="inherit")&&
         !String.IsNullOrWhiteSpace(decision.Title)){
        string title=Logic.Title(decision.Title.Trim()).Trim();
        if(title!=""){
          if(!m.Events.Any(e=>e.Id==task.Id&&e.Text==task.Text&&e.Note==task.Note))
            Logic.Record(m,task,"整理前",Logic.Now());
          // Re-checking an AI headline must not stack AI paraphrases above the user's own words.
          var prior=m.Events.FindLast(e=>e.Id==task.Id&&e.Action=="AI 整理");
          int priorLength=task.Note.Length;
          if(prior==null||prior.Text!=task.Text)OriginalContent.Preserve(task,task.Text);
          rewrite=title!=ListTitle(task)||task.Note.Length!=priorLength;
          if(title!=ListTitle(task))task.Text=title;
        }
      }
      TimeJobs.Clear(task,"ai");
      task.TimeState=state;task.TimeSource=source;
      task.TimeWhy=state=="conflict"?(decision.Kind=="time"?"识别到的时间已过，请重新确认。":decision.Reason):"";
      TimeJobs.Set(task,next);
      if(rewrite||before!=next)Logic.Record(m,task,rewrite?"AI 整理":source==""?"识别提醒":"关联提醒",Logic.Now());
    }
    async Task ProcessTime(){
      if(timeClosed||timeRequest!=null||DateTime.Now<noTimeWorkUntil)return;
      string now=Logic.Now();
      var queue=m.Tasks.Where(x=>Logic.Live(x)&&TimeJobs.Pending(x)&&x.TimeNext!=""&&
        String.CompareOrdinal(x.TimeNext,now)<=0).OrderBy(x=>x.TimeRef,StringComparer.Ordinal).ToList();
      var task=queue.FirstOrDefault(x=>(TimeEnabled||x.TimeMode=="requested")&&
        x.Id!=openTimeEditor&&!(NB!=null&&NB.Id==x.Id&&(NB.Dirty||NB.IME))&&!WaitForParent(x));
      if(task==null)return;
      var job=task.TimeJob;
      var request=timeRequest=new CancellationTokenSource();runningTimeId=job;
      try{
        Dictionary<string,Todo> peers=null;
        TimeDecision decision=null;
        SmartFailure failure=null;
        TimeRequest input=null;
        try{
          if(task.TimeRoute!=providers.Route)throw new SmartFailure("服务已切换，请重新识别。",false);
          input=TimeInput(task,out peers);
          decision=await resolveTime(input,request.Token);
        }catch(OperationCanceledException){if(request.IsCancellationRequested)return;failure=new SmartFailure("识别超时",true);}
         catch(SmartFailure ex){failure=ex;}
         catch(ArgumentException){failure=new SmartFailure("内容过长或格式不支持，请缩短后重新识别。",false);}
         catch(Exception){failure=new SmartFailure("识别未完成，将自动重试。",true);}
        if(timeClosed||request.IsCancellationRequested)return;
        task=m.Tasks.FirstOrDefault(x=>Logic.Live(x)&&x.TimeJob==job);
        if(task==null||task.Id==openTimeEditor||
           NB!=null&&NB.Id==task.Id&&(NB.Dirty||NB.IME))return;
        if(task.TimeRoute!=providers.Route)failure=new SmartFailure("服务已切换，请重新识别。",false);
        var current=task;
        if(!Commit(delegate{
          if(failure!=null){RetryTime(current,failure.Retryable,failure.Message);return;}
          Dictionary<string,Todo> fresh;
          var latest=TimeInput(current,out fresh);
          if(input.Peers.Count!=latest.Peers.Count||input.Peers.Any(p=>!fresh.ContainsKey(p.Id)||
            fresh[p.Id].Id!=peers[p.Id].Id||fresh[p.Id].Reminder!=p.Reminder||ListTitle(fresh[p.Id])!=p.Title)){
            current.TimeState="pending";return;
          }
          FinishTime(current,decision,fresh);
        }))noTimeWorkUntil=DateTime.Now.AddMinutes(1);
        else RefreshTimeViews();
      }finally{
        timeRequest=null;runningTimeId="";request.Dispose();KickTimeQueue();
      }
    }
  }
}
