using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PinTask {
  public partial class Board {
    const string TestSecret="test-no-real-credentials";
    static int transportChecks;
    static void DemandTransport(bool ok,string name){
      if(!ok)throw new Exception(name);
      transportChecks++;
    }
    static void RejectUrl(Action action){
      try{action();}catch(ArgumentException){transportChecks++;return;}
      throw new Exception("Invalid URL accepted");
    }
    static void RejectChat(Action action,bool retry){
      try{action();}
      catch(SmartFailure e){
        DemandTransport(e.Retryable==retry&&e.InnerException==null&&!e.Message.Contains(TestSecret)&&
          !e.Message.Contains("不外传"),"failure type and redaction");
        return;
      }
      throw new Exception("Unsafe response accepted");
    }
    sealed class ChatFixture:HttpMessageHandler {
      public string Url="",Key="",Body="",Response="";
      public int Code=200;
      public Exception Throw;
      protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken t){
        Url=r.RequestUri.AbsoluteUri;Key=r.Headers.Authorization.ToString();
        DemandTransport(r.Method==HttpMethod.Post&&r.Content.Headers.ContentType.MediaType=="application/json","JSON POST");
        Body=await r.Content.ReadAsStringAsync();
        if(Throw!=null)throw Throw;
        return new HttpResponseMessage((HttpStatusCode)Code){Content=new StringContent(Response,Encoding.UTF8,"application/json")};
      }
    }
    static string ChatReply(string value,string finish="stop"){
      return new JavaScriptSerializer().Serialize(new{choices=new[]{new{finish_reason=finish,
        message=new{role="assistant",content=value,reasoning_content="不外传"}}}});
    }
    static void RunTransportChecks(){
      var all=ChatTransport.All;
      DemandTransport(all.First().Id=="openai"&&all.Last().Id=="custom"&&all.Select(t=>t.Id).Distinct().Count()==all.Length,"unique profiles");
      using(var h=ChatTransport.NewHandler())DemandTransport(!h.AllowAutoRedirect&&!h.UseCookies&&!h.UseDefaultCredentials,"transport isolation");
      foreach(string address in new[]{"","localhost:9000/v1","http://example.org","https://user:pwd@example.org","https://@example.org",
        "https://example.org/v1?x=1","https://example.org/v1#abc","file:///local","https://example.org/path here",
        "https://example.org/v1/responses","https://example.org/path\r\nextra"})RejectUrl(()=>ChatTransport.Normalize(address));
      DemandTransport(ChatTransport.Normalize(" https://service.example/v1/chat/completions/ ")=="https://service.example/v1","endpoint suffix");
      DemandTransport(ChatTransport.Normalize("http://localhost:8080/v1/")=="http://localhost:8080/v1","local server");
      DemandTransport(new Uri(ChatTransport.Normalize("http://[::1]:8080/v1/")).IsLoopback,"IPv6 local");
      var qwen=all.Single(t=>t.Id=="qwen");
      const string workspace="https://llm-xyz.cn-beijing.maas.aliyuncs.com/compatible-mode/v1";
      DemandTransport(qwen.NormalizeForProvider(workspace)==workspace,"Qwen workspace");
      foreach(string address in new[]{"https://x.maas.aliyuncs.com.test/compatible-mode/v1","https://dashscope.aliyuncs.com:444/compatible-mode/v1",
        "https://example.org/compatible-mode/v1","https://dashscope.aliyuncs.com/v1"})RejectUrl(()=>qwen.NormalizeForProvider(address));
      var json=new JavaScriptSerializer();
      string payload=json.Serialize(new{model="demo/model",instructions="必须遵守",input="输入测试",
        text=new{format=new{schema=new{type="object",required=new[]{"kind"}}}}});
      foreach(var service in all.Where(t=>t.Id!="openai")){
        var url=service.Id=="custom"?"https://local.example/test/v1":service.BaseUrl;
        if(service.Id!="custom")RejectUrl(()=>service.NormalizeForProvider("https://wrong.example/v1"));
        var f=new ChatFixture{Response=ChatReply("{\"kind\":\"none\"}")};
        var result=service.SendViaAsync(url,payload,TestSecret,false,CancellationToken.None,()=>f).GetAwaiter().GetResult();
        var send=(Dictionary<string,object>)json.DeserializeObject(f.Body);
        var messages=((object[])send["messages"]).Cast<Dictionary<string,object>>().ToList();
        DemandTransport(f.Url==url+"/chat/completions"&&f.Key=="Bearer "+TestSecret&&!f.Body.Contains(TestSecret),"bound key and endpoint");
        DemandTransport(send.Count==2&&(string)send["model"]=="demo/model"&&messages.Count==2&&
          (string)messages[0]["role"]=="system"&&((string)messages[0]["content"]).Contains("必须遵守")&&
          ((string)messages[0]["content"]).Contains("required")&&(string)messages[1]["role"]=="user"&&
          (string)messages[1]["content"]=="输入测试","preserve schema and user data");
        DemandTransport(!result.Contains("不外传")&&result.Contains("output_text"),"ignore reasoning");
      }
      var s=all.Single(t=>t.Id=="deepseek");
      Func<ChatFixture,string> run=f=>s.SendViaAsync(s.BaseUrl,payload,TestSecret,false,CancellationToken.None,()=>f).GetAwaiter().GetResult();
      foreach(int code in new[]{301,400,401,402,403,404,408,413,429,500,503,504})
        RejectChat(()=>run(new ChatFixture{Code=code,Response="不外传"+TestSecret}),code==408||code==429||code>=500);
      RejectChat(()=>run(new ChatFixture{Code=429,Response="{\"error\":{\"code\":\"insufficient_quota\"}}"}),false);
      RejectChat(()=>run(new ChatFixture{Code=429,Response="{\"error\":{\"type\":\"insufficient_user_quota\"}}"}),false);
      RejectChat(()=>run(new ChatFixture{Response="{\"error\":{\"type\":\"rate_limit_reached\"}}"}),true);
      RejectChat(()=>run(new ChatFixture{Response=ChatReply("{}","length")}),true);
      RejectChat(()=>run(new ChatFixture{Response="invalid"}),true);
      RejectChat(()=>run(new ChatFixture{Throw=new HttpRequestException(TestSecret)}),true);
      RejectChat(()=>run(new ChatFixture{Throw=new TaskCanceledException()}),true);
      var token=new CancellationToken(true);
      try{
        s.SendViaAsync(s.BaseUrl,payload,TestSecret,false,token,()=>new ChatFixture()).GetAwaiter().GetResult();
        throw new Exception("Cancellation ignored");
      }catch(OperationCanceledException){transportChecks++;}
      var client=new SmartClient("unused-test",()=>"",()=>{throw new Exception("wrong transport");});
      client.ExternalModel=()=>"Qwen/ForTesting";client.ExternalKey=()=>TestSecret;
      string reply="";
      ChatFixture fixture=null;
      client.ExternalTransport=(data,key,probe,ct)=>s.SendViaAsync(s.BaseUrl,data,key,probe,ct,()=>fixture=new ChatFixture{Response=ChatReply(reply)});
      reply="{\"tasks\":[{\"text\":\"连通性检查\",\"reminder\":\"\"}]}";
      client.TestAsync("",null,CancellationToken.None).GetAwaiter().GetResult();transportChecks++;
      reply="```json\n{\"tasks\":[{\"text\":\"交稿\",\"reminder\":\"\"}]}\n```";
      DemandTransport(client.ParseAsync("交稿",DateTime.Today,CancellationToken.None).GetAwaiter().GetResult().Single().Text=="交稿","manual roundtrip");
      reply=json.Serialize(new{kind="inherit",source="p1",reminder="",reason="存在直接依赖",title="下游",note=""});
      var input=new TimeRequest{Title="下游",Reference=new DateTime(2026,12,31,9,0,0)};
      input.Peers.Add(new TimePeer{Id="p1",Title="上游",Reminder="2026-12-31 19:30:00"});
      var inherited=client.ResolveAsync(input,CancellationToken.None).GetAwaiter().GetResult();
      DemandTransport(inherited.Source=="p1"&&inherited.Title=="下游"&&inherited.Note=="","time routing roundtrip");
      var packet=(Dictionary<string,object>)json.DeserializeObject(fixture.Body);
      var message=(Dictionary<string,object>)((object[])packet["messages"])[1];
      var timeInput=(Dictionary<string,object>)json.DeserializeObject((string)message["content"]);
      DemandTransport(((Dictionary<string,object>)timeInput["previous"]).ContainsKey("source"),"include previous source");
      reply=json.Serialize(new{kind="time",source="",reminder="2026-12-31 19:30:00",reason="描述更新了时间",title="整理展览资料",note="核对纸样"});
      var change=new TimeRequest{Title="整理展览资料",Note="核对纸样，今晚7.30",Reference=input.Reference};
      var timed=client.ResolveAsync(change,CancellationToken.None).GetAwaiter().GetResult();
      DemandTransport(timed.Title=="整理展览资料"&&timed.Note=="核对纸样"&&timed.Reminder=="2026-12-31 19:30:00","title and note roundtrip");
    }
    [STAThread]public static void Main(){
      try{RunTransportChecks();Console.WriteLine("PASS "+transportChecks+" offline chat transport checks");}
      catch(Exception ex){Console.Error.WriteLine(ex);Environment.ExitCode=1;}
    }
  }
}
