using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace PromptStudio
{
    public sealed class FriendlyError : Exception { public FriendlyError(string reason) : base(reason) {} }

    // Direct child process. No cmd.exe, user text on command line, or copied credentials.
    public class Codex
    {
        public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PromptStudio");
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        const string PackageKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        public static string Find()
        {
            try {
                using (var packages = Registry.CurrentUser.OpenSubKey(PackageKey)) {
                    if (packages != null) foreach (string id in packages.GetSubKeyNames()
                        .Where(x => x.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) &&
                                    x.EndsWith("__2p2nqsd0c76g0",StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(x=>x, StringComparer.OrdinalIgnoreCase)) {
                        using(var key = packages.OpenSubKey(id)) {
                            string root = key == null ? null : key.GetValue("PackageRootFolder") as string;
                            if (root==null || !Path.IsPathRooted(root)) continue;
                            string exe = Path.Combine(root,"app","resources","codex.exe");
                            if(File.Exists(exe)) return exe;
                        }
                    }
                }
            } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {} catch(IOException) {}
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var paths = new[] {
                Environment.GetEnvironmentVariable("CODEX_APP_RUNTIME_CLI_PATH"),
                Path.Combine(local,"Microsoft","WindowsApps","codex.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin","codex.exe")
            };
            foreach(var exe in paths) if(!String.IsNullOrEmpty(exe) && Path.IsPathRooted(exe) &&
                String.Equals(Path.GetFileName(exe),"codex.exe",StringComparison.OrdinalIgnoreCase) && File.Exists(exe)) return exe;
            throw new FriendlyError("未找到 Codex。请先安装或更新官方 Codex 桌面应用，再点右上角重新检测。");
        }

        public class RunResult { public int code; public string output, error; }
        static RunResult Run(string exe,string args,string dir,string input,int seconds,CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            var info = new ProcessStartInfo(exe,args) {
                WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
                RedirectStandardError=true, RedirectStandardInput=true, StandardOutputEncoding=Utf8, StandardErrorEncoding=Utf8
            };
            foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().ToArray())
            {
                string name=key.ToUpperInvariant();
                if(name.StartsWith("OPENAI_") || name.StartsWith("CHATGPT_") || (name.StartsWith("CODEX_") && name!="CODEX_HOME"))
                    info.EnvironmentVariables.Remove(key);
            }
            using(var p=new Process{StartInfo=info}) {
                try { p.Start(); }
                catch(System.ComponentModel.Win32Exception) { throw new FriendlyError("无法启动本机 Codex。请检查官方应用是否已更新或可用。"); }
                using(var limit=new CancellationTokenSource(TimeSpan.FromSeconds(seconds)))
                using(var combined=CancellationTokenSource.CreateLinkedTokenSource(cancel,limit.Token))
                using(combined.Token.Register(delegate{ try { if(!p.HasExited) p.Kill(); } catch(InvalidOperationException) {} catch(System.ComponentModel.Win32Exception) {} })) {
                    Task<string> stdout=p.StandardOutput.ReadToEndAsync(), stderr=p.StandardError.ReadToEndAsync();
                    try {
                        using(var pipe=p.StandardInput.BaseStream) {
                            if(input!=null) {
                                byte[] data=Utf8.GetBytes(input);
                                pipe.Write(data,0,data.Length);
                            }
                        }
                    } catch(IOException) {}
                    p.WaitForExit();
                    cancel.ThrowIfCancellationRequested();
                    if(limit.IsCancellationRequested) throw new FriendlyError("Codex 响应超时，输入已保留。请检查网络和登录状态后重试。");
                    if(!Task.WaitAll(new Task[]{stdout,stderr},5000))
                        throw new FriendlyError("未能读完 Codex 输出，输入已保留。");
                    return new RunResult {code=p.ExitCode,output=stdout.Result,error=stderr.Result};
                }
            }
        }
        public static bool IsChatGPT(RunResult r)
        {
            var lines = (r.output+"\n"+r.error).Split('\n').Select(x=>x.Trim()).ToArray();
            return r.code==0 && lines.Any(x=>x.Equals("Logged in using ChatGPT",StringComparison.OrdinalIgnoreCase)) &&
                !lines.Any(x=>x.IndexOf("using an API key",StringComparison.OrdinalIgnoreCase)>=0);
        }
        public static string CheckLogin(CancellationToken cancel)
        {
            string exe=Find();
            Directory.CreateDirectory(Home);
            var r=Run(exe,"login status",Home,null,18,cancel);
            if(!IsChatGPT(r)) throw new FriendlyError("没有检测到 ChatGPT 登录。请在本机 Codex 用 ChatGPT 登录，再点右上角重新检测。不会切换到 API 计费。");
            return exe;
        }

        public class Envelope
        {
            public string type {get;set;}
            public EventItem item {get;set;}
            public Usage usage {get;set;}
        }
        public class EventItem
        {
            public string type {get;set;}
            public string text {get;set;}
            public string phase {get;set;}
        }
        public class Usage
        {
            public int input_tokens {get;set;}
            public int output_tokens {get;set;}
            public int cached_input_tokens {get;set;}
        }
        public Usage LastUsage {get;private set;}
        public Draft Parse(RunResult r)
        {
            LastUsage=null;
            string final=null;
            bool ended=false, failed=false;
            var json=Data.Json;
            foreach(string line in r.output.Split('\n')) {
                if(!line.TrimStart().StartsWith("{")) continue;
                Envelope ev;
                try { ev=json.Deserialize<Envelope>(line); } catch (ArgumentException) {continue;} catch (InvalidOperationException) {continue;}
                if(ev==null) continue;
                if(ev.type=="turn.completed") { ended=true; LastUsage=ev.usage; }
                if(ev.type=="turn.failed") failed=true;
                if(ev.type=="item.completed" && ev.item!=null && ev.item.type=="agent_message" && ev.item.phase!="commentary")
                    final=ev.item.text;
            }
            if(r.code!=0 || !ended || failed || String.IsNullOrWhiteSpace(final)) {
                string log=(r.error+"\n"+r.output).ToLowerInvariant();
                if(log.Contains("usage limit") || log.Contains("usage_limit") || log.Contains("quota") || log.Contains("rate limit") || log.Contains("429 too many"))
                    throw new FriendlyError("当前 Codex 额度或请求频率受限。请在 Codex 查看用量，稍后再试。");
                if(log.Contains("unauthorized") || log.Contains("401 ") || log.Contains("refresh_token") || log.Contains("not logged in"))
                    throw new FriendlyError("ChatGPT 登录已失效。请在 Codex 重新登录，再点右上角检测。");
                if(log.Contains("unexpected argument") || log.Contains("unsupported value") || log.Contains("invalid schema") || log.Contains("error loading"))
                    throw new FriendlyError("当前 Codex 版本无法加载优化参数，请检查桌面应用更新。");
                if(log.Contains("network") || log.Contains("timed out") || log.Contains("stream disconnected") || log.Contains("connect error"))
                    throw new FriendlyError("连接 Codex 服务失败。请检查网络后重试，原文仍保留。");
                throw new FriendlyError("这次没有收到完整结果。请检查 Codex 能否正常对话，再重试。");
            }
            try {
                var parsed=json.Deserialize<Draft>(final);
                if (parsed==null) throw new FormatException();
                return parsed.Validate();
            } catch(Exception) { throw new FriendlyError("返回格式不完整，已保留输入和上一稿。可重新优化。"); }
        }

        const string Flags = "exec --ignore-user-config --ephemeral --skip-git-repo-check --sandbox read-only --color never --json -c forced_login_method=chatgpt -c web_search=disabled -c project_doc_max_bytes=0 -c model_reasoning_effort=medium -c features.shell_tool=false -c features.unified_exec=false -c features.apps=false -c features.plugins=false -c features.hooks=false -c features.multi_agent=false -c features.computer_use=false -c features.browser_use=false -c features.image_generation=false -c features.view_image=false -c skills.include_instructions=false -c skills.max_context_tokens=1 -c features.shell_snapshot=false";

        public Draft Optimize(Entry material,string previous,CancellationToken cancel)
        {
            string payload=Data.Request(material,previous);
            string cli=CheckLogin(cancel);
            string dir=Path.Combine(Home,"work",Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string rules=Path.Combine(dir,"editor.txt"), schema=Path.Combine(dir,"response.json");
            try {
                File.WriteAllText(rules,Data.Resource("editor.txt"),Utf8);
                File.WriteAllText(schema,Data.Resource("response.schema.json"),Utf8);
                if(!System.Text.RegularExpressions.Regex.IsMatch(material.model,@"^[a-zA-Z0-9][a-zA-Z0-9._-]*$")||
                   !System.Text.RegularExpressions.Regex.IsMatch(material.effort,@"^[a-zA-Z0-9_-]+$"))throw new FriendlyError("模型设置无效。");
                string flags=Flags.Replace("exec --","exec -m "+material.model+" --").Replace("effort=medium","effort="+material.effort);
                string args=flags+" -c \"model_instructions_file='"+rules.Replace('\\','/')+"'\" --output-schema \""+schema+"\" -";
                var result=Run(cli,args,dir,payload,240,cancel);
                cancel.ThrowIfCancellationRequested();
                return Parse(result);
            } finally {
                try { File.Delete(rules); File.Delete(schema); Directory.Delete(dir,false); }
                catch(IOException) {} catch(UnauthorizedAccessException) {}
            }
        }
    }
}
