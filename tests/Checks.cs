using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DaDa {
    sealed partial class App {
        static void Require(bool yes,string test){
            if(!yes)throw new Exception("FAIL "+test);
            Console.WriteLine("PASS "+test);
        }
        static void Shot(Window window,string path){
            window.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            var bmp=new RenderTargetBitmap(1112,1088,192,192,PixelFormats.Pbgra32);
            bmp.Render((Visual)window.Content);
            var png=new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Open(path,FileMode.CreateNew))png.Save(file);
        }
        static int Check(string[] args){
            try{
                Console.OutputEncoding=Assets.Utf8;
                if(args.Length!=2)throw new Exception("Usage: DaDa.Checks.exe NEW_DIRECTORY FIXTURE_PORT");
                string qa=Path.GetFullPath(args[0]);
                if(Directory.Exists(qa))throw new Exception("Choose a fresh directory");
                Directory.CreateDirectory(qa);
                Assets.Folder=Path.Combine(qa,"app");
                Assets.Root=Path.Combine(qa,"Rime");
                string channel="DaDa_"+Guid.NewGuid().ToString("N");
                Require(Engine.Selected==null,"offline default");
                Require(Engine.Run("translate-auto","你好",false).output=="Hello","dictionary");
                Require(Engine.Run("translate-auto","Thank you!",false).output=="谢谢！","reverse dictionary");
                Require(!Engine.Run("translate-auto","这是一个测试",false).ok,"unknown phrase offline");
                Require(!Engine.Run("to-english",new string('a',2001),false).ok,"length limit");
                var s2t=Engine.Run("s2t","头发与网络",false);
                Console.WriteLine(s2t.output+" / "+s2t.engine);
                Require(s2t.output=="頭髮與網絡"&&s2t.engine.StartsWith("OpenCC"),"OpenCC s2t");
                Require(Engine.Run("t2s","網絡",false).output=="网络","OpenCC t2s");
                Require(Chinese.Map("网络",true)=="網絡"&&Chinese.Map("網絡",false)=="网络","Windows fallback");
                var clock=new Freshness(121,10);
                Require(!clock.Allows(121,100),"ignore old clipboard");
                clock.Observe(122,200);
                Require(clock.Allows(122,201)&&!clock.Allows(122,200+Stopwatch.Frequency*11),"clipboard expiry");
                clock.Own(123);
                Require(!clock.Allows(123,202),"ignore own output");
                string prior=Path.Combine(qa,"prior"), custom=Path.Combine(prior,"default.custom.yaml");
                Assets.Create(custom,Assets.Utf8.GetBytes("custom"));
                var blank=Path.Combine(prior,"weasel.custom.yaml");
                Assets.Create(blank,new byte[0]);
                Weasel.InstallTo(prior,channel);
                Require(File.ReadAllText(custom)=="custom"&&new FileInfo(blank).Length>0,"keep prior configuration");
                Weasel.Restore(prior);
                Require(!Weasel.Enabled(prior)&&File.ReadAllText(custom)=="custom"&&new FileInfo(blank).Length==0,"restore");
                var conflict=Path.Combine(prior,"luna_pinyin.custom.yaml");
                Assets.Create(conflict,Assets.Utf8.GetBytes("user patch"));
                bool blocked=false;
                try{Weasel.InstallTo(prior,channel);}catch(IOException){blocked=true;}
                Require(blocked&&!File.Exists(Path.Combine(prior,"DaDa.ico"))&&File.ReadAllText(conflict)=="user patch","conflict preflight");
                string changed=Path.Combine(qa,"changed");
                Weasel.InstallTo(changed,channel);
                File.AppendAllText(Path.Combine(changed,"luna_pinyin.custom.yaml"),"# customized");
                blocked=false;
                try{Weasel.Restore(changed);}catch(IOException){blocked=true;}
                Require(blocked&&Weasel.Enabled(changed)&&File.Exists(Path.Combine(changed,"DaDa.ico")),"keep user edits");
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
                var p=new App();p.Load();
                p.win.WindowStartupLocation=WindowStartupLocation.Manual;
                p.win.Left=-25000;p.win.Top=-25000;p.win.ShowActivated=false;p.win.ShowInTaskbar=false;
                p.win.Show();p.State(false,"离线词典");
                p.Ui<ComboBox>("Shortcut").ItemsSource=p.quick;
                p.Ui<ComboBox>("Shortcut").SelectedIndex=0;
                p.Choose(0);p.input.Text="这件毛衣可以手洗吗？";
                p.Manual();
                var elapsed=Stopwatch.StartNew();
                while(p.busy&&elapsed.ElapsedMilliseconds<5000){
                    p.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    Thread.Sleep(10);
                }
                Require(p.output.Text=="Can I hand wash this sweater?"&&p.Btn("Copy").IsEnabled,"WPF manual translation");
                Shot(p.win,Path.Combine(qa,"panel.png"));
                p.Options(true);
                Shot(p.win,Path.Combine(qa,"settings.png"));
                p.win.Hide();
                int port=Int32.Parse(args[1]);
                Require(!Model.IsAllowed("glm:cloud")&&!Model.IsAllowed("a\nb"),"model filtering");
                Engine.Select(new Model(port,"fixture"));
                Engine.Selected=null;Engine.Load();
                Require(LocalAI.List(port).SequenceEqual(new[]{"fixture"}),"hide cloud models");
                Require(Engine.Selected.Port==port&&Engine.Run("status","",false).ok,"local model selection");
                Require(Engine.Run("translate-auto","A new sentence.",false).output=="一个新句子。","local model translation");
                Engine.Select(null);Engine.Load();
                Require(Engine.Selected==null,"local model disabled");
                Engine.Selected=new Model(port,"fixture");
                Weasel.InstallTo(Assets.Root,channel);
                Assets.Create(Path.Combine(Assets.Root,"dada-test-only"),new byte[0]);
                new CandidateServer(channel,(a,b,c)=>Console.WriteLine(a)).Start();
                Console.WriteLine("READY");
                Console.ReadLine();
                app.Shutdown();
                return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
