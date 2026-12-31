using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PinTask {
  // Profiles are immutable. Each invocation receives the endpoint and secret from the same snapshot.
  internal sealed class ChatTransport {
    internal readonly string Id,Name,BaseUrl,Model,KeyPage;
    ChatTransport(string id,string name,string url,string model,string page){
      Id=id;Name=name;BaseUrl=url;Model=model;KeyPage=page;
    }
    public override string ToString(){return Name;}
    internal static readonly ChatTransport[] All={
      new ChatTransport("openai","OpenAI","https://api.openai.com/v1","gpt-4.1-mini","https://platform.openai.com/api-keys"),
      new ChatTransport("doubao","豆包 · 火山方舟","https://ark.cn-beijing.volces.com/api/v3","doubao-seed-2-1-lite-260915","https://ark.volcengine.com/region:cn-beijing/apikey"),
      new ChatTransport("kimi","Kimi · 月之暗面","https://api.moonshot.cn/v1","kimi-k3.2-flash","https://platform.kimi.com/console/api-keys"),
      new ChatTransport("qwen","通义千问 · 阿里云百炼","https://dashscope.aliyuncs.com/compatible-mode/v1","qwen-plus","https://bailian.console.aliyun.com/cn-beijing/model/settings/api-key"),
      new ChatTransport("deepseek","DeepSeek","https://api.deepseek.com","deepseek-flash","https://platform.deepseek.com/api_keys"),
      new ChatTransport("gemini","Google Gemini","https://generativelanguage.googleapis.com/v1beta/openai","gemini-3.5-flash-lite","https://aistudio.google.com/apikey"),
      new ChatTransport("zhipu","智谱 GLM","https://open.bigmodel.cn/api/paas/v4","glm-5.3-flash","https://bigmodel.cn/usercenter/proj-mgmt/apikeys"),
      new ChatTransport("siliconflow","硅基流动","https://api.siliconflow.cn/v1","Qwen/Qwen3.6-27B","https://cloud.siliconflow.cn/account/ak"),
      new ChatTransport("openrouter","OpenRouter","https://openrouter.ai/api/v1","openai/gpt-4.1-mini","https://openrouter.ai/settings/keys"),
      new ChatTransport("custom","自定义兼容接口","","","")
    };
    const string Endpoint="/chat/completions";
    internal static string Normalize(string baseUrl){
      string raw=(baseUrl??"").Trim();
      Uri u;
      if(raw.Length>2048||raw.IndexOfAny(new[]{'?','#','@','\\'})>=0||
          !Uri.TryCreate(raw,UriKind.Absolute,out u)||String.IsNullOrEmpty(u.Host)||
          u.UserInfo!=""||u.Query!=""||u.Fragment!=""||u.Port<=0)
        throw new ArgumentException("请填写完整的接口地址，不要包含账号、查询参数或片段。");
      foreach(char c in raw)if(Char.IsControl(c)||Char.IsWhiteSpace(c))
        throw new ArgumentException("接口地址不能包含空格或换行。");
      bool local=u.Host=="localhost"||u.Host=="127.0.0.1"||
        (u.HostNameType==UriHostNameType.IPv6&&u.IsLoopback);
      if(u.Scheme!="https"&&!(u.Scheme=="http"&&local))
        throw new ArgumentException("请使用 HTTPS 接口地址。仅本机服务可使用 HTTP。");
      string url=u.AbsoluteUri.TrimEnd('/');
      if(url.EndsWith(Endpoint,StringComparison.OrdinalIgnoreCase))url=url.Substring(0,url.Length-Endpoint.Length).TrimEnd('/');
      if(url.EndsWith("/responses",StringComparison.OrdinalIgnoreCase))
        throw new ArgumentException("此处需要 Chat Completions 接口的根地址。");
      return url;
    }
    internal string NormalizeForProvider(string baseUrl){
      string url=Normalize(baseUrl);
      if(Id=="custom"||url==BaseUrl)return url;
      if(Id=="qwen"){
        var u=new Uri(url);
        string host=u.Host;
        if(u.Scheme=="https"&&u.IsDefaultPort&&u.AbsolutePath=="/compatible-mode/v1"&&
            (host.EndsWith(".maas.aliyuncs.com",StringComparison.Ordinal)||
             host=="dashscope-intl.aliyuncs.com"||host=="dashscope-us.aliyuncs.com"||
             host=="cn-hongkong.dashscope.aliyuncs.com"))return url;
        throw new ArgumentException("请填写百炼官方的地域或业务空间地址，路径应为 /compatible-mode/v1。");
      }
      throw new ArgumentException("该服务商只允许使用预设接口地址。");
    }

    // A portable two-message request avoids vendor-specific sampling, thinking and schema flags.
    // The downstream validator is shared with Responses and enforces the same output contract.
    static string ChatRequest(string body){
      var json=new JavaScriptSerializer();
      var src=(Dictionary<string,object>)json.DeserializeObject(body);
      var text=(Dictionary<string,object>)src["text"];
      var format=(Dictionary<string,object>)text["format"];
      var instructions=(string)src["instructions"]+"\n请只输出一个符合以下 JSON Schema 的 JSON 对象。"+
        "不要输出 Schema 本身、Markdown、推理过程或任何额外内容。\n"+json.Serialize(format["schema"]);
      return json.Serialize(new {model=(string)src["model"],messages=new[]{
        new {role="system",content=instructions},new {role="user",content=(string)src["input"]}
      }});
    }

    static string Field(Dictionary<string,object> obj,string name){
      object value;
      return obj!=null&&obj.TryGetValue(name,out value)?Convert.ToString(value):"";
    }
    // Inspect only stable error indicators. Never include raw server bodies or URLs in the UI.
    static SmartFailure Failure(int status,Dictionary<string,object> data){
      object nested;
      var error=data!=null&&data.TryGetValue("error",out nested)?nested as Dictionary<string,object>:data;
      var code=Field(error,"code");int embedded;
      if(status==200&&Int32.TryParse(code,out embedded)&&embedded>=400&&embedded<600)status=embedded;
      string info=(code+" "+Field(error,"type")+" "+Field(error,"message")).ToLowerInvariant();
      if(status==402||info.Contains("insufficient_quota")||info.Contains("billing_hard_limit")||
         info.Contains("insufficient_user_quota")||info.Contains("insufficient balance")||info.Contains("insufficient_balance")||
         info.Contains("insufficient credits")||info.Contains("quota_exceeded")||
         info.Contains("arrearage")||info.Contains("余额不足")||info.Contains("欠费")||
         info.Contains("额度不足")||info.Contains("费用不足")||code=="1113")
        return new SmartFailure("余额或可用额度不足，请检查服务商账户。",false);
      if(status==401||status==403||info.Contains("invalid_api_key"))
        return new SmartFailure("鉴权失败或无访问权限，请检查密钥、服务区域和模型权限。",false);
      if(status>=300&&status<400)return new SmartFailure("服务要求重定向，已停止请求。请检查接口地址。",false);
      if(status==408||status==504)return new SmartFailure("请求超时，请稍后重试。",true);
      if(status==429||code=="1302"||info.Contains("rate_limit"))return new SmartFailure("服务暂时限流，请稍后重试。",true);
      if(status==425||status>=500)return new SmartFailure("服务暂不可用，请稍后重试。",true);
      if(status==413||info.Contains("context_length"))return new SmartFailure("内容过长，请缩短后重试。",false);
      return new SmartFailure("服务商未接受请求，请检查接口地址、模型 ID 或接入点。",false);
    }
    static string Response(string body,int status){
      var json=new JavaScriptSerializer();
      Dictionary<string,object> root=null;
      try{root=json.DeserializeObject(body) as Dictionary<string,object>;}
      catch(ArgumentException){}catch(InvalidOperationException){}
      if(status!=200||root!=null&&root.ContainsKey("error")&&root["error"]!=null)throw Failure(status,root);
      if(root==null)throw new FormatException();
      var choices=(object[])root["choices"];
      if(choices.Length!=1)throw new FormatException();
      var choice=(Dictionary<string,object>)choices[0];
      var message=(Dictionary<string,object>)choice["message"];
      string finish=Field(choice,"finish_reason"),role=Field(message,"role");
      if(finish=="content_filter"||Field(message,"refusal")!="")
        throw new SmartFailure("服务商未生成结果，请修改输入后重试。",false);
      if(finish!=""&&finish!="stop"||role!=""&&role!="assistant")throw new FormatException();
      string output=((string)message["content"]).Trim();
      if(output.StartsWith("```",StringComparison.Ordinal)&&output.EndsWith("```",StringComparison.Ordinal)){
        int eol=output.IndexOf('\n');
        if(eol<3||eol+4>=output.Length)throw new FormatException();
        string language=output.Substring(3,eol-3).Trim();
        if(language!=""&&!String.Equals(language,"json",StringComparison.OrdinalIgnoreCase))throw new FormatException();
        output=output.Substring(eol+1,output.Length-eol-4).Trim();
      }
      if(!output.StartsWith("{",StringComparison.Ordinal)||!output.EndsWith("}",StringComparison.Ordinal))
        throw new FormatException();
      return json.Serialize(new{status="completed",output=new[]{
        new{type="message",role="assistant",status="completed",content=new[]{new{type="output_text",text=output}}}
      }});
    }

    internal static HttpClientHandler NewHandler(){
      return new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false,
        SslProtocols=SslProtocols.Tls12};
    }
    internal Task<string> SendAsync(string baseUrl,string body,string key,bool probe,CancellationToken token){
      return SendViaAsync(baseUrl,body,key,probe,token,NewHandler);
    }
    internal async Task<string> SendViaAsync(string baseUrl,string body,string key,bool probe,CancellationToken token,
        Func<HttpMessageHandler> transport){
      token.ThrowIfCancellationRequested();
      if(Id=="openai")throw new SmartFailure("OpenAI 请使用原生 Responses 接口。",false);
      string url,request;
      try{url=NormalizeForProvider(baseUrl)+Endpoint;request=ChatRequest(body);}
      catch{throw new SmartFailure("请求或服务商地址无效，请检查配置和内容长度。",false);}
      if(String.IsNullOrWhiteSpace(key))throw new SmartFailure("请先设置当前服务商的密钥。",false);
      foreach(char ch in key)if(ch<'!'||ch>'~')throw new SmartFailure("密钥包含无效字符，请检查后重试。",false);
      try{
        using(var http=new HttpClient(transport()){Timeout=TimeSpan.FromSeconds(probe?30:60),MaxResponseContentBufferSize=512*1024})
        using(var req=new HttpRequestMessage(HttpMethod.Post,url)){
          req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
          req.Content=new StringContent(request,Encoding.UTF8,"application/json");
          using(var response=await http.SendAsync(req,token).ConfigureAwait(false)){
            string content=response.Content==null?"":await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            try{return Response(content,(int)response.StatusCode);}
            catch(SmartFailure){throw;}
            catch{throw new SmartFailure("服务商未返回完整的 JSON 结果，请稍后重试。",true);}
          }
        }
      }catch(SmartFailure){throw;}
       catch(OperationCanceledException){token.ThrowIfCancellationRequested();throw new SmartFailure("请求超时，请稍后重试。",true);}
       catch{token.ThrowIfCancellationRequested();throw new SmartFailure("无法连接服务商，请检查网络。",true);}
    }
  }
}
