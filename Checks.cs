using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using System.Windows.Forms;
namespace PromptStudio {
 public sealed partial class Studio {
    static string[] jobs;
    int index=-1;
    ResultInfo info;
#if BENCH
    string began;
    string copied;
    int first;
#endif
    bool failed;
    static bool SetupTest(string[] args){
#if BENCH
        if(args.Length>0 && args[0]=="--bench"){
            jobs=args.Skip(1).Where(x=>System.Text.RegularExpressions.Regex.IsMatch(x,@"^[013]-[1-9]$")).ToArray();
            return true;
        }
#endif
        jobs=new string[0];return args.Length==1 && args[0]=="--check-startup";
    }
    void TestError(string reason){
        if(failed||closed)return;
        failed=true;Environment.ExitCode=23;
#if BENCH
        Console.WriteLine("FAIL "+reason);
#endif
        BeginInvoke(new Action(()=>Close()));
    }
    async void TestReady(){
        try{
            if(index>=0)return;
            string ok=await core.ExecuteScriptAsync("Boolean(document.querySelector('#run').offsetWidth>120 && document.querySelector('#idea').offsetHeight>50 && document.querySelector('#account').classList.contains('online'))");
            if(ok!="true"){TestError("initial layout "+ok);return;}
#if BENCH
            Console.WriteLine("Native web ready ms "+warmMs);
            Directory.CreateDirectory("bench/runs");
            if(jobs.Length==0){
                await SaveFrame("home-final");
                var samples=Data.Json.Deserialize<Entry[]>(Data.Resource("samples.js").Substring("window.samples=".Length).TrimEnd('\n',';','\r'));
                history.Add(samples[0]);
                var journal=new Journal(testFile);journal.Load();
                if(journal.Items.Count!=1||journal.Items[0].result.prompt!=samples[0].result.prompt)throw new Exception("Encrypted history");
                Send(new{kind="history",items=journal.Items,open=true});
                await Task.Delay(140);
                await core.ExecuteScriptAsync("document.querySelector('.recent').click()");
                await Task.Delay(200);
                string s=await core.ExecuteScriptAsync("document.querySelector('#editing').value");
                if(Data.Json.Deserialize<string>(s)!=samples[0].result.prompt.Replace("\r\n","\n"))throw new Exception("Loaded draft differs");
                Console.WriteLine("PASS native history and restored draft");
                await core.ExecuteScriptAsync("document.querySelector('#settings').click();document.querySelectorAll('.pref button')[1].click();document.querySelector('#close').click();document.querySelector('[data-page=terms]').click()");
                await Task.Delay(300);
                await SaveFrame("night");
                await core.ExecuteScriptAsync("document.querySelector('#settings').click();document.querySelectorAll('.pref button')[0].click();document.querySelector('#close').click();document.querySelector('[data-page=options]').click()");
                await Task.Delay(300);
                await SaveFrame("directions");
                var q=await core.ExecuteScriptAsync("document.querySelector('.advice button').click();document.querySelector('#extra').value.length>0");
                if(q!="true")throw new Exception("suggestion");
                await core.ExecuteScriptAsync("document.querySelector('.advice button').click();document.querySelector('[data-page=draft]').click();document.querySelector('#focus').click()");
                await Task.Delay(250);
                await SaveFrame("focus");
                Console.WriteLine("PASS native themes, suggestions and reading view");
                await core.ExecuteScriptAsync("document.querySelector('#copy').click()");
                await Task.Delay(140);
                if(copied!=samples[0].result.prompt.Replace("\r\n","\n").Trim())throw new Exception("Copy payload mismatch");
                var testReader=new PromptReader();
                const string sentence="测试\"文字\"，转义符\\，\n下一行 😄";
                foreach(char ch in Data.Json.Serialize(new{prompt=sentence,terms=new[]{"不应混入正文"}}))
                    testReader.Feed(ch.ToString());
                if(!testReader.Ended||testReader.Body!=sentence)throw new Exception("Stream cutoff");
                Console.WriteLine("PASS copy payload intercepted before Windows clipboard and single-character stream");
            }else await SaveFrame("empty");
#endif
            NextTest();
        }catch(Exception e){TestError(e.ToString());}
    }
    void TestResult(ResultInfo result){info=result;}
    void NextTest(){
        index++;
        if(index>=jobs.Length){Close();return;}
#if BENCH
        var id=jobs[index];info=null;first=0;
        if(File.Exists("bench/runs/new-"+id+".json")) {NextTest();return;}
        var entry=Data.Json.Deserialize<Entry[]>(Data.Resource("cases.json"))[int.Parse(id.Split('-')[0])];
        began=DateTimeOffset.Now.ToString("o");
        Console.WriteLine("new "+id+" "+began);
        Send(new{kind="test",entry});
#endif
    }
#if BENCH
    async Task SaveFrame(string name) {
        using(var f=File.Create("bench/runs/"+name+".png"))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
#endif
    async void Metric(BridgeMessage m){
#if BENCH
        try{
            if(index<0||index>=jobs.Length)return;
            string id=jobs[index];
            if(m.name=="first"){
                first=m.ms;
                Console.WriteLine("readable ms "+m.ms);
                if(id=="0-1")await SaveFrame("stream");
                return;
            }
            if(m.name!="full"||info==null)return;
            info.times["first"]=first;info.times["full"]=m.ms;
            if(first<1||info.channel!="stream")throw new Exception("missing stream");
            string content=Data.Json.Deserialize<string>(await core.ExecuteScriptAsync("document.querySelector('#editing').value"));
            if(content!=info.result.prompt.Replace("\r\n","\n"))throw new Exception("body mismatch");
            var report=new{id,version="new",start=began,mode=history.Items[0].mode,model=info.model,times=info.times,usage=info.usage,result=info.result,warmMs};
            File.WriteAllText("bench/runs/new-"+id+".json",Data.Json.Serialize(report),new UTF8Encoding(false));
            Console.WriteLine("done "+id+" "+Data.Json.Serialize(info.times)+" "+Data.Json.Serialize(info.usage));
            await SaveFrame("result-"+id);
            if(id=="0-1"||id=="1-1"){
                foreach(string page in new[]{"terms","plan","options","draft"}){
                    await core.ExecuteScriptAsync("document.querySelector('[data-page="+page+"]').click()");
                    await Task.Delay(120);
                    if(page!="draft")await SaveFrame(page+"-"+id);
                }
            }
            await Task.Delay(140);
            NextTest();
        }catch(Exception e){TestError(e.ToString());}
#else
        await Task.CompletedTask;
#endif
    }
 }
}
