using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Reflection;
using System.Runtime.InteropServices;
[assembly: AssemblyTitle("理序 · 提示词优化器")]
[assembly: AssemblyProduct("理序 Prompt Studio")]
[assembly: AssemblyVersion("2.0.0.0")]
namespace PromptStudio {
    public sealed class BridgeMessage {
        public string kind="",idea="",extra="",previous="",title="",text="",format="",name="";
        public int id,mode,ms;
        public bool dirty;
    }
    public partial class Studio:Form {
        const string Origin="https://lixu.invalid/";
        readonly WebView2 web=new WebView2{Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(238,242,237)};
        readonly StreamEngine engine=new StreamEngine();
        readonly Journal history;
        readonly bool testing;
        readonly string testFile;
        readonly Stopwatch started=Stopwatch.StartNew();
        bool closed,blockHistory,dirty,booted,busyCheck;
        CancellationTokenSource job;
        CoreWebView2 core;
        long warmMs;
        public Studio(bool test) {
            testing=test;
            BackColor=Color.FromArgb(238,242,237);
            Text="理序 · 提示词优化器";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var area=Screen.PrimaryScreen.WorkingArea;
            float scale;using(var g=CreateGraphics())scale=g.DpiX/96f;
            AutoScaleMode=AutoScaleMode.None;
            StartPosition=FormStartPosition.CenterScreen;
            MinimumSize=new Size((int)(380*scale),(int)(520*scale));
            ClientSize=new Size(Math.Min(area.Width-50,(int)(1320*scale)),Math.Min(area.Height-74,(int)(850*scale)));
            if(test){
                ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
                Location=new Point(-31000,-30000);ClientSize=new Size((int)(1280*scale),(int)(800*scale));
            }
            Directory.CreateDirectory(Codex.Home);
            testFile=Path.Combine(Codex.Home,"test-"+Guid.NewGuid().ToString("N")+".bin");
            string path=test?testFile:Path.Combine(Codex.Home,"recent-v2.bin");
            history=new Journal(path);
            try {
                if(!test){
                    string marker=Path.Combine(Codex.Home,"v2-initialized");
                    string old=Path.Combine(Codex.Home,"recent.bin");
                    if(!File.Exists(marker)){
                        if(!File.Exists(path)&&File.Exists(old))File.Copy(old,path,false);
                        File.WriteAllText(marker,"v2");
                    }
                }
                history.Load();
            } catch {blockHistory=true;}
            Controls.Add(web);
            Shown+=async delegate{await Boot();};
            FormClosing+=OnClose;
            FormClosed+=delegate{closed=true;if(job!=null)job.Cancel();engine.Dispose();if(testing&&File.Exists(testFile))File.Delete(testFile);};
        }
        protected override bool ShowWithoutActivation { get {return testing;} }
        void OnClose(object sender,FormClosingEventArgs e){
            if(testing || e.CloseReason==CloseReason.WindowsShutDown)return;
            string msg=job!=null?"仍在生成，要停止本轮并关闭吗？":dirty?"当前有未保存的输入或修改，确定关闭吗？":null;
            if(msg!=null&&MessageBox.Show(this,msg,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)e.Cancel=true;
        }
        void Send(object obj){
            if(closed||IsDisposed||core==null||!booted)return;
            if(InvokeRequired){BeginInvoke(new Action(()=>Send(obj)));return;}
            if(core.Source!=Origin)return;
            core.PostWebMessageAsJson(Data.Json.Serialize(obj));
        }
        void Toast(string text){Send(new{kind="toast",text});}
        async Task Boot(){
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Codex.Home,testing?"test-browser":"browser"));
                await web.EnsureCoreWebView2Async(env);core=web.CoreWebView2;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDefaultScriptDialogsEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.IsZoomControlEnabled=true;
                core.Settings.IsWebMessageEnabled=true;
                core.NavigationStarting+=(s,e)=>{if(e.Uri!=Origin||booted)e.Cancel=true;};
                core.NewWindowRequested+=(s,e)=>{e.Handled=true;};
                core.FrameNavigationStarting+=(s,e)=>{e.Cancel=true;};
                core.PermissionRequested+=(s,e)=>{e.State=CoreWebView2PermissionState.Deny;};
                core.DownloadStarting+=(s,e)=>{e.Cancel=true;};
                core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
                core.WebResourceRequested+=(s,e)=>{
                    string path=e.Request.Uri.StartsWith(Origin,StringComparison.Ordinal)?e.Request.Uri.Substring(Origin.Length):"invalid";
                    if(path=="")path="index.html";
                    string type=null;
                    if(path=="index.html")type="text/html";else if(path=="app.js"||path=="samples.js")type="text/javascript";
                    else if(path=="style.css")type="text/css";else if(path=="mark.svg"||path=="crane.svg")type="image/svg+xml";
                    if(type==null){e.Response=env.CreateWebResourceResponse(null,403,"Blocked","");return;}
                    var bytes=Encoding.UTF8.GetBytes(Data.Resource(path));
                    e.Response=env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK",
                      "Content-Type: "+type+"; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n");
                };
                core.WebMessageReceived+=Message;
                core.Navigate(Origin);
            }catch(Exception e){
                if(testing){TestError(e.ToString());return;}
                MessageBox.Show("无法打开界面，请确认 Microsoft Edge WebView2 运行时可用。\n"+e.GetBaseException().Message,Text);
                Close();
            }
        }
        void Message(object sender,CoreWebView2WebMessageReceivedEventArgs ev){
            if(ev.Source!=Origin||core.Source!=Origin)return;
            try{
                var m=Data.Json.Deserialize<BridgeMessage>(ev.WebMessageAsJson);
                if(m==null)return;
                switch(m.kind){
                    case "ready":
                        if(booted)return;
                        booted=true;Check();
                        if(blockHistory)Toast("未能读取本机历史。已停止自动保存，避免覆盖已有文件。");
                        break;
                    case "check":if(job==null)Check();break;
                    case "dirty":dirty=m.dirty;break;
                    case "generate":if(job==null)Generate(m);break;
                    case "stop":if(job!=null)job.Cancel();break;
                    case "history":Send(new{kind="history",items=history.Items,open=true});break;
                    case "clear":history.Items.Clear();history.Save();blockHistory=false;Toast("已清空本版本的历史记录。");break;
                    case "paste":
                        if(Clipboard.ContainsText())Send(new{kind="paste",text=Clipboard.GetText()});
                        else Toast("剪贴板中没有文本。");break;
                    case "copy":
#if BENCH
                        if(testing){copied=m.text;break;}
#endif
                        if(!String.IsNullOrWhiteSpace(m.text)){Clipboard.SetText(m.text);Toast("已复制优化稿正文。");}break;
                    case "export":Export(m);break;
                    case "timing":if(testing)Metric(m);break;
                }
            }catch(ExternalException){Toast("系统剪贴板正忙，请稍后重试。");}
            catch(Exception e){if(testing)TestError(e.ToString());else Toast("操作未完成，当前内容仍保留在窗口中。");}
        }
        async void Check(){
            if(busyCheck)return;
            busyCheck=true;
            try{
                await engine.Warm();
                warmMs=started.ElapsedMilliseconds;
                Send(new{kind="account",ok=true,label="Codex 已连接",tip="正在使用本机 ChatGPT 登录。点击重新检测。"});
                if(testing)TestReady();
            }catch(Exception e){
                if(testing){TestError(e.ToString());return;}
                bool login=e is FriendlyError;
                Send(new{kind="account",ok=false,label=login?"检测登录":"兼容模式",error=login?e.Message:"流式连接暂不可用。可再次检测，提交时若仍不可用将尝试兼容模式。"});
            }finally{busyCheck=false;}
        }
        async void Generate(BridgeMessage m){
            int id=m.id;
            var entry=new Entry{idea=m.idea??"",extra=m.extra??"",mode=m.mode};
            if(m.mode<0||m.mode>2||String.IsNullOrWhiteSpace(entry.idea)||entry.idea.Length+entry.extra.Length+(m.previous??"").Length>60000){
                Send(new{kind="failed",id,text="请检查输入和长度。"});return;
            }
            var cts=new CancellationTokenSource();job=cts;
            try{
                var info=await engine.Generate(entry,m.previous,(kind,text)=>Send(new{kind,text,id}),cts.Token);
                cts.Token.ThrowIfCancellationRequested();
                entry.result=info.result;
                if(!blockHistory)try{history.Add(entry);}catch{blockHistory=true;}
                string tip=info.model+(info.channel=="stream"?" · 流式生成":" · 兼容模式");
                if(info.usage!=null)tip+=" · 输入 "+info.usage.input_tokens.ToString("N0")+"，输出 "+info.usage.output_tokens.ToString("N0")+" tokens";
                if(testing)TestResult(info);
                Send(new{kind="done",id,entry,info=tip,warning=blockHistory?"生成完成，历史保存失败。请先复制或导出正文。":""});
            }catch(OperationCanceledException){Send(new{kind="failed",id,text=""});}
            catch(Exception e){
                if(testing)TestError(e.ToString());
                else Send(new{kind="failed",id,text=e is FriendlyError?e.Message:"生成未完成。原文仍在，请检查本机 Codex 后重试。"});
            }finally{job=null;cts.Dispose();}
        }
        void Export(BridgeMessage m) {
            var ext=m.format=="md"?"md":"txt";
            string title=new string((m.title??"").Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).Take(45).ToArray()).Trim();
            using(var save=new SaveFileDialog {FileName="提示词 - "+title+"."+ext,Filter=ext=="md"?"Markdown|*.md":"纯文本|*.txt",DefaultExt=ext,OverwritePrompt=true}){
                if(save.ShowDialog(this)==DialogResult.OK){File.WriteAllText(save.FileName,m.text,new UTF8Encoding(true));Send(new{kind="saved",text="已导出到 "+Path.GetFileName(save.FileName)});}
            }
        }
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [STAThread] public static int Main(string[] args){
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool test=SetupTest(args);
            bool own;
            using(var mutex=new Mutex(true,"Local\\Lixu.PromptStudio.V2"+(test?".Tests":""),out own)){
                if(!own){
                    var me=Process.GetCurrentProcess();
                    foreach(var p in Process.GetProcessesByName(me.ProcessName)){
                        if(p.Id==me.Id||p.SessionId!=me.SessionId||p.MainWindowTitle!="理序 · 提示词优化器")continue;
                        if(IsIconic(p.MainWindowHandle))ShowWindowAsync(p.MainWindowHandle,9);
                        SetForegroundWindow(p.MainWindowHandle);break;
                    }
                    return 0;
                }
                try{Application.Run(new Studio(test));}finally{mutex.ReleaseMutex();}
            }
            return Environment.ExitCode;
        }
    }
}
