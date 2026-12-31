using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    ActionMenu ProviderMenu(ChatTransport current,Action<ChatTransport> pick){
      var menu=ActionsMenu();
      foreach(var option in ChatTransport.All){
        var service=option;
        var tick=Glyph("check",14,accent);tick.Margin=M(0,0,10);
        if(service!=current)tick.Opacity=0;
        var name=Txt(service.Name,13.5,service==current?accent:ink,service==current);
        var choice=new MenuItem{Header=H(tick,name)};
        AutomationProperties.SetName(choice,service.Name);
        choice.Click+=delegate{if(service!=current)pick(service);};
        menu.Items.Add(choice);
      }
      return menu;
    }
    void ResetPending(bool enabled){
      if(!m.Tasks.Any(TimeJobs.Pending))return;
      if(Commit(delegate{
        foreach(var t in m.Tasks.Where(TimeJobs.Pending)){
          if(!enabled){TimeJobs.Stop(t);continue;}
          t.TimeJob=Guid.NewGuid().ToString("N");t.TimeRoute=providers.Route;
          t.TimeState="pending";t.TimeWhy="";t.TimeNext=Logic.Now();t.TimeTry=0;
        }
      }))RefreshTimeViews();
    }
    void PauseForSwitch(){
      if(!m.Tasks.Any(TimeJobs.Pending))return;
      if(Commit(delegate{
        foreach(var item in m.Tasks.Where(TimeJobs.Pending)){
          item.TimeJob=Guid.NewGuid().ToString("N");
          item.TimeNext="";item.TimeState="blocked";item.TimeWhy="新服务通过测试后继续识别。";
        }
      }))RefreshTimeViews();
    }
    void ApiSettings(Window owner){
      var body=V();
      var w=Dialog("AI 服务与识别",512,body,owner);
      var svc=providers.Active;
      var providerName=NBLine("",14,ink,true);
      var dropdown=Btn(Bar(Dock(Glyph("chevron-down",15,muted),W.Controls.Dock.Right),providerName),
        null,"选择 AI 服务商",hover,soft,12,38);
      dropdown.HorizontalContentAlignment=HorizontalAlignment.Stretch;
      var host=NBLine("",12,muted);host.Margin=M(0,6,0,0);
      var address=Field("");Hint(address,"接口根地址");address.FontSize=13;
      var urlArea=V(Label("接口根地址"),address);
      var model=Field("");Hint(model,"模型 ID");model.FontSize=14;
      address.Padding=model.Padding=M(5,4,5,4);
      var modelTitle=Label("模型 ID");
      var key=new PasswordBox{FontFamily=FontFamily,FontSize=14,Foreground=ink,Background=Brushes.Transparent,
        BorderThickness=new Thickness(0),Padding=M(10,5,10,5),CaretBrush=ink,
        VerticalContentAlignment=VerticalAlignment.Center,MinHeight=37,MaxLength=2048};
      Hint(key,"API 密钥");
      var ghost=NBLine("",13,muted);ghost.IsHitTestVisible=false;ghost.Margin=M(11,0,8);
      var password=new Grid();password.Children.Add(key);password.Children.Add(ghost);
      var outline=new Border{Child=password,Background=card,BorderThickness=new Thickness(1),
        BorderBrush=line,CornerRadius=new CornerRadius(8)};
      key.GotKeyboardFocus+=delegate{outline.BorderBrush=accent;};key.LostKeyboardFocus+=delegate{outline.BorderBrush=line;};
      var getKey=Link("获取密钥 ↗",null,accent);getKey.Margin=M(0,0,-7);
      var keyLine=Bar(Dock(getKey,W.Controls.Dock.Right),Txt("API 密钥",13,ink,true));keyLine.Margin=M(0,6);
      var check=Check("AI 自动识别时间、关联并整理待办",providers.Enabled);
      check.Margin=M(0,14,0,4);
      var info=Txt("有线索时发送标题、描述、必要的旧内容和前置项的标题与时间。原文和备注保留在描述中。超时自动重试，调用会产生用量。",12.5,muted);
      info.LineHeight=19;info.Margin=M(27,0,0,10);
      var offline=Check("本机识别简单时间",providers.OfflineEnabled);
      offline.Margin=M(0,0,0,4);
      var localInfo=Txt("AI 自动识别关闭或无密钥时，只设提醒，不改原文、不关联待办。",12.5,muted);
      localInfo.LineHeight=19;localInfo.Margin=M(27,0,0,12);
      var tip=Txt("",12.5,muted);tip.LineHeight=19;
      var testLabel=Txt("测试连接",13,accent,true);
      var test=Btn(testLabel,null,"测试连接",soft,hover,11,32);test.Margin=M(10,0,0);
      var state=Bar(Dock(test,W.Controls.Dock.Right),tip);
      var remove=Link("移除密钥",null,danger);remove.Margin=M(-7);
      var cancel=Link("关闭",w.Close);cancel.Margin=M(0,0,6);
      var save=ActionKey("保存并测试",null);
      var footer=Bar(Dock(H(cancel,save),W.Controls.Dock.Right),remove);remove.HorizontalAlignment=HorizontalAlignment.Left;
      footer.Margin=M(0,13);
      var rule=Line();rule.Margin=M(0,13);
      var label=Txt("服务商",13,ink,true);label.Margin=M(0,1,0,7);
      var pendingCount=m.Tasks.Count(TimeJobs.Pending);
      var waiting=Txt(pendingCount+" 项待处理。切换服务后由新服务识别，关闭 AI 自动识别会停止重试。",12,accent);
      waiting.Visibility=pendingCount==0?Visibility.Collapsed:Visibility.Visible;waiting.Margin=M(0,0,0,8);
      body.Children.Add(V(label,dropdown,host,urlArea,modelTitle,model,keyLine,outline,check,info,offline,localInfo,waiting,state,rule,footer));
      string origin="",loadedModel="",loadedAddress="";
      bool closed=false,loading=false,settingsOnly=false,editedFlags=false;
      CancellationTokenSource request=null;
      Func<bool> hasKey=delegate{using(var value=key.SecurePassword)return value.Length>0;};
      Action controls=delegate{
        bool busy=request!=null,typed=hasKey(),noKey=!typed&&origin=="";
        bool ready=!noKey&&model.Text.Trim()!=""&&address.Text.Trim()!="";
        bool same=!typed&&svc==providers.Active&&model.Text.Trim()==loadedModel&&address.Text.Trim()==loadedAddress;
        bool enableAI=check.IsChecked==true&&!providers.Enabled;
        // Also keep a second click after saving local preferences on the non-network path.
        settingsOnly=noKey||(same&&editedFlags&&!enableAI);
        dropdown.IsEnabled=address.IsEnabled=key.IsEnabled=model.IsEnabled=check.IsEnabled=offline.IsEnabled=remove.IsEnabled=!busy;
        var action=settingsOnly?"保存设置":"保存并测试";
        ((TextBlock)save.Content).Text=action;AutomationProperties.SetName(save,action);
        test.IsEnabled=busy||ready;save.IsEnabled=!busy&&(ready||settingsOnly);
        testLabel.Text=busy?"停止测试":"测试连接";
        Hint(test,testLabel.Text);
        ghost.Visibility=typed?Visibility.Collapsed:Visibility.Visible;
        remove.Visibility=origin=="本地密钥"?Visibility.Visible:Visibility.Collapsed;
      };
      Action changed=delegate{
        if(loading||closed)return;
        controls();tip.Foreground=muted;
        tip.Text=settingsOnly?"仅保存识别开关，不测试连接。":"更改尚未保存。测试只发送固定示例。";
      };
      Action load=delegate{
        loading=true;key.Clear();
        providerName.Text=svc.Name;origin=providers.Origin(svc);
        modelTitle.Text=svc.Id=="doubao"?"模型 ID 或推理接入点 ID":"模型 ID";
        model.Text=loadedModel=providers.Model(svc);address.Text=loadedAddress=providers.Address(svc);
        urlArea.Visibility=ApiProfiles.Editable(svc)?Visibility.Visible:Visibility.Collapsed;
        host.Visibility=ApiProfiles.Editable(svc)?Visibility.Collapsed:Visibility.Visible;
        host.Text=svc.BaseUrl;
        getKey.Visibility=svc.KeyPage==""?Visibility.Collapsed:Visibility.Visible;
        ghost.Text=origin==""?"粘贴该服务的密钥":origin=="环境变量"?"使用 OPENAI_API_KEY":"已加密保存，留空沿用";
        tip.Text=providers.Faulted?"配置文件无法读取，已暂停调用。":origin==""?"未填写密钥时仅保存识别开关。":
          svc==providers.Active?"当前服务 · 测试仅发送「连通性检查」":"保存后切换服务。";
        tip.Foreground=muted;loading=false;controls();
      };
      dropdown.Click+=delegate{
        var menu=ProviderMenu(svc,selected=>{svc=selected;load();});
        menu.MinWidth=Math.Min(360,dropdown.ActualWidth);menu.PlacementTarget=dropdown;
        dropdown.ContextMenu=menu;
        menu.Closed+=delegate{if(dropdown.ContextMenu==menu)dropdown.ContextMenu=null;};
        menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
      };
      getKey.Click+=delegate{
        try{Process.Start(new ProcessStartInfo(svc.KeyPage){UseShellExecute=true});}
        catch{tip.Text=svc.KeyPage;tip.Foreground=accent;}
      };
      remove.Click+=delegate{
        if(!Confirm(w,"移除密钥？","仅移除本机保存的 "+svc.Name+" 密钥。其他服务不受影响。","移除"))return;
        try{
          providers.Remove(svc);
          if(svc==providers.Active)PauseForSwitch();
          load();
        }catch(Exception){tip.Foreground=danger;tip.Text="无法移除密钥。";}
      };
      key.PasswordChanged+=delegate{changed();};model.TextChanged+=delegate{changed();};
      address.TextChanged+=delegate{changed();};
      check.Click+=delegate{editedFlags=true;changed();};
      offline.Click+=delegate{editedFlags=true;changed();};
      load();
      Func<bool,Task> run=async persist=>{
        if(request!=null||closed)return;
        var attempt=request=new CancellationTokenSource();controls();
        bool saved=false;
        try{
          if(persist){
            bool enabled=check.IsChecked==true,local=offline.IsChecked==true;
            if(settingsOnly){
              if(enabled&&!providers.Enabled&&svc!=providers.Active&&providers.Origin(providers.Active)!="")
                throw new InvalidOperationException("请先填写所选服务的密钥，或切回当前服务再开启 AI。");
              bool stop=providers.Enabled&&!enabled;
              providers.SaveRecognition(enabled,local);
              if(stop){ResetPending(false);waiting.Visibility=Visibility.Collapsed;}
              svc=providers.Active;load();
              tip.Text="已保存识别设置。";tip.Foreground=green;return;
            }
            providers.Save(svc,key.Password,model.Text,address.Text,enabled,local);
            if(!providers.Enabled){ResetPending(false);waiting.Visibility=Visibility.Collapsed;}
            else PauseForSwitch();
            saved=true;editedFlags=false;load();
          }
          tip.Text=saved?"已保存，正在测试…":"正在测试连接…";tip.Foreground=accent;
          await providers.Probe(svc,key.Password,model.Text,address.Text,attempt.Token);
          if(closed||attempt.IsCancellationRequested)return;
          tip.Text=saved?"已保存，连接正常":"连接正常，设置未更改";tip.Foreground=green;
          if(saved&&providers.Enabled)ResetPending(true);
        }catch(OperationCanceledException){
          if(!closed){tip.Text=saved?"已保存，已停止测试":"已停止测试";tip.Foreground=muted;}
        }catch(Exception ex){
          if(closed)return;
          tip.Foreground=danger;
          tip.Text=(saved?"已保存。":"")+(ex is InvalidOperationException||ex is ArgumentException?ex.Message:"测试失败，请检查服务设置。");
        }finally{
          request=null;attempt.Dispose();
          if(!closed)controls();
        }
      };
      save.Click+=async delegate{await run(true);};
      test.Click+=async delegate{if(request!=null)request.Cancel();else await run(false);};
      w.Closed+=delegate{closed=true;if(request!=null)request.Cancel();key.Clear();};
      Display(w);
    }
  }
}
