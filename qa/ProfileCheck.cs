using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PinTask {
  public partial class Board {
    static int checks;
    static void Expect(bool ok,string name){
      if(!ok)throw new Exception(name);
      checks++;Console.WriteLine("PASS "+name);
    }
    static IEnumerable<T> Nodes<T>(DependencyObject root) where T:FrameworkElement{
      if(root is T)yield return (T)root;
      for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
        foreach(var item in Nodes<T>(VisualTreeHelper.GetChild(root,i)))yield return item;
    }
    static T Named<T>(Window win,string label) where T:FrameworkElement{
      win.UpdateLayout();
      return Nodes<T>(win).FirstOrDefault(x=>x.IsVisible&&AutomationProperties.GetName(x)==label);
    }
    static void Click(Window win,string label){
      var b=Named<Button>(win,label);
      if(b==null||!b.IsEnabled)throw new Exception("Missing action "+label);
      b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void Modal(Action open,Action<Window> check){
      var parent=panel;Exception failure=null;bool visited=false;
      var action=Dispatcher.BeginInvoke(new Action(delegate{
        var w=panel;
        try{
          if(w==null||w==parent)throw new Exception("Expected a new modal window");
          visited=true;w.UpdateLayout();check(w);
        }catch(Exception e){failure=e;}
        finally{if(w!=null&&w!=parent&&w.IsVisible)w.Close();}
      }),DispatcherPriority.ApplicationIdle);
      try{open();}finally{action.Abort();}
      if(failure!=null)throw failure;
      if(!visited)throw new Exception("Dialog did not open");
    }
    static void Capture(Window w,string name){
      w.UpdateLayout();
      var image=new RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth),(int)Math.Ceiling(w.ActualHeight),96,96,PixelFormats.Pbgra32);
      image.Render((FrameworkElement)w.Content);
      var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
      using(var file=File.Create(name+".png"))encoder.Save(file);
    }
    static ChatTransport Provider(string id){return ChatTransport.All.Single(p=>p.Id==id);}
    static void Refuse(Action action,string label){
      try{action();}
      catch(ArgumentException){Expect(true,label);return;}
      catch(InvalidOperationException){Expect(true,label);return;}
      throw new Exception("Accepted unsafe change: "+label);
    }
    static void StorageChecks(string path){
      var p=new ApiProfiles(path,true);
      var a=Provider("kimi");var b=Provider("deepseek");var c=Provider("custom");
      var q=Provider("qwen");
      const string keyA="offline-key-one",keyB="offline-key-two";
      const string url="https://service.example/v1",other="https://other.example/v1";
      const string workspace="https://llm-test.cn-beijing.maas.aliyuncs.com/compatible-mode/v1";
      string file=Path.Combine(path,"services.json");
      Expect(p.Active==Provider("openai")&&p.Origin(p.Active)==""&&!p.Faulted&&p.OfflineEnabled&&!p.Enabled,"clean isolated defaults");
      Expect(!new ApiProfiles(path).Enabled,"without a saved profile, environment credentials never enable automatic uploads");
      File.WriteAllText(file,"{\"Active\":\"openai\",\"Enabled\":false,\"Profiles\":{}}");
      p=new ApiProfiles(path,true);
      Expect(p.OfflineEnabled&&!p.Enabled,"legacy profile defaults to local time without re-enabling AI");
      p.Save(a,keyA,a.Model,a.BaseUrl,true);
      var snapshot=p.Client(a,a.BaseUrl,a.Model,"");
      p.Save(b,keyB,b.Model,b.BaseUrl,false);
      var raw=File.ReadAllText(file);
      Expect(!raw.Contains(keyA)&&!raw.Contains(keyB),"DPAPI secrets absent from plaintext");
      p=new ApiProfiles(path,true);
      Expect(p.Active==b&&!p.Enabled&&p.Route==b.Id+"|"+b.BaseUrl,"active and manual state restored");
      Expect(p.Client(b,b.BaseUrl,b.Model,"").ExternalKey()==keyB&&
        p.Client(a,a.BaseUrl,a.Model,"").ExternalKey()==keyA,"provider secrets survive reload");
      p.Save(a,"","alternate-model",a.BaseUrl,true);
      Expect(p.Active==a&&p.Enabled&&p.Model(a)=="alternate-model"&&
        p.Client(a,a.BaseUrl,p.Model(a),"").ExternalKey()==keyA,"switch and update model, retain own secret");
      p.Save(c,keyB,"demo/model",url+"/chat/completions/",true);
      Expect(p.Address(c)==url&&p.Route=="custom|"+url,"canonical custom route");
      Refuse(()=>p.Save(c,"","demo/model",other,true),"refuse address change without new key");
      Refuse(()=>p.Client(c,other,"demo/model",""),"refuse test with previous endpoint key");
      Expect(p.Address(c)==url&&p.Client(c,url,p.Model(c),"").ExternalKey()==keyB,"refusal leaves old config intact");
      p.Save(c,keyA,"demo/model",other,true);
      p.Save(q,keyB,q.Model,workspace,true);
      Refuse(()=>p.Save(q,"",q.Model,q.BaseUrl,true),"new Qwen workspace requires separate key");
      p=new ApiProfiles(path,true);
      Expect(p.Active==q&&p.Address(q)==workspace&&p.Address(c)==other&&
        p.Client(c,other,p.Model(c),"").ExternalKey()==keyA,"changed and workspace URLs survive reload");
      // Change only a disposable in-memory profile to verify the DPAPI entropy binding.
      var corrupt=new ApiProfiles(path,true);
      corrupt.Get(b).Secret=corrupt.Get(a).Secret;
      Refuse(()=>corrupt.Client(b,b.BaseUrl,b.Model,"").ExternalKey(),"reject another provider's protected secret");
      corrupt.Get(c).Address=url;
      Refuse(()=>corrupt.Client(c,url,p.Model(c),"").ExternalKey(),"reject another address's protected secret");
      p.Remove(a);
      p=new ApiProfiles(path,true);
      Expect(p.Origin(a)==""&&p.Active==q&&p.Client(b,b.BaseUrl,b.Model,"").ExternalKey()==keyB,"remove just one credential");
      Expect(snapshot.ExternalModel()==a.Model&&snapshot.ExternalKey()==keyA,"in-flight profile snapshot stays isolated");
      p.SaveRecognition(false,true);
      p=new ApiProfiles(path,true);
      Expect(!p.Enabled&&p.OfflineEnabled&&p.Active==q&&p.Origin(q)!="","disable automatic calls without losing profiles");
      p.SaveRecognition(false,false);
      p=new ApiProfiles(path,true);
      Expect(!p.Enabled&&!p.OfflineEnabled,"both switches may be off after restart");
      p.Save(q,"",q.Model,workspace,true);
      p=new ApiProfiles(path,true);
      Expect(p.Enabled&&!p.OfflineEnabled,"service update preserves local preference");
      p.Save(q,"",q.Model,workspace,false,true);
      p=new ApiProfiles(path,true);
      Expect(!p.Enabled&&p.OfflineEnabled,"save service and independent recognition flags in one operation");
      File.WriteAllText(file,"broken");
      var fault=new ApiProfiles(path,true);
      Expect(fault.Faulted&&!fault.Enabled,"corrupted settings pause service");
      Refuse(()=>fault.Save(a,keyA,a.Model,a.BaseUrl,true),"preserve unreadable settings");
      Expect(File.ReadAllText(file)=="broken","failed write leaves original intact");
      File.Delete(file);
    }
    static void SelectProvider(Window w,ChatTransport service){
      var button=Named<Button>(w,"选择 AI 服务商");
      Click(w,"选择 AI 服务商");w.UpdateLayout();
      var menu=button.ContextMenu;
      if(menu==null||!menu.IsOpen)throw new Exception("Missing provider menu");
      try{
        menu.UpdateLayout();
        var options=menu.Items.Cast<MenuItem>().ToArray();
        Expect(options.Length==10&&options.Select(x=>AutomationProperties.GetName(x))
          .SequenceEqual(ChatTransport.All.Select(p=>p.Name)),"10 provider entries, select "+service.Id);
        var item=options.Single(x=>AutomationProperties.GetName(x)==service.Name);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
      }finally{menu.IsOpen=false;}
      w.UpdateLayout();
      Expect(Nodes<TextBlock>(button).Any(x=>x.Text==service.Name)&&
        (Named<TextBox>(w,"接口根地址")!=null)==ApiProfiles.Editable(service),"visible provider and address policy "+service.Id);
    }
    static void ToggleFlag(Window w,string name,bool enabled){
      var flag=Named<CheckBox>(w,name);
      if(flag==null||!flag.IsEnabled)throw new Exception("Missing switch "+name);
      flag.IsChecked=enabled;flag.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
    }
    const string LocalFlag="本机识别简单时间",AiFlag="AI 自动识别时间、关联并整理待办";
    void ProfileDialog(bool dark,string path){
      Modal(()=>ApiSettings(this),w=>{
        var key=Named<PasswordBox>(w,"API 密钥");
        Expect(key!=null&&key.Password==""&&!Named<Button>(w,"测试连接").IsEnabled&&
          Named<Button>(w,"保存设置").IsEnabled,"empty secret permits settings but blocks calls");
        Expect(Named<CheckBox>(w,LocalFlag).IsChecked==true&&RecognitionSummary()==LocalFlag,"local time is available without key");
        if(!dark)Capture(w,"provider-light");
        var start=providers.Active;
        key.Password="offline-example";
        Expect(Named<Button>(w,"测试连接").IsEnabled,"manual test available after input");
        var q=Provider("qwen");
        SelectProvider(w,q);
        Expect(key.Password==""&&Named<TextBox>(w,"模型 ID").Text==q.Model&&
          Named<TextBox>(w,"接口根地址").Text==q.BaseUrl,"switch clears typed key and loads provider defaults");
        if(dark)Capture(w,"provider-dark");
        SelectProvider(w,Provider("custom"));
        Expect(Named<TextBox>(w,"接口根地址").Text==""&&Named<TextBox>(w,"模型 ID").Text=="","custom profile starts blank");
        SelectProvider(w,Provider("doubao"));
        Expect(providers.Active==start&&!Named<Button>(w,"测试连接").IsEnabled,"unsaved switch keeps active profile");
        if(!dark){
          ToggleFlag(w,AiFlag,false);Click(w,"保存设置");
          Expect(!providers.Enabled&&providers.OfflineEnabled&&providers.Active==start,"disable AI with no key and no provider switch");
          ToggleFlag(w,LocalFlag,false);Click(w,"保存设置");
          var reloaded=new ApiProfiles(path,true);
          Expect(!reloaded.Enabled&&!reloaded.OfflineEnabled&&RecognitionSummary()=="自动识别已关闭","turn off both with no key");
          ToggleFlag(w,LocalFlag,true);Click(w,"保存设置");
          Expect(!providers.Enabled&&new ApiProfiles(path,true).OfflineEnabled&&RecognitionSummary()==LocalFlag,"enable local only with no key");
        }
        Click(w,"关闭");
      });
    }
    void ConfiguredDialog(string path){
      var svc=Provider("deepseek");
      providers.Save(svc,"offline-example",svc.Model,svc.BaseUrl,true,true);
      string sealedKey=providers.Get(svc).Secret;
      Modal(()=>ApiSettings(this),w=>{
        Expect(Named<Button>(w,"测试连接").IsEnabled&&RecognitionSummary().Contains(svc.Name),"configured AI preferred to local");
        ToggleFlag(w,LocalFlag,false);Click(w,"保存设置");
        var reloaded=new ApiProfiles(path,true);
        Expect(!reloaded.OfflineEnabled&&reloaded.Enabled&&reloaded.Get(svc).Secret==sealedKey&&
          Nodes<TextBlock>(w).Any(t=>t.Text=="已保存识别设置。"),"local change never probes or rewrites stored key");
        Expect(Named<Button>(w,"保存设置")!=null,"repeat click after saving local preferences cannot probe");
        ToggleFlag(w,LocalFlag,true);Click(w,"保存设置");
        Expect(providers.OfflineEnabled&&providers.Enabled&&Named<Button>(w,"测试连接").IsEnabled,"enable local without testing AI");
        ToggleFlag(w,AiFlag,false);Click(w,"保存设置");
        Expect(!providers.Enabled&&RecognitionSummary()==LocalFlag&&Named<Button>(w,"测试连接").IsEnabled,"local mode keeps manual test");
        ToggleFlag(w,AiFlag,true);
        Expect(Named<Button>(w,"保存并测试").IsEnabled,"explicit remote enable still offers connection check");
        Click(w,"关闭");
      });
      Expect(!providers.Enabled&&providers.OfflineEnabled,"cancel keeps local-only mode");
    }
    [STAThread] public static void Main(){
      string path=Path.GetFullPath("profiles-"+Guid.NewGuid().ToString("N"));
      try{
        Directory.CreateDirectory(path);StorageChecks(path);
        var app=new App{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        foreach(bool dark in new[]{false,true}){
          var store=new Store(path);var data=store.Load();data.Pinned=false;data.Dark=dark;
          var b=new Board(store,data,true){ShowActivated=false};
          b.providers=new ApiProfiles(path,true);
          try{b.Show();b.UpdateLayout();b.ProfileDialog(dark,path);if(dark)b.ConfiguredDialog(path);}
          finally{b.Close();}
        }
        app.Shutdown();
        Console.WriteLine("PASS "+checks+" offline profile checks");
      }catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
      finally{
        File.Delete(Path.Combine(path,"services.json"));
        if(Directory.Exists(path)&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path);
      }
    }
  }
}
