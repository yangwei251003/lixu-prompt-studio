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
    static bool visionCheck, switchCheck,discussionCheck,planningCheck;
    string code;
    int first;
#endif
    bool failed;
    static bool SetupTest(string[] args){
#if BENCH
        if(args.Length==1 && args[0]=="--planning-check"){planningCheck=true;jobs=new string[0];return true;}
        if(args.Length==1 && args[0]=="--discussion-check"){discussionCheck=true;jobs=new string[0];return true;}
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
            if(planningCheck){index=0;await CheckPlanning();return;}
            if(discussionCheck){index=0;await CheckDiscussion();return;}
            if(visionCheck||switchCheck){await CheckSelection();return;}
            if(jobs.Length==0){
                await SaveFrame("home-final");
                await CheckControls();
                await CheckPlanningControls();
                var samples=Data.Json.Deserialize<Entry[]>(Data.Resource("samples.js").Substring("window.samples=".Length).TrimEnd('\n',';','\r'));
                // A migrated draft can contain old suggestions and a question already answered verbatim.
                var demo=samples[0].result;
                demo.assumptions=new[]{"旧版建议不应再次出现"};
                demo.questions=demo.questions.Concat(new[]{new Question{ask="需要点击查看大图吗？",
                    choices=new[]{"建议支持点击查看大图，配以简短的作品说明。","只展示缩略图"}}}).ToArray();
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
                string checks=await Ui(@"const original=q('#editing').value;
                    if(q('#badge').textContent!=='2'||q('#more').innerText.includes('旧版建议')||q('.route').ariaPressed!=='false')return 'repeat';
                    q('.route').click();q('[data-page=draft]').click();q('[data-page=options]').click();
                    if(q('#preview').disabled||q('.route').ariaPressed!=='true'||q('#editing').value!==original)return 'pick';
                    q('.skipTopic').click();
                    if(!q('#preview').disabled||q('#badge').textContent!=='1')return 'skip';
                    q('.talkLinks button:nth-child(2)').click();q('.recent').click();
                    if(q('#badge').textContent!=='2')return 'restore';
                    q('.custom').click();q('#customText').value='增加一条可复制的到场路线';q('#setAnswer').click();
                    if(q('#preview').disabled||!q('.pendingRow').innerText.includes('到场路线'))return 'free';
                    q('.pendingRow button:last-child').click();
                    if(!q('#preview').disabled||q('#extra').value||q('#editing').value!==original)return 'remove';
                    return 'ok';");
                if(checks!="\"ok\"")throw new Exception("Discussion controls "+checks);
                Console.WriteLine("PASS duplicate filtering, no preselection, skip/restore, custom answer, retract");
                var q=await core.ExecuteScriptAsync("document.querySelector('.route').click();!document.querySelector('#extra').value && !document.querySelector('#preview').disabled && document.querySelector('.route').ariaPressed==='true'");
                if(q!="true")throw new Exception("suggestion");
                await core.ExecuteScriptAsync("document.querySelector('.route').click();document.querySelector('[data-page=draft]').click();document.querySelector('#focus').click()");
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
        if(entry.mode==2)ConfirmBenchmark();
#endif
    }
#if BENCH
    async Task<string> Ui(string js){
        return await core.ExecuteScriptAsync("(()=>{const q=s=>document.querySelector(s);"+js+"})()");
    }
    async Task WaitFor(string condition){
        for(int i=0;i<1000;i++){
            await Task.Delay(250);
            if(i%80==8)Console.WriteLine("Progress "+await Ui("return [q('#stage').textContent,q('#seconds').textContent,q('#meta').textContent,q('#progress').hidden,q('#problem').innerText]"));
            if(await Ui("return Boolean("+condition+")")=="true")return;
            if(await Ui("return !q('#notice').hidden")=="true")throw new Exception(await Ui("return q('#problem').innerText"));
        }
        throw new Exception("Timeout "+condition);
    }
    bool simulateInterview;
    int simulatedRequests;
    BridgeMessage lastRequest;
    void SimulateInterview(BridgeMessage m){
        simulatedRequests++;
        lastRequest=m;
        if(m.operation=="finalize"){
            Send(new{kind="failed",id=m.id,text=""});return;
        }
        if(m.operation!="interview")throw new Exception("Expected interview");
        var sample=Data.Json.Deserialize<Entry[]>(Data.Resource("samples.js").Substring("window.samples=".Length).TrimEnd('\n',';','\r'))[1];
        var brief=new Draft{prompt="",title="",understanding="做一份设备利用率汇报。",
            points=new[]{"只依据原表，不联网。"},reply="优先确认老师最关注的变化。",questions=sample.result.questions};
        Send(new{kind="interview",id=m.id,entry=new Entry{idea=m.idea,extra=m.extra,mode=2,model=m.model,effort=m.effort,result=brief.Validate()}});
    }
    async Task CheckPlanningControls(){
        simulateInterview=true;
        try{
            var request=new Entry{idea="给学院老师汇报设备使用率。",mode=2,effort="xhigh"};
            Send(new{kind="test",entry=request});
            await WaitFor("!q('#composer').hidden&&!q('#reviewPlan').hidden&&q('#progress').hidden");
            if(simulatedRequests!=1||lastRequest.effort!="xhigh"||Data.ResponseSchema(new Entry{operation="interview"}).Contains("\"prompt\""))throw new Exception("Interview scope");
            await Ui("q('#chat').value='用原始表格。';q('#chat').dispatchEvent(new Event('input'));q('#discuss').click()");
            await WaitFor("q('.asked') && q('#progress').hidden");
            if(simulatedRequests!=2||!lastRequest.conversation.Contains("原始表格")||await Ui("return q('#chat').value")!="\"\"")throw new Exception("Interview follow-up");
            var check=await Ui(@"q('.route').click();q('#reviewPlan').click();const brief=q('#briefText');
                if(!brief||!q('.reviewChoice')||!q('#copy').disabled||q('#editing').value)return false;
                brief.value+='\n验收项 T-14';brief.dispatchEvent(new Event('input'));q('.reviewBar .outline').click();return true");
            await Task.Delay(150);
            if(check!="true"||simulatedRequests!=2)throw new Exception("Cancel confirmation "+check);
            check=await Ui(@"q('#reviewPlan').click();if(!q('#briefText').value.includes('T-14'))return false;
                 q('#confirmPlan').click();return true");
            if(check!="true")throw new Exception("Edit not preserved");
            await WaitFor("q('#progress').hidden&&!q('#composer').hidden");
            if(simulatedRequests!=3||!lastRequest.confirmed||lastRequest.planId!=lastRequest.id-1||lastRequest.operation!="finalize"||
               lastRequest.decisions.Length!=2||!lastRequest.decisions[0].Contains("T-14")||!String.IsNullOrEmpty(lastRequest.conversation)||history.Items.Count!=0)
                throw new Exception("Confirm gate "+Data.Json.Serialize(lastRequest));
            check=await Ui(@"if(!q('.pendingRow')||q('#editing').value)return false;
                q('#idea').value+='新版本';q('#idea').dispatchEvent(new Event('input'));q('#reviewPlan').click();
                return q('#reviewPlan').disabled&&!q('#modal').open");
            if(check!="true"||simulatedRequests!=3)throw new Exception("Stale review");
            await Ui("q('#fresh').click();q('#dialogBody .primary').click()");
            await Task.Delay(150);
            if(await Ui("return q('#idea').value===''&&q('#planSteps').hidden")!="true")throw new Exception("Plan reset");
            Console.WriteLine("PASS interview schema, follow-up, edit, explicit confirmation, failure recovery and input change");
        }finally{simulateInterview=false;}
    }
    async void ConfirmBenchmark(){
        try{
            await WaitFor("!q('#reviewPlan').hidden && !q('#composer').hidden && q('#progress').hidden");
            await Ui("q('#reviewPlan').click();q('#confirmPlan').click()");
        }catch(Exception ex){TestError(ex.ToString());}
    }
    async Task CheckPlanning(){
        var effort=await Ui(@"q('[data-mode=""2""]').click();
            q('#idea').value='想给学校摄影社做个有质感的招新网页，让新生扫码了解社团、看作品。其他细节我还没想好。';
            q('#idea').dispatchEvent(new Event('input'));q('#run').click();return q('#effort').value");
        if(effort!="\"xhigh\"" || await Ui("return q('#progress').hidden")=="true")throw new Exception("Interview did not start "+effort);
        await WaitFor("q('#progress').hidden&&!q('#composer').hidden&&!q('#reviewPlan').hidden");
        if(interview==null||history.Items.Count>0||info.result.prompt!=""||info.result.questions.Length==0||
           await Ui("return q('#editing').value===''&&q('#copy').disabled&&q('#export').disabled&&q('.tabs').hidden")!="true")throw new Exception("Premature draft");
        Console.WriteLine("PASS first interview "+info.model+" "+effort+" "+info.times["parsed"]+"ms "+info.result.understanding+" "+info.result.questions[0].ask);
        await Task.Delay(200);await SaveFrame("planning-first");
        await Ui(@"q('#chat').value='只做手机端的作品展示，不报名，也不收集个人资料。共 12 张照片，迎新现场网络很慢。怎样才能兼顾速度和观感？';
            q('#chat').dispatchEvent(new Event('input'));q('#discuss').click()");
        await WaitFor("q('#progress').hidden&&q('.answer')&&q('.asked')");
        Console.WriteLine("Follow-up "+info.times["parsed"]+"ms "+info.result.reply+" "+String.Join(" / ",info.result.points));
        if(info.result.prompt!=""||history.Items.Count!=0)throw new Exception("Draft during follow-up");
        await Task.Delay(180);await SaveFrame("planning-discussion");
        var review=await Ui(@"if(q('.route'))q('.route').click();
            q('#reviewPlan').click();q('#briefText').value+='\n验收编号 DX-24，需交付可运行网页和测试记录。';q('#briefText').dispatchEvent(new Event('input'));
            return q('#briefText').value");
        if(!review.Contains("DX-24"))throw new Exception("Review missing");
        Console.WriteLine("Review "+review);
        await Task.Delay(180);await SaveFrame("planning-review");
        await Ui("q('.reviewBar .outline').click()");
        await Task.Delay(250);
        if(history.Items.Count!=0||job!=null||await Ui("return !q('#editing').value&&!q('#modal').open")!="true")throw new Exception("Cancel review");
        if(await Ui("q('#reviewPlan').click();return q('#modal').open && q('#briefText').value.includes('DX-24')")!="true")throw new Exception("Edited review lost");
        await Ui("q('#confirmPlan').click()");
        await WaitFor("q('#progress').hidden&&q('#editing').value");
        var original=info.result.prompt;
        if(history.Items.Count!=1||!original.Contains("DX-24")||!original.Contains("12")||history.Items[0].effort!="xhigh")throw new Exception("Draft details "+original);
        Console.WriteLine("PASS confirmed XHigh draft "+info.times["parsed"]+"ms "+original);
        await Task.Delay(160);await SaveFrame("planning-final");
        await Ui(@"q('[data-page=options]').click();q('#chat').value='如果活动临时更换地点，如何让已经拿到海报的同学及时得知？先讨论，不改稿。';
            q('#chat').dispatchEvent(new Event('input'));q('#discuss').click()");
        await WaitFor("q('#progress').hidden&&q('#more>.asked')&&q('#more>.answer')");
        if(history.Items.Count!=1||original.Replace("\r\n","\n")!=Data.Json.Deserialize<string>(await Ui("return q('#editing').value")))throw new Exception("Discussion replaced draft");
        Console.WriteLine("PASS discussion after draft "+info.times["parsed"]+"ms "+info.result.reply);
        await Ui(@"q('.talkLinks button').click();q('#customText').value='加入验收用例 QA-25，活动地点更新后，原二维码需显示最新地址。';q('#setAnswer').click();q('#preview').click()");
        await WaitFor("q('#adopt')");
        if(history.Items.Count!=1||!info.result.prompt.Contains("QA-25")||!info.result.prompt.Contains("DX-24"))throw new Exception("Proposal invalid");
        await Task.Delay(200);await SaveFrame("planning-revision");
        await Ui("q('#adopt').click()");
        await WaitFor("!q('#modal').open&&q('#editing').value.includes('QA-25')");
        if(history.Items.Count!=2||history.Items[1].result.prompt!=original)throw new Exception("Revision history");
        Console.WriteLine("PASS revision after planning "+info.times["parsed"]+"ms, original preserved");
        Close();
    }
    async Task CheckDiscussion(){
        Console.WriteLine("Start discussion "+await Ui(@"q('#idea').value='为共用的 Windows 电脑设计一个清理工具，交付能运行的本地应用。需要快速、标准、深度三档，数据不上网，每个清理项由我确认，可恢复，每次生成操作报告。';
           q('#effort').value='medium';q('#idea').dispatchEvent(new Event('input'));q('#run').click();return [q('#effort').value,q('#stage').textContent,q('#progress').hidden];"));
        if(await Ui("return q('#progress').hidden")=="true"&&history.Items.Count==0)throw new Exception("Not submitted");
        await WaitFor("q('#progress').hidden && q('#editing').value");
        var orig=info.result.prompt;
        Console.WriteLine("Draft "+info.model+" "+info.times["parsed"]+"ms "+orig);
        Console.WriteLine("Questions "+Data.Json.Serialize(info.result.questions));
        await Ui(@"q('#edit').click();q('#editing').value+='\n界面主按钮文案为「开始检查」。';q('#editing').dispatchEvent(new Event('input'));q('#edit').click();
            q('[data-page=options]').click();");
        await Task.Delay(200);await SaveFrame("discovery");
        var original=await Ui("return q('#editing').value");
        await Ui(@"q('#chat').value='我担心一个人在电脑上做检查时，别人正用另一个账号工作，可能会打断他们。能结合这份稿讨论两种处理方式吗？只讨论，不改稿。';
           q('#chat').dispatchEvent(new Event('input'));q('#discuss').click();");
        await WaitFor("q('#progress').hidden&&q('.answer')");
        if(original!=await Ui("return q('#editing').value")||history.Items.Count!=1)throw new Exception("Discussion altered original");
        Console.WriteLine("Reply "+info.times["parsed"]+"ms "+info.result.reply+" "+Data.Json.Serialize(info.result.questions));
        await Task.Delay(200);await SaveFrame("followup");
        await Ui(@"q('#chat').value='接着上一个顾虑。如果对方锁屏去吃饭，但程序还在导出视频，该怎样判断能不能开始？给我两个具体选项，先不改原稿。';
           q('#chat').dispatchEvent(new Event('input'));q('#discuss').click();");
        await WaitFor("q('#progress').hidden&&q('#more .fold .asked')&&q('.route')");
        Console.WriteLine("Follow-up "+info.times["parsed"]+"ms "+info.result.reply+" "+Data.Json.Serialize(info.result.questions));
        if(original!=await Ui("return q('#editing').value")||history.Items.Count!=1)throw new Exception("Follow-up altered original");
        await Task.Delay(200);await SaveFrame("followup-two");
        await Ui("q('.route').click()");
        await Ui(@"q('.talkLinks button').click();q('#customText').value='新增验收用例 QA-17，模拟另一用户正在线工作，验证检查过程不会关闭对方的程序。';q('#setAnswer').click();q('#preview').click();");
        await WaitFor("q('#adopt')");
        if(original!=await Ui("return q('#editing').value")||history.Items.Count!=1||proposed==null||proposed.decisions.Length!=2)throw new Exception("Preview mutated original");
        Console.WriteLine("Preview "+info.times["parsed"]+"ms "+info.result.prompt);
        await Task.Delay(200);await SaveFrame("preview");
        if(await Ui("q('.review button').click();const full=!q('.review>.answer').hidden && q('.review>.answer').textContent.includes('QA-17');q('.review button').click();return full && !q('.diff').hidden")!="true")throw new Exception("Diff toggle");
        var held=proposed;
        await Ui("q('.reviewBar .outline').click()");
        await Task.Delay(180);
        if(original!=await Ui("return q('#editing').value")||history.Items.Count!=1)throw new Exception("Declined preview changed source");
        if(await Ui("q('#preview').click();return !!q('#adopt')")!="true"||proposed!=held)throw new Exception("Preview cache");
        await Ui("q('#adopt').click()");
        await WaitFor("!q('#modal').open");
        if(history.Items.Count!=2||history.Items[1].result.prompt!=orig||!info.result.prompt.Contains("QA-17")||
           !info.result.prompt.Contains("开始检查")||history.Items[0].decisions.Length!=2||
           await Ui("return q('#editing').value.includes('QA-17')")!="true")throw new Exception("Proposed change missing");
        Console.WriteLine("PASS discussion, preview, explicit adoption, retained manual edit and original history");
        Close();
    }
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
        await Ui("q('[data-page=options]').click();q('#result').scrollIntoView()");
        await Task.Delay(150);
        if(await Ui("return q('#view').scrollWidth<=q('#view').clientWidth+1&&document.documentElement.scrollWidth<=innerWidth+1&&q('#composer').scrollWidth<=q('#composer').clientWidth+1")!="true")
           throw new Exception("Narrow discussion layout");
        await SaveFrame("discussion-small");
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
        if(visionCheck)ConfirmBenchmark();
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
