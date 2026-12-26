using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using JsonMap=System.Collections.Generic.Dictionary<string,object>;
namespace PromptStudio {
    // Only a complete JSON string or an unambiguous prefix of 'prompt' is shown.
    sealed class PromptReader {
        readonly StringBuilder buffer=new StringBuilder(), text=new StringBuilder();
        static readonly Regex field=new Regex(@"(?:^|[,{])\s*""prompt""\s*:\s*""", RegexOptions.Compiled);
        int offset=-1;
        public bool Ended {get;private set;}
        public string Body { get {return text.ToString();} }
        public string Raw {get{return buffer.ToString();}}
        public int Length {get{return text.Length;}}
        public void Feed(string part) {
            buffer.Append(part);
            if(Ended)return;
            if(offset<0) {
                var m=field.Match(buffer.ToString());
                if(!m.Success)return;
                offset=m.Index+m.Length;
            }
            while(offset<buffer.Length) {
                char ch=buffer[offset];
                if(ch=='"') {Ended=true;return;}
                if(ch=='\\'){
                    if(offset+1>=buffer.Length)return;
                    char esc=buffer[offset+1];
                    if(esc=='u'){
                        if(offset+6>buffer.Length)return;
                        ch=(char)int.Parse(buffer.ToString(offset+2,4),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
                        offset+=6;
                    }else{
                        int ix="\"\\/bfnrt".IndexOf(esc);
                        if(ix<0)throw new FormatException();
                        ch="\"\\/\b\f\n\r\t"[ix];offset+=2;
                    }
                }else offset++;
                text.Append(ch);
            }
        }
    }
    public class ResultInfo {
        public Draft result;
        public Codex.Usage usage;
        public string model, channel;
        public Dictionary<string,long> times=new Dictionary<string,long>();
    }
    public sealed class StreamEngine:IDisposable {
        public sealed class Choice {
            public string model, label, standard;
            public string[] efforts;
            public bool vision, preferred;
        }
        public Choice[] Choices {get;private set;}
        string preparedModel;
        static IEnumerable<object> Sequence(object value) {
            var seq=value as System.Collections.IEnumerable;
            return seq==null?Enumerable.Empty<object>():seq.Cast<object>();
        }
        void ListModels(){
            var list=new List<Choice>();
            string cursor=null;
            do{
                var page=Call("model/list",new{cursor,limit=100,includeHidden=false});
                foreach(var r in Sequence(At(page,"data"))){
                    string model=S(r,"model");
                    var efforts=Sequence(At(r,"supportedReasoningEfforts")).Select(x=>S(x,"reasoningEffort"))
                        .Where(x=>Regex.IsMatch(x,@"^[a-zA-Z0-9_-]+$")).Distinct().ToArray();
                    if(!Regex.IsMatch(model,@"^[a-zA-Z0-9][a-zA-Z0-9._-]*$")||efforts.Length==0||list.Any(c=>c.model==model))continue;
                    list.Add(new Choice{model=model,label=S(r,"displayName"),standard=S(r,"defaultReasoningEffort"),
                        efforts=efforts,preferred=Object.Equals(At(r,"isDefault"),true),
                        vision=Sequence(At(r,"inputModalities")).Contains("image")});
                }
                cursor=S(page,"nextCursor");
            }while(cursor.Length!=0 && list.Count<500);
            if(list.Count==0)throw new FriendlyError("未找到可选模型，请重新检测 Codex。");
            Choices=list.ToArray();
        }
        Process child;
        string thread,exe;
        int rpcId;
        readonly object sync=new object();
        readonly SemaphoreSlim single=new SemaphoreSlim(1,1);
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        static readonly string Work=Path.Combine(Codex.Home,"studio2");
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false);
        static readonly string[] Limits={"features.shell_tool=false","features.unified_exec=false","features.apps=false","features.plugins=false",
          "features.hooks=false","features.multi_agent=false","features.computer_use=false","features.browser_use=false","features.image_generation=false",
          "features.view_image=false","features.shell_snapshot=false","features.memories=false","skills.include_instructions=false","skills.max_context_tokens=1",
          "project_doc_max_bytes=0","web_search=disabled","notify=[]","sandbox_mode=read-only","approval_policy=never","model_provider=openai"};
        static JsonMap Map(object o){return o as JsonMap ?? new JsonMap();}
        static object At(object v,params string[] keys) {
            foreach(var key in keys){object value;if(!Map(v).TryGetValue(key,out value))return null;v=value;}
            return v;
        }
        static string S(object v,params string[] keys){return Convert.ToString(At(v,keys),CultureInfo.InvariantCulture)??"";}
        static int Count(object v,string key){return Convert.ToInt32(At(v,key)??0);}
        public static string SessionFlags(){
            // Extract section names only. No changes to the user's persistent configuration.
            var home=Environment.GetEnvironmentVariable("CODEX_HOME");
            if(String.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
            string path=Path.Combine(home,"config.toml");
            var flags=new List<string>(Limits);
            if(File.Exists(path)){
                var seen=new HashSet<string>();
                foreach(string l in File.ReadLines(path)){
                    Match m=Regex.Match(l,@"^\s*\[\s*mcp_servers\s*\.\s*['""]?([a-zA-Z_0-9-]+)['""]?\s*[\].]");
                    if(m.Success && seen.Add(m.Groups[1].Value))flags.Add("mcp_servers."+m.Groups[1].Value+".enabled=false");
                }
            }
            return "app-server --stdio -c "+String.Join(" -c ",flags);
        }
        void Launch(CancellationToken token) {
            exe=Codex.CheckLogin(token);
            Directory.CreateDirectory(Work);
            var si=new ProcessStartInfo(exe,SessionFlags()){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Work,
                RedirectStandardInput=true,RedirectStandardError=true,RedirectStandardOutput=true,StandardOutputEncoding=Utf8,StandardErrorEncoding=Utf8};
            foreach(string k in si.EnvironmentVariables.Keys.Cast<string>().ToArray()) {
                string n=k.ToUpperInvariant();
                if(n.StartsWith("OPENAI_")||n.StartsWith("CHATGPT_")||(n.StartsWith("CODEX_") && n!="CODEX_HOME"))si.EnvironmentVariables.Remove(k);
            }
            lock(sync) {
                token.ThrowIfCancellationRequested();
                child=Process.Start(si);
                child.ErrorDataReceived+=(s,e)=>{};child.BeginErrorReadLine();
            }
            Call("initialize",new{clientInfo=new{name="lixu_studio",title="Lixu",version="2.3.0"},capabilities=new{experimentalApi=true}});
            Write(new{method="initialized",@params=new{}});
            var config=Call("config/read",new{includeLayers=false});
            foreach(var kv in Map(At(config,"config","mcp_servers")))
                if(!Object.Equals(At(kv.Value,"enabled"),false))throw new InvalidOperationException("MCP must be disabled for this session.");
            if(Object.Equals(At(config,"config","features","plugins"),true))throw new InvalidOperationException("Plugins still enabled.");
            Verify();ListModels();
        }
        void Verify() {
            // Check the login method only. Full account lookup can require an additional workspace discovery request.
            string method;
            try{
                var status=Call("getAuthStatus",new{includeToken=false,refreshToken=false});
                method=S(status,"authMethod");
            }catch(FriendlyError){
                method=S(Call("account/read",new{refreshToken=false}),"account","type");
            }
            if(method!="chatgpt")throw new FriendlyError("请先在 Codex 中使用 ChatGPT 登录。未使用 API 密钥。");
        }
        void Write(object o){
            byte[] data=Utf8.GetBytes(Data.Json.Serialize(o)+"\n");
            var dst=child.StandardInput.BaseStream;dst.Write(data,0,data.Length);dst.Flush();
        }
        JsonMap Read(){
            while(true) {
                var l=child.StandardOutput.ReadLine();
                if(l==null)throw new EndOfStreamException();
                var ev=Data.Json.Deserialize<JsonMap>(l);
                if(ev==null)continue;
                if(ev.ContainsKey("method") && ev.ContainsKey("id")){
                    Write(new{id=ev["id"],error=new{code=-32601,message="Unavailable in text editor"}});
                    continue;
                }
                return ev;
            }
        }
        JsonMap Call(string method,object args,Action<JsonMap> onEvent=null){
            int id=++rpcId;
            Write(new{method,id,@params=args});
            while(true){
                var ev=Read();
                if(At(ev,"id")!=null && S(ev,"id")==id.ToString(CultureInfo.InvariantCulture)){
                    if(ev.ContainsKey("error"))throw Explain(S(ev,"error","message"));
                    return Map(At(ev,"result"));
                }
                if(onEvent!=null)onEvent(ev);
            }
        }
        static FriendlyError Explain(string msg) {
            string m=msg.ToLowerInvariant();
            if(m.Contains("workspace routing discovery"))return new FriendlyError("Codex 暂时无法连接工作区。请检查网络，稍后重新检测连接。");
            if(m.Contains("rate limit")||m.Contains("usage limit")||m.Contains("quota")||m.Contains("429")||m.Contains("usage_limit"))
                return new FriendlyError("Codex 当前用量或频率受限。请在 Codex 里查看用量，稍后重试。");
            if(m.Contains("401")||m.Contains("unauthorized")||m.Contains("token expired"))return new FriendlyError("ChatGPT 登录已过期。登录 Codex 后重新检测。");
            if(m.Contains("unsupported")||m.Contains("model is not"))return new FriendlyError("本机 Codex 不支持当前模型或参数。请核对客户端版本和账号。");
            return new FriendlyError("未收到 Codex 的完整回复，原文与上一稿已保留。请检查网络再试。");
        }
        void Prepare(CancellationToken ct,Entry entry=null){
            if(child==null || child.HasExited){Stop();Launch(ct);}
            var choice=entry==null?(Choices.FirstOrDefault(x=>x.preferred)??Choices[0]):Choices.FirstOrDefault(x=>x.model==entry.model);
            if(choice==null || (entry!=null && !choice.efforts.Contains(entry.effort)))
                throw new FriendlyError("所选模型或推理强度已不可用，请重新检测并选择。");
            if(entry!=null && entry.imageCount>0 && !choice.vision)throw new FriendlyError("当前模型不支持图片，请换用可读图的模型。");
            string model=choice.model;
            if(thread!=null && preparedModel==model)return;
            if(thread!=null){
                Write(new{id=++rpcId,method="thread/unsubscribe",@params=new{threadId=thread}});
                thread=null;
            }
            ct.ThrowIfCancellationRequested();
            var t=Call("thread/start",new{model,modelProvider="openai",serviceTier="default",cwd=Work,
                ephemeral=true,sandbox="read-only",approvalPolicy="never",environments=new object[0],
                baseInstructions=Data.Resource("editor.txt")});
            if(S(t,"model")!=model || S(t,"modelProvider")!="openai" || S(t,"sandbox","type")!="readOnly")
                throw new FriendlyError("Codex 未确认所选模型或只读设置，已停止提交。");
            preparedModel=model;
            thread=S(t,"thread","id");
            if(thread.Length==0)throw new InvalidOperationException("Could not prepare thread.");
        }
        public bool WorkspaceReady {get;private set;}
        public Task Warm(){
            return Task.Run(delegate{
                single.Wait(lifetime.Token);
                try{
                    using(var wait=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                        wait.CancelAfter(45000);
                        using(wait.Token.Register(Stop)){
                            try{
                                if(child!=null && !child.HasExited)ListModels();
                                Prepare(wait.Token);Verify();
                                WorkspaceReady=false;
                                try{
                                    var acct=Call("account/read",new{refreshToken=false});
                                    WorkspaceReady=S(acct,"account","type")=="chatgpt";
                                }catch(FriendlyError){ /* Login and model selection still work during workspace outages. */ }
                                wait.Token.ThrowIfCancellationRequested();
                            }
                            catch{Stop();throw;}
                        }
                    }
                }finally{single.Release();}
            });
        }
        public Task<ResultInfo> Generate(Entry entry,string previous,string[] images,Action<string,string> emit,CancellationToken cancel) {
            var watch=Stopwatch.StartNew();
            return Task.Run(delegate{
                var info=new ResultInfo{model=entry.model,channel="stream"};
                Action<string> mark=key=>{if(!info.times.ContainsKey(key))info.times.Add(key,watch.ElapsedMilliseconds);};
                string input=Data.Request(entry,previous);
                using(var life=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token,cancel)){
                    life.CancelAfter(TimeSpan.FromMinutes(4));
                    single.Wait(life.Token);
                    try{
                        using(life.Token.Register(Stop)){
                            try{
                                emit("stage","正在连接本机 Codex");
                                Prepare(life.Token,entry);Verify();mark("ready");
                            }catch(Exception ex){
                                Stop();life.Token.ThrowIfCancellationRequested();
                                if(ex is FriendlyError)throw;
                                // Only before turn/start. Never resubmit an ambiguous or interrupted generation.
                                if(images.Length>0)throw new FriendlyError("图片需要流式连接。请重新检测后重试，本轮未提交。");
                                var classic=new Codex();
                                emit("stage","已切换至兼容模式，完成后显示全文");
                                info.channel="compatibility";
                                info.result=classic.Optimize(entry,previous,life.Token);info.usage=classic.LastUsage;
                                mark("parsed");return info;
                            }
                            var schema=Data.Json.DeserializeObject(Data.Resource("response.schema.json"));
                            string tid=thread, active=null, message=null;
                            bool complete=false;
                            var reader=new PromptReader();
                            int sent=0;
                            long lastFrame=-100;
                            emit("stage","正在整理需求，等待正文");
                            Action<JsonMap> notice=ev=>{
                                var prm=At(ev,"params");
                                if(S(prm,"threadId")!=tid)return;
                                var method=S(ev,"method");
                                if(method=="thread/tokenUsage/updated"){
                                    object u=At(prm,"tokenUsage","last");
                                    info.usage=new Codex.Usage{input_tokens=Count(u,"inputTokens"),cached_input_tokens=Count(u,"cachedInputTokens"),output_tokens=Count(u,"outputTokens")};
                                } else if(method=="turn/started"){mark("turn");}
                                else if(method=="item/agentMessage/delta") {
                                    string id=S(prm,"itemId"); if(id!=active){active=id;reader=new PromptReader();sent=0;}
                                    mark("delta");reader.Feed(S(prm,"delta"));
                                    if(reader.Length>sent && (watch.ElapsedMilliseconds-lastFrame>=48 || reader.Ended)){
                                        var body=reader.Body;
                                        if(Char.IsHighSurrogate(body[body.Length-1]))return;
                                        if(body.Count(c=>!Char.IsWhiteSpace(c))>=24)mark("firstText");
                                        emit("text",body);lastFrame=watch.ElapsedMilliseconds;sent=reader.Length;
                                    }
                                    if(reader.Ended && reader.Length>0 && !info.times.ContainsKey("body")){
                                        mark("body");emit("stage","正文已到，正在整理术语和计划");
                                    }
                                }else if(method=="item/completed" && S(prm,"item","type")=="agentMessage" && S(prm,"item","phase")!="commentary"){
                                    message=S(prm,"item","text");mark("message");
                                }else if(method=="turn/completed"){
                                    mark("turnEnd");
                                    if(S(prm,"turn","status")!="completed")throw Explain(S(prm,"turn","error","message"));
                                    complete=true;
                                }else if(method=="error" && !Object.Equals(At(prm,"willRetry"),true)){
                                    throw Explain(S(prm,"error","message"));
                                }else if(method=="error"){emit("stage","Codex 正在恢复连接");}
                            };
                            mark("dispatch");life.Token.ThrowIfCancellationRequested();
                            var parts=new List<object>{new{type="text",text=input,text_elements=new object[0]}};
                            foreach(string image in images)parts.Add(new{type="image",url=image});
                            Call("turn/start",new{threadId=tid,model=entry.model,effort=entry.effort,
                                input=parts.ToArray(),outputSchema=schema},notice);
                            while(!complete)notice(Read());
                            life.Token.ThrowIfCancellationRequested();
                            if(String.IsNullOrEmpty(message))throw new FormatException("missing complete message");
                            info.result=Data.Json.Deserialize<Draft>(message).Validate();
                            mark("parsed");
                            thread=null;
                            try{Write(new{id=++rpcId,method="thread/unsubscribe",@params=new{threadId=tid}});}catch{Stop();}
                            return info;
                        }
                    }catch(Exception ex){
                        Stop();cancel.ThrowIfCancellationRequested();
                        if(life.IsCancellationRequested)throw new FriendlyError("等待 Codex 超时，原文仍在。可以再次尝试。");
                        if(ex is FriendlyError)throw;
                        if(ex is FormatException)throw new FriendlyError("回复格式不完整。请重试，已有结果不会被替换。");
                        throw new FriendlyError("Codex 连接中断，请重新检测登录后重试。");
                    }finally{single.Release();}
                }
            });
        }
        void Stop(){
            lock(sync){
                Process p=child;child=null;thread=null;
                if(p==null)return;
                try{if(!p.HasExited)p.Kill();}catch(Exception){}
                p.Dispose();
            }
        }
        public void Dispose(){lifetime.Cancel();Stop();}
    }
}
