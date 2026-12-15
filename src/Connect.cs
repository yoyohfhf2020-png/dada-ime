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
        readonly HashSet<string> connected=new HashSet<string>();
        bool installing;
        ImeState ime;
        Func<string,ImeState> inspect=Weasel.Inspect;
        void BindSetup(){
            Btn("Script").Click+=(o,e)=>ToggleScript();
            Btn("ScriptSetting").Click+=(o,e)=>ToggleScript();
            win.Activated+=(o,e)=>RenderScript();
            Btn("Script").MouseEnter+=(o,e)=>RenderScript();
            Btn("ScriptSetting").MouseEnter+=(o,e)=>RenderScript();
            Btn("Setup").Click+=(o,e)=>{
                if(installing)return;
                ProfileStatus();
                if(ime==ImeState.Ready)Options(true);else Welcome();
            };
            Btn("Install").Click+=(o,e)=>{
                if(ime==ImeState.Ready){
                    Options(false);
                    if(input.Text.Length==0)Txt("Hint").Text="切到达达中文模式，试打 hello! 或 nihao.";
                }else ChangeProfile(false);
            };
            Btn("Refresh").Click+=(o,e)=>{ProfileStatus();ConnectPipe();};
            Btn("Skip").Click+=(o,e)=>Options(false);
            Btn("Enable").Click+=(o,e)=>ChangeProfile(false);
            Btn("Restore").Click+=(o,e)=>ChangeProfile(true);
            Btn("SystemIcon").Click+=(o,e)=>ChangeSystemIcon();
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
                    string folder=Path.Combine(Assets.Folder,"licenses-2.4.2");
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
            Ui<DockPanel>("ScriptRow").Visibility=ready?Visibility.Visible:Visibility.Collapsed;
            Txt("ScriptCurrent").Text=label;
            Txt("ScriptTarget").Text=enabled?target:"—";
            Txt("ScriptLabel").Text=enabled?"当前输入"+current:"无法读取简繁设置";
            Btn("ScriptSetting").Content=action;
            Btn("Script").ToolTip=enabled?action+"输入，从下一个词起生效":action;
            System.Windows.Automation.AutomationProperties.SetName(Btn("Script"),label+"，"+action);
            Btn("Script").IsEnabled=Btn("ScriptSetting").IsEnabled=enabled;
            if(scriptItem!=null){
                scriptItem.Available=ready;
                scriptItem.Enabled=enabled;
                scriptItem.Text=enabled?label+"    "+action:action;
            }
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
        async void ChangeSystemIcon(){
            if(installing)return;
            var current=KeyboardIcon.Applied();
            if(!current.HasValue)return;
            bool apply=!current.Value;
            installing=true;
            try{
                string action=apply?"换成蓝白 DA":"恢复为小狼毫原图标";
                if(!Confirm("将 Win + 空格列表中「小狼毫」的图标"+action+"？\n\n此设置影响本机所有账户的简体中文小狼毫，需要管理员权限。名称和其他输入法保持不变。"))return;
                ProfileStatus();
                bool ok=await Task.Run(()=>KeyboardIcon.Request(apply));
                ProfileStatus();
                Txt("RimeStatus").Text=ok?"图标设置已保存。若 Windows 仍显示旧图标，请注销后再登录。":"系统图标没有更改，请确认小狼毫使用原版图标且已允许管理员操作。";
            }catch(Win32Exception){Txt("RimeStatus").Text="未获授权，系统图标没有更改。";}
             catch{Txt("RimeStatus").Text="请重新打开设置，检查系统图标的状态。";}
            finally{installing=false;RenderButtons();}
        }
        void RenderButtons(){
            foreach(var id in new[]{"Enable","Restore","Install","Refresh","Skip","Setup","SystemIcon"})Btn(id).IsEnabled=!installing;
            RefreshApiSummary();
            RenderScript();
        }
        void RenderProfile(ImeState state){
            ime=state;
            string title,action,detail;
            switch(state){
                case ImeState.Missing:
                    title="安装 Windows 输入法";action="安装输入法";
                    detail="已内置小狼毫和万象拼音词库，可以离线安装。确认后将添加简体中文键盘并启用达达方案。需要管理员授权，现有输入法会保留。";
                    break;
                case ImeState.Incomplete:
                    title="小狼毫安装不完整";action="打开官方下载页";
                    detail="检测到小狼毫安装记录，但找不到部署工具。请用官方安装包修复，完成后点「重新检测」。";
                    break;
                case ImeState.Disabled:
                    title="在 Windows 中启用小狼毫";action="打开语言设置";
                    detail="已找到小狼毫，但 Windows 尚未启用这个键盘。请在中文的语言选项里添加「小狼毫」，返回后点「重新检测」。";
                    break;
                case ImeState.Available:
                    title="启用达达拼音方案";action="启用达达方案";
                    detail="Windows 已启用小狼毫。接下来会添加万象拼音词库、达达简繁方案和英文候选，保留已有的方案列表和主题。";
                    break;
                case ImeState.Legacy:
                    title="为达达添加万象拼音";action="添加万象拼音";
                    detail="升级将存档旧配置，增加万象拼音词库、英文候选和标点候选。原有简繁方案和用户词库会保留。";
                    break;
                case ImeState.InputUpdate:
                    title="更新达达输入规则";action="更新输入规则";
                    detail="每行最多 7 个候选，按 - 翻到上一页，按 = 翻到下一页。\n恢复小狼毫标点候选，按 / 后用空格选半角斜杠。\n升级会存档旧配置，保留用户词库和简繁偏好。";
                    break;
                case ImeState.Pending:
                    title="万象拼音还未生效";action="重新部署";
                    detail="请在小狼毫「输入法设定」中勾选「达达DaDa · 万象拼音」，然后重新部署。已有的个人方案列表会保留。";
                    break;
                case ImeState.Ready:
                    title="输入法已就绪";action="重新部署";
                    detail="按 Win + 空格切到达达或小狼毫，按 F4 选「达达DaDa · 万象拼音」。输入 ni，用数字 1 到 7 选词，按 = 翻到下一页，按 - 返回上一页。";
                    break;
                default:
                    title="暂时无法检测输入法";action="重新检测";
                    detail="无法确认 Windows 键盘或方案状态。请检查小狼毫安装和 Rime 文件夹权限后重试。";
                    break;
            }
            Txt("InstallTitle").Text=title;
            Ui<StackPanel>("SwitchHint").Visibility=state==ImeState.Missing?Visibility.Visible:Visibility.Collapsed;
            Txt("RimeStatus").Text=detail;
            Btn("Enable").Content=action;
            Btn("Setup").Content=state==ImeState.Ready?"输入法已就绪":state==ImeState.Missing?action:"设置输入法";
            Btn("Install").Content=state==ImeState.Ready?"试打拼音":action;
            Btn("Skip").Content=state==ImeState.Ready?"打开翻译面板":"先用翻译面板";
            Btn("Restore").Visibility=Weasel.Enabled(Assets.Root)?Visibility.Visible:Visibility.Collapsed;
            Btn("Refresh").Visibility=state==ImeState.Disabled||state==ImeState.Incomplete||state==ImeState.Pending
                ?Visibility.Visible:Visibility.Collapsed;
            var icon=KeyboardIcon.Applied();
            Btn("SystemIcon").Visibility=icon.HasValue&&(icon.Value||state==ImeState.Ready)?Visibility.Visible:Visibility.Collapsed;
            Btn("SystemIcon").Content=icon==true?"恢复 Win + 空格原图标":"在 Win + 空格中使用 DA 图标";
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
            installing=true;
            string message=null;
            try{
                Assets.Root=Weasel.UserRoot();
                ProfileStatus();
                if(!restore&&(previous!=ime||ime==ImeState.Unknown))return;
                if(!restore&&(ime==ImeState.Disabled||ime==ImeState.Incomplete)){
                    string url=ime==ImeState.Disabled?"ms-settings:regionlanguage":"https://github.com/rime/weasel/releases/tag/0.17.4";
                    Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                    return;
                }
                var root=Assets.Root;
                bool fresh=!restore&&ime==ImeState.Missing;
                if(fresh){
                    if(!Confirm("安装内置的小狼毫 0.17.4 和万象拼音词库，并在以下目录接入达达？\n\n"+root+
                        "\n\n小狼毫会随 Windows 启动。请在系统授权窗口核对 weasel-0.17.4.0-installer.exe。现有输入法会保留。"))return;
                    Txt("RimeStatus").Text="正在校验并安装内置小狼毫，请在 Windows 弹出的窗口中允许安装…";
                    await Task.Run(()=>Weasel.InstallWeasel());
                    Assets.Root=Weasel.UserRoot();
                    ProfileStatus();
                    if(ime==ImeState.Missing)throw new IOException("没有检测到小狼毫，请检查 Windows 安装权限后再试。");
                    if(ime!=ImeState.Available&&ime!=ImeState.Pending&&ime!=ImeState.Ready)return;
                    fresh=String.Equals(root,Assets.Root,StringComparison.OrdinalIgnoreCase);
                    root=Assets.Root;
                }
                if(restore){
                    if(!Confirm("将达达添加的配置改名存档，恢复原来的空文件，随后重新部署。小狼毫和用户词库会保留。继续吗？"))return;
                    await Task.Run(()=>Weasel.Restore(root));
                }else if(ime==ImeState.Legacy||ime==ImeState.InputUpdate){
                    string change=ime==ImeState.Legacy?"添加万象拼音并更新输入规则":"更新候选数量、翻页和标点规则";
                    if(!Confirm("将旧版达达配置存档，"+change+"并重新部署？\n\n"+root+"\n\n原有用户词库会保留。发现个人修改时将停止升级。"))return;
                    Txt("RimeStatus").Text="正在存档配置并更新输入规则…";
                    await Task.Run(()=>Weasel.Upgrade(root));
                }else if(!Weasel.Enabled(root)){
                    if(!fresh&&!Confirm("在以下 Rime 目录添加万象拼音词库、达达简繁方案、翻译组件和蓝白主题，并重新部署？\n\n"+root+"\n\n已有的方案列表和主题会保留。拼音补丁冲突时停止接入。"))return;
                    Txt("RimeStatus").Text="正在解压万象拼音词库…";
                    await Task.Run(()=>Weasel.InstallTo(root,"DaDa_"+Guid.NewGuid().ToString("N")));
                }
                Txt("RimeStatus").Text="正在部署小狼毫。首次编译万象拼音词库可能需要几分钟，请稍候…";
                if(!restore||Weasel.Deployer()!=null)await Task.Run(()=>Weasel.Deploy());
                if(restore)message="已撤销接入。达达配置已改名存档，小狼毫仍可使用。";
            }
             catch(Win32Exception e){message=e.NativeErrorCode==1223?"已取消 Windows 授权。可重新安装或先用翻译面板。":"无法启动安装程序或系统设置，请检查 Windows 权限。";}
             catch(InvalidDataException e){message=e.Message;}
             catch(IOException e){message=e.Message;}
             catch{message="接入未完成。请确认小狼毫已安装，用户目录可写，再重试。";}
            finally{
                installing=false;ProfileStatus();
                if(message!=null)Txt("RimeStatus").Text=message;
                ConnectPipe();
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
