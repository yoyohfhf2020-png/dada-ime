using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
#if CHECKS
using ShortcutClipboard=DaDa.SyntheticClipboard;
#else
using ShortcutClipboard=DaDa.Native;
#endif

[assembly: AssemblyTitle("达达DaDa")]
[assembly: AssemblyProduct("达达DaDa")]
[assembly: AssemblyDescription("达达DaDa · 本地输入与翻译")]
// Framework's inbox csc does not add this attribute. Without it the runtime
// applies legacy TLS compatibility switches even on Windows with .NET 4.8.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyVersion("2.5.2.0")]
[assembly: AssemblyFileVersion("2.5.2.1")]

namespace DaDa {
    sealed partial class App {
        const string Name="达达DaDa";
        const string Identifier="DaDa.Input.Desktop.2";
        internal const string Instance=@"Local\"+Identifier;
        readonly string[] actions={"translate-auto","to-english","s2t","t2s"};
        readonly string[] labels={"中英互译","译成英文","简体转繁体","繁体转简体"};
        readonly string[] quick={"Alt + /","Alt + Y","Ctrl + Alt + /","关闭"};
        readonly Dictionary<int,int> keys=new Dictionary<int,int>();
        readonly DispatcherTimer dismiss=new DispatcherTimer();
        readonly DispatcherTimer refresh=new DispatcherTimer();
        readonly string setting=Path.Combine(Assets.Folder,"shortcuts.txt");
        Window win,toast;
        TextBox input,output;
        Button[] tabs;
        Preferences cfg;
        Freshness clock;
        IntPtr hwnd;
        int current=0, maxChars, seconds, shortIndex=3, shortId=71;
        bool busy, statusPending, quitting, activeSource, setKeys, quiet, cleaned;
        string pendingCopy;
        T Ui<T>(string id) where T:class {return win.FindName(id) as T;}
        TextBlock Txt(string id) {return Ui<TextBlock>(id);}
        Button Btn(string id){return Ui<Button>(id);}
        static Brush Color(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
        static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
        static BitmapImage Logo(int width) {
            var b=new BitmapImage();
            using(var stream=Resource("DA.png")){
                b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; b.DecodePixelWidth=width;
                b.StreamSource=stream; b.EndInit(); b.Freeze();
            }
            return b;
        }
        static int MainError(string reason) {
            MessageBox.Show(reason,Name,MessageBoxButton.OK,MessageBoxImage.Warning);
            return 1;
        }
        [STAThread] public static int Main(string[] args) {
#if CHECKS
            return Check(args);
#else
            if(args.Length==1&&args[0]=="--install-machine")return Setup.Elevated(false);
            if(args.Length==1&&args[0]=="--remove-machine")return Setup.Elevated(true);
            if(args.Length==1&&args[0]=="--uninstall")return Setup.Uninstall();
            if(args.Length==1&&args[0]=="--check-deepseek")return ApiClient.CheckDeepSeekTransport();
            if(args.Length==1&&args[0]=="--self-test"){
                try{
                    if(!ApiClient.ModernTlsDefaults)return 7;
                    Assets.Folder=Path.Combine(Path.GetTempPath(),"DaDaIME-check-"+Guid.NewGuid().ToString("N"));
                    if(Engine.Run("translate-auto","你好",false).output!="Hello")return 2;
                    if(Engine.Run("t2s","網絡",false).output!="网络")return 3;
                    Assets.Root=Path.Combine(Assets.Folder,"Rime");
                    Keyboard.Extract(Path.Combine(Assets.Folder,"Keyboard"));
                    Weasel.InstallTo(Assets.Root,"DaDa_1234abcd");
                    if(Weasel.InputScript(Assets.Root,true)!='T'||Weasel.InputScript(Assets.Root,true)!='S')return 5;
                    Weasel.Restore(Assets.Root);
                    var checkApp=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var checkPanel=new App();
                    checkPanel.Load();
                    checkPanel.RenderProfile(ImeState.Missing);
                    checkPanel.Welcome();
                    checkPanel.Options(true);
                    checkPanel.inspect=root=>ImeState.Ready;
                    checkPanel.OpenTools();
                    if(checkPanel.Ui<Grid>("ToolsPage").Visibility!=Visibility.Visible)return 8;
                    checkPanel.OpenApi();
                    if(checkPanel.EditingProvider.Id!="deepseek"||ApiSettings.Active!=null)return 6;
                    checkPanel.Options(false);
                    checkApp.Shutdown();
                    return 0;
                }catch{return 4;}
            }
            Native.SetCurrentProcessExplicitAppUserModelID(Identifier);
            // Older keyboard clients can still be loaded in open applications.
            // A normal right click always opens the main page. A selection
            // from an already-open legacy menu only focuses its own control.
            bool background=BackgroundRequest(args);
            string choice=LegacyChoice(args);
            bool installed=args.Contains("--installed")||args.Contains("--upgraded");
            if(Setup.Administrator())return MainError("请用普通方式启动达达。安装和卸载时会单独请求管理员权限。");
            if(!Keyboard.IsInstalledCopy()&&Keyboard.Installed()!=null){
                try{Keyboard.Run(Keyboard.Installed(),Keyboard.Client,background?"--background":choice??"--panel").Dispose();return 0;}
                catch{return MainError("无法打开已安装的达达，请检查安装目录。");}
            }
            if(!background&&!installed&&args.Length==0){
                // A previous panel would consume the single-instance signal and
                // hide the upgrade. Only an idle, verified copy can hand off.
                try{
                    var previous=Keyboard.Previous();
                    if(previous!=null&&Keyboard.Active(previous,Keyboard.Client)&&
                       Setup.Inspect()==ImeState.Update&&!Setup.ClosePanel()){
                        return MainError("旧版达达有未完成的操作或文字。请先保存内容，从旧版设置页底部退出后台或面板，再打开新版。");
                    }
                }catch{return MainError("暂时无法确认旧版达达状态，请先保存内容并退出旧版面板。");}
            }
            if(installed||args.Contains("--installed-background")){
                for(int i=0;i<120;i++){
                    Mutex original;
                    if(!Mutex.TryOpenExisting(Instance,out original))break;
                    original.Dispose();
                    Thread.Sleep(50);
                }
            }
            bool fresh;
            using(var guard=new Mutex(true,Instance,out fresh)){
                if(!fresh){
                    if(!background&&!Wake(choice))return MainError("达达正在启动或旧版仍在运行。请稍后重试。若已打开旧版，请先保存文字并退出旧版达达。");
                    return 0;
                }
                using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+".Open"))
                using(var remove=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+".Remove")){
                try {
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
                    Assets.Root=Weasel.UserRoot();
                    var panel=new App();
                    panel.Load();
                    var listener=ThreadPool.RegisterWaitForSingleObject(wake,(o,t)=>panel.win.Dispatcher.BeginInvoke(new Action(panel.ShowMain)),null,-1,false);
                    var exitListener=ThreadPool.RegisterWaitForSingleObject(remove,(o,t)=>panel.win.Dispatcher.BeginInvoke(new Action(panel.ExitForRemoval)),null,-1,false);
                    app.Exit+=(o,e)=>{listener.Unregister(null);exitListener.Unregister(null);panel.Cleanup();};
                    panel.BindLegacyChoices(app);
                    panel.Start(background,PanelRequest(args)||choice!=null);
                    if(choice!=null)panel.FocusLegacyChoice(choice);
                    if(installed){
                        if(args.Contains("--upgraded")&&panel.ime==ImeState.Ready)
                            panel.Txt("Hint").Text="已升级至 "+Keyboard.Version+"。左键 DA 切换中英文，右键打开主面板。";
                        else panel.Welcome();
                    }
                    app.Run();
                    return 0;
                } catch(Exception ex) {
                    return MainError("达达DaDa 启动遇到问题。请确认项目文件和配置完整。\n"+ex.Message);
                }
                }
            }
#endif
        }
        static bool BackgroundRequest(string[] args){
            return args.Contains("--background")||args.Contains("--installed-background")||
                args.Contains("--tray")||args.Contains("--installed-tray");
        }
        static bool PanelRequest(string[] args){
            return args.Contains("--panel")||args.Contains("--ime-tools");
        }
        static bool Wake(string choice){
            for(int n=0;n<20;n++){
                EventWaitHandle signal;
                // Before 2.5.0 the .Open event only showed the old panel and
                // silently swallowed the user's attempt to run an installer.
                EventWaitHandle compatible;
                if(EventWaitHandle.TryOpenExisting(Instance+".Remove",out compatible))using(compatible){
                    if(EventWaitHandle.TryOpenExisting(Instance+".Open"+choice,out signal))using(signal)return signal.Set();
                }
                Thread.Sleep(50);
            }
            return false;
        }
        void Load() {
            cfg=Engine.Load();
            maxChars=2000;
            seconds=10;
            using(var stream=Resource("Panel.xaml")) win=(Window)XamlReader.Load(stream);
            win.Icon=Logo(64);
            Ui<Image>("Logo").Source=Logo(96);
            input=Ui<TextBox>("Input"); output=Ui<TextBox>("Output");
            tabs=new[]{Btn("Auto"),Btn("English"),Btn("S2T"),Btn("T2S")};
            for(int i=0;i<tabs.Length;i++) {
                int j=i; tabs[i].Click+=(o,e)=>Choose(j);
            }
            input.TextChanged+=(o,e)=> ResetOutput();
            input.GotKeyboardFocus+=(o,e)=>Ui<Border>("Editor").BorderBrush=Color("#6A96FC");
            input.LostKeyboardFocus+=(o,e)=>Ui<Border>("Editor").BorderBrush=Color("#D3DFF1");
            Btn("Close").Click+=(o,e)=>Hide();
            Btn("Minimize").Click+=(o,e)=>win.WindowState=WindowState.Minimized;
            Btn("Clear").Click+=(o,e)=>{input.Clear();ResetOutput();input.Focus();};
            Btn("Run").Click+=(o,e)=>Manual();
            Btn("Paste").Click+=(o,e)=>{
                try {string v=Clipboard.GetText();if(v.Length==0){Message("剪贴板里没有文字",true);return;}input.Text=v;input.Focus();input.CaretIndex=v.Length;}
                catch {Message("剪贴板正忙，请重试",true);}
            };
            Btn("Copy").Click+=(o,e)=>Copy();
            Btn("Server").Click+=(o,e)=>{Options(true);CheckService();};
            Btn("Help").Click+=(o,e)=>Options(Ui<Border>("Options").Visibility!=Visibility.Visible);
            Btn("Quit").Click+=(o,e)=>{
                if(installing||busy||apiPending){Notify("操作尚未完成","请在操作结束后再退出后台。",false);return;}
                if(Confirm("退出后台将暂停 AI 翻译和快捷键，面板中的文字也会清空。拼音输入仍可使用。\n\n若只想隐藏面板，请取消后点右上角的关闭按钮。仍要退出吗？"))Quit();
            };
            BindApi();BindSetup();
            Ui<Grid>("Header").MouseLeftButtonDown+=(o,e)=> {if(e.ButtonState==MouseButtonState.Pressed)win.DragMove();};
            win.PreviewKeyDown+=(o,e)=>{
                if(e.Key==Key.Escape){
                    if(installing){e.Handled=true;return;}
                    if(Ui<Grid>("ToolsPage").IsVisible)Options(false);
                    else if(Ui<Grid>("ApiPage").IsVisible)Options(true);
                    else if(Ui<Grid>("Welcome").IsVisible||Ui<Border>("Options").IsVisible) Options(false); else Hide();
                    e.Handled=true;
                } else if(e.Key==Key.Return && System.Windows.Input.Keyboard.Modifiers==ModifierKeys.Control && Ui<Grid>("Body").IsVisible){
                    Manual(); e.Handled=true;
                }
            };
            win.Closing+=(o,e)=>{if(!quitting){e.Cancel=true;Hide();}};
            dismiss.Tick+=(o,e)=>{dismiss.Stop();if(toast!=null)toast.Hide();};
            refresh.Interval=TimeSpan.FromSeconds(20);
            refresh.Tick+=(o,e)=>{if(win.IsVisible && win.WindowState!=WindowState.Minimized)CheckService();};
            Choose(0);
            Txt("Guide").Text="复制文字后 "+seconds+" 秒内按快捷键，译文会替换剪贴板内容。看到完成提示后按 Ctrl + V 粘贴。";
        }
        void Start(bool hidden,bool main=false) {
            quiet=hidden;
            hwnd=new WindowInteropHelper(win).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(Hook);
            clock=new Freshness(ShortcutClipboard.GetClipboardSequenceNumber(),seconds);
            activeSource=Native.AddClipboardFormatListener(hwnd);
            // This window handle stays alive while hidden. It receives the
            // existing hotkey and clipboard messages without a tray icon.
            Configure();
            ConnectPipe();
            quiet=false;
            refresh.Start();
            if(!hidden)Present(main);
            if(Keyboard.IsInstalledCopy())StartKeyboard();
        }
        async void StartKeyboard(){
            try{await Task.Run(()=>Keyboard.Start());}
            catch{Notify("输入服务启动失败","请从达达主面板进入「输入法设置」，点「重启输入服务」。",true);}
        }
        void Configure() {
            var lines=new List<string>();
            int conflict=0;
            for(int i=0;i<actions.Length;i++){
                string spec;
                if(!cfg.hotkeys.TryGetValue(actions[i],out spec)) spec="";
                bool ok=Native.Register(hwnd,41+i,spec);
                if(ok)keys[41+i]=i; else conflict++;
                lines.Add(labels[i]+"     "+String.Join(" + ",spec.Split('+').Select(k=>k.Length==1?k.ToUpperInvariant():System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(k)))+(ok?"":"  ·  未注册"));
            }
            Txt("Keys").Text=String.Join("\n",lines);
            var combo=Ui<ComboBox>("Shortcut");
            combo.ItemsSource=quick;
            int target=0;
            try { if(File.Exists(setting)){
                string saved=File.ReadLines(setting).LastOrDefault();
                int found=Array.IndexOf(quick,saved);
                if(found>=0)target=found;
            }}catch {}
            combo.SelectionChanged+=(o,e)=>{if(!setKeys && combo.SelectedIndex>=0)SetShortcut(combo.SelectedIndex,true);};
            SetShortcut(target,false);
            if(conflict>0)Notify("有快捷键未能注册","请关闭旧版助手或在设置里查看冲突",true);
            if(!activeSource)Notify("无法跟踪复制时间","快捷翻译暂停，请使用面板",true);
        }
        void SetShortcut(int index,bool save) {
            int next=shortId==71?72:71;
            if(index!=shortIndex){
                if(index!=3 && !Native.Register(hwnd,next,quick[index])) {
                    Notify("快捷键已被占用","请在设置里选择另一组按键",true);
                } else {
                    if(shortIndex!=3)Native.UnregisterHotKey(hwnd,shortId);
                    shortId=next;shortIndex=index;
                    if(save)try{
                        Directory.CreateDirectory(Path.GetDirectoryName(setting));
                        File.AppendAllText(setting,quick[index]+Environment.NewLine);
                    }catch{Notify("快捷键本次有效","设置未能保存到本机",true);}
                }
            }
            setKeys=true;Ui<ComboBox>("Shortcut").SelectedIndex=shortIndex;setKeys=false;
            Txt("QuickKey").Text=shortIndex==3?"Ctrl + Enter":quick[shortIndex];
            Txt("QuickHint").Text=shortIndex==3?"在面板中处理文字":"复制后快速翻译";
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
            if(msg==0x031D && clock!=null) clock.Observe(ShortcutClipboard.GetClipboardSequenceNumber(),Stopwatch.GetTimestamp());
            if(msg==0x0312){
                int id=w.ToInt32(),action;
                if(id==shortId && shortIndex!=3)action=0;
                else if(!keys.TryGetValue(id,out action))return IntPtr.Zero;
                handled=true;win.Dispatcher.BeginInvoke(new Action(()=>Quick(action)));
            }
            return IntPtr.Zero;
        }
        void Cleanup(){
            if(cleaned)return;cleaned=true;
            refresh.Stop();dismiss.Stop();
            if(hwnd!=IntPtr.Zero){
                foreach(var id in keys.Keys)Native.UnregisterHotKey(hwnd,id);
                if(shortIndex!=3)Native.UnregisterHotKey(hwnd,shortId);
                if(activeSource)Native.RemoveClipboardFormatListener(hwnd);
            }
        }
        bool Idle(){
            return !installing&&!busy&&!apiPending&&input.Text.Length==0&&output.Text.Length==0&&
                pendingCopy==null&&Ui<Grid>("ApiPage").Visibility!=Visibility.Visible;
        }
        void ExitForRemoval(){
            if(Idle())Quit();
        }
        void Handoff(bool migrated){
            if(!Idle()||Keyboard.IsInstalledCopy()||ime!=ImeState.Ready)return;
            try{
                string dir=Keyboard.Installed();
                if(dir==null)return;
                using(var next=Keyboard.Run(dir,Keyboard.Client,!win.IsVisible?"--installed-background":migrated?"--upgraded":"--installed")){
                    if(next!=null)Quit();
                }
            }catch{Txt("RimeStatus").Text="安装已完成。下次请从开始菜单打开达达。";}
        }
        void Quit(){
            if(installing){Notify("正在更新输入法","请在操作完成后退出",false);return;}
            quitting=true;Cleanup();Application.Current.Shutdown();
        }
        void Hide(){
            LeaveApi();
            win.Hide();
        }
        bool firstOpen=true;
        void ShowMain(){Present(true);}
        void Present(bool main){
            quiet=false;
            win.Show();win.WindowState=WindowState.Normal;
            if(win.ShowActivated)win.Activate();
            OpenPage(main);
            CheckService();
        }
        void OpenPage(bool main=false){
            if(installing)return;
            bool welcome=firstOpen||Ui<Grid>("Welcome").IsVisible;
            firstOpen=false;
            ProfileStatus();
            if(!main&&welcome&&ime!=ImeState.Ready&&pendingCopy==null){
                Welcome();
                return;
            }
            Options(false);
            if(pendingCopy!=null && !busy) {
                output.Text=pendingCopy;pendingCopy=null;
                Txt("OutputTitle").Text="待复制的快捷处理结果";
                Btn("Copy").IsEnabled=true;Txt("CopyLabel").Text="复制";
                Message("剪贴板发生了变化，结果仅显示在这里",false);
            }
            input.Focus();
        }
        void Options(bool state){
            LeaveApi();
            Ui<Grid>("ToolsPage").Visibility=Visibility.Collapsed;
            Ui<Grid>("Welcome").Visibility=Visibility.Collapsed;
            Ui<Grid>("Footer").Visibility=Visibility.Visible;
            Btn("Setup").Visibility=Btn("Server").Visibility=state?Visibility.Collapsed:Visibility.Visible;
            Ui<Border>("Options").Visibility=state?Visibility.Visible:Visibility.Collapsed;
            Ui<Grid>("Body").Visibility=state?Visibility.Collapsed:Visibility.Visible;
            Btn("Help").Content=state?"返回面板":"翻译与快捷键";
            if(!state){RenderScript();if(input.Text.Length==0&&output.Text.Length==0&&!busy)ResetOutput();input.Focus();}
            else {
                if(!installing)ProfileStatus();
                Ui<ScrollViewer>("SettingsScroll").ScrollToTop();
            }
        }
        void Choose(int i){
            if(busy)return;
            for(int j=0;j<tabs.Length;j++) {
                tabs[j].Background=Color(i==j?"#FFFFFF":"Transparent");
                tabs[j].Foreground=Color(i==j?"#1147D9":"#4F617C");
                tabs[j].FontWeight=i==j?FontWeights.SemiBold:FontWeights.Normal;
                tabs[j].BorderBrush=Color(i==j?"#DBE4F1":"Transparent");
            }
            current=i;
            Txt("Hint").Text=i<2?"输入或粘贴文字，试试「你好」":"输入或粘贴要转换的文字";
            ResetOutput();
        }
        void Message(string message,bool bad) {
            Txt("Caption").Text=message;Txt("Caption").Foreground=Color(bad?"#B23E34":"#617592");
        }
        void ResetOutput(){
            output.Clear();Btn("Copy").IsEnabled=false;Txt("CopyLabel").Text="复制";
            Txt("Action").Text=current<2?"翻译":"转换";
            Txt("OutputTitle").Text=current<2?"译文":"转换结果";
            Txt("Hint").Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            int count=input.Text.Length;
            for(int j=1;j<input.Text.Length;j++) if(char.IsSurrogatePair(input.Text,j-1)) count--;
            Txt("Count").Text=count+" / "+maxChars;
            Txt("Count").Foreground=Color(count>maxChars?"#C03836":"#71819B");
            Btn("Run").IsEnabled=!busy && count<=maxChars;
            var api=ApiSettings.Active;
            string tip=api!=null?"词典优先 · "+api.Source.Name+" API  ·  Ctrl + Enter 翻译":
                Engine.Selected==null?"Ctrl + Enter 翻译  ·  长句可配置翻译 API 或本机 AI":"本机 AI  ·  Ctrl + Enter 翻译";
            Message(current<2?tip:"本机离线转换  ·  Ctrl + Enter 转换",false);
        }
        void State(bool online,string title) {
            Txt("Status").Text=title;
            Ui<System.Windows.Shapes.Ellipse>("Dot").Fill=Color(online?"#149067":"#8A9AB2");
            Btn("Server").ToolTip=online?"本机模型已连接 · 查看设置":"配置翻译 API 与本机模型";
        }
        async void CheckService(){
            if(quitting)return;
            var api=ApiSettings.Active;
            if(api!=null){
                // Never poll billable services on startup or from the periodic UI timer.
                Txt("Status").Text="API 已启用";
                Ui<System.Windows.Shapes.Ellipse>("Dot").Fill=Color("#245BF3");
                Btn("Server").ToolTip=api.Source.Name+" · "+api.ModelId+" · 查看设置";
                return;
            }
            if(statusPending||busy)return;
            var expected=Engine.Selected;
            if(expected==null){State(false,"离线词典");return;}
            statusPending=true;
            var result=await Task.Run(()=>Engine.Run("status","",false));
            if(Engine.Selected==expected&&ApiSettings.Active==null)State(result.ok,result.ok?"本机 AI 在线":"AI 未连接");
            statusPending=false;
        }
        bool canRun=true;
        void SetBusy(bool value){
            busy=value;
            foreach(var button in tabs) button.IsEnabled=!value;
            input.IsReadOnly=value;
            if(value){canRun=Btn("Run").IsEnabled;Btn("Run").IsEnabled=false;}else Btn("Run").IsEnabled=canRun;
            Btn("Paste").IsEnabled=!value; Btn("Clear").IsEnabled=!value;
        }
        async void Manual(){
            if(busy || !Btn("Run").IsEnabled)return;
            if(String.IsNullOrWhiteSpace(input.Text)){Message("请先输入文字",true);input.Focus();return;}
            ResetOutput();SetBusy(true);
            var original=input.Text;int i=current;
            Txt("Action").Text="处理中";
            Message(i<2?"正在翻译…":"正在离线转换…",false);
            var result=await Task.Run(Engine.Prepare(actions[i],original,false));
            SetBusy(false);Txt("Action").Text=i<2?"翻译":"转换";
            RenderAnswer(result);
        }
        void RenderAnswer(Answer a){
            if(a.ok) {
                output.Text=a.output; output.ScrollToHome(); Btn("Copy").IsEnabled=true;
                Message(a.engine+"   /   "+(a.latency_ms<1000?a.latency_ms+" ms":(a.latency_ms/1000.0).ToString("0.0")+" 秒"),false);
                if(a.engine=="本机 AI"&&Engine.Selected!=null&&ApiSettings.Active==null)State(true,"本机 AI 在线");
            } else {Message(a.Problem(),true);}
        }
        void Copy(){
            if(output.Text.Length==0)return;
            uint stamp;
            if(Native.TryWrite(hwnd,output.Text,null,out stamp)){
                clock.Own(stamp);Txt("CopyLabel").Text="已复制";
            }else Message("剪贴板暂时不可用，请重试",true);
        }
        async void Quick(int index){
            if(index<2&&Ui<Grid>("ApiPage").IsVisible){
                Notify("设置密钥期间暂停快捷翻译","请先返回翻译面板或收起设置",false);return;
            }
            if(busy){Notify("正在处理上一段文字","请稍等片刻",false);return;}
            uint captured=ShortcutClipboard.GetClipboardSequenceNumber();
            if(!activeSource || !clock.Allows(captured,Stopwatch.GetTimestamp())) {
                Notify("请先复制一段新文字","按 Ctrl + C 后 "+seconds+" 秒内使用快捷键",true);return;
            }
            string source;
            try {source=ShortcutClipboard.ReadText();}
            catch {Notify("剪贴板正忙","请稍后重试",true);return;}
            if(String.IsNullOrWhiteSpace(source)||ShortcutClipboard.GetClipboardSequenceNumber()!=captured){
                Notify("没有读到可用文字","请重新复制后再试",true);return;
            }
            if(source.Length>maxChars*2){Notify("内容过长","请分段复制后再试",true);return;}
            quiet=false;
            SetBusy(true);
            if(index<2)Notify("正在翻译","请等待完成提示",false);
            var result=await Task.Run(Engine.Prepare(actions[index],source,false,true));
            SetBusy(false);
            if(!result.ok){Notify(labels[index]+"未完成",result.Problem(),true);return;}
            uint stamp;
            if(!ShortcutClipboard.TryWrite(hwnd,result.output,captured,out stamp)) {
                pendingCopy=result.output;
                Notify("已保留当前剪贴板","右键 DA 或从开始菜单打开达达，查看结果",true);return;
            }
            clock.Own(stamp);Notify(labels[index]+"完成","按 Ctrl + V 粘贴结果",false);
        }
        void Post(string title,string detail,bool error){
            win.Dispatcher.BeginInvoke(new Action(()=>{quiet=false;Notify(title,detail,error);}));
        }
        void Notify(string title,string detail,bool error){
            if(quiet || quitting)return;
            if(toast==null){
                toast=new Window{Title=Name,ShowActivated=false,ShowInTaskbar=false,Topmost=true,
                    AllowsTransparency=true,Background=Brushes.Transparent,WindowStyle=WindowStyle.None,
                    Focusable=false,IsHitTestVisible=false,ResizeMode=ResizeMode.NoResize,Width=338,Height=102};
                toast.SourceInitialized+=(o,e)=>{
                    var handle=new WindowInteropHelper(toast).Handle;
                    Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000000|0x80|0x20);
                };
            }
            var mark=new Image{Source=Logo(72),Width=35,Height=35,Margin=new Thickness(0,0,13,0)};
            var group=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            group.Children.Add(new TextBlock{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=15,FontWeight=FontWeights.SemiBold,
                Foreground=Color(error?"#B74138":"#162748"),Text=title});
            group.Children.Add(new TextBlock{FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=12,Foreground=Color("#556A85"),
                Text=detail,Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap,MaxWidth=234});
            var panel=new DockPanel{LastChildFill=true};
            panel.Children.Add(mark);panel.Children.Add(group);
            toast.Content=new Border{Background=Brushes.White,BorderBrush=Color("#DBE5F4"),BorderThickness=new Thickness(1),
                Margin=new Thickness(11),Padding=new Thickness(15,7,11,7),CornerRadius=new CornerRadius(15),Child=panel,
                Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.DarkSlateBlue,Opacity=.18,BlurRadius=15,ShadowDepth=3}};
            var area=SystemParameters.WorkArea;
            toast.Left=area.Right-toast.Width-9;toast.Top=area.Bottom-toast.Height-9;
#if CHECKS
            toast.Left=-25000; toast.Top=-25000;
#endif
            if(!toast.IsVisible)toast.Show();
            dismiss.Stop();dismiss.Interval=TimeSpan.FromMilliseconds(error?4200:2350);dismiss.Start();
        }
    }
}
