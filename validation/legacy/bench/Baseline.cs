using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;
using PromptStudio;

class Baseline {
    static Stopwatch clock = new Stopwatch();
    static Dictionary<string,long> times = new Dictionary<string,long>();
    public static void Mark(string name) { lock(times) if(!times.ContainsKey(name)) times[name]=clock.ElapsedMilliseconds; }
    public static async Task<string> Read(StreamReader reader) {
        StringBuilder s=new StringBuilder(); string line;
        while((line=await reader.ReadLineAsync().ConfigureAwait(false))!=null) {
            if(line.Contains("\"thread.started\"")) Mark("thread");
            if(line.Contains("\"turn.started\"")) Mark("turn");
            if(line.Contains("\"agent_message\"")) Mark("message");
            if(line.Contains("\"turn.completed\"")) Mark("turnEnd");
            s.AppendLine(line);
        }
        return s.ToString();
    }
    static void Render(FrameworkElement grid) {
        grid.Measure(new Size(1280,800));
        grid.Arrange(new Rect(0,0,1280,800));
        grid.UpdateLayout();
        new RenderTargetBitmap(1280,800,96,96,PixelFormats.Pbgra32).Render(grid);
    }
    [STAThread] public static int Main(string[] args){
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var output=Path.GetFullPath("bench/runs");
        string journal=Path.Combine(output,"base-test-"+Guid.NewGuid().ToString("N")+".bin");
        var ws=new Workspace(journal);
        var cases=Data.Json.Deserialize<Entry[]>(Data.Resource("cases.json"));
        foreach(var id in args){
            string dst=Path.Combine(output,"old-"+id+".json");
            if(File.Exists(dst))continue;
            var e=cases[int.Parse(id.Split('-')[0])];
            ws.Reset();ws.Get<TextBox>("Idea").Text=e.idea;ws.Get<TextBox>("Extra").Text=e.extra;
            ws.Get<RadioButton>(new[]{"Fast","Pro","Deep"}[e.mode]).IsChecked=true;
            Render(ws.Root);
            Console.WriteLine("old "+id+" "+DateTimeOffset.Now.ToString("o"));
            var frame=new DispatcherFrame();
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
            tick.Tick+=delegate{ if(!ws.Running){tick.Stop();frame.Continue=false;} };
            times.Clear();
            var start=DateTimeOffset.Now.ToString("o");clock.Restart();
            ws.Get<Button>("Generate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            tick.Start();Dispatcher.PushFrame(frame);
            Render(ws.Root);Mark("full");Mark("first");clock.Stop();
            if(ws.current==null){Console.WriteLine("FAIL "+ws.Get<TextBlock>("Status").Text);return 1;}
            var report=new {id,version="old",start,mode=e.mode,model="gpt-6.3-astra",times,usage=ws.Usage,result=ws.current.result};
            File.WriteAllText(dst,Data.Json.Serialize(report),new UTF8Encoding(false));
            Console.WriteLine(id+" "+Data.Json.Serialize(times)+" "+Data.Json.Serialize(ws.Usage));
        }
        if(File.Exists(journal))File.Delete(journal);
        return 0;
    }
}
