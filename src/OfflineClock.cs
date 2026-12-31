using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace PinTask {
  // One explicit future time, in the user's local wall clock. Never guess a
  // default hour, silently advance an expired date, or parse a list as one task.
  internal static class OfflineClock {
    const string Digits="0-9〇零一二两三四五六七八九十";
    const string N="["+Digits+"]{1,3}";
    const string Start="(?<!["+Digits+@".百千万/a-zA-Z])(?<![0-9]:)";
    const char FieldBreak='\u001f';
    static Regex Pattern(string source){
      return new Regex(source,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(40));
    }
    static readonly Regex Spaces=Pattern(@"[ \t　]+");
    static readonly Regex Bullet=Pattern(@"(?m)^[ \t]*(?:[-*•][ \t]+|\[[ xX]?\]|[0-9一二三四五六七八九十]{1,3}[.．、)）](?![0-9]))");
    // A dot is ambiguous in versions, dates and decimal quantities. Only
    // treat it as a clock separator immediately after a time-of-day phrase.
    static readonly Regex DottedClock=Pattern(
      @"(?<phase>凌晨|清晨|早上|上午|中午|午后|下午|傍晚|晚上|夜里|深夜|早|晚|夜|晨) *(?<h>[0-9]{1,2})\.(?<m>[0-9]{2})(?![0-9a-zA-Z.:%年月日号点时分秒])");
    static readonly Regex Ambiguous=Pattern(
      @"不确定|不一定|不清楚|待确认|待定|可能|也许|估计|约(?= *[0-9零一二三四五六七八九十])|待通知|取消|已过期|已结束|刚才|原计划|改期未定|另行通知|同一时间|时间冲突"+
      @"|(?:版本号?|编号|ip地址|version) *:? *[0-9]{1,2} *[:.]|"+
      @"[\r\n;、]|。(?!$)|每(?:隔|半|天|日|晚|早|周|星期|月|年|个|逢|次|[0-9一二两三四五六七八九十])|隔天|工作日|循环|重复提醒|提前|推迟|延后|大约|左右|大概|差不多|前后|几点|[点时]多|或(?:者)?|(?:然后|接着|并且)|[和及]再|另[外有]" +
      @"|(?:不|没必要|禁止|无需|无须|别|取消|关闭|无|免|去掉).{0,24}(?:提醒|通知|闹钟|响铃)|(?:提醒|通知|闹钟)(?:取消|关闭|关掉)" +
      @"|(?i:UTC|GMT|[0-9] *(?:AM|PM|Z)\b)|配比|比例|比分|宽高比|国外时间" +
      @"|昨天|昨日|昨晚|前天|大后天|上周|上星期|上个月|去年|周末|明后天|这两天|下个?月|月底|月末|下旬|节假日|(?:以下|总结|有|共|第)"+N+@"点" +
      @"|["+Digits+@"](?:点|时|分)? *(?:到|至|[-~—]) *"+N+@"(?:点|时|[:])|(?:点(?:钟|半|一刻|三刻)?|(?<!小)时|:[0-9]{2})(?:之|以)?[前后]|[点时]几分|[0-9]点[0-9]?[0-9]秒");
    static readonly Regex DatePart=Pattern(
      @"(?<day>今[天日早晚晨夜]|明[天日早晚晨夜]|后[天日])" +
      @"|(?<week>下下|下|本|这)?(?:个)?(?:星期|周|礼拜)(?<weekday>[一二三四五六日天1-7])" +
      @"|"+Start+@"(?:(?:(?<year>[0-9〇零一二三四五六七八九]{4}|今年|明年)年? *)?(?<month>"+N+@")月 *(?<date>"+N+@")[日号]" +
      @"|(?:(?<year>[0-9]{4})(?<sep>[-./])(?<month>[0-9]{1,2})\k<sep>|(?<month>[0-9]{1,2})[-/])(?<date>[0-9]{1,2})(?![0-9./-])" +
      @"|(?<date>"+N+@")[日号])");
    static readonly Regex Period=Pattern(@"凌晨|清晨|早上|上午|中午|午后|下午|傍晚|晚上|夜里|深夜|早(?= *["+Digits+@"])|晚(?= *["+Digits+@"])");
    static readonly Regex WallClock=Pattern(
      Start+@"(?<hour>"+N+@") *(?:: *(?<minute>[0-9]{2})(?::00)?(?![0-9:])" +
      @"|(?:点(?:钟)?|时)(?: *(?<part>半|一刻|三刻)| *(?<minute>"+N+@") *分| *(?<minute>[0-9]{2}|[一二三四五]?十[一二三四五六七八九]?|[零〇][一二三四五六七八九]))?(?!["+Digits+@":]))");
    static readonly Regex Interval=Pattern(
      @"(?:半 *个? *小时|(?<!["+Digits+@"])(?<quarters>[一三13]) *刻钟?|"+Start+@"(?:"+
      @"(?<hours>"+N+@") *个? *(?<half>半)? *小时(?:(?<half>半)| *(?<minutes>"+N+@") *分钟?)?"+
      @"|(?<minutes>"+N+@") *分钟?)) *(?:之|以)?后");
    static readonly Regex Unused=Pattern(
      @"(?<![0-9.a-zA-Z])[0-9]{1,2}\.[0-9]{1,2}(?![0-9.a-zA-Z%])|"+
      @"(?:星期|礼拜|周[一二三四五六日天末]|下周|本周|今[早晚]|明[早晚]|今年|明年|后年|次日|隔日|次月|[上下]午|[早晚]上|凌晨|中午|傍晚)" +
      @"|["+Digits+@"] *(?:月|年|日|号|点|时|个?半?小时|分钟|秒|天后|:[0-9])|半小时|[0-9]{4}[-./][0-9]|[0-9] *[点时] *[到至]");
    static readonly Regex Joiner=Pattern(@"[,，]|以及|还有|并在|再去|和(?:下午|上午|明天|今天)");

    static int Number(string raw){
      if(raw=="")return -1;
      string s=raw.Replace('〇','零').Replace('两','二');
      int ten=s.IndexOf('十');
      const string cn="零一二三四五六七八九";
      if(ten>=0){
        if(ten>1||s.Length>ten+2)return -1;
        int tens=ten==0?1:cn.IndexOf(s[0]);
        int ones=s.Length==ten+1?0:cn.IndexOf(s[ten+1]);
        return tens<=0||ones<0?-1:tens*10+ones;
      }
      int value=0;
      foreach(char c in s){
        int digit=c>='0'&&c<='9'?c-'0':cn.IndexOf(c);
        if(digit<0)return -1;
        value=value*10+digit;
      }
      return value;
    }

    static DateTime ResolveDay(Match m,DateTime today,out string phase){
      phase="";
      if(!m.Success)return today;
      GroupCollection g=m.Groups;
      string day=g["day"].Value;
      if(day!=""){
        if("早晨晚夜".IndexOf(day[1])>=0)phase="早晨".IndexOf(day[1])>=0?"早上":"晚上";
        return today.AddDays("今明后".IndexOf(day[0]));
      }
      if(g["weekday"].Success){
        string weekday=g["weekday"].Value,week=g["week"].Value;
        int target=weekday=="天"||weekday=="日"?7:Number(weekday);
        int offset=target-1-((int)today.DayOfWeek+6)%7;
        if(week=="下下")offset+=14;
        else if(week=="下"||(week==""&&offset<0))offset+=7;
        return today.AddDays(offset);
      }
      string yr=g["year"].Value;
      int year=yr==""||yr=="今年"?today.Year:yr=="明年"?today.Year+1:Number(yr);
      int month=g["month"].Success?Number(g["month"].Value):today.Month;
      int date=Number(g["date"].Value);
      return new DateTime(year,month,date,0,0,0,today.Kind);
    }

    static int Hour(int hour,string phase){
      if(hour<0||hour>23)return -1;
      switch(phase){
        case "午后":case "下午":
          if(hour<12)hour+=12;
          return hour>=13&&hour<=19?hour:-1;
        case "傍晚":case "晚上":case "晚":case "夜里":case "深夜":
          if(hour<12)hour+=12;
          return hour>=17?hour:-1;
        case "中午":return hour==1||hour==2?hour+12:hour>=11&&hour<=14?hour:-1;
        case "凌晨":return hour==12?0:hour<=6?hour:-1;
        case "清晨":case "早上":case "早":case "上午":return hour<12?hour:-1;
        default:return hour;
      }
    }

    static int Delay(Match match){
      GroupCollection g=match.Groups;
      if(g["quarters"].Success)return 15*Number(g["quarters"].Value);
      int h=g["hours"].Success?Number(g["hours"].Value):0;
      int m=g["minutes"].Success?Number(g["minutes"].Value):0;
      if(h<0||m<0||(h>0&&m>=60)||g["half"].Captures.Count>1)return -1;
      if(g["half"].Success||!g["hours"].Success&&!g["minutes"].Success)m+=30;
      return h*60+m;
    }
    static string Remove(string text,Match m){return m.Success?text.Remove(m.Index,m.Length).Insert(m.Index," "):text;}

    // Check both fields together. A conflicting hint or a cancellation in
    // either field vetoes the result; never silently prefer the first match.
    internal static string Detect(string title,string note,DateTime reference){
      title=title??"";note=note??"";
      if(title.Length>8000||note.Length>8000-title.Length)return "";
      try{
        // Description paragraphs and punctuation can surround a single
        // appointment. Keep boundaries while checking for other time cues
        // across all paragraphs, and reject explicit multi-item checklists.
        if(Bullet.Match(note).NextMatch().Success)return "";
        string body=note.Trim().Replace('\r',FieldBreak).Replace('\n',FieldBreak)
          .Replace(',',FieldBreak).Replace('，',FieldBreak).Replace('。',FieldBreak);
        DateTime time;
        return TryRead(title.Trim()+FieldBreak+body,reference,out time)
          ?time.ToString(Logic.Format,CultureInfo.InvariantCulture):"";
      }catch(RegexMatchTimeoutException){return "";}
    }

    static bool TryRead(string input,DateTime now,out DateTime when){
      when=default(DateTime);
      try{
        char[] chars=input.Trim().ToCharArray();
        for(int i=0;i<chars.Length;i++)if(chars[i]>='！'&&chars[i]<='～')chars[i]=(char)(chars[i]-0xfee0);
        string s=Spaces.Replace(new string(chars)," ");
        s=DottedClock.Replace(s,"${phase} ${h}:${m}");
        if(Ambiguous.IsMatch(s))return false;
        // Remove calendar words before matching the clock, e.g. 周五三点.
        var delay=Interval.Match(s);
        var date=DatePart.Match(s);
        if(date.NextMatch().Success||delay.NextMatch().Success)return false;
        string phase;
        DateTime day=ResolveDay(date,now.Date,out phase);
        s=Remove(s,date);
        var period=Period.Match(s);
        if(period.Success){
          if(phase!=""||period.NextMatch().Success)return false;
          phase=period.Value;s=Remove(s,period);
        }
        var time=WallClock.Match(s);
        DateTime target;
        if(delay.Success){
          if(date.Success||phase!=""||time.Success)return false;
          int minutes=Delay(delay);
          if(minutes<=0)return false;
          // The editor stores whole minutes. Round a delay up so it never fires early.
          long ticks=now.Ticks%TimeSpan.TicksPerMinute;
          target=now.AddMinutes(minutes).AddTicks(ticks==0?0:TimeSpan.TicksPerMinute-ticks);
          s=Remove(s,delay);
        }else{
          if(!time.Success||time.NextMatch().Success)return false;
          var g=time.Groups;
          int hour=Hour(Number(g["hour"].Value),phase);
          int minute=g["minute"].Success?Number(g["minute"].Value):
            g["part"].Value=="半"?30:g["part"].Value=="一刻"?15:g["part"].Value=="三刻"?45:0;
          if(hour<0||minute<0||minute>=60)return false;
          target=day.AddHours(hour).AddMinutes(minute);
          s=Remove(s,time);
        }
        if(target<=now||Unused.IsMatch(s))return false;
        foreach(string field in s.Split(FieldBreak))
          if(Joiner.IsMatch(field.Trim(' ',',')))return false;
        when=target;return true;
      }catch(ArgumentOutOfRangeException){return false;}
    }
  }
}
