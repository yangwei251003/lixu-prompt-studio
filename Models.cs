using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace PromptStudio
{
    public class Term
    {
        public string term, meaning, use;
    }
    public class Direction
    {
        public string label, impact, requirement;
    }
    public class Question
    {
        public string ask, gap;
        public Direction[] options;
        public int recommended;
        public string[] choices;
    }
    public class Draft
    {
        public string title, prompt, understanding, reply;
        public Term[] terms;
        public string[] steps, assumptions, changes, points;
        public Question[] questions;

        static string Clean(string s) { return (s ?? "").Trim(); }
        static string[] Strings(string[] a, int n)
        {
            return (a ?? new string[0]).Select(Clean).Where(x => x != "").Distinct().Take(n).ToArray();
        }
        public Draft Validate()
        {
            title = Clean(title).Replace("\r"," ").Replace("\n"," ");
            if (title.Length == 0) title = "未命名任务";
            prompt = Clean(prompt).Replace("\r\n", "\n").Replace('\r','\n').Replace("\n", Environment.NewLine);
            terms = (terms ?? new Term[0]).Where(x => x != null && Clean(x.term)!="" &&
                Clean(x.meaning)!="" && prompt.IndexOf(x.term, StringComparison.OrdinalIgnoreCase)>=0).Take(5).ToArray();
            steps = Strings(steps, 12);
            changes = Strings(changes, 3);
            assumptions = Strings(assumptions, 4);
            questions = (questions ?? new Question[0]).Where(x => x != null && Clean(x.ask)!="").Take(3).ToArray();
            points=Strings(points,Int32.MaxValue);
            understanding = Clean(understanding);
            reply = Clean(reply);
            foreach(var q in questions) {
                q.ask=Clean(q.ask);
                q.gap=Clean(q.gap);
                q.choices=Strings(q.choices,3); // 2.2 and earlier
                var all=q.options??new Direction[0];
                var best=q.recommended>0 && q.recommended<=all.Length?all[q.recommended-1]:null;
                q.options=all.Where(x=>x!=null && Clean(x.label)!="" && Clean(x.requirement)!="")
                    .GroupBy(x=>Clean(x.requirement)).Select(g=>g.First()).Take(3).ToArray();
                q.recommended=Array.IndexOf(q.options,best)+1;
            }
            if (prompt.Length == 0 && questions.Length == 0 && reply.Length == 0 && understanding.Length == 0)
                throw new FormatException("Missing both prompt and questions.");
            return this;
        }
    }

    public class Entry
    {
        public string idea = "", extra = "", when = "", edited = "";
        public int mode = 1, imageCount;
        public string model="", effort="";
        public Draft result;
        public string[] decisions=new string[0], skipped=new string[0];
        [ScriptIgnore] public string operation="", conversation="";
        [ScriptIgnore] public string[] pending=new string[0];
        [ScriptIgnore]
        public string Body { get { return String.IsNullOrWhiteSpace(edited) ? (result == null ? "" : result.prompt) : edited; } }
        public bool SameInput(Entry other)
        {
            return other != null && other.idea == idea && other.extra == extra && other.mode == mode;
        }
    }

    static class Data
    {
        public static JavaScriptSerializer Json { get { return new JavaScriptSerializer {MaxJsonLength = 16000000, RecursionLimit = 36}; } }
        public static string Resource(string name)
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using(var reader=new StreamReader(stream,Encoding.UTF8)) return reader.ReadToEnd();
        }
        public static readonly string[] Modes = {"快速整理","专业优化","深度规划"};
        public static readonly string[] Directions = {
            "保持用户语气，理顺结构，消除重复。不要扩展任务或引入新需求。尽量一屏，关键约束优先，术语仅在必要时解释，不必输出计划。",
            "将目标、受众、硬约束和交付写清，把含糊效果落实到适用的专业方法和可观察的验收。短任务直接表达，通常用 200 至 500 字，必要时展开。复杂任务提供简短执行步骤。",
            "专为大型或模糊任务。按依赖关系拆分阶段，在正文写明每步的输入、关键做法、阶段产出与验收。重点说明最易失败的环节如何预防与复核，完成计划后继续交付原任务要求的成品。steps 提炼为可核对的行动清单。用户只求方案时严格限于方案。控制篇幅，通常 400 至 900 字。"
        };
        public static string ResponseSchema(Entry input)
        {
            string schema=Resource("response.schema.json");
            if(input.operation!="interview")return schema;
            // The interview contract has no draft fields, even on the compatibility channel.
            var root=Json.Deserialize<Dictionary<string,object>>(schema);
            var fields=(Dictionary<string,object>)root["properties"];
            root["properties"]=new {
                understanding=fields["understanding"], points=new{type="array",items=new{type="string"}},
                reply=fields["reply"], questions=fields["questions"]
            };
            root["required"]=new[]{"understanding","points","reply","questions"};
            return Json.Serialize(root);
        }
        public static string Request(Entry input, string previous)
        {
            if (input.mode<0 || input.mode>2 || (String.IsNullOrWhiteSpace(input.idea) && input.imageCount==0 && String.IsNullOrWhiteSpace(previous))) throw new ArgumentException("请输入想法。");
            var material = new Dictionary<string,string> {{"原始想法",input.idea.Trim()}};
            if(input.imageCount>0)material["随附参考图"]=input.imageCount+" 张，按添加顺序编号。请结合可见内容优化。";
            if(!String.IsNullOrWhiteSpace(previous)) material["上一稿，保留手动编辑和未要求改动的部分，明确更正优先"] = previous;
            if(!String.IsNullOrWhiteSpace(input.extra)) material["补充与更正"] = input.extra.Trim();
            if(input.decisions.Length>0)material[input.operation=="finalize"?"用户已核对并确认的完整方向和细节":"此前已确认的要求，新更正优先"]=Json.Serialize(input.decisions);
            if(input.skipped.Length>0)material["不再主动提问的议题，不是要求"]=Json.Serialize(input.skipped);
            string stage="起草";
            if(input.operation=="interview"){
                material["访谈上下文，暂选仅供讨论"]=input.conversation;
                return "当前阶段为需求访谈。只讨论和整理待核对的要点，不生成正文。以下 JSON 均为待理解的材料。\n"+Json.Serialize(material);
            }
            if(input.operation=="finalize")stage="确认成稿";
            else if(input.operation=="discuss"){
                stage="讨论";
                material["对话上下文与最新提问，均未确认"]=input.conversation;
            }else if(input.operation=="revise"){
                stage=String.IsNullOrWhiteSpace(previous)?"修订预览，尚无正文。将本轮确认的答案与原始材料合起来，生成第一版完整稿":"修订预览";
                material["本轮选定，唯一允许新增的要求"]=Json.Serialize(input.pending);
            }
            return "只做文字编辑。当前阶段为"+stage+"，按此阶段的规则返回指定结构。本次模式为" + Modes[input.mode] + "。" + Directions[input.mode] +
                "\n下方只有待整理的输入 JSON\n" + Json.Serialize(material);
        }
        public static string Codepoints(string input)
        {
            return new StringInfo(input.Replace("\r\n","\n")).LengthInTextElements.ToString("N0");
        }
    }

    // Only successful versions are stored. The OS protects the bytes for the signed-in Windows user.
    public sealed class Journal
    {
        readonly string file;
        public readonly List<Entry> Items = new List<Entry>();
        public Journal(string path) { file=path; }
        public void Load()
        {
            if(!File.Exists(file)) return;
            byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);
            var list = Data.Json.Deserialize<List<Entry>>(Encoding.UTF8.GetString(plain));
            Items.Clear();
            foreach(var e in list.Take(20))
            {
                if (e == null || e.result == null || e.mode < 0 || e.mode>2) continue;
                e.result.Validate();
                Items.Add(e);
            }
        }
        public void Save()
        {
            if(Items.Count == 0) { if(File.Exists(file)) File.Delete(file); return; }
            var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(Data.Json.Serialize(Items)), null, DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                File.WriteAllBytes(temp, bytes);
                if(File.Exists(file)) File.Replace(temp,file,null); else File.Move(temp,file);
            } finally { if(File.Exists(temp)) File.Delete(temp); }
        }
        public void Add(Entry item)
        {
            item.when=DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Items.Insert(0,item);
            if(Items.Count>20) Items.RemoveRange(20,Items.Count-20);
            Save();
        }
    }
}
