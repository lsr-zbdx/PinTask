using System;
using System.Collections.Generic;
using System.Linq;

namespace PinTask {
  public partial class Board {
    static int hintChecks;
    static void AssertHint(bool valid,string label){
      hintChecks++;
      if(!valid){Console.Error.WriteLine("FAIL "+label);Environment.ExitCode=1;}
    }
    static Todo HintTask(string id,string title,string note=""){
      return new Todo{Id=id,Text=title,Note=note};
    }
    static void EventHints(){
      var meeting=HintTask("m","开会");meeting.Reminder="2027-01-01 17:30:00";
      var review=HintTask("r","明天下午三点项目评审会");review.Reminder="2027-01-01 15:00:00";
      var inactive=HintTask("old","开会");inactive.Done="done";
      var tasks=new[]{HintTask("n","客户回访","下午开会"),HintTask("1","预订会议室"),
        HintTask("2","发邮件给活动志愿者"),HintTask("3","会后发报告"),
        HintTask("4","准备开会材料"),HintTask("5","发邮件"),HintTask("6","整理会议纪要"),
        inactive,meeting};
      foreach(string link in new[]{"开完会展位表通过邮件发给志愿者","开完会把展位表发给志愿者","会后发报告",
        "会议结束后发邮件","等散会再联系","开会后整理纪要","参加完会议再回家","开完会明天19:30发报告"}){
        AssertHint(TimeHints.MayDepend(link,"")&&TimeHints.MayDepend("邮件",link),"meeting cue "+link);
        var item=HintTask("x",link);
        AssertHint(TimeHints.Related(tasks,item).SequenceEqual(new[]{meeting}),"meeting only "+link);
        AssertHint(TimeHints.Related(tasks,HintTask("x","发邮件",link)).SequenceEqual(new[]{meeting}),
          "meeting from description "+link);
      }
      var after=HintTask("x","会后发报告");
      var possible=TimeHints.Related(tasks.Concat(new[]{review}),after);
      AssertHint(possible.Count==2&&possible.Contains(meeting)&&possible.Contains(review),"leave multiple meetings to model");
      AssertHint(!TimeHints.Related(tasks.Where(t=>t!=meeting),after).Any(),"never infer a meeting from a sibling or private note");
      var original=HintTask("u","归档","跟第1项开完会发邮件");
      original.OriginalChars=original.Note.Length;
      AssertHint(!TimeHints.Related(tasks,original).Any()&&!TimeHints.ExplicitSource(tasks.ToList(),original,tasks[0]),
        "original text prefix cannot reinstate an old dependency");
      original.Note+="\n会后发报告";
      AssertHint(TimeHints.Related(tasks,original).SequenceEqual(new[]{meeting}),"new note after retained prefix remains active");
      foreach(var sample in new[]{
        new[]{"写完周报后发邮件","写周报","写论文"},
        new[]{"看完需求文档再发邮件","查看需求文档","批改需求文档"},
        new[]{"看完报告后发邮件","阅读报告","看完报告后出门"},
        new[]{"开完项目评审会发邮件","参加项目评审会","整理项目评审会材料"},
        new[]{"培训后发邮件","参加新人培训","准备培训材料"},
        new[]{"拿到合同后发邮件","领取合同","拟定合同"},
        new[]{"收到样品再发邮件","签收样品","签收快递"},
        new[]{"读完论文后发邮件","读论文","写论文"},
        new[]{"面试结束后发邮件","参加面试","整理面试题"}
      }){
        var first=HintTask("f",sample[1]);
        AssertHint(TimeHints.MayDepend(sample[0],"")&&TimeHints.MayDepend("",sample[0]),"event cue "+sample[0]);
        AssertHint(TimeHints.Related(new[]{first,HintTask("z",sample[2]),HintTask("y","发邮件")},HintTask("x",sample[0]))
          .SequenceEqual(new[]{first}),"event anchor "+sample[0]);
      }
      foreach(string plain in new[]{"开会","会议室","买学习资料","看完整文档","研究社会后勤成本","研究培训后台","签收样品"}){
        AssertHint(!TimeHints.MayDepend(plain,""),"unrelated text "+plain);
      }
    }
    [STAThread]public static void Main(){
      EventHints();
      foreach(string cue in new[]{
        "v3样册校对晚上7.30结束","7.30完成","明早９点交稿","今晚","明晚八点一刻","下周五下午3点半","半个小时后",
        "25 分钟后","12月31日","三十一号下午三点","19时30分","一刻钟后开会","周三","本月","月底","2027-01-01",
        "2027/1/1","3月1号","08:03","１２：５０","11:59:01","每天","提前通知","已过期","改期","取消提醒","7:30.","７．３０。",
        "不要提醒","提醒我","上午","下班前","月底再说","09:00 至 17:30","明天9点或后天十点","tomorrow","next Friday","9 pm","in 45 minutes"}){
        AssertHint(TimeHints.MayHaveTime(cue,""),"title cue "+cue);
        AssertHint(TimeHints.MayHaveTime("标题",cue),"description cue "+cue);
      }
      foreach(string plain in new[]{null,""," ","v3样册校对","v3样册校对的下游","5. 排版校对","2、交付样稿","第3项","检查 v1.2.3","v3.30 测试","使用 7.30GB 显存","task 4","检查 CPU / GPU","训练轮次 7.30%","将项目发给同事","下载 7B 模型","192.168.1.2"}){
        AssertHint(!TimeHints.MayHaveTime(plain,plain),"avoid clock false positive "+plain);
      }
      foreach(string link in new[]{"v3样册校对的下游","上游","等印刷完成后寄出","部署结束后发邮件","与第3项同步","跟随任务2","与任务1同时","上一条","前置任务","样册校对后续","待测试通过后","v3样册校对后跑评测","depends on build"}){
        AssertHint(TimeHints.MayDepend(link,""),"title dependency "+link);
        AssertHint(TimeHints.MayDepend("",link),"description dependency "+link);
      }
      AssertHint(!TimeHints.MayDepend("5. 排版校对","使用 CPU 和 GPU"),"no blanket dependency");
      AssertHint(!TimeHints.MayDepend("任务2",""),"mere number");
      AssertHint(TimeHints.TimeChanged("今晚7.30开会","","今晚8.30开会",""),"dot time edit");
      AssertHint(TimeHints.TimeChanged("晚饭","七点","晚饭","八点"),"description time edit");
      AssertHint(TimeHints.TimeChanged("晚饭","七点","晚饭","七点半"),"part-hour edit");
      AssertHint(TimeHints.TimeChanged("负责人","周一","负责人","周二"),"weekday edit");
      AssertHint(TimeHints.TimeChanged("明天开会","","开会",""),"removed day");
      AssertHint(TimeHints.TimeChanged("开会","9:20","开会",""),"removed note time");
      AssertHint(TimeHints.TimeChanged("开会","9:20","开会","取消提醒 9:20"),"cancellation");
      AssertHint(TimeHints.TimeChanged("开会","提醒","开会","不必再提醒"),"negative request");
      AssertHint(TimeHints.TimeChanged("开会","9:20前","开会","9:20后"),"inverted time cue");
      AssertHint(!TimeHints.TimeChanged("早上９：３０开会","带书","早上9:30开会","带纸笔"),"manual reminder unaffected by typo, width");
      AssertHint(!TimeHints.TimeChanged("文案A","周一开会","文案B","周一开会讨论后续"),"unrelated title and note edit");
      AssertHint(!TimeHints.TimeChanged("5. v3排版","周一结束","1. v3排版","周一结束"),"renumbering");
      AssertHint(!TimeHints.TimeChanged(null,null,"新事项","仅有备注"),"no cue introduced");

      var source=HintTask("s","5. v3样册校对晚上7.30结束");
      var target=HintTask("t","V3 样册校对的下游");
      var other=HintTask("o","v4样册校对今晚七点结束");
      var unrelated=HintTask("u","今晚7.30到家","v3 样册校对");
      var done=HintTask("d",source.Text);done.Done="done";
      var trash=HintTask("e",source.Text);trash.Deleted="deleted";
      var archived=HintTask("a",source.Text);archived.Archived="legacy";
      var sameId=HintTask("t",target.Text);
      var rows=new[]{unrelated,other,source,done,trash,archived,target};
      var matches=TimeHints.Related(rows,target);
      AssertHint(matches.SequenceEqual(new[]{source}),"different version, inactive, note-only peer and self excluded");
      AssertHint(TimeHints.Related(rows,sameId).SequenceEqual(new[]{source}),"self excluded by ID");
      var child=HintTask("c","准备下游","等 v3 样册校对完成后启动");
      AssertHint(TimeHints.Related(new[]{other,source,unrelated},child).SequenceEqual(new[]{source}),"current description reference");
      var gpu=HintTask("gpu","v3 GPU 样册校对今晚八点结束");
      var cpu=HintTask("cpu","v3 CPU 样册校对今晚九点结束");
      var gpuChild=HintTask("dst","v3 gpu 样册校对的下游");
      AssertHint(TimeHints.Related(new[]{gpu,cpu},gpuChild).SequenceEqual(new[]{gpu}),"CPU and GPU workloads separated");
      AssertHint(TimeHints.Related(new[]{gpu,cpu},target).Count==2,"ambiguous source left to model");
      var batch=Enumerable.Range(0,10).Select(i=>HintTask("x"+i,source.Text)).ToArray();
      batch[8].Reminder="2027-01-01 08:00:00";
      var top=TimeHints.Related(batch,target);
      AssertHint(top.Count==6&&top.Contains(batch[8]),"bounded candidates favour assigned reminder on ties");
      AssertHint(TimeHints.Related(rows,HintTask("new","跟第2项同步")).SequenceEqual(new[]{other}),"explicit number");
      AssertHint(TimeHints.Related(rows,HintTask("new","跟上一条同步")).SequenceEqual(new[]{target}),"relative number");
      AssertHint(TimeHints.Related(rows,HintTask("new","下游")).Count==0,"no blanket upload");
      AssertHint(TimeHints.Related(rows,HintTask("new","今晚7.30结束")).Count==0,"time alone is not a link");
      AssertHint(TimeHints.Related(new[]{HintTask("p","去印刷厂打样")},HintTask("q","打样完成后寄件")).Count==1,"short action reference");
      AssertHint(TimeHints.Related(new[]{HintTask("p","布置春季展览")},HintTask("q","春季展览结束后清场")).Count==1,"topic overlap");
      AssertHint(TimeHints.Related(new[]{HintTask("p","项目 Alpha 发版")},HintTask("q","ALPHA 上线后的跟进")).Count==1,"mixed English");
      if(Environment.ExitCode==0)Console.WriteLine("PASS "+hintChecks+" time and context hint checks");
    }
  }
}
