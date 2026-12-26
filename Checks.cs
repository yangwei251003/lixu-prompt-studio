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
    static bool visionCheck, switchCheck;
    string code;
    int first;
#endif
    bool failed;
    static bool SetupTest(string[] args){
#if BENCH
        if(args.Length==1 && (args[0]=="--vision-check" || args[0]=="--switch-check")){
            visionCheck=args[0]=="--vision-check";switchCheck=!visionCheck;jobs=new string[0];return true;
        }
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
            string ok=await core.ExecuteScriptAsync("Boolean(document.querySelector('#run').offsetWidth>120 && document.querySelector('#idea').offsetHeight>50 && document.querySelector('#model').options.length>0 && !document.querySelector('#effort').disabled)");
            if(ok!="true"){TestError("initial layout "+ok);return;}
#if BENCH
            Console.WriteLine("Native web ready ms "+warmMs+" workspace="+engine.WorkspaceReady);
            Directory.CreateDirectory("bench/runs");
            Console.WriteLine("Models "+offered.Length+" vision "+offered.Count(c=>c.vision));
            if(visionCheck||switchCheck){await CheckSelection();return;}
            if(jobs.Length==0){
                await SaveFrame("home-final");
                await CheckControls();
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
                await CheckReading(samples[1]);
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
        // Reproduce the original 2.0 benchmark only for the numbered test cases.
        entry.model="gpt-6.3-astra";entry.effort=new[]{"low","medium","high"}[entry.mode];
        began=DateTimeOffset.Now.ToString("o");
        Console.WriteLine("new "+id+" "+began);
        Send(new{kind="test",entry});
#endif
    }
#if BENCH
    async Task CheckReading(Entry sample){
        await core.ExecuteScriptAsync("document.querySelector('#focus').click()");
        Send(new{kind="history",items=new[]{sample},open=true});
        await Task.Delay(140);
        await core.ExecuteScriptAsync("document.querySelector('.recent').click()");
        await Task.Delay(200);
        await SaveFrame("reader-light");
        await core.ExecuteScriptAsync("document.querySelector('#settings').click();document.querySelectorAll('.pref button')[1].click();document.querySelector('#close').click()");
        await Task.Delay(180);
        await SaveFrame("reader-night");
        var check=await core.ExecuteScriptAsync(@"(()=>{
          const q=s=>document.querySelector(s),v=q('#view'),a=q('#article'),text=q('#editing').value;
          const first=text.split('\n')[0];
          if(a.querySelector('details')||a.innerText.split(first).length!==2)return 'duplicate';
          if(v.scrollHeight<=v.clientHeight||v.scrollWidth>v.clientWidth)return 'scroll';
          v.scrollTop=156;const y=v.scrollTop;
          q('[data-page=terms]').click();q('.comparison summary').click();
          const part=q('.excerpt'),before=part.textContent;
          q('.compareNav button:last-child').click();
          if(before===part.textContent||q('.comparison').scrollHeight>q('.comparison').clientHeight+1)return 'compare';
          q('[data-page=draft]').click();
          if(Math.abs(v.scrollTop-y)>2||a.innerText.split(first).length!==2)return 'position '+v.scrollTop;
          q('#edit').click();
          if(v.scrollHeight>v.clientHeight+1||q('#editing').clientHeight<90)return 'editor';
          q('#edit').click();q('#copy').click();return 'ok';
        })()");
        await Task.Delay(180);
        if(check!="\"ok\""||copied!=sample.result.prompt.Replace("\r\n","\n").Trim())throw new Exception("Reader test "+check);
        Console.WriteLine("PASS single draft, scroll restore, paragraph comparison, editor and exact copy");
        await core.ExecuteScriptAsync("document.querySelector('[data-page=terms]').click();document.querySelector('.comparison summary').click()");
        await Task.Delay(150);
        await SaveFrame("reader-compare");
        var prevSize=ClientSize;
        ClientSize=new System.Drawing.Size((int)(prevSize.Width*390/1280.0),prevSize.Height);
        await Task.Delay(300);
        var small=await core.ExecuteScriptAsync(@"(()=>{
           const q=s=>document.querySelector(s),v=q('#view');
           if(v.scrollWidth>v.clientWidth+1)return 'compare';
           q('[data-page=draft]').click();q('#result').scrollIntoView();
           if(v.scrollWidth>v.clientWidth+1||document.documentElement.scrollWidth>innerWidth+1)return 'draft';
           q('#edit').click();
           if(q('#editing').clientHeight<120||v.scrollHeight>v.clientHeight+1)return 'edit';
           q('#edit').click();v.scrollTop=0;
           return innerWidth;
        })()");
        Console.WriteLine("Narrow viewport "+small);
        if(!small.All(Char.IsDigit)||int.Parse(small)>420)throw new Exception("Narrow layout failed "+small);
        await Task.Delay(200);await SaveFrame("reader-small");
        ClientSize=prevSize;
        await Task.Delay(100);
        await core.ExecuteScriptAsync("document.querySelector('#settings').click();document.querySelectorAll('.pref button')[0].click();document.querySelector('#close').click()");
    }
    async Task CheckControls(){
        string test=await core.ExecuteScriptAsync(@"(()=>{
          const q=s=>document.querySelector(s), e=q('#effort'), opts=Array.from(q('#model').options);
          const expected=['low','medium','xhigh'];
          for(let i=0;i<3;i++){
            document.querySelectorAll('[data-mode]')[i].click();
            if(e.value!==expected[i])return 'default '+i+' '+e.value;
          }
          if(!opts.length || e.disabled)return 'selectors';
          const canvas=document.createElement('canvas');canvas.width=120;canvas.height=120;
          canvas.toBlob(blob=>{
            const dt=new DataTransfer();dt.items.add(new File([blob],'a.png',{type:'image/png'}));
            q('#idea').dispatchEvent(new ClipboardEvent('paste',{clipboardData:dt,bubbles:true,cancelable:true}));
          });
          return 'ok';
        })()");
        if(test!="\"ok\"")throw new Exception(test);
        await Task.Delay(350);
        await core.ExecuteScriptAsync(@"(()=>{
          const c=document.createElement('canvas');
          c.toBlob(blob=>{
            const dt=new DataTransfer();dt.items.add(new File([blob],'b.jpg',{type:'image/jpeg'}));
            document.dispatchEvent(new DragEvent('drop',{dataTransfer:dt,bubbles:true,cancelable:true}));
          },'image/jpeg');
        })()");
        await Task.Delay(350);
        var count=await core.ExecuteScriptAsync("document.querySelectorAll('.photo').length");
        if(count!="2")throw new Exception("paste/drop "+count);
        await core.ExecuteScriptAsync("document.querySelector('.thumb').click()");
        if(await core.ExecuteScriptAsync("!!document.querySelector('dialog[open] .zoom')")!="true")throw new Exception("preview");
        await core.ExecuteScriptAsync("document.querySelector('#close').click();document.querySelector('.remove').click();document.querySelector('.remove').click();document.querySelector('[data-mode=\"1\"]').click();");
        if(await core.ExecuteScriptAsync("document.querySelectorAll('.photo').length")!="0")throw new Exception("remove");
        Console.WriteLine("PASS mode defaults, synthetic clipboard/drop, preview and remove");
    }
    async Task CheckSelection(){
        index=0;
        code="Q"+new Random().Next(10000,99999);
        var mode=await core.ExecuteScriptAsync(@"(()=>{
            const q=s=>document.querySelector(s),m=q('#model'),e=q('#effort');
            m.selectedIndex=0;m.dispatchEvent(new Event('change'));
            q('[data-mode=""2""]').click();
            if(e.value!=='xhigh')return e.value;
            if(!"+(visionCheck?"true":"false")+@"){
                q('[data-mode=""1""]').click();
                m.selectedIndex=1;m.dispatchEvent(new Event('change'));e.value='low';e.dispatchEvent(new Event('change'));
                q('#idea').value='帮我写个介绍图书馆新书的公众号推文，面向大一新生，正文限 300 字。';
                return e.value;
            }
            q('#idea').value='请把参考图整理成一份能让设计师复现标牌的提示词。准确抄录图片上的编号，说明图形、颜色和左右位置，保留原图文字。';
            const canvas=document.createElement('canvas');canvas.width=1100;canvas.height=480;
            const g=canvas.getContext('2d');g.fillStyle='#faf4da';g.fillRect(0,0,1100,480);
            g.fillStyle='#156957';g.beginPath();g.arc(210,240,140,0,Math.PI*2);g.fill();
            g.fillStyle='#b8392c';g.font='bold 146px Arial';g.fillText('"+code+@"',430,292);
            canvas.toBlob(blob=>{const dt=new DataTransfer();dt.items.add(new File([blob],'card.png',{type:'image/png'}));q('#files').files=dt.files;q('#files').dispatchEvent(new Event('change'));});
            return e.value;
        })()");
        if(mode!=(visionCheck?"\"xhigh\"":"\"low\""))throw new Exception("effort "+mode);
        if(visionCheck){
            for(int i=0;i<50;i++){
                await Task.Delay(100);
                if(await core.ExecuteScriptAsync("!!document.querySelector('.photo img')")=="true")break;
            }
            if(await core.ExecuteScriptAsync("document.querySelectorAll('.photo img').length")!="1")throw new Exception("image attach");
        }
        await Task.Delay(150);
        await SaveFrame(visionCheck?"vision-input":"switch-input");
        Console.WriteLine("Request "+mode+" image-only code "+(visionCheck?code:"none"));
        await core.ExecuteScriptAsync("document.querySelector('#run').click()");
    }
    async Task SaveFrame(string name) {
        using(var f=File.Create("bench/runs/"+name+".png"))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
#endif
    async void Metric(BridgeMessage m){
#if BENCH
        try{
            if(visionCheck||switchCheck){
                if(m.name!="full"||info==null)return;
                var entry=history.Items[0];
                var body=info.result.prompt;
                Console.WriteLine("RESULT "+info.model+" "+entry.effort+" "+info.channel+" "+m.ms+"ms "+body);
                if(entry.imageCount!=(visionCheck?1:0)||entry.effort!=(visionCheck?"xhigh":"low")||!body.Any()||
                    (visionCheck?!body.Contains(code):entry.model!=offered[1].model))throw new Exception("Selection/image validation");
                await SaveFrame(visionCheck?"vision-result":"switch-result");
                Console.WriteLine("PASS live model and input check");Close();return;
            }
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
