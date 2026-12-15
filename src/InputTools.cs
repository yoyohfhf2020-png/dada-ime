using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DaDa {
    sealed partial class App {
        // Legacy notifications are navigation requests only. The allowlist
        // must never be used to invoke actions or pass arbitrary arguments.
        static readonly Dictionary<string,string> LegacyChoices=new Dictionary<string,string>{
            {"--legacy-dictionary","ToolDictionary"},{"--legacy-deploy","ToolDeploy"},
            {"--legacy-sync","ToolSync"},{"--legacy-update","ToolUpdate"},{"--legacy-exit","Quit"}
        };
        static string LegacyChoice(string[] args){
            return args.Length==1&&LegacyChoices.ContainsKey(args[0])?args[0]:null;
        }
        void BindLegacyChoices(Application app){
            foreach(string choice in LegacyChoices.Keys){
                var signal=new EventWaitHandle(false,EventResetMode.AutoReset,Instance+".Open"+choice);
                var listener=ThreadPool.RegisterWaitForSingleObject(signal,(o,t)=>
                    win.Dispatcher.BeginInvoke(new Action(()=>{ShowMain();FocusLegacyChoice(choice);})),null,-1,false);
                app.Exit+=(o,e)=>{listener.Unregister(null);signal.Dispose();};
            }
        }
        void FocusLegacyChoice(string choice){
            string target;
            if(installing||!HasKeyboard||!LegacyChoices.TryGetValue(choice,out target))return;
            if(target=="Quit")Options(true);
            else{
                OpenTools();
                ToolMessage("已定位「"+Btn(target).Content+"」。请点击按钮继续。重新打开原应用即可刷新旧菜单。");
            }
            win.UpdateLayout();
            Btn(target).BringIntoView();
            Btn(target).Focus();
        }
        static readonly string[] ToolActions={"ToolOptions","ToolDictionary","ToolDeploy","ToolSync","ToolRestart","ToolSettings","ToolsBack"};
        bool HasKeyboard {
            get{return ime==ImeState.Ready||ime==ImeState.Available||ime==ImeState.Pending||
                ime==ImeState.Disabled||ime==ImeState.InputUpdate||ime==ImeState.Legacy;}
        }
        void BindInputTools(){
            Btn("ToolsBack").Click+=(o,e)=>Options(false);
            Btn("ToolScript").Click+=(o,e)=>ToggleScript();
            Btn("ToolOptions").Click+=(o,e)=>RunTool("settings");
            Btn("ToolDictionary").Click+=(o,e)=>RunTool("/dict");
            Btn("ToolDeploy").Click+=(o,e)=>RunTool("/deploy");
            Btn("ToolSync").Click+=(o,e)=>RunTool("/sync");
            Btn("ToolRestart").Click+=(o,e)=>RunTool("restart");
            Btn("ToolSettings").Click+=(o,e)=>Options(true);
            Btn("ToolUser").Click+=(o,e)=>Explore(Assets.Root);
            Btn("ToolProgram").Click+=(o,e)=>Explore(Keyboard.Installed());
            Btn("ToolLog").Click+=(o,e)=>Explore(Path.Combine(Path.GetTempPath(),"rime.weasel"));
            Btn("ToolUpdate").Click+=(o,e)=>Browse("/releases/latest");
            Btn("ToolGuide").Click+=(o,e)=>Browse("/blob/main/docs/guide.md");
            Btn("ToolFeedback").Click+=(o,e)=>Browse("/issues");
            Txt("ToolVersion").Text=Name+"  "+Keyboard.Version;
        }
        void Browse(string page){
            try{Process.Start(new ProcessStartInfo(Registration.Project+page){UseShellExecute=true});}
            catch{ToolMessage("无法打开浏览器，请在 GitHub 上访问 dada-ime。",true);}
        }
        void Explore(string folder){
            try{
                if(!Directory.Exists(folder)){ToolMessage("这个目录尚未生成。",true);return;}
                Process.Start(new ProcessStartInfo(folder){UseShellExecute=true,Verb="open"});
            }catch{ToolMessage("无法打开文件夹，请检查访问权限。",true);}
        }
        void ToolMessage(string text,bool error=false){
            Txt("RimeStatus").Foreground=Color(error?"#A23C32":"#476183");
            Txt("RimeStatus").Text=text;
        }
        void OpenTools(){
            if(installing)return;
            ProfileStatus();
            if(!HasKeyboard){Welcome();return;}
            LeaveApi();firstOpen=false;
            Ui<Grid>("Welcome").Visibility=Ui<Grid>("Body").Visibility=Ui<Grid>("Footer").Visibility=
                Ui<Border>("Options").Visibility=Btn("Setup").Visibility=Btn("Server").Visibility=Visibility.Collapsed;
            Ui<Grid>("ToolsPage").Visibility=Visibility.Visible;
            ToolMessage(ime==ImeState.Ready?"左键 DA 切换中英文，右键打开主面板。关窗后仍可翻译。":Txt("RimeStatus").Text);
            RenderScript();
        }
        async void RunTool(string action){
            if(installing||!HasKeyboard)return;
            if(action=="/sync"&&!Confirm("按当前 Rime 同步配置合并用户词库和资料？\n\n如果你将同步目录设在网盘里，网盘可能上传这些资料。"))return;
            if(action=="restart"&&!Confirm("重启达达输入服务？请先完成正在输入的文字。"))return;
            installing=true;RenderButtons();
            ToolMessage(action=="/deploy"?"正在部署输入方案和词库，请稍候…":
                action=="restart"?"正在重启输入服务…":action=="/sync"?"正在同步用户资料…":"请在打开的工具窗口中完成操作。");
            try{
                await Task.Run(()=>{
                    if(action=="restart"){Keyboard.Start(true);return;}
                    if(action=="settings"){
                        Action save=Weasel.SettingsBackup(Assets.Root);
                        try{Keyboard.Tool("");}finally{save();}
                    }else Keyboard.Tool(action);
                });
                ProfileStatus();ConnectPipe();
                ToolMessage(ime!=ImeState.Ready?Txt("RimeStatus").Text:
                    action=="restart"?"输入服务已重启。":action=="/sync"?"用户资料已同步。":
                    action=="/deploy"?"部署完成，达达拼音已就绪。":"已返回达达输入法设置。");
            }catch(IOException e){ToolMessage(e.Message,true);}
             catch{ToolMessage("操作未完成，请检查用户目录权限和运行日志。",true);}
            finally{installing=false;RenderButtons();}
        }
    }
}
