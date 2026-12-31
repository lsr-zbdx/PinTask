using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace PinTask {
  public partial class Board {
    // Split review is separate from the automatic single-task reminder queue.
    Func<string,DateTime,CancellationToken,Task<List<Suggestion>>> recognizeTitle;
    Func<bool> canRecognize;
    Func<string> recognitionModel;
    static bool FreshReminder(string stamp){
      return !String.IsNullOrEmpty(stamp)&&String.CompareOrdinal(stamp,Logic.Now())>0;
    }

    // Keep the original ID, activity history, manual position and favourite on the first item.
    // Each additional item is inserted directly after it in a single atomic commit.
    bool SaveRecognition(Todo existing,string source,string note,int index,List<Suggestion> items){
      if(items==null||items.Count==0)return false;
      var first=existing==null?null:m.Tasks.FirstOrDefault(x=>x.Id==existing.Id);
      if(existing!=null&&!Logic.Live(first))return false;
      if(items.Any(x=>String.IsNullOrWhiteSpace(x.Text)))return false;
      index=Math.Max(0,Math.Min(index,m.Tasks.Count(Logic.Live)-(first==null?0:1)));
      if(!Commit(delegate{
        var now=Logic.Now();
        var kept=new Todo{Note=note,OriginalChars=first==null?0:first.RetainedChars(note)};
        if(items.Count>1||items[0].Text.Trim()!=source.Trim())OriginalContent.Preserve(kept,source.Trim());
        for(int i=0;i<items.Count;i++){
          var prior=i==0?first:null;
          var choice=items[i];
          string title=choice.Text.Trim();
          if(i==0&&title==source.Trim()&&prior!=null&&title==ListTitle(prior).Trim())title=prior.Text;
          string reminder=choice.Reminder;
          var row=prior;
          if(prior==null||prior.Text!=title||prior.Note!=kept.Note||prior.Reminder!=reminder)
            row=Logic.Put(m,prior,title,kept.Note,reminder,now,false,kept.OriginalChars);
          TimeJobs.Clear(row,"manual");Logic.Move(m,row.Id,index+i);
        }
      }))return false;
      recent="";Refresh();list.UpdateLayout();
      if(index<taskRows.Count)taskRows[index].BringIntoView();
      return true;
    }

    void RecognizeSaved(Window owner,Todo item){
      var current=m.Tasks.FirstOrDefault(x=>x.Id==item.Id);
      if(!Logic.Live(current))return;
      string title=ListTitle(current);
      int index=m.Tasks.Where(Logic.Live).TakeWhile(x=>x.Id!=current.Id).Count();
      SmartSplit(owner,title,items=>{
        if(!SaveRecognition(current,title,current.Note,index,items))return;
        if(NB!=null&&NB.Win==owner){
          NBBind(current);NBUpdateIndex(true);
        }
      },true,current.Reminder==""?null:current.Reminder,delegate{RecheckTime(current);},current.ActiveNote);
    }
  }
}
