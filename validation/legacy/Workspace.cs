using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PromptStudio
{
    public class Workspace
    {
        public Grid Root;
        public T Get<T>(string name) where T:class
        {
            var item=Root.FindName(name) as T;
            if(item==null) throw new ArgumentException("Missing element "+name);
            return item;
        }
        Button B(string name) {return Get<Button>(name);}
        TextBlock T(string name) {return Get<TextBlock>(name);}
        TextBox Box(string name) {return Get<TextBox>(name);}
        RadioButton Radio(string name) {return Get<RadioButton>(name);}
        void Show(string name,bool visible){Get<FrameworkElement>(name).Visibility=visible?Visibility.Visible:Visibility.Collapsed;}
        static Brush BrushOf(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
        Window Owner {get {return Window.GetWindow(Root);}}
        readonly string[] tabs={"MainTab","TermTab","StepTab","AskTab"};
        readonly string[] depths={"Fast","Pro","Deep"};
        readonly string[] hints={"理顺语序、删去重复，尽量保留你原本的表达。","补充专业术语，把模糊的效果变成具体要求。","为复杂任务拆分阶段、交付内容和验收标准。"};
        readonly Journal history;
        readonly CancellationTokenSource life=new CancellationTokenSource();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        readonly Stopwatch watch=new Stopwatch();
        const string Privacy="只优化文字。点击优化后，内容将通过本机 Codex 发送给 ChatGPT。";
        public Entry current;
        public Codex.Usage Usage {get;private set;}
        public bool Running {get {return job!=null;}}
        CancellationTokenSource job;
        bool loading, loginBusy, historyBlocked, closing;
        int statusVersion;
        int Mode { get{return Math.Max(0,Array.FindIndex(depths,n=>Radio(n).IsChecked==true));} }
        int Tab { get{return Math.Max(0,Array.FindIndex(tabs,n=>Radio(n).IsChecked==true));} }
        public Workspace(string historyFile)
        {
            Root=(Grid)XamlReader.Parse(Data.Resource("Main.xaml"));
            Get<ContentControl>("Logo").Content=(UIElement)XamlReader.Parse(Data.Resource("Mark.xaml"));
            history=new Journal(historyFile);
            try {history.Load();} catch(Exception){historyBlocked=true;}
            Box("Idea").TextChanged+=delegate{UpdateFields();};
            Box("Extra").TextChanged+=delegate{UpdateFields();};
            Box("Output").TextChanged+=delegate{UpdateOutput();};
            foreach(var name in tabs) Radio(name).Checked+=delegate{if(!loading) Draw();};
            foreach(var name in depths) Radio(name).Checked+=delegate{UpdateFields();};
            B("Account").Click+=delegate{Check();};
            B("Examples").Click+=delegate{Examples();};
            B("Paste").Click+=delegate{
                try{
                    string text=Clipboard.GetText();
                    if(String.IsNullOrWhiteSpace(text)){Notice("剪贴板没有文本。",true);return;}
                    var idea=Box("Idea"); idea.Focus();
                    int at=idea.SelectionStart;
                    idea.SelectedText=text; idea.CaretIndex=Math.Min(idea.Text.Length,at+text.Length);
                    idea.ScrollToEnd();
                }catch(Exception){Notice("暂时无法读取剪贴板，可以按 Ctrl + V 粘贴。",true);}
            };
            B("Generate").Click+=delegate{if(Running) Cancel(); else Submit();};
            B("Copy").Click+=delegate{Copy();};
            B("Export").Click+=delegate{Export();};
            B("New").Click+=delegate{if(ReplaceAllowed()) Reset();};
            B("History").Click+=delegate{ShowHistory();};
            B("HideHistory").Click+=delegate{HideHistory();};
            Get<Border>("Shade").MouseLeftButtonDown+=delegate{HideHistory();};
            B("ClearHistory").Click+=delegate{ClearHistory();};
            timer.Tick+=delegate{BusyText();};
            Reset();
            if(historyBlocked) Notice("历史记录暂时无法读取，已暂停保存，避免覆盖原记录。",true);
        }
        public void Start() { Box("Idea").Focus();Check(); }
        void Notice(string s,bool error)
        {
            statusVersion++;
            var label=T("Status"); label.Text=s; label.ToolTip=s;
            label.Foreground=BrushOf(error?"#B03D50":"#616B87");
        }
        async void Toast(string s)
        {
            Notice(s,false);
            int version=statusVersion;
            await Task.Delay(3200);
            if(!closing && version==statusVersion) Notice(Privacy,false);
        }
        public void LoginState(bool ok)
        {
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill=BrushOf(ok?"#15AB7A":"#DC8651");
            T("AccountText").Text=ok?"ChatGPT · Codex":"重新检测登录";
            B("Account").ToolTip=ok?"已检测到本机 Codex 使用 ChatGPT 登录。用量计入当前账号。点击重新检测。":"点击重新检测 ChatGPT 登录";
        }
        async void Check()
        {
            if(Running || loginBusy) return;
            loginBusy=true;
            bool retry=T("AccountText").Text!="检测登录中";
            T("AccountText").Text="检测登录中";
            try{
                await Task.Run(()=>Codex.CheckLogin(life.Token));
                LoginState(true);
                if(retry) Toast("本机 Codex 已通过 ChatGPT 登录。");
            }catch(OperationCanceledException) {}
            catch(Exception e){LoginState(false);Notice(e is FriendlyError ? e.Message : "登录检测失败，请确认本机 Codex 可以使用。",true);}
            finally{loginBusy=false;}
        }
        public Entry Input()
        {
            return new Entry{idea=Box("Idea").Text,extra=Box("Extra").Text,mode=Mode};
        }
        bool Dirty {
            get {
                if(current==null) return Box("Idea").Text.Length>0 || Box("Extra").Text.Length>0;
                return !current.SameInput(Input()) || (Box("Output").Text!=current.Body && Box("Output").Text!=exported);
            }
        }
        bool Confirm(string msg){
            return MessageBox.Show(Owner,msg,"理序 · 提示词优化器",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
        }
        bool ReplaceAllowed(){
            return !Running && (!Dirty || Confirm("当前有尚未保存的文字。确定替换当前内容吗？"));
        }
        public bool CanClose(){
            if(Running && !Confirm("优化还在进行。确定停止并关闭窗口吗？"))return false;
            if(!Running && Dirty && !Confirm("当前还有没有保存的文字。确定直接关闭吗？"))return false;
            closing=true;
            if(job!=null) job.Cancel();
            timer.Stop();life.Cancel();
            return true;
        }
        void Examples(){
            var menu=new ContextMenu{PlacementTarget=B("Examples"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14};
            var demos=Data.Json.Deserialize<Entry[]>(Data.Resource("cases.json"));
            var names=new[]{"摄影社招新网页","实训室数据汇报","只有一个模糊想法","耳机科普分镜"};
            for(int i=0;i<demos.Length;i++){
                var example=demos[i];
                var option=new MenuItem{Header=names[i]+"     ·     "+Data.Modes[example.mode],Padding=new Thickness(12,8,16,8)};
                option.Click+=delegate{if(ReplaceAllowed()){Reset();Box("Idea").Text=example.idea;Box("Extra").Text=example.extra;Radio(depths[example.mode]).IsChecked=true;Box("Idea").Focus();Box("Idea").CaretIndex=example.idea.Length;}};
                menu.Items.Add(option);
            }
            menu.IsOpen=true;
        }
        public void Reset()
        {
            loading=true;
            current=null;exported="";
            foreach(string name in new[]{"Idea","Extra","Output"}) {
                var field=Box(name);
                field.IsUndoEnabled=false; field.Clear(); field.IsUndoEnabled=true;
            }
            Radio("Pro").IsChecked=true; Radio("MainTab").IsChecked=true;
            loading=false;
            Show("AskBadge",false);
            UpdateFields();Draw();Notice(Privacy,false);
            Box("Idea").Focus();
        }
        void UpdateFields()
        {
            if(loading)return;
            var input=Input();
            Show("IdeaHint",input.idea.Length==0);Show("ExtraHint",input.extra.Length==0);
            T("IdeaCount").Text=Data.Codepoints(input.idea)+" 字";
            T("ModeHint").Text=hints[Mode];
            T("ExtraHint").Text=current==null?"可以写限制条件、参考风格，或希望保留的细节。":"写下想改的地方，或在「待确认」中选择答案。";
            if(!Running) T("RunText").Text=current==null || current.idea!=input.idea ? "开始优化" : (current.SameInput(input) && current.Body==Box("Output").Text ? "再优化一次":"继续优化");
            UpdateOutput();
        }
        void UpdateOutput(){
            if(loading)return;
            string text=Box("Output").Text;
            bool hasText=!String.IsNullOrWhiteSpace(text);
            B("Copy").IsEnabled=B("Export").IsEnabled=hasText && !Running;
            T("EditHint").Text=current!=null && text!=current.result.prompt?(text==exported?"已导出":"已编辑 · 未导出"):"可直接编辑";
            if(current!=null && !Running) T("RunText").Text=current.idea!=Box("Idea").Text?"开始优化":(current.SameInput(Input()) && current.Body==text?"再优化一次":"继续优化");
            if(Running) {T("OutputCount").Text="正在优化";return;}
            if(current==null) T("OutputCount").Text=Box("Idea").Text.Trim()==""?"等待输入":"准备就绪";
            else if(!current.SameInput(Input())) T("OutputCount").Text="输入有变 · 当前为上一稿";
            else if(!hasText) T("OutputCount").Text=current.result.prompt==""?"请先补充关键信息":"正文为空";
            else T("OutputCount").Text=Data.Codepoints(text)+" 字   ·   "+Data.Modes[current.mode];
        }
        void SetBusy(bool busy)
        {
            foreach(string name in new[]{"Idea","Extra","Output"}) Box(name).IsReadOnly=busy;
            foreach(string name in new[]{"Account","New","History","Paste","Examples","Tabs","Modes"}) Get<UIElement>(name).IsEnabled=!busy;
            B("Generate").IsEnabled=true;
            Show("Spark",!busy);
            T("RunHint").Text=busy?"Esc":"Ctrl + Enter";
            Show("Progress",busy);
            if(busy){
                T("RunText").Text="停止优化";
                T("EmptyTitle").Text="正在整理你的想法";
                B("Generate").ToolTip="停止当前请求 · Esc";
                Show("EditorPane",false);Show("DetailPane",false);Show("EmptyPane",true);
                watch.Restart(); BusyText(); timer.Start();
                Notice("本轮通过 ChatGPT 登录的 Codex 生成，只编辑提示词，不执行原任务。",false);
            }else{
                timer.Stop();watch.Stop();
                B("Generate").ToolTip="开始优化 · Ctrl + Enter";
            }
            UpdateFields();
        }
        void BusyText(){
            T("EmptyText").Text="正在等待 Codex 返回"+Data.Modes[Mode]+"结果\n已用 "+(int)watch.Elapsed.TotalSeconds+" 秒，可随时停止";
        }
        void Cancel(){
            if(job==null)return;
            B("Generate").IsEnabled=false;
            job.Cancel();
        }
        public async void Submit(){
            if(Running || closing)return;
            Entry input=Input();
            if(String.IsNullOrWhiteSpace(input.idea)){
                Notice("先写一句想法，或从「试个例子」选一个起点。",true);Box("Idea").Focus();return;
            }
            string previous="";
            if(current!=null && current.idea==input.idea && (current.extra!=input.extra || current.Body!=Box("Output").Text))
                previous=Box("Output").Text;
            if(input.idea.Length+input.extra.Length+previous.Length>60000) {
                Notice("本轮材料超过 6 万字符。请保留目标、重要限制和相关片段后再试，内容未被截断。",true);return;
            }
            job=CancellationTokenSource.CreateLinkedTokenSource(life.Token);
            CancellationToken token=job.Token;
            var codex=new Codex();
            SetBusy(true);
            bool done=false;
            try{
                input.result=await Task.Run(()=>codex.Optimize(input,previous,token));
                token.ThrowIfCancellationRequested();
                Usage=codex.LastUsage;
                LoginState(true);
                done=true;
                bool saved=false;
                if(!historyBlocked) {
                    try{history.Add(input);saved=true;}
                    catch(Exception) {historyBlocked=true;}
                }
                string info=input.result.prompt==""?"需要先确认方向。选择答案或补充要求后，点「继续优化」。":
                    "优化完成，耗时 "+(int)watch.Elapsed.TotalSeconds+" 秒。"+(input.result.questions.Length>0?"可选答「待确认」里的问题，继续打磨。":"复制正文即可用于新对话。");
                Notice(saved?info:"优化完成，但本机历史保存失败，请及时复制或导出。",!saved);
                if(Usage!=null) T("Status").ToolTip=info+"\nCodex 回报输入 "+Usage.input_tokens.ToString("N0")+" tokens，输出 "+Usage.output_tokens.ToString("N0")+" tokens。具体额度以账号用量为准。";
            }catch(OperationCanceledException){Notice("已停止本轮优化，保留原有内容。",false);}
            catch(FriendlyError e){if(e.Message.Contains("登录")||e.Message.Contains("未找到 Codex"))LoginState(false);Notice(e.Message,true);}
            catch(Exception){Notice("未能完成优化。请检查本机 Codex 和可用存储空间，原文已保留。",true);}
            finally{
                job.Dispose();job=null;
                if(!closing) {
                    SetBusy(false);
                    if(done) Load(input);else Draw();
                }
            }
        }
        public void Load(Entry entry){
            loading=true;
            current=entry;exported="";
            foreach(var name in new[]{"Idea","Extra","Output"}) Box(name).IsUndoEnabled=false;
            Box("Idea").Text=entry.idea; Box("Extra").Text=entry.extra;
            Box("Output").Text=entry.Body;
            foreach(var name in new[]{"Idea","Extra","Output"}) {Box(name).IsUndoEnabled=true;Box(name).ScrollToHome();}
            Radio(depths[entry.mode]).IsChecked=true;
            Radio(entry.Body==""?"AskTab":"MainTab").IsChecked=true;
            T("ResultTitle").Text=entry.result.title;T("ResultTitle").ToolTip=entry.result.title;
            int n=entry.result.questions.Length;
            T("AskCount").Text=n.ToString();
            Show("AskBadge",n>0);
            loading=false;
            UpdateFields();Draw();
        }
        static TextBlock Text(string value,double size,string color,bool bold){
            return new TextBlock{Text=value??"",TextWrapping=TextWrapping.Wrap,FontSize=size,
                Foreground=BrushOf(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,LineHeight=size+9};
        }
        static Border Block(UIElement child,string background,Thickness pad){
            return new Border{Child=child,Padding=pad,Background=BrushOf(background),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,0,0,12)};
        }
        static void AddSection(StackPanel parent,string heading,string intro){
            var title=Text(heading,17,"#222B4B",true);
            title.Margin=new Thickness(0,10,0,6);parent.Children.Add(title);
            var helper=Text(intro,13,"#68728E",false);helper.Margin=new Thickness(0,0,0,15); parent.Children.Add(helper);
        }
        public void Draw()
        {
            if(Running)return;
            int tab=Tab;
            bool empty=current==null || (tab==0 && current.result.prompt=="");
            Show("EmptyPane",empty);Show("EditorPane",!empty && tab==0);Show("DetailPane",!empty && tab!=0);
            var stack=Get<StackPanel>("DetailStack");stack.Children.Clear();
            if(empty) {
                string[] titles={"把想法变成清晰的提示词","读懂每一个专业词","看清任务怎么做","只补充真正重要的信息"};
                string[] desc={"在左侧写下想法，再点「开始优化」。\n成稿可以直接编辑、复制或继续完善。",
                    "生成后，这里会用白话解释稿里的术语，\n并举例说明它对实际效果有什么帮助。",
                    "选「深度规划」再开始优化，\n查看每个阶段要做什么、如何验收。",
                    "生成后，可以在这里查看 AI 的建议，\n选择想要的方向，或自己补充。"};
                T("EmptyTitle").Text=current==null?titles[tab]:"还需要你决定一个方向";
                T("EmptyText").Text=current==null?desc[tab]:"请查看「待确认」，补充关键信息后继续优化。";
                return;
            }
            var draft=current.result;
            if(tab==0)return;
            if(tab==1){
                AddSection(stack,"术语解读",draft.terms.Length==0?"这次用日常表达就能说清，没有额外加入术语。":"看看这些专业用语在这次任务里具体指什么。");
                foreach(var term in draft.terms){
                    var card=new StackPanel();
                    card.Children.Add(Text(term.term,16,"#4D43C6",true));
                    var def=Text(term.meaning,14,"#262E49",false);def.Margin=new Thickness(0,5,0,6);
                    card.Children.Add(def);card.Children.Add(Text(term.use,14,"#606D8B",false));
                    stack.Children.Add(Block(card,"#F6F7FD",new Thickness(16,12,16,14)));
                }
            }
            if(tab==2){
                AddSection(stack,"执行计划",draft.steps.Length==0?"这次没有额外拆分步骤。需要分阶段规划时，选择「深度规划」再优化。":"按先后顺序整理的行动清单。优化器只提供计划，不执行这些步骤。");
                for(int i=0;i<draft.steps.Length;i++) {
                    var row=new DockPanel();
                    var num=Text((i+1).ToString("00"),15,"#5347D8",true);
                    num.Margin=new Thickness(0,0,17,0);row.Children.Add(num);
                    row.Children.Add(Text(draft.steps[i],15,"#303954",false));
                    stack.Children.Add(Block(row,"#F6F7FD",new Thickness(15,13,15,13)));
                }
            }
            if(tab==3) {
                if(draft.questions.Length>0){
                    AddSection(stack,"还有哪些细节可以补充",draft.prompt==""?"当前信息不足以确定方向。点选答案或在左侧补充，然后继续优化。":"选项会填入左侧「补充要求」，也可以自己写。已有成稿可直接使用。");
                    foreach(var q in draft.questions){
                        var card=new StackPanel();
                        card.Children.Add(Text(q.ask,15,"#242D4B",true));
                        var choices=new WrapPanel{Margin=new Thickness(0,8,0,0)};
                        foreach(var choice in q.choices){
                            var btn=new Button{Style=(Style)Root.FindResource("Outline"),Content=Text(choice,13,"#4F45BC",false),
                                MaxWidth=274,Margin=new Thickness(0,2,8,6),Padding=new Thickness(12,7,12,7)};
                            btn.Click+=delegate{Answer(q,choice);};
                            choices.Children.Add(btn);
                        }
                        if(q.choices.Length==0) {
                            var btn=new Button{Style=(Style)Root.FindResource("Outline"),Content="填写答案"};
                            btn.Click+=delegate{Answer(q,"");};choices.Children.Add(btn);
                        }
                        card.Children.Add(choices);
                        stack.Children.Add(Block(card,"#F6F7FD",new Thickness(15,13,15,9)));
                    }
                }
                if(draft.assumptions.Length>0){
                    AddSection(stack,"AI 补充的建议","这些是可调整的建议。想改动时，在左侧写出偏好即可。");
                    foreach(var a in draft.assumptions)
                        stack.Children.Add(Block(Text(a,14,"#3F4F65",false),"#F0F8F7",new Thickness(15,12,15,12)));
                }
                if(draft.questions.Length+draft.assumptions.Length==0)
                    AddSection(stack,"暂无需要确认的事项","可以直接使用本次提示词。");
            }
            Get<ScrollViewer>("DetailPane").ScrollToTop();
        }
        public void Answer(Question q, string value) {
            var field=Box("Extra");
            string prefix=q.ask.Trim().TrimEnd('？','?')+" → ";
            var lines=field.Text.Replace("\r\n","\n").Split('\n').ToList();
            int at=lines.FindIndex(l=>l.StartsWith(prefix,StringComparison.Ordinal));
            if(at<0) {if(lines.Count==1 && lines[0]=="") lines.Clear(); at=lines.Count; lines.Add("");}
            lines[at]=prefix+value;
            field.Text=String.Join(Environment.NewLine,lines);
            field.Focus(); field.CaretIndex=String.Join(Environment.NewLine,lines.Take(at+1)).Length;
            field.ScrollToLine(Math.Max(0,field.GetLineIndexFromCharacterIndex(field.CaretIndex)));
            Toast("已填入补充要求。可继续选择或修改，再点「继续优化」。");
        }
        public string CopyBody() {return Box("Output").Text.Trim();}
        async void Copy(){
            if(Running || CopyBody()=="")return;
            try {
                Clipboard.SetDataObject(CopyBody(),true);
                T("CopyText").Text="已复制";
                Toast("已复制优化稿正文，可以粘贴到新对话。");
                await Task.Delay(1700);T("CopyText").Text="复制提示词";
            }catch(Exception){Notice("剪贴板正忙，请稍后再试，或在正文里全选复制。",true);}
        }
        public string Markdown() {
            var d=current.result;
            var sb=new StringBuilder("# "+d.title+"\r\n\r\n"+CopyBody()+"\r\n");
            if(d.terms.Length>0) sb.AppendLine("\r\n## 术语解读\r\n");
            foreach(var t in d.terms) sb.AppendLine("**"+t.term+"**　"+t.meaning+" "+t.use+"\r\n");
            if(d.steps.Length>0) sb.AppendLine("\r\n## 执行计划\r\n");
            for(int i=0;i<d.steps.Length;i++) sb.AppendLine((i+1)+". "+d.steps[i]);
            if(d.assumptions.Length>0) sb.AppendLine("\r\n## 可调整的建议\r\n");
            foreach(var a in d.assumptions) sb.AppendLine("- "+a);
            if(d.questions.Length>0) sb.AppendLine("\r\n## 待确认\r\n");
            foreach(var q in d.questions) sb.AppendLine("- "+q.ask+" "+String.Join(" / ",q.choices));
            return sb.ToString();
        }
        string exported="";
        void Export(){
            if(current==null||Running||CopyBody()=="")return;
            string name=new string(current.result.title.Where(c=>!Path.GetInvalidFileNameChars().Contains(c)).Take(46).ToArray()).Trim().TrimEnd('.');
            var dialog=new SaveFileDialog{FileName="提示词 - "+name, Filter="纯文本，仅优化稿 (*.txt)|*.txt|Markdown，含术语和计划 (*.md)|*.md",DefaultExt=".txt",AddExtension=true,OverwritePrompt=true,Title="导出到本机 · 文件为普通文本"};
            try {
                if(dialog.ShowDialog(Owner)==true) {
                    File.WriteAllText(dialog.FileName,dialog.FilterIndex==2?Markdown():CopyBody(),new UTF8Encoding(true));
                    exported=Box("Output").Text;
                    T("EditHint").Text="已导出";
                    Toast("已导出到 "+dialog.FileName);
                }
            }catch(Exception){Notice("保存失败，请换一个可写位置。",true);}
        }
        public void ShowHistory(){
            if(Running)return;
            var list=Get<StackPanel>("Recent");
            list.Children.Clear();
            if(history.Items.Count==0)list.Children.Add(Text(historyBlocked?"历史文件暂时无法读取。":"还没有优化记录。",14,"#67718D",false));
            foreach(var entry in history.Items){
                var content=new StackPanel();
                var line=Text(entry.result.title,15,"#222947",true);
                content.Children.Add(line);
                var note=Text(entry.when+"     "+Data.Modes[entry.mode],12,"#67718D",false);note.Margin=new Thickness(0,5,0,0);content.Children.Add(note);
                var btn=new Button{Style=(Style)Root.FindResource("Outline"),Content=content,Margin=new Thickness(0,0,0,10),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(15,12,15,12)};
                btn.Click+=delegate{if(ReplaceAllowed()){HideHistory();Load(entry);Toast("已恢复这次优化。");}};
                list.Children.Add(btn);
            }
            B("ClearHistory").IsEnabled=history.Items.Count!=0 || historyBlocked;
            Show("HistoryLayer",true);
            B("HideHistory").Focus();
        }
        public void HideHistory(){Show("HistoryLayer",false);Box("Idea").Focus();}
        void ClearHistory(){
            if(!Confirm("确定清空这台电脑上的全部优化历史吗？已导出的文件和当前窗口内容会保留。"))return;
            history.Items.Clear();
            try{history.Save();historyBlocked=false;Toast("本机历史记录已清空。");}
            catch(Exception){Notice("历史文件暂时无法清除，请稍后重试。",true);historyBlocked=true;}
            ShowHistory();
        }
        public void Shortcuts(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape){
                if(Get<Grid>("HistoryLayer").IsVisible)HideHistory();
                else if(Running)Cancel();
                else return;
                e.Handled=true;return;
            }
            if(Running || Get<Grid>("HistoryLayer").IsVisible)return;
            if(Keyboard.Modifiers==ModifierKeys.Control){
                if(e.Key==Key.Enter){e.Handled=true;if(!e.IsRepeat)Submit();}
                if(e.Key==Key.N){e.Handled=true;if(!e.IsRepeat && ReplaceAllowed())Reset();}
                if(e.Key==Key.H){e.Handled=true;ShowHistory();}
                if(e.Key==Key.S){e.Handled=true;if(!e.IsRepeat)Export();}
            }
            if(Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift) && e.Key==Key.C){e.Handled=true;Copy();}
        }
    }
}
