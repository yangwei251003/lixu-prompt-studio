using System;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

[assembly:AssemblyTitle("理序 · 提示词优化器")]
[assembly:AssemblyProduct("理序 Prompt Studio")]
[assembly:AssemblyVersion("1.0.0.0")]
namespace PromptStudio
{
    static class Desktop
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int code);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);

        public static Window MakeWindow(Workspace ws)
        {
            var area=SystemParameters.WorkArea;
            var win=new Window {
                Title="理序 · 提示词优化器", Width=Math.Min(1180,Math.Max(880,area.Width-54)),
                Height=Math.Min(790,Math.Max(570,area.Height-48)),
                MinWidth=880,MinHeight=570, Content=ws.Root,Background=Brushes.White,
                WindowStartupLocation=WindowStartupLocation.CenterScreen, ResizeMode=ResizeMode.CanResize
            };
            WindowChrome.SetWindowChrome(win,new WindowChrome{
                CaptionHeight=0, ResizeBorderThickness=new Thickness(6),
                GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(0),
                UseAeroCaptionButtons=false
            });
            win.SourceInitialized+=delegate{
                win.MaxHeight=SystemParameters.WorkArea.Height+14;
                if(area.Width<920 || area.Height<610) win.WindowState=WindowState.Maximized;
            };
            Action maximize=delegate{win.WindowState=win.WindowState==WindowState.Maximized ? WindowState.Normal:WindowState.Maximized;};
            ws.Get<Button>("Close").Click+=delegate{win.Close();};
            ws.Get<Button>("Minimize").Click+=delegate{win.WindowState=WindowState.Minimized;};
            ws.Get<Button>("Maximize").Click+=delegate{maximize();};
            win.StateChanged+=delegate{
                bool max=win.WindowState==WindowState.Maximized;
                ws.Root.Margin=new Thickness(max?7:0);
                ws.Get<Button>("Maximize").Content=max?"\uE923":"\uE922";
            };
            ws.Get<Border>("DragSurface").MouseLeftButtonDown+=(s,e)=>{
                if(e.ClickCount==2) maximize();
                else if(e.LeftButton==MouseButtonState.Pressed) win.DragMove();
            };
            win.PreviewKeyDown+=ws.Shortcuts;
            win.Closing+=(s,e)=>{e.Cancel=!ws.CanClose();};
            win.Loaded+=delegate{ws.Start();};
            return win;
        }

        [STAThread]
        public static int Main(string[] args)
        {
            // Exercise the packaged window and the real login check without foreground input or a model turn.
            if(args.Length==1 && args[0]=="--check-startup") {
                try {
                    var checkApp=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var probe=new Workspace(Path.Combine(Codex.Home,"recent.bin"));
                    var hidden=MakeWindow(probe);
                    if(new WindowInteropHelper(hidden).EnsureHandle()==IntPtr.Zero) return 21;
                    probe.Root.Measure(new Size(1080,720));
                    probe.Root.Arrange(new Rect(0,0,1080,720));
                    probe.Root.UpdateLayout();
                    if(probe.Get<Button>("Generate").ActualWidth<100 || probe.Get<TextBox>("Idea").ActualHeight<20) return 22;
                    Codex.CheckLogin(CancellationToken.None);
                    hidden.Close();checkApp.Shutdown();
                    return 0;
                } catch(FriendlyError) {return 23;} catch(Exception) {return 24;}
            }
            bool own;
            using(var singleton=new Mutex(true,@"Local\PromptStudio.Lixu.4A8DB919",out own)){
                if(!own) {
                    var self=System.Diagnostics.Process.GetCurrentProcess();
                    foreach(var p in System.Diagnostics.Process.GetProcessesByName(self.ProcessName)) {
                        if(p.Id==self.Id || p.SessionId!=self.SessionId || p.MainWindowTitle!="理序 · 提示词优化器") continue;
                        var h=p.MainWindowHandle;
                        if(IsIconic(h)) ShowWindowAsync(h,9);
                        SetForegroundWindow(h);
                        break;
                    }
                    return 0;
                }
                try {
                    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                    var ws=new Workspace(Path.Combine(Codex.Home,"recent.bin"));
                    var win=MakeWindow(ws);
                    return app.Run(win);
                } catch(Exception err) {
                    MessageBox.Show("窗口未能正常运行。请重新打开应用。\n"+err.GetBaseException().Message,"理序 · 提示词优化器",MessageBoxButton.OK,MessageBoxImage.Error);
                    return 1;
                } finally { singleton.ReleaseMutex(); }
            }
        }
    }
}
