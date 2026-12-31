using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PinTask {
  // These are routing hints only. No calendar math, inferred deadlines or
  // dependency decisions are made here. The model gets the original wording.
  internal static class TimeHints {
    const string Number=@"[0-9零〇一二两三四五六七八九十百千万半几]{1,8}";
    static Regex Pattern(string pattern){
      return new Regex(pattern,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(80));
    }
    static readonly Regex Timing=Pattern(
      @"(?<![a-z0-9_.])(?:\d{4}[-./]\d{1,2}[-./]\d{1,2}|\d{1,2}[-/]\d{1,2})(?!\d|[./-]\d)"+
      @"|(?<![a-z0-9_.])\d{1,2}(?:\s*:\s*\d{1,2}(?::\d{1,2})?|\.\d{2})(?:\s*[ap]m)?(?![\da-z%]|[.:]\d)(?:之?[前后]|左右)?"+
      @"|"+Number+@"\s*(?:点(?:钟)?|时)(?:\s*(?:半|[一三]刻|"+Number+@"\s*分?))?(?:之?[前后]|整|多|左右)?"+
      @"|"+Number+@"\s*(?:个?半?小时|分(?:钟)?|秒(?:钟)?|刻钟?|天|工作日|周|星期|个月|年|月|日|号)(?:半|之?[前后]|内|起|左右)?"+
      @"|(?:上上|下下|上|下|本|这)?个?(?:周|星期|礼拜)[一二三四五六日天末1-7]"+
      @"|(?:上上|下下|上|下|本|这)个?(?:周|星期|礼拜|季度|月)|年[初中底末]|月[初中底末]|[上中下]旬"+
      @"|[今明昨][天早晨晚夜日年]|[前后][天日年]|明后天|次[日晨周月年]|隔天|每天|每日|每晚|每周|每月|每隔|工作日|节假日"+
      @"|凌晨|清晨|早上|上午|中午|午后|下午|晚上|傍晚|夜里|深夜|[早晚](?=[0-9一二三四五六七八九十])|午休|[上下]班[前后]?"+
      @"|(?:不需要|无需|不用|不要|不必|不再|别|不|取消|关闭|撤销|移除|删除|暂停|无)?(?:再|给我|重新|设置|设定|定时|设|设个){0,3}(?:提醒|闹钟|定时器)"+
      @"|(?:提前|推迟|延后|延迟|顺延|延期|过期|改期|改到|挪到|截止|截至|到期|取消|最迟|最晚|之前|之后|准时|定时|倒计时)"+
      @"|(?<![a-z0-9_])(?:today|tonight|tomorrow|yesterday|noon|midnight|morning|afternoon|evening|deadline|remind|due|mon(?:day)?|tue(?:sday)?|wed(?:nesday)?|thu(?:rsday)?|fri(?:day)?|sat(?:urday)?|sun(?:day)?|\d+\s*(?:am|pm|h|m|min|hrs?|mins?|secs?|hours?|minutes?|days?|weeks?))(?![a-z0-9_])");
    static readonly Regex Relation=Pattern(
      @"上游|下游|后续|前置|后置|前驱|后继|依赖|关联|联动|跟随|随同|衔接|承接|紧接|接着|继承|沿用|同步|同时|同一时间|同一时刻|同时间|一起提醒|一致提醒|同上|上一(?:个|项|条)|前一(?:个|项|条)"+
      @"|(?:完成|结束|做完|训练完|跑完|交付|上线|通过|就绪|出结果|到达)(?:之?后|以后|时|就|再|立即|马上)|等(?:待)?(?=.{1,40}(?:完成|结束|做完|跑完|就绪|发来|到达))"+
      @"|(?:之|以)?后(?=再|才|就|马上|立即|接着|继续|开始|启动|执行|进行|安排|提醒|跑|发)"+
      @"|(?:after|upstream|downstream|depends? on|follow[ -]?up|blocked by|same time)(?![a-z])");
    static readonly Regex Ordinal=Pattern(
      @"(?:依赖|关联|跟随?|随|等待?|与|和|同|接着|前置(?:是|为)?|在|按|基于|参照|参考|沿用|同步|继承|绑定)\s*(?:任务|待办|事项|编号|#|第)\s*(?<n>[0-9]{1,6})(?!\d)"+
      @"|(?:任务|待办|事项|编号|#|第)\s*(?<n>[0-9]{1,6})(?!\d)\s*(?:项|条|个)?(?:的)?(?:下游|完成后|结束后|之后|以后|同步|同时|为前置)");
    static readonly Regex Prior=Pattern(@"(?:上|前)一(?:个|项|条)(?:任务|待办|事项)?|同上");
    // The action after the event is often unrelated to its title. Retrieve by the
    // preceding event only, so e.g. other outgoing emails never become meeting peers.
    const string Meetings=@"会议|开会|例会|周会|晨会|早会|组会|班会|年会|评审会|讨论会|研讨会|碰头会|协调会|复盘会|沟通会|见面会|发布会";
    const string Events=@"培训|面试|答辩|评审|考试|讲座|交接|验收|演示|演讲|复诊|体检|签约|出差|上课|下课|比赛|演出|彩排|汇报";
    const string Receipts=@"拿到|收到|领到|取到|拿回|签收|接收|领取|获取|取回";
    static readonly Regex EventCue=Pattern(
      @"(?<meeting>开完了?会|(?:参加|开|听)完了?[a-z0-9\u3400-\u9fff ]{0,12}?(?:"+Meetings+@")|散会|(?:开|参加)了?会以后|(?:"
        +Meetings+@"|(?<![机社学协误理工领宴])会)(?:结束|开完|散场)?(?:之|以)?后(?!台|勤|续|果|面))"+
      @"|(?<event>"+Events+@")(?:结束|完成|完毕|完|通过)?(?:之|以)?后(?!台|勤|续|果|面)"+
      @"|(?<action>写|看|读|审|签|改|拍|填|交|录|听|核对|校对|检查|翻译)完(?!成|整|全|善|毕|美|工|好)"+
      @"|(?<receipt>拿到|收到|领到|取到|拿回|签收)(?=.{1,40}(?:后|再|就|立即|马上|接着|把|开始|提交|发给|通知|联系|交给|寄给|发送|登记))");
    static readonly Regex MeetingTitle=Pattern(@"(?:"+Meetings+@")(?!室|费|纪要|记录|材料|通知|报告|邮件|邀请|资料|设备|流程|链接|用|前|后)");
    static readonly Regex ReceiptTitle=Pattern(Receipts);
    static readonly Regex ReadingTitle=Pattern(@"阅读|查看|读|看");
    static readonly Regex ActionEnd=Pattern(@"(?:之|以)?后|然后|接着|再|就|马上|立即|记得|把|开始|发给|发邮件|[\n\r，,。；;！!?？]");
    static readonly Regex EventMaterial=Pattern(@"材料|资料|通知|报告|面试题|试题|费用|名单|邀请|准备|讲义|纪要|总结");
    internal static bool ExplicitSource(List<Todo> live,Todo task,Todo other){
      try{
        string text=Fold(task.Text)+"\n"+Fold(task.ActiveNote);
        int position=live.IndexOf(other)+1;
        return Ordinal.Matches(text).Cast<Match>().Any(m=>int.Parse(m.Groups["n"].Value)==position)
            ||(Prior.IsMatch(text)&&live.IndexOf(task)==position);
      }catch(RegexMatchTimeoutException){return false;}
    }
    static string Fold(string text){
      if(String.IsNullOrEmpty(text))return "";
      char[] chars=text.ToCharArray();
      for(int i=0;i<chars.Length;i++){
        if(chars[i]>='！'&&chars[i]<='～')chars[i]=(char)(chars[i]-0xfee0);
        else if(chars[i]=='　')chars[i]=' ';
      }
      return new string(chars).ToLowerInvariant();
    }
    static bool Has(Regex regex,string title,string note){
      try{return regex.IsMatch(Fold(title))||regex.IsMatch(Fold(note));}
      catch(RegexMatchTimeoutException){return false;}
    }
    internal static bool MayHaveTime(string title,string note){return Has(Timing,title,note);}
    internal static bool MayDepend(string title,string note){
      return Has(Relation,title,note)||Has(Ordinal,title,note)||Has(EventCue,title,note);
    }
    static IEnumerable<string> Cues(string text){
      foreach(Match cue in Timing.Matches(Fold(text)))yield return cue.Value.Replace(" ","").Replace("\t","");
    }
    static bool Changed(string before,string after){
      return before!=after&&!Cues(before).SequenceEqual(Cues(after));
    }
    internal static bool TimeChanged(string oldTitle,string oldNote,string title,string note){
      try{return Changed(oldTitle,title)||Changed(oldNote,note);}
      catch(RegexMatchTimeoutException){return false;}
    }

    // Match only topical anchors. Boilerplate, timing and dependency words
    // should never cause unrelated titles to be included in a request.
    static readonly Regex Version=Pattern(@"(?:版本|ver(?:sion)?|v)\s*(?<v>\d+(?:\.\d+)*)");
    static readonly Regex Device=Pattern(@"(?<![a-z])[cgnt]pu");
    static readonly Regex Generic=Pattern(@"(?:等待|完成|结束|提醒|确认|安排|需要|处理|开始|任务|待办|事项|记录|提交|检查|整理|预计|时间|计划|准备|执行|更新|进行|通知|看看|查看|有关|下一步|前一个|上一个|之后|之前|以后|然后|再去|用时|工作)");
    static readonly Regex Topic=Pattern(@"[a-z][a-z0-9_+-]+|[\u3400-\u9fff]{2,}");
    static readonly HashSet<string> WeakWords=new HashSet<string>{
      "项目","版本","模型","结果","报告","资料","内容","时间","文件","训练","测试","提醒","进度",
      "the","and","for","from","with","task","test"
    };
    sealed class Keys {
      internal readonly HashSet<string> Versions=new HashSet<string>(),Devices=new HashSet<string>(),
        Names=new HashSet<string>(),Chinese=new HashSet<string>(),Pairs=new HashSet<string>(),ShortWords=new HashSet<string>();
      internal Keys(string text){
        string clean=Timing.Replace(text," ");
        foreach(Match v in Version.Matches(clean))Versions.Add(v.Groups["v"].Value);
        foreach(Match d in Device.Matches(clean))Devices.Add(d.Value);
        clean=Generic.Replace(Relation.Replace(Version.Replace(Device.Replace(clean," ")," ")," ")," ");
        foreach(Match word in Topic.Matches(clean)){
          string s=word.Value.Trim('的','在','与','和','跟','将','后','等','要','把','先','再');
          if(s.Length<2)continue;
          if(s[0]<128){
            if(s.Length>=3&&!WeakWords.Contains(s))Names.Add(s);
            continue;
          }
          if(s.Length==2&&!WeakWords.Contains(s))ShortWords.Add(s);
          for(int i=0;i+1<s.Length;i++)Pairs.Add(s.Substring(i,2));
          for(int i=0;i+2<s.Length;i++)Chinese.Add(s.Substring(i,3));
        }
      }
      internal int Score(Keys other){
        bool version=Versions.Overlaps(other.Versions),device=Devices.Overlaps(other.Devices);
        if(!version&&Versions.Count>0&&other.Versions.Count>0)return 0;
        if(!device&&Devices.Count>0&&other.Devices.Count>0)return 0;
        bool name=Names.Overlaps(other.Names);
        int overlap=other.Chinese.Count(Chinese.Contains);
        bool pair=Pairs.Overlaps(other.Pairs);
        bool directPair=ShortWords.Overlaps(other.Pairs)||other.ShortWords.Overlaps(Pairs);
        if(!name&&overlap==0&&!directPair&&!(version&&(pair||device||Names.Count+Pairs.Count==0)))return 0;
        return (version?16:0)+(device?8:0)+(name?6:0)+Math.Min(5,overlap)+(directPair?2:0);
      }
    }
    sealed class EventQuery {
      readonly Keys topic;
      readonly string action,kind;
      readonly bool meeting,receipt,reading;
      internal EventQuery(string text){
        var cue=EventCue.Match(text);
        if(!cue.Success){topic=new Keys(text);return;}
        meeting=cue.Groups["meeting"].Success;
        kind=cue.Groups["event"].Value;
        action=cue.Groups["action"].Value;
        receipt=cue.Groups["receipt"].Success;
        reading=action=="看"||action=="读";
        if(meeting||kind!=""){
          int start=text.LastIndexOf('\n',cue.Index)+1;
          topic=new Keys(text.Substring(start,cue.Index-start)+cue.Value);
        }else{
          string rest=text.Substring(cue.Index+cue.Length).TrimStart('了','的',' ');
          var end=ActionEnd.Match(rest);
          string obj=end.Success?rest.Substring(0,end.Index):rest;
          topic=new Keys((receipt?"领取":reading?"读":action)+obj);
        }
      }
      internal int Score(string title){
        if(meeting||!String.IsNullOrEmpty(kind)){
          if(EventCue.IsMatch(title))return 0;
          if(meeting){
            if(!MeetingTitle.IsMatch(title))return 0;
          }else if(!title.Contains(kind)||EventMaterial.IsMatch(title))return 0;
          var peer=new Keys(title);
          if(topic.Versions.Count>0&&peer.Versions.Count>0&&!topic.Versions.Overlaps(peer.Versions))return 0;
          return 4+topic.Score(peer);
        }
        if(receipt||reading){
          var verb=receipt?ReceiptTitle:ReadingTitle;
          if(!verb.IsMatch(title)||EventCue.IsMatch(title))return 0;
          title=verb.Replace(title,receipt?"领取":"读");
        }else if(!String.IsNullOrEmpty(action)&&(!title.Contains(action)||EventCue.IsMatch(title)))return 0;
        return topic.Score(new Keys(title));
      }
    }
    internal static List<Todo> Related(IEnumerable<Todo> tasks,Todo current){
      if(current==null||tasks==null)return new List<Todo>();
      try{
        var active=tasks.Where(Logic.Live).ToList();
        int index=active.FindIndex(t=>t==current||(!String.IsNullOrEmpty(current.Id)&&t.Id==current.Id));
        string text=Fold(current.Text)+"\n"+Fold(current.ActiveNote);
        var query=new EventQuery(text);
        var selected=new HashSet<int>();
        foreach(Match mention in Ordinal.Matches(text))selected.Add(int.Parse(mention.Groups["n"].Value)-1);
        if(Prior.IsMatch(text))selected.Add(index<0?active.Count-1:index-1);
        var ranked=new List<KeyValuePair<int,Todo>>();
        for(int i=0;i<active.Count;i++){
          if(i==index)continue;
          var peer=active[i];
          // Only other tasks' titles participate. Never collect their notes.
          int score=selected.Contains(i)?100:query.Score(Fold(peer.Text));
          if(score>0)ranked.Add(new KeyValuePair<int,Todo>(score,peer));
        }
        return ranked.OrderByDescending(r=>r.Key).ThenByDescending(r=>!String.IsNullOrEmpty(r.Value.Reminder))
          .Take(6).Select(r=>r.Value).ToList();
      }catch(RegexMatchTimeoutException){return new List<Todo>();}
    }
  }
}
