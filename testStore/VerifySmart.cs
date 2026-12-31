using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using PinTask;

class VerifySmart
{
    const string Local = "sk-synthetic-local-123456";
    const string Other = "sk-synthetic-env-123456";
    const string Input = "明天下午三点开会，另外买一支笔";
    static DateTime now = new DateTime(2026, 12, 31, 20, 55, 30);
    static int checks, calls;
    static string request, url, auth, method, media, response;
    static HttpStatusCode code = HttpStatusCode.OK;
    static Func<CancellationToken, Task> hook;
    static JavaScriptSerializer js = new JavaScriptSerializer();
    static void Check(bool test, string name)
    {
        if (!test) throw new Exception(name);
        checks++;
        Console.WriteLine("PASS " + name);
    }
    sealed class OfflineHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken t)
        {
            calls++;
            request = await r.Content.ReadAsStringAsync();
            url = r.RequestUri.AbsoluteUri;
            method = r.Method.ToString();
            media = r.Content.Headers.ContentType.MediaType;
            auth = r.Headers.Authorization.ToString();
            if (hook != null) await hook(t);
            return new HttpResponseMessage(code) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
    static string Wrap(object[] rows)
    {
        return Envelope(new { tasks = rows });
    }
    static string Envelope(object value)
    {
        return js.Serialize(new { status = "completed", output = new object[] {
            new { type = "reasoning" },
            new { type = "message", role = "assistant", status = "completed",
                content = new[] {new { type = "output_text", text = js.Serialize(value) }} }
        }});
    }
    static void TimeFailure(Action action, bool shouldRetry, string test)
    {
        try { action(); }
        catch (SmartFailure e)
        {
            Check(e.Retryable == shouldRetry && e.InnerException == null && !e.Message.Contains(Local) &&
                !e.Message.Contains(Other) && !e.Message.Contains(Input), test);
            return;
        }
        throw new Exception(test);
    }

    static void VerifyTimes(SmartClient c, string file)
    {
        hook = null;
        code = HttpStatusCode.OK;
        c.Configure(Local, "gpt-4.1-mini", false, true);
        var legacy = Obj(js.DeserializeObject(File.ReadAllText(file)));
        legacy.Remove("TimeEnabled");
        File.WriteAllText(file, js.Serialize(legacy));
        string before = File.ReadAllText(file);
        Check(c.TimeEnabled() && c.AutoOnSave() && File.ReadAllText(file) == before,
            "legacy timing default on, no credential write on read");
        c.SetTimeEnabled(false);
        Check(!c.TimeEnabled() && c.AutoOnSave() &&
            (string)Obj(js.DeserializeObject(File.ReadAllText(file)))["ProtectedKey"] == (string)legacy["ProtectedKey"],
            "timing switch preserves protected key and legacy preferences");
        c.Configure("", "gpt-4.1-mini", false);
        Check(!c.TimeEnabled() && !c.AutoOnSave(), "model update does not reactivate timing switch");
        c.SetTimeEnabled(true);
        var task = new TimeRequest {
            Reference = now,
            Title = "校对展板",
            Note = "改到明天下午三点",
            PreviousTitle = "校对展板",
            PreviousNote = "明天十二点",
            PreviousReminder = "2027-01-01 12:00:00"
        };
        task.Peers.Add(new TimePeer { Id = "p2", Title = "准备展板", Reminder = "2027-01-01 10:00:00" });
        Func<TimeDecision> resolve = () => c.ResolveAsync(task, CancellationToken.None).GetAwaiter().GetResult();
        Action call = () => resolve();
        var timed = new { kind = "time", reminder = "2027-01-01 15:00:00", source = "", reason = "描述更新了时间", title = "校对展板", note = "" };
        response = Envelope(timed);
        var decision = resolve();
        Check(decision.Kind == "time" && decision.Reminder == timed.reminder && decision.Reason == timed.reason &&
            decision.Title == timed.title && decision.Note == "" && decision.Source == "" && auth == "Bearer " + Local, "description timing and key after preference changes");
        var payload = Obj(js.DeserializeObject(request));
        var data = Obj(js.DeserializeObject((string)payload["input"]));
        var format = Obj(Obj(payload["text"])["format"]);
        var schema = Obj(format["schema"]);
        var peer = Obj(((object[])data["peers"]).Single());
        Check((string)data["reference"] == "2026-12-31 20:55:30" && (string)data["weekday"] == "星期四" &&
            (string)Obj(data["current"])["note"] == task.Note && (string)Obj(data["previous"])["note"] == task.PreviousNote &&
            (string)Obj(data["previous"])["reminder"] == task.PreviousReminder && (string)Obj(data["previous"])["source"] == "" &&
            (string)peer["id"] == "p2" && peer.Count == 3 && !request.Contains(Local) &&
            !request.Contains(Other) && !(bool)payload["store"], "reference, previous context and minimal peer scope");
        string prompt = (string)payload["instructions"];
        Check(prompt.Contains("v3样册校对的下游") && prompt.Contains("7.30") && prompt.Contains("19:30") &&
            prompt.Contains("第2项") && prompt.Contains("冲突") && prompt.Contains("版本"), "dependency and edit guidance");
        Check(prompt.Contains("previous.source") && prompt.Contains("已提取") && prompt.Contains("非提醒用途") &&
            prompt.Contains("重写") && prompt.Contains("普通备注"), "extracted time, retained link and rewrite rules");
        Check(prompt.Contains("开完会寄出文件") && prompt.Contains("会后发报告") &&
            prompt.Contains("不猜测事件时长") && prompt.Contains("沿用已有提醒") && prompt.Contains("多场会议") &&
            prompt.Contains("会后明晚八点发报告") && prompt.Contains("原始备注由应用完整保留") &&
            prompt.Contains("写完周报") && prompt.Contains("拿到合同"), "event follow-up, ambiguity, explicit time and title-only instructions");
        var eventTask = new TimeRequest { Reference = now, Title = "开完会展位表通过邮件发给志愿者" };
        eventTask.Peers.Add(new TimePeer { Id = "p3", Title = "开会", Reminder = "2027-01-01 17:30:00" });
        response = Envelope(new { kind = "inherit", source = "p3", reminder = "", reason = "直接后续",
            title = "会后将展位表发给志愿者", note = "" });
        var follow = c.ResolveAsync(eventTask, CancellationToken.None).GetAwaiter().GetResult();
        var eventData = Obj(js.DeserializeObject((string)Obj(js.DeserializeObject(request))["input"]));
        Check(follow.Kind == "inherit" && follow.Source == "p3" && follow.Reminder == "" &&
            follow.Title == "会后将展位表发给志愿者" &&
            (string)Obj(((object[])eventData["peers"]).Single())["reminder"] == "2027-01-01 17:30:00",
            "meeting reminder sent as context and inherited by reference without inferred duration");
        Check((string)format["name"] == "reminder_decision" && (bool)format["strict"] &&
            !(bool)schema["additionalProperties"] && ((object[])schema["required"]).Length == 6 &&
            Obj(schema["properties"]).Count == 6 && ((object[])Obj(Obj(schema["properties"])["kind"])["enum"]).Length == 5,
            "strict reminder response schema");
        foreach (string kind in new[] { "none", "keep", "conflict" })
        {
            response = Envelope(new { kind = kind, source = "", reminder = "", reason = "确认结果", title = "意外改写", note = "意外说明" });
            decision = resolve();
            Check(decision.Kind == kind && decision.Title == null && decision.Note == null && decision.Source == "" && decision.Reminder == "", kind + " accepted without time or source");
        }
        task.PreviousSource = "p2";
        response = Envelope(new { kind = "inherit", source = "p2", reminder = "", reason = "依赖前置项",
            title = "  校对 v3 展板  ", note = "核对 12 张图\n保留 9:00 评审记录" });
        decision = resolve();
        data = Obj(js.DeserializeObject((string)Obj(js.DeserializeObject(request))["input"]));
        Check((string)Obj(data["previous"])["source"] == "p2" && decision.Title == "校对 v3 展板" &&
            decision.Note == "核对 12 张图\n保留 9:00 评审记录", "prior source and multiline note preserved");
        Check(decision.Kind == "inherit" && decision.Source == "p2" && decision.Reminder == "",
            "inherit returns validated peer id only");
        task.PreviousSource = "p3";
        int beforeInvalid = calls;
        TimeFailure(call, false, "previous source must belong to current peer set");
        Check(beforeInvalid == calls, "no request for unknown prior source");
        task.PreviousSource = "";
        foreach (object malformed in new object[] {
            new { kind = "time", source = "", reminder = "2027-02-29 19:30:00", reason = "", title = "标题", note = "" },
            new { kind = "time", source = "p2", reminder = timed.reminder, reason = "", title = "标题", note = "" },
            new { kind = "none", source = "", reminder = timed.reminder, reason = "", title = "标题", note = "" },
            new { kind = "inherit", source = "p4", reminder = "", reason = "", title = "标题", note = "" },
            new { kind = "inherit", source = "p2", reminder = timed.reminder, reason = "", title = "标题", note = "" },
            new { kind = "conflict", source = "p2", reminder = "", reason = "", title = "标题", note = "" },
            new { kind = "time", source = "", reminder = "15:00", reason = "", title = "标题", note = "" },
            new { kind = "time", source = "", reminder = timed.reminder, reason = "" },
            new { kind = "time", source = "", reminder = timed.reminder, reason = "", title = "   ", note = "" },
            new { kind = "inherit", source = "p2", reminder = "", reason = "", title = "一\n二", note = "" },
            new { kind = "time", source = "", reminder = timed.reminder, reason = "", title = "标题", note = "备注\0" },
            new { kind = "time", source = "", reminder = timed.reminder, reason = "", title = "标题", note = (string)null },
            new { kind = "time", source = "", reminder = timed.reminder, reason = "", title = 1, note = "" },
            new { kind = "other", source = "", reminder = "", reason = "", title = "标题", note = "" },
            new { kind = "none", source = "", reminder = "", reason = "", title = "标题", note = "", additional = "data" },
            new { kind = "none", source = "", reminder = "" }
        })
        {
            response = Envelope(malformed);
            TimeFailure(call, true, "invalid reminder shape, time or peer is retryable");
        }
        task.PreviousReminder = "";
        response = Envelope(new { kind = "keep", source = "", reminder = "", reason = "", title = "标题", note = "" });
        TimeFailure(call, true, "cannot keep missing reminder");
        task.Peers[0].Id = "original-id";
        int at = calls;
        TimeFailure(call, false, "raw task identifier rejected before submission");
        Check(calls == at, "invalid id never leaves the client");
        task.Peers[0].Id = "p2";
        response = Envelope(new { kind = "none", source = "", reminder = "", reason = Local + Other + Input, title = "标题", note = "" });
        Check(!resolve().Reason.Contains(Local), "untrusted reason not exposed");
        response = Local + Other + Input;
        foreach (int status in new[] { 400, 401, 403, 404, 408, 413, 422, 429, 500, 502, 503, 504 })
        {
            code = (HttpStatusCode)status;
            TimeFailure(call, status == 408 || status == 429 || status >= 500, "API retry policy " + status);
        }
        code = (HttpStatusCode)429;
        response = js.Serialize(new { error = new { code = "insufficient_quota", message = Local + Input } });
        TimeFailure(call, false, "insufficient quota suspends automatic requests");
        code = HttpStatusCode.OK;
        hook = t => { throw new HttpRequestException(Local + Input); };
        TimeFailure(call, true, "network errors retry without body");
        hook = t => { throw new OperationCanceledException(Other); };
        TimeFailure(call, true, "transport timeout retries");
        using (var stop = new CancellationTokenSource())
        {
            hook = t => { stop.Cancel(); t.ThrowIfCancellationRequested(); return Task.FromResult(0); };
            Cancel(() => c.ResolveAsync(task, stop.Token).GetAwaiter().GetResult(), "explicit time request cancellation");
        }
        hook = null;

        // A non-default provider must never use the OpenAI endpoint or stored bearer.
        var external = new SmartClient(Path.GetDirectoryName(file), () => Local, () => new OfflineHandler());
        string tokenKey = "test:key.partner";
        external.ExternalKey = () => tokenKey;
        at = calls;
        TimeFailure(() => external.ResolveAsync(task, CancellationToken.None).GetAwaiter().GetResult(),
            false, "partial provider cannot fall back to primary transport");
        external.ExternalModel = () => "vendor/model-id";
        int routed = 0;
        external.ExternalTransport = (body, key, probe, token) => {
            var parsed = Obj(js.DeserializeObject(body));
            if (key != tokenKey || (string)parsed["model"] != "vendor/model-id" || body.Contains(Local) || body.Contains(tokenKey))
                throw new Exception("wrong provider credentials");
            routed++;
            return Task.FromResult(probe ? Wrap(new object[] { new { text = "连通性检查", reminder = "" } }) : response);
        };
        response = Envelope(timed);
        Check(external.ResolveAsync(task, CancellationToken.None).GetAwaiter().GetResult().Reminder == timed.reminder,
            "provider timing transport");
        response = Wrap(new object[] { new { text = "核对", reminder = "" } });
        Check(external.ParseAsync(Input, now, CancellationToken.None).GetAwaiter().GetResult().Count == 1,
            "provider splitting transport");
        external.TestAsync("", null, CancellationToken.None).GetAwaiter().GetResult();
        Check(routed == 3 && calls == at, "provider probe, split and decision never call OpenAI");
        external.ExternalTransport = (body, key, probe, token) => { throw new SmartFailure("请检查当前服务的余额。", false); };
        TimeFailure(() => external.ResolveAsync(task, CancellationToken.None).GetAwaiter().GetResult(),
            false, "non-retryable provider error propagated");
    }
    static void Reject(Action run, string test)
    {
        try { run(); }
        catch (Exception ex)
        {
            Check((ex is InvalidOperationException || ex is ArgumentException) &&
                ex.InnerException == null && !ex.Message.Contains(Input) &&
                !ex.Message.Contains(Local) && !ex.Message.Contains(Other), test);
            return;
        }
        throw new Exception(test);
    }
    static void Cancel(Action run, string test)
    {
        try { run(); }
        catch (OperationCanceledException) { Check(true, test); return; }
        throw new Exception(test);
    }
    static Dictionary<string,object> Obj(object o) { return (Dictionary<string,object>)o; }
    public static void Main()
    {
        // Inspect the transport only. No SendAsync or credential accessor on this instance.
        var wrapper = typeof(Smart).GetField("Client", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        var make = (Func<HttpMessageHandler>)typeof(SmartClient).GetField("handler", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(wrapper);
        using (var real = (HttpClientHandler)make())
            Check(!real.AllowAutoRedirect && !real.UseDefaultCredentials && !real.UseCookies, "production redirects, cookies and automatic auth disabled");
        string folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
        string file = Path.Combine(folder, "settings.json");
        string env = "";
        var c = new SmartClient(folder, () => env, () => new OfflineHandler());
        Func<List<Suggestion>> run = () => c.ParseAsync(Input, now, CancellationToken.None).GetAwaiter().GetResult();
        Check(c.Source() == "" && c.ModelName() == "gpt-4.1-mini" && !Directory.Exists(folder), "empty credential store");
        Reject(() => run(), "no key rejected");
        Action probe = () => c.TestAsync("", null, CancellationToken.None).GetAwaiter().GetResult();
        Reject(probe, "probe requires a key");
        Reject(() => c.Configure(Local, Local, false), "key in model field rejected");
        Reject(() => c.Configure(Local, "bad\nmodel", false), "invalid model rejected");
        Reject(() => c.Configure(Local + "\r\n", "", false), "blank model rejected");
        Reject(() => c.Configure("bad\n" + Local, "gpt-4.1-mini", false), "invalid key rejected");
        Check(calls == 0 && !Directory.Exists(folder), "no changes after errors");
        env = Other;
        Check(c.Source() == "环境变量", "environment fallback");
        var row = new { text = "开会", reminder = "2027-01-01 15:00:00" };
        response = Wrap(new object[] { row, new { text = "买一支笔", reminder = "" } });
        var r = run();
        Check(r.Count == 2 && r[0].Reminder == row.reminder && r[1].Reminder == "" && r[1].Text == "买一支笔", "structured response across year");
        Check(auth == "Bearer " + Other && url == "https://api.openai.com/v1/responses" && method == "POST" &&
            media == "application/json", "endpoint, request type and auth");
        var body = Obj(js.DeserializeObject(request));
        var format = Obj(Obj(body["text"])["format"]);
        var schema = Obj(format["schema"]);
        Check((string)body["input"] == Input && (string)body["model"] == "gpt-4.1-mini" &&
            !(bool)body["store"] && body.Count == 5 && !request.Contains(Other) && ((string)body["instructions"]).Contains("2026-12-31 20:55:30"),
            "input scope, date and disabled storage");
        Check((bool)format["strict"] && (string)format["type"] == "json_schema" &&
            !(bool)schema["additionalProperties"] && (int)Obj(Obj(schema["properties"])["tasks"])["maxItems"] == 20, "strict JSON response schema");
        c.Configure(Local, "gpt-4.1-mini", false);
        Check(c.Source() == "本地密钥" && !File.ReadAllText(file).Contains(Local), "DPAPI encrypted config");
        Check(!c.AutoOnSave(), "automatic API defaults off");
        c.Configure("", "gpt-4.1-mini", false, true);
        Check(c.AutoOnSave(), "explicit automatic mode survives reload");
        c.Configure("", "gpt-4.1-mini-2025-04-14", false);
        Check(!c.AutoOnSave(), "disabling automatic API persists");
        run();
        Check(c.ModelName().EndsWith("2025-04-14") && auth == "Bearer " + Local && !request.Contains(Local),
            "local priority, model-only edit keeps key");
        var prior = File.ReadAllText(file);
        string normal = response;
        var synthetic = new { text = "连通性检查", reminder = "" };
        response = Wrap(new object[] { synthetic });
        int start = calls;
        probe();
        var test = Obj(js.DeserializeObject(request));
        Check(calls == start + 1 && method == "POST" && url == "https://api.openai.com/v1/responses" &&
            auth == "Bearer " + Local && (string)test["model"] == "gpt-4.1-mini-2025-04-14", "one real endpoint probe with saved settings");
        Check((string)test["input"] == synthetic.text && !request.Contains(Input) && !request.Contains(Local) &&
            !request.Contains(Other) && !request.Contains("0001-01-01") && !(bool)test["store"] &&
            (int)test["max_output_tokens"] <= 256 && test.Count == 6, "probe contains no user context, store disabled and output capped");
        Check(js.Serialize(test["text"]) == js.Serialize(body["text"]), "probe exercises exact split response schema");
        c.TestAsync(Other, "gpt-4.1-mini", CancellationToken.None).GetAwaiter().GetResult();
        Check(auth == "Bearer " + Other && (string)Obj(js.DeserializeObject(request))["model"] == "gpt-4.1-mini" &&
            File.ReadAllText(file) == prior, "testing form values never saves changes");
        start = calls;
        Reject(() => c.TestAsync(Other,"",CancellationToken.None).GetAwaiter().GetResult(), "probe rejects empty model");
        Reject(() => c.TestAsync("bad","test",CancellationToken.None).GetAwaiter().GetResult(), "probe rejects invalid key");
        Check(calls == start, "bad probe settings not sent");
        response = normal;
        Reject(probe, "non-probe output is not a successful connection");
        response = Wrap(new object[] { new { text = synthetic.text, reminder = "2027-01-01 10:30:00" } });
        Reject(probe, "probe rejects unsolicited reminders");
        response = Wrap(new object[0]);
        Reject(probe, "probe rejects empty results");
        response = "{bad";
        Reject(probe, "probe rejects invalid structure");
        response = Local + Other + Input;
        foreach (int status in new int[] { 302, 401, 403, 404, 429 })
        {
            code = (HttpStatusCode)status;
            Reject(probe, "probe error redaction " + status);
        }
        code = HttpStatusCode.OK;
        using (var stop = new CancellationTokenSource())
        {
            hook = t => { stop.Cancel(); t.ThrowIfCancellationRequested(); return Task.FromResult(0); };
            Cancel(() => c.TestAsync("",null,stop.Token).GetAwaiter().GetResult(), "stop a running probe");
            start = calls;
            Cancel(() => c.TestAsync("",null,stop.Token).GetAwaiter().GetResult(), "avoid sending a cancelled probe");
            Check(start == calls, "cancelled probe skipped");
        }
        hook = null;
        response = normal;
        c.Configure("", "gpt-4.1-mini", true);
        run();
        Check(c.Source() == "环境变量" && auth == "Bearer " + Other && Directory.GetFiles(folder).Length == 1 &&
            (string)Obj(js.DeserializeObject(File.ReadAllText(file)))["ProtectedKey"] == "", "remove local key only");
        File.WriteAllText(file, "{broken");
        Reject(() => run(), "broken credential file rejected");
        c.Configure("", "gpt-4.1-mini", true);
        response = Wrap(new object[0]);
        Check(run().Count == 0, "empty suggestions");
        response = Wrap(Enumerable.Repeat((object)row, 20).ToArray());
        Check(run().Count == 20, "maximum suggestions");
        response = Wrap(Enumerable.Repeat((object)row, 21).ToArray());
        Reject(() => run(), "too many suggestions");
        response = Wrap(new object[] {row, new { text = "错误", reminder = "2027-02-29 15:30:00" }});
        Reject(() => run(), "bad dates do not silently drop rows");
        response = Wrap(new object[] {new { text = "内容", reminder = "2027-01-01" }});
        Reject(() => run(), "ambiguous date format rejected");
        response = Wrap(new object[] {new { text = " ", reminder = "" }});
        Reject(() => run(), "empty title rejected");
        response = Wrap(new object[] {new { text = "内容", reminder = "", other = 123 }});
        Reject(() => run(), "extra fields rejected");
        response = Wrap(new object[] {row}).Replace("completed", "incomplete");
        Reject(() => run(), "incomplete response");
        response = Wrap(new object[] {row}).Replace("output_text", "refusal");
        Reject(() => run(), "refusal");
        response = Local + Other + Input;
        Reject(() => run(), "malformed response redaction");
        foreach (int status in new int[] { 302, 400, 401, 403, 404, 408, 429, 500 })
        {
            code = (HttpStatusCode)status;
            Reject(() => run(), "response redaction " + status);
        }
        code = HttpStatusCode.OK;
        hook = t => { throw new HttpRequestException(Local + Other + Input); };
        Reject(() => run(), "network exception redaction");
        hook = t => { throw new OperationCanceledException(Local + Other + Input); };
        Reject(() => run(), "timeout redaction");
        var cancel = new CancellationTokenSource();
        hook = t => { cancel.Cancel(); t.ThrowIfCancellationRequested(); return Task.FromResult(0); };
        Cancel(() => c.ParseAsync(Input, now, cancel.Token).GetAwaiter().GetResult(), "cancellation while sending");
        int before = calls;
        Cancel(() => c.ParseAsync(Input, now, cancel.Token).GetAwaiter().GetResult(), "cancellation before sending");
        Reject(() => c.ParseAsync(" ", now, CancellationToken.None).GetAwaiter().GetResult(), "empty prompt");
        Reject(() => c.ParseAsync(new string('x',8001), now, CancellationToken.None).GetAwaiter().GetResult(), "overlong prompt");
        Check(before == calls, "invalid requests not sent");
        VerifyTimes(c, file);
        Console.WriteLine("PASS " + checks + " offline checks");
    }
}
