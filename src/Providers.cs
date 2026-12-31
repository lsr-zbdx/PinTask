using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PinTask {
  // Capture an immutable provider/model/URL per call. Switching the UI cannot retarget a request.
  internal sealed class ApiProfiles {
    public sealed class Profile {
      public string Model="",Address="",Secret="";
    }
    public sealed class State {
      public string Active="openai";
      public bool Enabled=false;
      // Missing on profiles created before local recognition was introduced.
      public bool OfflineEnabled=true;
      public Dictionary<string,Profile> Profiles=new Dictionary<string,Profile>();
    }
    readonly string directory,file;
    readonly bool isolated;
    State state=new State();
    internal bool Faulted;
    internal ApiProfiles(string root,bool testing=false){
      isolated=testing;directory=root;file=Path.Combine(root,"services.json");
      // A key inherited from the shell is not consent to send new notes.
      // Keep the stored choice when upgrading from a legacy installation.
      if(!File.Exists(file)){
        state.Enabled=!isolated&&File.Exists(Path.Combine(root,"settings.json"))&&Smart.TimeEnabled();
        return;
      }
      try{
        var read=new JavaScriptSerializer().Deserialize<State>(File.ReadAllText(file,Encoding.UTF8));
        if(read==null||read.Profiles==null||!ChatTransport.All.Any(s=>s.Id==read.Active))throw new FormatException();
        state=read;
      }catch{Faulted=true;state.Enabled=false;}
    }
    internal ChatTransport Active{get{return ChatTransport.All.Single(p=>p.Id==state.Active);}}
    internal bool Enabled{get{return state.Enabled&&!Faulted;}}
    internal bool OfflineEnabled{get{return state.OfflineEnabled&&!Faulted;}}
    internal string Route{get{return Active.Id+"|"+Address(Active);}}
    internal static bool Editable(ChatTransport service){return service.Id=="custom"||service.Id=="qwen";}
    internal Profile Get(ChatTransport service){
      Profile p;
      return state.Profiles.TryGetValue(service.Id,out p)&&p!=null?p:new Profile();
    }
    internal string Model(ChatTransport service){
      if(service.Id=="openai")return isolated?"gpt-4.1-mini":Smart.ModelName();
      string model=Get(service).Model;
      return String.IsNullOrEmpty(model)?service.Model:model;
    }
    internal string Address(ChatTransport service){
      var address=Get(service).Address;
      return Editable(service)&&!String.IsNullOrEmpty(address)?address:service.BaseUrl;
    }
    internal string Origin(ChatTransport service){
      if(service.Id=="openai")return isolated?"":Smart.Source();
      return String.IsNullOrEmpty(Get(service).Secret)?"":"本地密钥";
    }
    static byte[] Scope(string service,string address){return Encoding.UTF8.GetBytes("PinTask/"+service+"/"+address);}
    static string Protect(string id,string address,string key){
      var bytes=Encoding.UTF8.GetBytes(key);
      try{return Convert.ToBase64String(ProtectedData.Protect(bytes,Scope(id,address),DataProtectionScope.CurrentUser));}
      finally{Array.Clear(bytes,0,bytes.Length);}
    }
    static string ReadKey(string id,string address,string encoded){
      if(String.IsNullOrEmpty(encoded))throw new SmartFailure("请在 AI 设置中填写该服务商的密钥。",false);
      try{
        var bytes=ProtectedData.Unprotect(Convert.FromBase64String(encoded),Scope(id,address),DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}
      }catch{throw new SmartFailure("无法读取该服务的密钥，请重新填写。",false);}
    }
    static string Base(ChatTransport service,string address){
      if(service.Id=="openai")return service.BaseUrl;
      return service.NormalizeForProvider(Editable(service)?address:service.BaseUrl);
    }
    static void Validate(string key,string model){
      if(model==""||model.Length>180||model.StartsWith("sk-",StringComparison.OrdinalIgnoreCase)||model.Any(Char.IsWhiteSpace)||model.Any(Char.IsControl))
        throw new ArgumentException("请填写有效的模型 ID 或推理接入点 ID。");
      if(key.Length>2048||key.Any(c=>c<33||c>126))throw new ArgumentException("密钥中不能含空格、换行或非英文字符。");
    }
    void Persist(State next){
      if(Faulted)throw new InvalidOperationException("服务配置文件无法读取。为保留原密钥，已停止写入。");
      string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
      try{
        Directory.CreateDirectory(directory);
        File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(next),new UTF8Encoding(false));
        if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        state=next;
      }catch{throw new InvalidOperationException("无法写入服务配置。");}
      finally{try{File.Delete(tmp);}catch{}}
    }
    State Copy(){
      var json=new JavaScriptSerializer();
      return json.Deserialize<State>(json.Serialize(state));
    }
    internal void SaveRecognition(bool enabled,bool offlineEnabled){
      var next=Copy();next.Enabled=enabled;next.OfflineEnabled=offlineEnabled;Persist(next);
    }
    void SaveOpenAI(State next,string key,string model,bool remove){
      if(isolated)throw new InvalidOperationException("离线测试不能写入个人密钥。");
      var before=state;
      Persist(next);
      try{Smart.Configure(key,model,remove);}
      catch{Persist(before);throw;}
    }
    internal void Save(ChatTransport service,string key,string model,string address,bool enabled,bool? offlineEnabled=null){
      key=key.Trim();model=model.Trim();Validate(key,model);
      var next=Copy();next.Active=service.Id;next.Enabled=enabled;
      if(offlineEnabled.HasValue)next.OfflineEnabled=offlineEnabled.Value;
      if(service.Id=="openai"){
        SaveOpenAI(next,key,model,false);return;
      }else{
        address=Base(service,address);
        var before=Get(service);
        if(key==""&&before.Address!=address)throw new ArgumentException("切换接口地址后请重新填写对应密钥。");
        string secret=key==""?before.Secret:Protect(service.Id,address,key);
        if(String.IsNullOrEmpty(secret))throw new ArgumentException("请先填写服务商密钥。");
        next.Profiles[service.Id]=new Profile{Model=model,Address=address,Secret=secret};
      }
      Persist(next);
    }
    internal void Remove(ChatTransport service){
      var next=Copy();next.Profiles.Remove(service.Id);
      if(service.Id=="openai"&&!isolated){SaveOpenAI(next,"",Smart.ModelName(),true);return;}
      Persist(next);
    }
    internal SmartClient Client(ChatTransport service,string address,string model,string typed){
      if(service.Id=="openai")throw new InvalidOperationException("请使用 OpenAI 原生连接。");
      address=Base(service,address);
      Validate(typed,model);
      Profile saved=Get(service);
      if(typed==""&&address!=saved.Address)throw new SmartFailure("请为此服务地址单独设置密钥。",false);
      var cli=new SmartClient(directory,()=>"",()=>{throw new InvalidOperationException("服务商未指定。");});
      cli.ExternalKey=()=>typed!=""?typed:ReadKey(service.Id,address,saved.Secret);
      cli.ExternalModel=()=>model;
      cli.ExternalTransport=(body,key,probe,token)=>service.SendAsync(address,body,key,probe,token);
      return cli;
    }
    internal Task Probe(ChatTransport service,string key,string model,string address,CancellationToken token){
      if(isolated)throw new InvalidOperationException("离线测试不发出真实请求。");
      key=key.Trim();model=model.Trim();Validate(key,model);
      if(service.Id=="openai"){
        return Smart.TestAsync(key,model,token);
      }
      return Client(service,address,model,key).TestAsync("",null,token);
    }
    internal Task<TimeDecision> Resolve(TimeRequest input,CancellationToken token){
      var service=Active;
      if(isolated||Faulted||Origin(service)=="")throw new SmartFailure("请在 AI 设置中配置密钥。",false);
      return service.Id=="openai"?Smart.ResolveAsync(input,token):Client(service,Address(service),Model(service),"").ResolveAsync(input,token);
    }
    internal Task<List<Suggestion>> Split(string input,DateTime now,CancellationToken token){
      var service=Active;
      if(isolated||Faulted||Origin(service)=="")throw new SmartFailure("请在 AI 设置中配置密钥。",false);
      return service.Id=="openai"?Smart.ParseAsync(input,now,token):Client(service,Address(service),Model(service),"").ParseAsync(input,now,token);
    }
  }
}
