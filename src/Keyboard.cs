using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace DaDa {
    internal static class Keyboard {
        internal const string Version="2.5.0";
        internal const string Product="达达DaDa";
        internal const string MachineKey=@"SOFTWARE\DaDaIME";
        internal const string Client="DaDa.exe", Host="DaDaInput.exe", Tools="DaDaTools.exe";
        internal static readonly string Base=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DaDaIME");
        internal static readonly string Stock=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Rime","weasel-0.17.4");
        internal static readonly string Source=Assembly.GetExecutingAssembly().Location;
        internal static string HashFile(string file){
            using(var stream=File.OpenRead(file))return Assets.Hash(stream);
        }
        internal static bool Same(string a,string b){
            return !String.IsNullOrEmpty(a)&&String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        }
        internal static bool SafeFolderName(string name){
            return name!=null&&Regex.IsMatch(name,@"\A[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}-[a-f0-9]{16}\z");
        }
        internal static string Registered(){
            using(var key=Registry.LocalMachine.OpenSubKey(MachineKey)){
                string name=key==null?null:key.GetValue("Package") as string;
                return SafeFolderName(name)?Path.Combine(Base,name):null;
            }
        }
        internal static string Installed(){
            string dir=Registered();
            if(dir==null||!Path.GetFileName(dir).StartsWith(Version+"-",StringComparison.Ordinal))return null;
            foreach(var name in new[]{Client,Host,Tools,"DaDaTip32.dll","DaDaTip64.dll","rime.dll",@"data\default.yaml"})
                if(!File.Exists(Path.Combine(dir,name)))return null;
            return dir;
        }
        internal static bool IsInstalledCopy(){
            string dir=Installed();
            return dir!=null&&Same(Source,Path.Combine(dir,Client));
        }
        internal static Dictionary<string,string> Files(){
            var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in Assets.Text("keyboard.sha256").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                var match=Regex.Match(line,@"\A([a-f0-9]{64})  ([A-Za-z0-9_.-]+(?:/[A-Za-z0-9_.-]+)*)\z");
                string name=match.Groups[2].Value;
                if(!match.Success||name.Split('/').Any(p=>p.StartsWith(".")||p.EndsWith("."))||
                   !(new[]{Host,Tools,"DaDaTip32.dll","DaDaTip64.dll","rime.dll"}.Contains(name)||
                     name.StartsWith("licenses/")||name.StartsWith("data/")))throw Invalid();
                files.Add(name,match.Groups[1].Value);
            }
            foreach(var name in new[]{Host,Tools,"DaDaTip32.dll","DaDaTip64.dll","rime.dll","data/default.yaml",
                    "data/weasel.yaml","data/luna_pinyin.dict.yaml","licenses/Weasel-0.17.4.txt","licenses/THIRD_PARTY.md"})
                if(!files.ContainsKey(name))throw Invalid();
            return files;
        }
        static InvalidDataException Invalid(){return new InvalidDataException("达达安装包校验失败，请重新下载。");}
        internal static void Extract(string dir){
            if(Directory.Exists(dir)||File.Exists(dir))throw new IOException("请选择新的安装目录。");
            var expected=Files();
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("keyboard.zip"))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                foreach(var file in zip.Entries){
                    string name=file.FullName.Replace('\\','/');
                    string digest;
                    if(!expected.TryGetValue(name,out digest)||file.Length>64*1024*1024)throw Invalid();
                    expected.Remove(name);
                    using(var input=file.Open())
                    using(var data=new MemoryStream()){
                        input.CopyTo(data);
                        byte[] bytes=data.ToArray();
                        if(Assets.Hash(bytes)!=digest)throw Invalid();
                        Assets.Create(Path.Combine(dir,name),bytes);
                    }
                }
            }
            if(expected.Count!=0)throw Invalid();
            File.Copy(Source,Path.Combine(dir,Client),false);
            Verify(dir);
        }
        internal static void Verify(string dir){
            var files=Files();
            files.Add(Client,HashFile(Source));
            foreach(var file in files){
                string path=Path.Combine(dir,file.Key);
                if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0||
                   HashFile(path)!=file.Value)throw Invalid();
            }
        }
        internal static Process Run(string dir,string name,string args){
            return Process.Start(new ProcessStartInfo(Path.Combine(dir,name),args){
                UseShellExecute=false,WorkingDirectory=dir
            });
        }
        internal static bool Active(string dir,string exe){
            int session;
            using(var current=Process.GetCurrentProcess())session=current.SessionId;
            bool found=false;
            foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
                using(process)try{
                    if(process.SessionId==session&&Same(process.MainModule.FileName,Path.Combine(dir,exe)))found=true;
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
            return found;
        }
        internal static void Stop(string dir,string name){
            if(!Active(dir,name))return;
            using(var stop=Run(dir,name,"/q")){
                if(!stop.WaitForExit(8000)||stop.ExitCode!=0)throw new IOException("输入服务正忙，请结束选词后重试。");
            }
            for(int i=0;i<80;i++){
                if(!Active(dir,name))return;
                Thread.Sleep(100);
            }
            throw new IOException("输入服务仍在使用，请稍后重试。");
        }
        internal static void Start(bool restart=false){
            string dir=Installed();
            if(dir==null)throw new IOException("请先安装达达输入法。");
            if(Active(Stock,"WeaselServer.exe")){
                if(!Setup.StockServer())throw new IOException("检测到其他版本的输入服务，请先退出该服务。");
                Stop(Stock,"WeaselServer.exe");
            }
            if(restart)Stop(dir,Host);
            if(!Active(dir,Host))using(var process=Run(dir,Host,"/ensure")){
                process.WaitForExit(550);
            }
            for(int n=0;n<8&&Active(dir,Host);n++){
                using(var probe=Run(dir,Host,"/status")){
                    if(!probe.WaitForExit(3000))break;
                    if(probe.ExitCode==0)return;
                }
                Thread.Sleep(450);
            }
            throw new IOException("输入服务未能连接，请从「输入法工具」重启服务。");
        }
        internal static void Tool(string args){
            string dir=Installed();
            if(dir==null)throw new IOException("找不到达达输入组件，请重新安装。");
            using(var p=Run(dir,Tools,args)){
                if(args=="/deploy"){
                    if(!p.WaitForExit(600000))throw new IOException("部署时间较长，请稍后重新检测。");
                }else p.WaitForExit();
                if(p.ExitCode!=0)throw new IOException("操作没有完成，请先关闭其他输入法工具，再检查日志。");
            }
        }
        internal static int Elevate(string option){
            using(var child=Process.Start(new ProcessStartInfo(Source,option){
                UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory
            })){
                if(child==null)return 1;
                child.WaitForExit();
                return child.ExitCode;
            }
        }
    }
}
