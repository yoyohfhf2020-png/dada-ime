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
    // Shortcut tests use only process-local text, never the Windows clipboard.
    static class SyntheticClipboard {
        internal static string Text="";
        static uint stamp=1;
        internal static uint GetClipboardSequenceNumber(){return stamp;}
        internal static string ReadText(){return Text;}
        internal static void Copy(string value){Text=value;stamp++;}
        internal static bool TryWrite(IntPtr hwnd,string value,uint? expected,out uint next){
            if(stamp!=expected){next=stamp;return false;}
            Copy(value);
            next=stamp;
            return true;
        }
    }

    sealed partial class App {
        static void Require(bool yes,string test){
            if(!yes)throw new Exception("FAIL "+test);
            Console.WriteLine("PASS "+test);
        }
        static void PreviousProfile(string root,string channel,string version){
            var files=new[]{"DaDa.ico","DaDa.channel",@"lua\dada.lua","luna_pinyin.custom.yaml",
                "luna_pinyin_simp.custom.yaml","default.custom.yaml","weasel.custom.yaml"}.ToList();
            if(version!="2.1.0")files.AddRange(new[]{"dada_wanxiang.dict.yaml","dada_wanxiang.schema.yaml"});
            var record=new System.Text.StringBuilder().AppendLine(Guid.NewGuid().ToString("N"));
            foreach(string name in files){
                string content="managed "+version;
                if(name=="DaDa.channel")content=channel;
                if(name=="luna_pinyin.custom.yaml"&&version=="2.4.1")content="patch:\n  \"dada/input_version\": 2\n";
                byte[] bytes=Assets.Utf8.GetBytes(content);
                Assets.Create(Path.Combine(root,name),bytes);
                record.AppendLine(name+"\t"+Assets.Hash(bytes)+"\tnew");
            }
            Assets.Create(Path.Combine(root,"DaDa.profile"),Assets.Utf8.GetBytes(record.ToString()));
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
        void CheckHiddenShortcut(string original,string expected,string description){
            Btn("Close").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            string draft=input.Text,answer=output.Text;
            bool handled=false;
            activeSource=true;clock=new Freshness(SyntheticClipboard.GetClipboardSequenceNumber(),10);
            SyntheticClipboard.Copy(original);
            Hook(IntPtr.Zero,0x031D,IntPtr.Zero,IntPtr.Zero,ref handled);
            keys[41]=0;
            Hook(IntPtr.Zero,0x0312,new IntPtr(41),IntPtr.Zero,ref handled);
            var timer=Stopwatch.StartNew();
            while(timer.ElapsedMilliseconds<6000&&SyntheticClipboard.Text!=expected){
                win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Thread.Sleep(10);
            }
            Require(handled&&!busy&&!win.IsVisible&&SyntheticClipboard.Text==expected&&
                input.Text==draft&&output.Text==answer&&!cleaned,description);
            keys.Remove(41);activeSource=false;
            dismiss.Stop();if(toast!=null)toast.Hide();
        }
        static int Check(string[] args){
            try{
                Console.OutputEncoding=Assets.Utf8;
                if(args.Length==1&&args[0]=="--panel"){
                    var folder=AppDomain.CurrentDomain.BaseDirectory;
                    if(!File.Exists(Path.Combine(folder,"dada-isolated-test")))return 2;
                    Assets.Folder=Path.Combine(folder,"prefs");
                    Assets.Root=Path.Combine(folder,"Rime");
                    var fixture=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var desktop=new App();
                    desktop.inspect=root=>ImeState.Ready;desktop.Load();
                    desktop.win.WindowStartupLocation=WindowStartupLocation.Manual;
                    desktop.win.Left=-25000;desktop.win.Top=-25000;desktop.win.ShowActivated=false;desktop.win.ShowInTaskbar=false;
                    desktop.Present(PanelRequest(args));
                    desktop.win.UpdateLayout();
                    desktop.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    if(!desktop.Ui<Grid>("Body").IsVisible||!desktop.Btn("Setup").IsVisible||desktop.Ui<Grid>("ToolsPage").IsVisible)return 3;
                    Shot(desktop.win,Path.Combine(folder,"panel-"+Guid.NewGuid().ToString("N")+".png"));
                    fixture.Shutdown();
                    return 0;
                }
                if(args.Length!=2)throw new Exception("Usage: DaDa.Checks.exe NEW_DIRECTORY FIXTURE_PORT");
                string qa=Path.GetFullPath(args[0]);
                if(Directory.Exists(qa))throw new Exception("Choose a fresh directory");
                Directory.CreateDirectory(qa);
                Assets.Folder=Path.Combine(qa,"app");
                Assets.Root=Path.Combine(qa,"Rime");
                string channel="DaDa_"+Guid.NewGuid().ToString("N");
                CheckSetup(qa);
                Require(Weasel.Inspect(Assets.Root,false,false,false)==ImeState.Missing,"clean install");
                Require(Weasel.Inspect(Assets.Root,false,false,true)==ImeState.Incomplete,"block silent upgrade");
                Require(Weasel.Inspect(Assets.Root,true,false,false)==ImeState.Disabled,"disabled keyboard");
                Require(Weasel.Inspect(Assets.Root,true,null,false)==ImeState.Unknown,"unavailable TSF");
                Require(Weasel.Inspect(Assets.Root,true,true,false)==ImeState.Available,"existing keyboard");
                string original=Path.Combine(Environment.SystemDirectory,"weasel.dll");
                Require(Registration.RecognizedIcon(original,0)&&!Registration.RecognizedIcon(original,1)&&
                    !Registration.RecognizedIcon(@"C:\custom.ico",0),"keep custom Windows icons");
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
                Require(Chinese.Map("网络網絡",true)=="網絡網絡","Windows exact conversion length");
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
                Require(!File.ReadAllText(Path.Combine(prior,"luna_pinyin.custom.yaml")).Contains("\"menu/page_size\""),"keep personal page size");
                Require(Weasel.InputScript(prior)=='D'&&Weasel.InputScript(prior,true)=='T',"per-user script preference");
                Require(Weasel.Inspect(prior,true,true,false)==ImeState.Pending,"profile alone is not ready");
                Weasel.Restore(prior);
                Require(!Weasel.Enabled(prior)&&File.ReadAllText(custom)=="custom"&&new FileInfo(blank).Length==0,"restore");
                Require(Weasel.InputScript(prior)=='T',"keep preference independent of restore");
                Require(!File.Exists(Path.Combine(prior,"dada_wanxiang.dict.yaml")),"restore removes active dictionary");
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
                blocked=false;
                try{Weasel.Upgrade(changed);}catch(IOException){blocked=true;}
                Require(blocked&&Weasel.Enabled(changed)&&Directory.GetFiles(changed,"*.disabled-*").Length==0,"block upgrade of modified profile");
                var personal=Path.Combine(qa,"personal");
                var personalMode=Path.Combine(personal,"DaDa.script");
                Assets.Create(personalMode,Assets.Utf8.GetBytes("unrelated"));
                blocked=false;
                try{Weasel.InstallTo(personal,channel);}catch(IOException){blocked=true;}
                Require(blocked&&File.ReadAllText(personalMode)=="unrelated"&&!Weasel.Enabled(personal),"preserve unrelated mode file");
                string old=Path.Combine(qa,"legacy");
                PreviousProfile(old,channel,"2.1.0");
                var collision=Path.Combine(old,"dada_wanxiang.dict.yaml");
                Assets.Create(collision,Assets.Utf8.GetBytes("personal"));
                blocked=false;
                try{Weasel.Upgrade(old);}catch(IOException){blocked=true;}
                Require(blocked&&File.ReadAllText(collision)=="personal"&&Weasel.Enabled(old),"preserve dictionary on conflict");
                File.Move(collision,collision+".saved");
                Weasel.Upgrade(old);
                Require(Weasel.Channel(old)==channel&&File.Exists(collision)&&Directory.GetFiles(old,"DaDa.profile.disabled-*").Length==1,"upgrade 2.1 profile");
                var previous=Path.Combine(qa,"previous");
                PreviousProfile(previous,channel,"2.2.0");
                var userData=Path.Combine(previous,"dada_wanxiang.userdb","fixture");
                Assets.Create(userData,Assets.Utf8.GetBytes("unchanged"));
                Require(Weasel.Inspect(previous,true,true,false)==ImeState.InputUpdate,"detect prior Wanxiang input rules");
                var collisionMode=Path.Combine(previous,"DaDa.script");
                Assets.Create(collisionMode,Assets.Utf8.GetBytes("unrelated"));
                blocked=false;
                try{Weasel.Upgrade(previous);}catch(IOException){blocked=true;}
                Require(blocked&&Weasel.Enabled(previous)&&File.ReadAllText(collisionMode)=="unrelated"&&
                    File.ReadAllText(Path.Combine(previous,"dada_wanxiang.dict.yaml"))=="managed 2.2.0","rollback on upgrade conflict");
                File.Move(collisionMode,collisionMode+".saved");
                Weasel.Upgrade(previous);
                Require(Weasel.Channel(previous)==channel&&Weasel.InputScript(previous)=='D'&&File.ReadAllText(userData)=="unchanged"&&
                    Directory.GetFiles(previous,"DaDa.profile.disabled-*").Length==1&&Weasel.Inspect(previous,true,true,false)==ImeState.Pending,
                    "upgrade 2.2 profile and wait for deployment");
                Weasel.Restore(previous);
                Require(!Weasel.Enabled(previous)&&File.ReadAllText(userData)=="unchanged","restore after input upgrade");
                var rules=Path.Combine(qa,"rules-v2");
                PreviousProfile(rules,channel,"2.4.1");
                Assets.Create(Path.Combine(rules,"DaDa.script"),Assets.Utf8.GetBytes("DaDa/1:T"));
                Require(Weasel.Inspect(rules,true,true,false)==ImeState.InputUpdate,"detect 2.3 to 2.4.1 punctuation rules");
                Weasel.Upgrade(rules);
                Require(Weasel.Channel(rules)==channel&&Weasel.InputScript(rules)=='T'&&
                    Directory.GetFiles(rules,"DaDa.profile.disabled-*").Length==1&&
                    Weasel.Inspect(rules,true,true,false)==ImeState.Pending,"upgrade paging rules and retain channel and script");
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
                var p=new App();p.inspect=root=>ImeState.Missing;p.Load();
                p.win.WindowStartupLocation=WindowStartupLocation.Manual;
                p.win.Left=-25000;p.win.Top=-25000;p.win.ShowActivated=false;p.win.ShowInTaskbar=false;
                p.win.Show();p.State(false,"离线词典");
                p.OpenPage();
                Shot(p.win,Path.Combine(qa,"setup.png"));
                var preview=p.Ui<System.Windows.Controls.Primitives.UniformGrid>("CandidatePreview");
                Require(preview.Rows==1&&preview.Columns==7&&preview.Children.Count==7,"seven-candidate preview");
                Require(p.Ui<Grid>("Welcome").IsVisible&&!p.Ui<Grid>("Body").IsVisible&&
                    p.Txt("InstallStatus").Text.Contains("离线安装")&&!Directory.Exists(Assets.Root),"first launch without writes");
                p.RenderProfile(ImeState.Disabled);
                Require((string)p.Btn("Install").Content=="打开语言设置"&&p.Btn("Refresh").IsVisible,"disabled keyboard recovery");
                p.RenderProfile(ImeState.Migrate);
                Shot(p.win,Path.Combine(qa,"migration.png"));
                Require((string)p.Btn("Install").Content=="升级达达"&&p.Txt("InstallStatus").Text.Contains("保留现有词库"),"legacy keyboard migration");
                p.RenderProfile(ImeState.Update);
                Shot(p.win,Path.Combine(qa,"update.png"));
                Require((string)p.Btn("Install").Content=="升级达达"&&p.Txt("InstallStatus").Text.Contains("右键直接打开达达主面板")&&
                    p.Txt("InstallTitle").Text.Contains(Keyboard.Version),"2.5.x in-place update instructions");
                p.RenderProfile(ImeState.InputUpdate);
                Shot(p.win,Path.Combine(qa,"upgrade.png"));
                Require((string)p.Btn("Install").Content=="更新输入规则"&&p.Txt("InstallStatus").Text.Contains("翻到下一页")&&
                    p.Txt("InstallStatus").Text.Contains("标点候选"),"input update instructions");
                p.RenderProfile(ImeState.Ready);
                Shot(p.win,Path.Combine(qa,"ready.png"));
                Require(p.Txt("InstallStatus").Text.Contains("Win + 空格"),"ready instructions");
                p.Btn("Skip").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                p.OpenPage();
                Require(p.Ui<Grid>("Body").IsVisible&&!p.Ui<Grid>("Welcome").IsVisible,"translation-only session");
                Require(!p.Btn("Script").IsVisible,"no input switch in translation-only session");
                Weasel.InstallTo(Assets.Root,channel);
                p.inspect=root=>ImeState.Ready;
                p.firstOpen=true;p.OpenPage();
                Require(p.Ui<Grid>("Body").IsVisible,"configured startup");
                p.Ui<ComboBox>("Shortcut").ItemsSource=p.quick;
                p.Ui<ComboBox>("Shortcut").SelectedIndex=0;
                p.quiet=true;
                Require(BackgroundRequest(new[]{"--tray"})&&BackgroundRequest(new[]{"--background"})&&
                    !BackgroundRequest(new[]{"--panel"})&&PanelRequest(new[]{"--ime-tools"})&&PanelRequest(new[]{"--panel"}),
                    "background startup and old keyboard commands route correctly");
                Require(p.Btn("Script").IsVisible&&p.Btn("Script").IsEnabled&&
                    p.Txt("ScriptTarget").Text=="繁体","initial script controls");
                p.Btn("Script").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(Weasel.InputScript(Assets.Root)=='T'&&p.Txt("ScriptCurrent").Text=="繁体输入","panel switches to traditional");
                Require((string)p.Btn("Setup").Content=="输入法设置","single input settings entry from main");
                p.Btn("Setup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Shot(p.win,Path.Combine(qa,"traditional.png"));
                Require(p.Btn("ToolScript").IsVisible&&!p.Btn("Script").IsVisible&&
                    (string)p.Btn("ToolScript").Content=="切换为简体","settings share the main switch");
                p.Btn("ToolScript").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(Weasel.InputScript(Assets.Root)=='S'&&p.Txt("ToolState").Text.Contains("简体"),"settings switch back to simplified");
                Shot(p.win,Path.Combine(qa,"tools.png"));
                Require(p.Ui<Grid>("ToolsPage").IsVisible&&!p.Ui<Border>("Options").IsVisible&&
                    p.Btn("ToolDictionary").IsVisible&&p.Btn("ToolSync").IsVisible&&p.Btn("ToolRestart").IsVisible&&
                    p.Btn("Restore").IsVisible,"unified input settings and maintenance actions");
                p.Btn("ToolsBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(!p.Ui<Grid>("ToolsPage").IsVisible&&p.Ui<Grid>("Body").IsVisible,"settings return to main");
                p.Btn("Setup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                p.Btn("Close").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(!p.win.IsVisible&&!p.quitting&&!p.cleaned&&p.toast==null,"close hides without a secondary icon or reminder");
                p.ShowMain();
                Require(p.Ui<Grid>("Body").IsVisible&&!p.Ui<Grid>("ToolsPage").IsVisible&&
                    p.Btn("Setup").IsVisible,"right click always returns from hidden input settings to main");
                Require(LegacyChoice(new[]{"--legacy-unknown"})==null&&LegacyChoice(new[]{"--legacy-sync","extra"})==null&&
                    LegacyChoice(new[]{"--panel"})==null,"only fixed legacy menu commands are recognized");
                foreach(string name in new[]{"dictionary","deploy","sync","update","exit"}){
                    p.ShowMain();
                    string command=LegacyChoice(new[]{"--legacy-"+name});
                    string id=name=="exit"?"Quit":"Tool"+Char.ToUpperInvariant(name[0])+name.Substring(1);
                    bool executed=false;
                    RoutedEventHandler check=(o,e)=>executed=true;
                    p.Btn(id).Click+=check;
                    p.FocusLegacyChoice(command);
                    p.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    Require(LegacyChoices[command]==id&&p.Btn(id).IsVisible&&!executed&&!p.installing&&!p.quitting&&
                        (id=="Quit"?p.Ui<Border>("Options").IsVisible:
                        p.Ui<Grid>("ToolsPage").IsVisible&&p.Txt("RimeStatus").Text.Contains((string)p.Btn(id).Content)),
                        "old menu focuses the matching button without executing "+name);
                    p.Btn(id).Click-=check;
                }
                p.ShowMain();
                p.Btn("Help").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                p.win.UpdateLayout();
                p.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Require(!p.Btn("Setup").IsVisible&&p.Btn("ApiOpen").IsVisible,"translation settings separate from keyboard settings");
                p.win.Close();
                Require(!p.win.IsVisible&&!p.quitting&&!p.cleaned,"window close request keeps the application alive");
                p.ShowMain();
                p.win.WindowState=WindowState.Minimized;p.ShowMain();
                Require(p.win.WindowState==WindowState.Normal&&p.Ui<Grid>("Body").IsVisible,"right click restores minimized main panel");
                p.quiet=false;
                Require(p.Idle(),"empty panel permits installation handoff");
                p.pendingCopy="saved shortcut result";
                p.ShowMain();p.Hide();p.ShowMain();
                Require(p.output.Text=="saved shortcut result"&&p.Btn("Copy").IsEnabled&&!p.Idle(),
                    "uncollected shortcut result survives repeated right click");
                p.Choose(0);p.input.Text="这件毛衣可以手洗吗？";
                Require(!p.Idle(),"do not close a panel containing a draft");
                p.Manual();
                var elapsed=Stopwatch.StartNew();
                while(p.busy&&elapsed.ElapsedMilliseconds<5000){
                    p.win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                    Thread.Sleep(10);
                }
                Require(p.output.Text=="Can I hand wash this sweater?"&&p.Btn("Copy").IsEnabled,"WPF manual translation");
                Shot(p.win,Path.Combine(qa,"panel.png"));
                p.Hide();p.ShowMain();
                Require(p.input.Text=="这件毛衣可以手洗吗？"&&p.output.Text=="Can I hand wash this sweater?",
                    "a hidden panel preserves the current draft and translation");
                p.Options(true);
                Shot(p.win,Path.Combine(qa,"settings.png"));
                int port=Int32.Parse(args[1]);
                Require(!Model.IsAllowed("glm:cloud")&&!Model.IsAllowed("a\nb"),"model filtering");
                Engine.Select(new Model(port,"fixture"));
                Engine.Selected=null;Engine.Load();
                Require(LocalAI.List(port).SequenceEqual(new[]{"fixture"}),"hide cloud models");
                Require(Engine.Selected.Port==port&&Engine.Run("status","",false).ok,"local model selection");
                Require(Engine.Run("translate-auto","A new sentence.",false).output=="一个新句子。","local model translation");
                p.CheckHiddenShortcut("A new sentence.","一个新句子。","hidden local AI shortcut");
                p.CheckHiddenShortcut("你好","Hello","hidden offline shortcut");
                p.ShowMain();
                Engine.Select(null);Engine.Load();
                Require(Engine.Selected==null,"local model disabled");
                p.CheckApi(qa,port);
                p.win.Hide();
                Require(File.ReadLines(Path.Combine(Assets.Root,"dada_wanxiang.dict.yaml")).Count(l=>l.Contains("\t")&&!l.StartsWith("#"))==1735527,"Wanxiang Lite seven tables");
                Require(File.ReadLines(Path.Combine(Assets.Root,@"lua\dada.lua")).Count(l=>System.Text.RegularExpressions.Regex.IsMatch(l,"^[a-z]+[13]$"))==70640,
                    "Wanxiang exact English spellings");
                Assets.Create(Path.Combine(Assets.Root,"dada-test-only"),new byte[0]);
                new CandidateServer(channel,(a,b,c)=>Console.WriteLine(a)).Start();
                Console.WriteLine("READY");
                Console.ReadLine();
                if(File.Exists(Path.Combine(Assets.Root,@"build\default.yaml"))){
                    Require(Weasel.Inspect(Assets.Root,true,true,false)==ImeState.Ready,"active Wanxiang and Ctrl+Y");
                    Require(Weasel.Inspect(Assets.Root,false,false,false)==ImeState.Missing,"stale profile after uninstall");
                }
                app.Shutdown();
                return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
