using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DaDa {
    sealed partial class App {
        const string UpgradeComplete="达达已升级。左键 DA 切换中英文，右键打开主面板。关闭面板后，翻译和快捷键继续运行。";
        readonly HashSet<string> connected=new HashSet<string>();
        bool installing;
        ImeState ime;
        Func<string,ImeState> inspect=Weasel.Inspect;
        void BindSetup(){
            Btn("Script").Click+=(o,e)=>ToggleScript();
            win.Activated+=(o,e)=>RenderScript();
            Btn("Script").MouseEnter+=(o,e)=>RenderScript();
            Btn("Setup").Click+=(o,e)=>{
                if(installing)return;
                ProfileStatus();
                if(HasKeyboard)OpenTools();else Welcome();
            };
            Btn("Install").Click+=(o,e)=>{
                if(ime==ImeState.Ready){
                    Options(false);
                    if(input.Text.Length==0)Txt("Hint").Text="切到达达中文模式，试打 hello! 或 nihao.";
                }else ChangeProfile(false);
            };
            Btn("Refresh").Click+=(o,e)=>{ProfileStatus();ConnectPipe();};
            Btn("Skip").Click+=(o,e)=>Options(false);
            Btn("Enable").Click+=(o,e)=>{
                if(ime==ImeState.Pending){ProfileStatus();ConnectPipe();}
                else ChangeProfile(false);
            };
            Btn("Restore").Click+=(o,e)=>ChangeProfile(true);
            BindInputTools();
            Btn("Scan").Click+=(o,e)=>ScanModels(false);
            Btn("Pull").Click+=(o,e)=>ScanModels(true);
            Btn("Ollama").Click+=(o,e)=>{
                try{Process.Start(new ProcessStartInfo("https://ollama.com/download/windows"){UseShellExecute=true});}
                catch{Txt("ModelStatus").Text="请用浏览器打开 ollama.com/download/windows";}
            };
            Btn("Connect").Click+=(o,e)=>SaveModel(false);
            Btn("Off").Click+=(o,e)=>SaveModel(true);
            Btn("Licenses").Click+=(o,e)=>{
                try{
                    string folder=Path.Combine(Assets.Folder,"licenses-"+Keyboard.Version);
                    foreach(var name in Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n=>n.StartsWith("license.",StringComparison.Ordinal))){
                        string path=Path.Combine(folder,Path.GetFileName(name.Substring(8)));
                        if(!File.Exists(path))Assets.Create(path,Assets.Data(name));
                    }
                    Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});
                }catch{Notify("无法打开许可文件","请前往项目主页查看开源许可",true);}
            };
            ProfileStatus();
            var port=Ui<TextBox>("Port");
            var models=Ui<ComboBox>("Models");
            port.TextChanged+=(o,e)=>{models.ItemsSource=null;};
            var m=Engine.Selected;
            if(m!=null){
                port.Text=m.Port.ToString();
                models.ItemsSource=new[]{m.Id};
                models.SelectedIndex=0;
            }
            ModelStatus();
        }
        void Welcome(){
            Ui<Grid>("ToolsPage").Visibility=Visibility.Collapsed;
            LeaveApi();
            Ui<Grid>("Body").Visibility=Ui<Border>("Options").Visibility=Ui<Grid>("Footer").Visibility=Visibility.Collapsed;
            Btn("Setup").Visibility=Btn("Server").Visibility=Visibility.Collapsed;
            Ui<Grid>("Welcome").Visibility=Visibility.Visible;
            Btn("Install").Focus();
        }
        void ProfileStatus(){
            RenderProfile(inspect(Assets.Root));
        }
        void RenderScript(){
            bool ready=ime==ImeState.Ready;
            bool enabled=ready&&!installing;
            bool traditional=false;
            if(enabled){
                try{traditional=Weasel.InputScript(Assets.Root)=='T';}
                catch(IOException){enabled=false;}
                catch(UnauthorizedAccessException){enabled=false;}
            }
            string current=traditional?"繁体":"简体",target=traditional?"简体":"繁体";
            string action=enabled?"切换为"+target:"简繁暂不可用";
            string label=enabled?current+"输入":"简繁输入";
            Btn("Script").Visibility=ready&&Ui<Border>("Options").Visibility!=Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
            Txt("ScriptCurrent").Text=label;
            Txt("ScriptTarget").Text=enabled?target:"—";
            Btn("Script").ToolTip=enabled?action+"输入，从下一个词起生效":action;
            System.Windows.Automation.AutomationProperties.SetName(Btn("Script"),label+"，"+action);
            Btn("Script").IsEnabled=enabled;
            Btn("ToolScript").Visibility=ready?Visibility.Visible:Visibility.Collapsed;
            Btn("ToolScript").Content=action;
            Btn("ToolScript").IsEnabled=enabled;
            Txt("ToolState").Text=ready?"达达DaDa · 万象拼音    "+label:"达达DaDa · 输入设置";

        }
        void ToggleScript(){
            if(ime!=ImeState.Ready||installing)return;
            try{
                char mode=Weasel.InputScript(Assets.Root,true);
                if(!win.IsActive)Notify("已切换为"+(mode=='T'?"繁体":"简体")+"输入","从下一个词起生效",false);
            }catch(IOException){Notify("简繁设置未保存","请检查达达配置后重试",true);}
             catch(UnauthorizedAccessException){Notify("简繁设置未保存","请检查 Rime 用户目录权限",true);}
            finally{RenderScript();}
        }
        void RenderButtons(){
            foreach(var id in new[]{"Enable","Restore","Install","Refresh","Skip","Setup"}.Concat(ToolActions))Btn(id).IsEnabled=!installing;
            RefreshApiSummary();
            RenderScript();
        }
        void RenderProfile(ImeState state){
            ime=state;
            string title,action,detail;
            switch(state){
                case ImeState.Missing:
                    title="安装达达输入法";action="安装达达";
                    detail="离线安装万象拼音和翻译面板，保留现有输入法。添加中文键盘和登录启动项需要管理员授权。左键 DA 切换中英文，右键打开主面板。";
                    break;
                case ImeState.Migrate:
                    title="升级到达达统一版";action="升级达达";
                    detail="保留现有词库、输入方案和简繁偏好。升级后，左键 DA 切换中英文，右键打开达达主面板。";
                    break;
                case ImeState.Update:
                    title="升级达达至 "+Keyboard.Version;action="升级达达";
                    detail="修复右键 DA 仍显示旧菜单的问题。左键切换中英文，右键直接打开达达主面板。输入法设置从主面板进入，现有词库和设置会保留。";
                    break;
                case ImeState.Incomplete:
                    title="需要确认现有键盘";action="查看升级说明";
                    detail="发现其他版本、个人图标或不完整的安装记录。为保护已有配置，已暂停自动安装。请查看升级说明。";
                    break;
                case ImeState.Disabled:
                    title="在 Windows 中启用达达";action="打开语言设置";
                    detail="请在中文的语言选项中添加「达达DaDa」键盘，然后返回这里点「重新检测」。";
                    break;
                case ImeState.Available:
                    title="启用达达拼音方案";action="启用达达方案";
                    detail="达达键盘已安装。接下来会添加万象拼音、简繁方案和英文候选，保留已有的方案列表和主题。";
                    break;
                case ImeState.Legacy:
                    title="为达达添加万象拼音";action="添加万象拼音";
                    detail="升级将存档旧配置，增加万象拼音词库、英文候选和标点候选。原有简繁方案和用户词库会保留。";
                    break;
                case ImeState.InputUpdate:
                    title="更新达达输入规则";action="更新输入规则";
                    detail="每行最多 7 个候选，按 - 翻到上一页，按 = 翻到下一页。\n保留标点候选，按 / 后用空格选半角斜杠。\n升级会存档旧配置，保留用户词库和简繁偏好。";
                    break;
                case ImeState.Pending:
                    title="万象拼音还未生效";action="输入法设置";
                    detail="打开「输入法设置」重新部署。如有个人方案列表，请在「方案与外观」勾选「达达DaDa · 万象拼音」。";
                    break;
                case ImeState.Ready:
                    title="输入法已就绪";action="重新部署";
                    detail="按 Win + 空格选「达达DaDa」，按 F4 选择万象拼音。左键 DA 切换中英文，右键打开主面板。";
                    break;
                default:
                    title="暂时无法检测输入法";action="重新检测";
                    detail="无法确认 Windows 键盘或方案状态。请检查达达安装和用户资料目录权限后重试。";
                    break;
            }
            Txt("InstallTitle").Text=title;
            Ui<StackPanel>("SwitchHint").Visibility=state==ImeState.Missing||state==ImeState.Migrate||state==ImeState.Update?Visibility.Visible:Visibility.Collapsed;
            Txt("RimeStatus").Foreground=Color("#476183");
            Txt("RimeStatus").Text=detail;
            Btn("Enable").Content=state==ImeState.Pending?"重新检测":action;
            Btn("Enable").Visibility=HasKeyboard&&state!=ImeState.Ready?Visibility.Visible:Visibility.Collapsed;
            Btn("Setup").Content=HasKeyboard?"输入法设置":(state==ImeState.Migrate||state==ImeState.Update)?"升级达达":"安装输入法";
            Btn("Install").Content=state==ImeState.Ready?"试打拼音":action;
            Btn("Skip").Content=state==ImeState.Ready?"打开翻译面板":"先用翻译面板";
            Btn("Restore").Visibility=HasKeyboard&&Weasel.Enabled(Assets.Root)?Visibility.Visible:Visibility.Collapsed;
            Btn("Refresh").Visibility=state==ImeState.Disabled||state==ImeState.Incomplete||state==ImeState.Pending
                ?Visibility.Visible:Visibility.Collapsed;
            RenderButtons();
        }
        void ConnectPipe(){
            if(!Weasel.Enabled(Assets.Root))return;
            try{
                string channel=Weasel.Channel(Assets.Root);
                if(connected.Contains(channel))return;
                new CandidateServer(channel,Post,()=>Weasel.Enabled(Assets.Root)&&Weasel.Channel(Assets.Root)==channel).Start();
                connected.Add(channel);
            }catch{Txt("RimeStatus").Text="候选通道未能连接，请退出并重新启动达达。";}
        }
        bool Confirm(string question){
            return MessageBox.Show(win,question,Name,MessageBoxButton.OKCancel,MessageBoxImage.Information,MessageBoxResult.Cancel)==MessageBoxResult.OK;
        }
        async void ChangeProfile(bool restore){
            if(installing)return;
            var previous=ime;
            if(!restore&&ime==ImeState.Pending){OpenTools();return;}
            installing=true;
            string message=null;
            bool installedNow=false;
            try{
                Assets.Root=Weasel.UserRoot();
                ProfileStatus();
                if(!restore&&(previous!=ime||ime==ImeState.Unknown))return;
                if(!restore&&(ime==ImeState.Disabled||ime==ImeState.Incomplete)){
                    string url=ime==ImeState.Disabled?"ms-settings:regionlanguage":Registration.Project+"/blob/main/docs/guide.md";
                    Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                    return;
                }
                var root=Assets.Root;
                if(!restore&&(ime==ImeState.Missing||ime==ImeState.Migrate||ime==ImeState.Update)){
                    await Task.Run(()=>Weasel.Preflight(root));
                    string old=ime==ImeState.Update?Keyboard.Previous():null;
                    if(ime==ImeState.Update&&old==null)throw new IOException("请重新检测现有版本。");
                    string from=Keyboard.PreviousVersion(old);
                    string change=ime==ImeState.Update?
                        (from==Keyboard.Version?"更新达达 "+from+" 预览版，修复旧菜单关闭后的面板焦点。":
                        "将达达 "+from+" 更新至 "+Keyboard.Version+"，修复旧窗口的 DA 右键菜单。"):
                        ime==ImeState.Migrate?
                        "将现有 0.17.4 输入服务、键盘图标和开始菜单整合到达达。卸载时可恢复之前的安装。":
                        "为这台电脑添加达达中文键盘和万象拼音。";
                    if(!Confirm(change+"\n\n达达将随 Windows 登录启动。保留其他输入法和现有词库。请先完成正在输入的文字，再允许管理员操作。"))return;
                    Txt("RimeStatus").Text="正在安装达达输入组件，请在 Windows 的确认窗口中允许安装…";
                    int result=await Task.Run(()=>Keyboard.Elevate("--install-machine"));
                    if(result!=0)throw new IOException(Setup.Failure(result));
                    installedNow=true;
                    if(old!=null)await Task.Run(()=>Keyboard.StopPreviousHost());
                    Assets.Root=Weasel.UserRoot();
                    if(!Keyboard.Same(root,Assets.Root))throw new IOException("用户资料目录已改变，请重新检测。");
                    try{Setup.UserShortcut(false);}catch{message="达达已安装，旧版面板快捷方式仍保留。";}
                    ProfileStatus();
                    if(!HasKeyboard)throw new IOException("请重新打开达达，确认 Windows 输入法安装结果。");
                    if(ime==ImeState.Disabled){await Task.Run(()=>Keyboard.Start());return;}
                }
                if(restore){
                    if(!Confirm("将达达添加的配置改名存档，恢复原来的空文件并重新部署。达达键盘和用户词库会保留。继续吗？"))return;
                    await Task.Run(()=>Weasel.Restore(root));
                }else if(ime==ImeState.Legacy||ime==ImeState.InputUpdate){
                    string change=ime==ImeState.Legacy?"添加万象拼音并更新输入规则":"更新候选数量、翻页和标点规则";
                    if(!installedNow&&!Confirm("将旧版达达配置存档，"+change+"并重新部署？\n\n"+root+"\n\n原有用户词库会保留。发现个人修改时将停止升级。"))return;
                    Txt("RimeStatus").Text="正在存档配置并更新输入规则…";
                    await Task.Run(()=>Weasel.Upgrade(root));
                }else if(!Weasel.Enabled(root)){
                    if(!installedNow&&!Confirm("在以下 Rime 目录添加万象拼音词库、达达简繁方案、翻译组件和蓝白主题，并重新部署？\n\n"+root+"\n\n已有的方案列表和主题会保留。拼音补丁冲突时停止接入。"))return;
                    Txt("RimeStatus").Text="正在解压万象拼音词库…";
                    await Task.Run(()=>Weasel.InstallTo(root,"DaDa_"+Guid.NewGuid().ToString("N")));
                }
                if(installedNow&&ime==ImeState.Ready){
                    Txt("RimeStatus").Text="正在切换到达达输入服务…";
                    await Task.Run(()=>Keyboard.Start());
                }else{
                    Txt("RimeStatus").Text="正在部署达达。首次编译万象拼音词库可能需要几分钟，请稍候…";
                    await Task.Run(()=>{
                        if(installedNow&&Setup.StockServer())Keyboard.Stop(Keyboard.Stock,"WeaselServer.exe");
                        try{Weasel.Deploy();}finally{Keyboard.Start();}
                    });
                }
                if(restore)message="已撤销方案接入。达达配置已改名存档，用户词库保持不变。";
                else if(installedNow&&(previous==ImeState.Migrate||previous==ImeState.Update)&&message==null)
                    message=UpgradeComplete;
            }
             catch(Win32Exception e){message=e.NativeErrorCode==1223?"已取消 Windows 授权。可重新安装或先用翻译面板。":"无法启动安装程序或系统设置，请检查 Windows 权限。";}
             catch(InvalidDataException e){message=e.Message;}
             catch(IOException e){message=e.Message;}
             catch{message="接入未完成。请确认达达已安装，用户目录可写，再重试。";}
            finally{
                installing=false;ProfileStatus();
                if(message!=null)Txt("RimeStatus").Text=message;
                ConnectPipe();
                if(installedNow&&(message==null||message==UpgradeComplete))Handoff(previous==ImeState.Migrate||previous==ImeState.Update);
            }
        }
        void ModelStatus(){
            var m=Engine.Selected;
            Txt("ModelStatus").Text=m==null?"本机 AI 已关闭，离线词典和简繁转换可用。":
                "本机端口 "+m.Port+" · "+m.Id+(ApiSettings.Active==null?"。":"。启用 API 的功能优先使用所选服务商。");
        }
        int Port(){
            int port;
            if(!Int32.TryParse(Ui<TextBox>("Port").Text,out port)||port<1024||port>65535)throw new ArgumentException();
            return port;
        }
        async void ScanModels(bool pull){
            if(pull&&!Confirm("通过本机 Ollama 下载 qwen2.5:1.5b（约 1 GB），需要联网。完成后请点击「连接」启用。"))return;
            var box=Ui<TextBox>("Port");var models=Ui<ComboBox>("Models");
            if(pull)box.Text="11434";
            models.ItemsSource=null;
            box.IsEnabled=models.IsEnabled=Btn("Scan").IsEnabled=Btn("Connect").IsEnabled=Btn("Pull").IsEnabled=false;
            var status=Txt("ModelStatus");
            try{
                int port=Port();
                if(pull){
                    status.Text="正在请求 Ollama 下载模型…";
                    await Task.Run(()=>LocalAI.Pull(s=>win.Dispatcher.BeginInvoke(new Action(()=>status.Text=s))));
                }
                status.Text="正在查找本机模型…";
                var ids=await Task.Run(()=>LocalAI.List(port));
                models.ItemsSource=ids;
                if(ids.Length>0){
                    models.SelectedIndex=pull&&ids.Contains(LocalAI.Suggested)?Array.IndexOf(ids,LocalAI.Suggested):0;
                    status.Text="选好模型后点击「连接」。请只使用可信的本机服务。";
                }else status.Text="找不到本地模型。使用 Ollama 时可点击「下载 Qwen 1.5B」。";
            }catch(ArgumentException){status.Text="请输入 1024 到 65535 之间的本机端口号。";}
             catch{status.Text=pull?"下载未完成，请检查 Ollama 是否运行以及网络连接。":"请启动本机模型服务并核对端口。Ollama 默认使用 11434。";}
            finally{box.IsEnabled=models.IsEnabled=Btn("Scan").IsEnabled=Btn("Connect").IsEnabled=Btn("Pull").IsEnabled=true;}
        }
        void SaveModel(bool off){
            try{
                string id=Ui<ComboBox>("Models").SelectedItem as string;
                if(!off&&id==null){Txt("ModelStatus").Text="请先查找并选择模型。";return;}
                var m=off?null:new Model(Port(),id);
                if(!off&&!Confirm("将词典未收录的待译文字提交给本机端口 "+m.Port+" 的模型 "+id+"？\n请确认此服务可信。服务自身可能记录或转发内容。"))return;
                Engine.Select(m);ModelStatus();State(false,off?"离线词典":"检查模型");CheckService();
            }catch{Txt("ModelStatus").Text="设置未保存，请检查本机端口和配置目录。";}
        }
    }
}
