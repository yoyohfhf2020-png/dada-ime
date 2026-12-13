using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DaDa {
    sealed partial class App {
        readonly HashSet<string> connected=new HashSet<string>();
        bool installing;
        void BindSetup(){
            Btn("Setup").Click+=(o,e)=>Options(true);
            Btn("Enable").Click+=(o,e)=>ChangeProfile(false);
            Btn("Restore").Click+=(o,e)=>ChangeProfile(true);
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
                    string folder=Path.Combine(Assets.Folder,"licenses-2.1.0");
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
        void ProfileStatus(){
            bool enabled=Weasel.Enabled(Assets.Root);
            Btn("Enable").Content=enabled?"重新部署":"接入小狼毫";
            Btn("Setup").Content=enabled?"小狼毫设置":"接入小狼毫";
            Btn("Restore").Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
            Btn("Enable").IsEnabled=Btn("Restore").IsEnabled=!installing;
            Txt("RimeStatus").Text=enabled?"用 Win + 空格切至小狼毫，选达达方案。输入 nihao，按 Ctrl + Y 查看 Hello，空格确认。":
                "需要小狼毫和朙月拼音方案。接入后，输入拼音时按 Ctrl + Y 查看英文候选。";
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
            installing=true;ProfileStatus();
            string message=null;
            try{
                if(!restore&&Weasel.Deployer()==null){
                    if(!Confirm("从 GitHub 下载并校验官方小狼毫 0.17.4 安装包（约 12 MB）？\n请在安装向导里保留朙月拼音，安装完成后返回达达。"))return;
                    Txt("RimeStatus").Text="正在获取小狼毫并等待安装向导完成…";
                    await Task.Run(()=>Weasel.DownloadInstaller());
                    if(Weasel.Deployer()==null)throw new IOException("还未检测到小狼毫。安装完成后请再次点击接入。");
                }
                Assets.Root=Weasel.UserRoot();
                var root=Assets.Root;
                if(restore){
                    if(!Confirm("将达达添加的配置改名存档，恢复原来的空文件，随后重新部署。小狼毫和用户词库会保留。继续吗？"))return;
                    Weasel.Restore(root);
                }else if(!Weasel.Enabled(root)){
                    if(!Confirm("在以下 Rime 目录添加达达拼音方案、翻译组件和蓝白主题，并重新部署？\n\n"+root+"\n\n已有的方案列表和主题会保留。拼音补丁冲突时停止接入。"))return;
                    Weasel.InstallTo(root,"DaDa_"+Guid.NewGuid().ToString("N"));
                }
                Txt("RimeStatus").Text="正在重新部署小狼毫，请稍候…";
                if(Weasel.Deployer()!=null)await Task.Run(()=>Weasel.Deploy());
                if(restore)message="已撤销接入。达达配置已改名存档，小狼毫仍可使用。";
            }catch(WebException){message="下载失败。请从 github.com/rime/weasel/releases 安装小狼毫，然后重试。";}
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
            Txt("ModelStatus").Text=m==null?"AI 已关闭。词典和简繁转换可直接使用。":
                "将待译文字发送到 127.0.0.1 的 "+m.Port+" 端口，模型为 "+m.Id+"。";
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
