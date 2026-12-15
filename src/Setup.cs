using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.Win32;

namespace DaDa {
    internal static class Setup {
        const string Backup="previous.json";
        static readonly string Common=Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
        static readonly string Link=Path.Combine(Common,Keyboard.Product+".lnk");
        static readonly string[] StockGroups={"小狼毫输入法","小狼毫輸入法","Weasel"};
        static readonly string[] StockLinks={"WeaselServer.exe","WeaselSetup.exe","WeaselDeployer.exe","uninstall.exe","README.txt"};
        static readonly MachineSettings Machine=new MachineSettings();

        [DllImport("shell32.dll")] static extern void SHChangeNotify(int eventId,uint flags,IntPtr item,IntPtr extra);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr window,uint msg,UIntPtr wParam,string lParam,uint flags,uint timeout,out UIntPtr result);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool MoveFileEx(string file,string target,uint flags);

        internal static bool StockServer(){
            var file=Path.Combine(Keyboard.Stock,"WeaselServer.exe");
            return File.Exists(file)&&Keyboard.HashFile(file)=="fef5af4516092a1ca26e4e307d118583ad3ff5df547a35fb66cb490ff99ef35b";
        }
        static bool StockFiles(){
            return StockServer()&&
                Keyboard.HashFile(Registration.StockTip(false))=="d1986bdae7a4807012b9da84cf8cf1459f1b19474bc52a989fc689bc6219f370"&&
                Keyboard.HashFile(Registration.StockTip(true))=="31f1d8e363fa884efdd86210edb4d135f25df1271fa2a9c0b5a85b14a45b30e4"&&
                Keyboard.HashFile(Path.Combine(Keyboard.Stock,"WeaselDeployer.exe"))=="6bea82d1b1e20864806dbce4b322233c188a381a806c4ebdb899d9ee7e89367a";
        }
        internal static ImeState Inspect(){
            string dir=Keyboard.Installed();
            if(dir!=null)return Registration.MatchesKeyboard(Machine,dir)?ImeState.Ready:ImeState.Incomplete;
            string previous=Keyboard.Previous();
            if(previous!=null){
                try{
                    if(File.Exists(Path.Combine(previous,Backup))&&
                       Registration.PreviousMatches(Machine,previous,PreviousWasStock(previous))&&
                       Keyboard.PreviousFiles(previous))return ImeState.Update;
                }catch(IOException){}catch(UnauthorizedAccessException){}
                return ImeState.Incomplete;
            }
            if(Machine.Read(false,Keyboard.MachineKey,"Package")!=null||
               Machine.Read(false,Registration.Startup,"DaDaIME")!=null||File.Exists(Link))return ImeState.Incomplete;
            if(Registration.Vacant(Machine))return ImeState.Missing;
            try{
                if(Registration.RecognizedStock(Machine)&&StockFiles()&&
                   Machine.Read(false,Registration.Entry,"UninstallString")==null&&
                   Machine.Read(true,Registration.Startup,"WeaselServer")==null)return ImeState.Migrate;
            }catch(IOException){}
            return ImeState.Incomplete;
        }
        static bool PreviousWasStock(string dir){
            string version=Keyboard.PreviousVersion(dir);
            return version!=null&&Object.Equals(Machine.Read(true,Registration.OldEntry,"DisplayVersion"),version);
        }
        static Dictionary<string,object> ReadBackup(string dir){
            Trusted(dir);
            string path=Path.Combine(dir,Backup);
            if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||
                new FileInfo(path).Length>1024*1024)throw new InvalidDataException("安装记录不完整。");
            return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
        }
        internal static bool Administrator(){
            using(var id=WindowsIdentity.GetCurrent())return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        static void Trusted(string folder){
            // Only deploy below a protected, non-redirected Program Files tree.
            if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException();
            var acl=Directory.GetAccessControl(folder);
            var owners=new[]{"S-1-5-18","S-1-5-32-544","S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464"};
            if(!owners.Contains(acl.GetOwner(typeof(SecurityIdentifier)).Value))throw new UnauthorizedAccessException();
            var writes=FileSystemRights.Write|FileSystemRights.Delete|FileSystemRights.DeleteSubdirectoriesAndFiles|
                FileSystemRights.ChangePermissions|FileSystemRights.TakeOwnership;
            foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
                if(rule.AccessControlType!=AccessControlType.Allow||owners.Contains(rule.IdentityReference.Value))continue;
                if(rule.IdentityReference.Value=="S-1-3-0"&&(rule.PropagationFlags&PropagationFlags.InheritOnly)!=0)continue;
                if(((int)rule.FileSystemRights&((int)writes|0x50000000))!=0)throw new UnauthorizedAccessException();
            }
        }
        static void Refresh(){
            SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
            UIntPtr result;
            SendMessageTimeout(new IntPtr(0xffff),0x001A,UIntPtr.Zero,"intl",2,300,out result);
        }
        static void Register(string dir,bool x86,bool remove){
            var tip=Registration.NewTip(dir,x86);
            if(Keyboard.HashFile(tip)!=Keyboard.Files()[Path.GetFileName(tip)])throw new InvalidDataException();
            string system=Environment.GetFolderPath(x86?Environment.SpecialFolder.SystemX86:Environment.SpecialFolder.System);
            var start=new ProcessStartInfo(Path.Combine(system,"regsvr32.exe"),"/s "+(remove?"/u ":"")+"\""+tip+"\""){
                UseShellExecute=false,WorkingDirectory=system,CreateNoWindow=true
            };
            start.EnvironmentVariables["TEXTSERVICE_PROFILE"]="hans";
            using(var process=Process.Start(start)){
                process.WaitForExit();
                if(process.ExitCode!=0)throw new IOException("Windows 未能注册达达键盘。");
            }
        }

        // No command is run from a shortcut. Only links to the recognized
        // installation are archived. Unrelated entries stay where they are.
        static string LinkTarget(string path){
            if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return null;
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut=shell.CreateShortcut(path);
            try{return (string)shortcut.TargetPath;}
            finally{Marshal.FinalReleaseComObject(shortcut);Marshal.FinalReleaseComObject(shell);}
        }
        internal static void UserShortcut(bool restore){
            string programs=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string path=Path.Combine(programs,Keyboard.Product+".lnk");
            string saved=Path.Combine(Assets.Folder,"previous-panel.lnk");
            if(restore){
                if(File.Exists(saved)&&!File.Exists(path))File.Move(saved,path);
                return;
            }
            if(!File.Exists(path)||File.Exists(saved))return;
            string target=LinkTarget(path);
            if(target==null||!Keyboard.Same(Path.GetFileName(target),"DaDa-Windows-x64.exe"))return;
            string oldBase=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DaDaIME");
            var parent=Directory.GetParent(Path.GetDirectoryName(target));
            if(parent!=null&&Keyboard.Same(parent.FullName,oldBase)){
                Directory.CreateDirectory(Assets.Folder);
                File.Move(path,saved);
            }
        }
        static void StockShortcuts(string dir,bool restore,Stack<Action> undo,string previous=null){
            string prior=previous==null?null:Path.Combine(previous,"previous-links");
            if(prior!=null&&Directory.Exists(prior))Trusted(prior);
            foreach(string group in StockGroups){
                string publicDir=Path.Combine(Common,group);
                string archive=Path.Combine(dir,"previous-links",group);
                string source=prior!=null?Path.Combine(prior,group):restore?archive:publicDir,target=restore?publicDir:archive;
                if(!Directory.Exists(source))continue;
                if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException();
                foreach(var path in Directory.GetFiles(source,"*.lnk")){
                    string program=LinkTarget(path);
                    if(!StockLinks.Any(n=>Keyboard.Same(program,Path.Combine(Keyboard.Stock,n))))continue;
                    string dest=Path.Combine(target,Path.GetFileName(path));
                    Directory.CreateDirectory(target);
                    if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException();
                    if(prior!=null){
                        File.Copy(path,dest,false);
                        undo.Push(()=>File.Delete(dest));
                        continue;
                    }
                    File.Move(path,dest);
                    undo.Push(()=>{Directory.CreateDirectory(source);File.Move(dest,path);});
                }
                if(prior==null&&!Directory.EnumerateFileSystemEntries(source).Any())Directory.Delete(source,false);
            }
        }
        static void Shortcut(string dir,bool remove,Stack<Action> undo){
            string target=Path.Combine(dir,Keyboard.Client);
            if(remove){
                if(Keyboard.Same(LinkTarget(Link),target)){
                    string saved=Path.Combine(dir,"removed.lnk");
                    File.Move(Link,saved);undo.Push(()=>File.Move(saved,Link));
                }
                return;
            }
            if(File.Exists(Link))throw new IOException("已有同名快捷方式。");
            string path=Path.Combine(dir,"program.lnk");
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(path);
            try{
                link.TargetPath=target;
                link.WorkingDirectory=dir;
                link.IconLocation=target+",0";
                link.Description="达达DaDa 输入法与翻译";
                link.Save();
            }finally{Marshal.FinalReleaseComObject(link);Marshal.FinalReleaseComObject(shell);}
            if(!Keyboard.Same(LinkTarget(path),target))throw new IOException("开始菜单快捷方式校验失败。");
            File.Move(path,Link);
            undo.Push(()=>File.Move(Link,path));
        }
        static void Undo(Stack<Action> actions){
            bool ok=true;
            while(actions.Count>0)try{actions.Pop()();}catch{ok=false;}
            if(!ok)throw new InvalidOperationException("恢复安装记录失败。");
        }
        static void InstallMachine(ref int stage){
            stage=1;
            var state=Inspect();
            if(state==ImeState.Ready){Keyboard.Verify(Keyboard.Installed());return;}
            bool update=state==ImeState.Update;
            string previous=update?Keyboard.Previous():null;
            bool stock=update?PreviousWasStock(previous):state==ImeState.Migrate;
            if(update&&previous==null||!update&&!stock&&state!=ImeState.Missing)throw new InvalidDataException("存在其他安装。");
            Directory.CreateDirectory(Keyboard.Base);
            Trusted(Keyboard.Base);
            string dir=Path.Combine(Keyboard.Base,Keyboard.Version+"-"+Guid.NewGuid().ToString("N").Substring(0,16));
            var changes=new Registration(Machine,dir,stock,Keyboard.Version,update);
            // A later uninstall must restore the original machine state, even
            // when this upgrade replaces a previously migrated 0.17.4 setup.
            var before=update?ReadBackup(previous):changes.Snapshot();
            new Registration(Machine,dir,stock).Validate(before);
            var undo=new Stack<Action>();
            try{
                stage=2;
                Keyboard.Extract(dir);
                Trusted(dir);
                var json=new JavaScriptSerializer().Serialize(before);
                Assets.Create(Path.Combine(dir,Backup),Assets.Utf8.GetBytes(json));
                if(Inspect()!=state||update&&(!Keyboard.Same(previous,Keyboard.Previous())||stock!=PreviousWasStock(previous)))
                    throw new IOException("安装环境已改变。");
                stage=3;
                if(stock)StockShortcuts(dir,false,undo,previous);
                if(update)Shortcut(previous,true,undo);
                else if(!stock){
                    foreach(bool x86 in new[]{true,false}){
                        stage=x86?4:5;
                        Register(dir,x86,false);
                        undo.Push(()=>Register(dir,x86,true));
                    }
                }
                stage=6;
                Shortcut(dir,false,undo);
                stage=7;
                changes.Apply(changes.Desired(),()=>{
                    if(!Registration.MatchesKeyboard(Machine,dir)||!changes.Matches())
                        throw new IOException("Windows 输入法校验失败。");
                });
            }catch{
                Undo(undo);
                CleanFiles(dir);
                throw;
            }
            Refresh();
        }

        static void CleanFiles(string dir){
            if(!Directory.Exists(dir)||!Keyboard.Same(Path.GetDirectoryName(dir),Keyboard.Base)||
               !Keyboard.SafeFolderName(Path.GetFileName(dir)))return;
            Trusted(dir);
            var expected=Keyboard.Files();
            expected[Keyboard.Client]=Keyboard.HashFile(Keyboard.Source);
            var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){dir,Path.Combine(dir,"previous-links")};
            foreach(string name in new[]{Backup,"removed.lnk","program.lnk"})expected[name]=null;
            foreach(var item in expected){
                string file=Path.Combine(dir,item.Key.Replace('/','\\'));
                for(string parent=Path.GetDirectoryName(file);parent!=dir;parent=Path.GetDirectoryName(parent))dirs.Add(parent);
                if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                if(item.Value!=null&&item.Value!=Keyboard.HashFile(file))continue;
                try{File.Delete(file);}
                catch(IOException){MoveFileEx(file,null,4);}
                catch(UnauthorizedAccessException){MoveFileEx(file,null,4);}
            }
            foreach(var folder in dirs.OrderByDescending(d=>d.Length)){
                if(!Directory.Exists(folder))continue;
                try{Directory.Delete(folder,false);}catch(IOException){MoveFileEx(folder,null,4);}
            }
        }
        static void UninstallMachine(){
            if(!Keyboard.IsInstalledCopy())throw new InvalidDataException();
            string dir=Keyboard.Installed();
            Trusted(Keyboard.Base);Trusted(dir);
            var before=ReadBackup(dir);
            bool stock=before.Keys.Any(k=>k=="32|"+Registration.OldEntry+"|UninstallString");
            var changes=new Registration(Machine,dir,stock);
            if(!changes.Matches()||!Registration.MatchesKeyboard(Machine,dir)||(stock&&!StockFiles()))
                throw new InvalidDataException("安装信息已改变。");
            changes.Validate(before);
            var undo=new Stack<Action>();
            try{
                Shortcut(dir,true,undo);
                if(stock)StockShortcuts(dir,true,undo);
                changes.Apply(before,()=>{
                    if(!stock)foreach(bool x86 in new[]{true,false}){
                        Register(dir,x86,true);
                        undo.Push(()=>Register(dir,x86,false));
                    }
                });
            }catch{Undo(undo);throw;}
            foreach(string path in new[]{Keyboard.MachineKey,Registration.Entry}){
                using(var key=Registry.LocalMachine.OpenSubKey(path)){
                    if(key==null||key.SubKeyCount!=0||key.ValueCount!=0)continue;
                }
                Registry.LocalMachine.DeleteSubKey(path,false);
            }
            CleanFiles(dir);
            Refresh();
        }
        internal static string Failure(int code){
            // The elevated process only returns a stage and a reason. Never
            // write detailed system paths, registry values or user data to a log.
            string[] stages={"","检查安装环境","校验程序文件","保留旧版快捷方式",
                "注册 32 位键盘","注册 64 位键盘","创建开始菜单入口","更新 Windows 键盘设置"};
            if(code>=100&&code/100<stages.Length)
                return stages[code/100]+"时遇到问题（"+code+"）。"+Failure(code%100);
            switch(code){
                case 5:return "未获得管理员权限。";
                case 6:return "另一项安装正在进行，请稍后重试。";
                case 10:return "安装记录、组件或键盘配置不匹配。为保护现有资料，操作已停止。";
                case 11:return "Windows 拒绝写入安装目录或键盘设置。请检查权限。";
                case 12:return "注册键盘或写入程序文件失败，请检查磁盘空间和系统权限。";
                case 13:return "安装回退未能完成，请保留程序目录并查看升级说明。";
                default:return "未能完成安装操作，错误代码 "+code+"。";
            }
        }
        internal static bool ClosePanel(){
            EventWaitHandle signal;
            if(EventWaitHandle.TryOpenExisting(App.Instance+".Remove",out signal))using(signal)signal.Set();
            for(int i=0;i<40;i++){
                Mutex instance;
                if(!Mutex.TryOpenExisting(App.Instance,out instance))return true;
                instance.Dispose();Thread.Sleep(100);
            }
            return false;
        }
        internal static int Uninstall(){
            string dir=Keyboard.Installed();
            if(dir==null||!Keyboard.IsInstalledCopy())return 10;
            if(MessageBox.Show("卸载达达输入法、翻译面板和启动项？\n\n用户词库、输入方案和翻译设置会保留。升级前已有的键盘组件将恢复。请先完成选词并保存面板里的文字。",
                Keyboard.Product,MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return 0;
            try{
                if(!ClosePanel())throw new IOException("达达面板仍在使用，请保存内容后在「翻译与快捷键」中退出后台，再卸载。");
                Keyboard.Stop(dir,Keyboard.Host);
                int result=Administrator()?Elevated(true):Keyboard.Elevate("--remove-machine");
                if(result!=0)throw new IOException(Failure(result));
                try{UserShortcut(true);}catch{}
                if(!Administrator()&&Registration.RecognizedStock(Machine)&&StockServer()&&
                   !Keyboard.Active(Keyboard.Stock,"WeaselServer.exe"))Keyboard.Run(Keyboard.Stock,"WeaselServer.exe","").Dispose();
                MessageBox.Show("达达已卸载，现有词库和个人设置已保留。重新登录后，Windows 将刷新正在使用的键盘组件。",
                    Keyboard.Product,MessageBoxButton.OK,MessageBoxImage.Information);
                return 0;
            }catch(Exception e){
                if(!Administrator()&&Keyboard.IsInstalledCopy())try{Keyboard.Start();}catch{}
                MessageBox.Show(e is IOException?e.Message:"卸载未完成，请检查系统授权。",Keyboard.Product,
                    MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
        internal static int Elevated(bool remove){
            int stage=0;
            try{
                if(!Administrator())return 5;
                using(var mutex=new Mutex(false,@"Global\DaDaIME.Setup.2")){
                    try{if(!mutex.WaitOne(0))return 6;}catch(AbandonedMutexException){}
                    try{if(remove)UninstallMachine();else InstallMachine(ref stage);}
                    finally{mutex.ReleaseMutex();}
                }
                return 0;
            }catch(InvalidDataException){return stage*100+10;}
             catch(UnauthorizedAccessException){return stage*100+11;}
             catch(System.Security.SecurityException){return stage*100+11;}
             catch(IOException){return stage*100+12;}
             catch(InvalidOperationException){return stage*100+13;}
             catch{return stage*100+14;}
        }
    }
}
