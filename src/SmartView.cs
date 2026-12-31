using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    void SmartFade(UIElement target){
      if(testing||!SystemParameters.ClientAreaAnimation)return;
      target.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(180)){
        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
      });
    }

    void SmartSplit(Window editor,string input,Action<List<Suggestion>> accepted,
        bool editing=false,string preferredTime=null,Action timeOnly=null,string description=""){
      if(String.IsNullOrWhiteSpace(input)){
        MessageBox.Show(editor,"请先输入待办标题。","AI 识别",MessageBoxButton.OK,MessageBoxImage.Information);return;
      }
      var body=V();
      var w=Dialog("AI 识别",520,body,editor);
      var intro=Txt("整理一项，或拆分多项待办",15,ink,true);
      var detail=Txt("整理时会发送标题、描述及相关前置项的标题和时间。改写后的待办会在描述里保留原文和原有备注。",12.5,muted);
      detail.LineHeight=20;detail.Margin=M(0,6,0,12);
      var text=Txt(input,15.5);text.LineHeight=26;
      var rows=V(text);
      if(!String.IsNullOrWhiteSpace(description)){
        var desc=Txt(description,13.5,muted);desc.Margin=M(0,6);desc.LineHeight=21;rows.Children.Add(desc);
      }
      string payload=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new{title=input,note=description});
      var scroll=new ScrollViewer{
        Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
        MaxHeight=Math.Max(90,Math.Min(310,WorkArea().Height-410)),MinHeight=50
      };
      NBScrollStyle(scroll);
      var box=new Border{Background=paper,Padding=new Thickness(15),CornerRadius=new CornerRadius(8),Child=scroll};
      var status=Txt("",12.5,muted);status.Margin=M(0,11,0,12);
      var config=Link("API 设置",null,accent);
      var cancel=Link("取消",w.Close);cancel.Margin=M(0,0,5);
      var send=ActionKey("发送并拆分",null);
      var confirm=ActionKey(editing?"确认更新":"确认添加",null);confirm.Visibility=Visibility.Collapsed;
      var allLabel=Txt("取消全选",13,accent,true);
      var all=Btn(allLabel,null,"取消全选");all.Visibility=Visibility.Collapsed;
      bool skipRecognition=false;
      var skip=Link("识别并整理",delegate{skipRecognition=true;w.Close();},accent);
      skip.Visibility=timeOnly==null?Visibility.Collapsed:Visibility.Visible;
      var footer=Bar(Dock(H(cancel,send,confirm),W.Controls.Dock.Right),
        Dock(H(config,all,skip),W.Controls.Dock.Left),new Grid());
      var keep=Check(preferredTime==""?"首项不设置提醒":"首项沿用当前提醒  "+Logic.ShortTime(preferredTime??""),true);
      keep.Margin=M(1,10,0,0);keep.Visibility=Visibility.Collapsed;
      body.Children.Add(V(intro,detail,box,keep,status,footer));
      List<Suggestion> selection=null;
      var choices=new List<CheckBox>();
      var times=new List<TextBlock>();
      CancellationTokenSource pending=null;
      bool closed=false;
      Action configStatus=delegate{
        if(payload.Length>8000){
          status.Text="单次限 8000 字，请返回编辑窗口分批处理。";
          status.Foreground=danger;send.IsEnabled=false;return;
        }
        bool ready=canRecognize();
        status.Text=ready?providers.Active.Name+"  ·  "+recognitionModel():"请先在「API 设置」中配置密钥。";
        status.Foreground=muted;send.IsEnabled=skip.IsEnabled=ready;
      };
      configStatus();
      config.Click+=delegate{ApiSettings(w);configStatus();};
      w.Closed+=delegate{closed=true;if(pending!=null)pending.Cancel();};
      Func<List<Suggestion>> picked=delegate{
        var result=new List<Suggestion>();
        for(int i=0;i<choices.Count;i++){
          var choice=choices[i];bool selected=choice.IsChecked==true;
          var item=(Suggestion)choice.Tag;
          bool useExisting=selected&&result.Count==0&&keep.IsChecked==true&&keep.Visibility==Visibility.Visible;
          bool expired=item.Reminder!=""&&!FreshReminder(item.Reminder);
          var stamp=useExisting?preferredTime:expired?"":item.Reminder;
          times[i].Text=stamp!=""?"提醒  "+Logic.ShortTime(stamp):!useExisting&&expired?"时间已过，不设提醒":"无提醒";
          times[i].Foreground=stamp!=""?accent:muted;
          if(selected)result.Add(new Suggestion{Text=item.Text,Reminder=stamp});
        }
        return result;
      };
      Action count=delegate{
        int n=picked().Count;
        confirm.IsEnabled=n>0;
        allLabel.Text=n==choices.Count?"取消全选":"全选";Hint(all,allLabel.Text);
        status.Text=n==0?"请勾选要保留的事项。":editing
          ?n==1?"更新原待办，保留位置和备注。":"第一项更新原待办，另 "+(n-1)+" 项依次插入。"
          :"已选 "+n+" 项，共 "+choices.Count+" 项";
      };
      keep.Checked+=delegate{count();};keep.Unchecked+=delegate{count();};
      all.Click+=delegate{
        bool select=choices.Any(c=>c.IsChecked!=true);
        foreach(var c in choices)c.IsChecked=select;
      };
      confirm.Click+=delegate{
        var result=picked();
        if(result.Count==0)return;
        selection=result;w.Close();
      };
      Action<List<Suggestion>> review=suggestions=>{
          if(suggestions.Count==0){
            status.Foreground=danger;status.Text="没有识别出待办，请修改原文后重试。";return;
          }
          intro.Text=suggestions.Count==1?"识别结果":"识别到 "+suggestions.Count+" 项待办";
          detail.Text=suggestions.All(s=>s.Reminder=="")?"没有识别到明确的提醒时间。可返回编辑窗口手动选择。":
            "请核对标题和时间，确认后才会保存。";
          rows.Children.Clear();choices.Clear();times.Clear();
          foreach(var s in suggestions){
            if(choices.Count>0)rows.Children.Add(Line(25));
            var title=Txt(s.Text,14,ink,true);title.LineHeight=22;
            var when=Txt("",12.5,muted);when.Margin=M(0,4);times.Add(when);
            var choice=Check(s.Text,true);
            choice.Tag=s;choice.Content=V(title,when);choice.Margin=M(0,9,3,9);
            choice.VerticalContentAlignment=VerticalAlignment.Top;
            choice.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            choice.Checked+=delegate{count();};choice.Unchecked+=delegate{count();};
            choices.Add(choice);rows.Children.Add(choice);
          }
          skip.Visibility=config.Visibility=send.Visibility=Visibility.Collapsed;
          confirm.Visibility=Visibility.Visible;
          if(choices.Count>1)all.Visibility=Visibility.Visible;
          if(preferredTime!=null)keep.Visibility=Visibility.Visible;
          status.Foreground=muted;count();scroll.ScrollToTop();SmartFade(rows);
      };
      send.Click+=async delegate{
        if(pending!=null||closed||!send.IsEnabled)return;
        var request=new CancellationTokenSource();pending=request;
        send.IsEnabled=config.IsEnabled=skip.IsEnabled=false;
        status.Foreground=accent;status.Text="正在识别时间和待办…";SmartFade(status);
        try{
          var suggestions=await recognizeTitle(payload,DateTime.Now,request.Token);
          if(!closed&&!request.IsCancellationRequested)review(suggestions);
        }catch(OperationCanceledException){
          if(!closed){status.Foreground=muted;status.Text="已取消识别。";}
        }catch(Exception ex){
          if(closed)return;
          status.Foreground=danger;
          status.Text=ex is ArgumentException||ex is InvalidOperationException?ex.Message:"识别失败，请检查 API 设置或网络连接。";
        }finally{
          pending=null;request.Dispose();
          if(!closed)send.IsEnabled=config.IsEnabled=skip.IsEnabled=true;
        }
      };
      Display(w);
      if(skipRecognition)timeOnly();
      else if(selection!=null)accepted(selection);
    }
  }
}
