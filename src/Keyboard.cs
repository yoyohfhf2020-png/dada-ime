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
        internal const string Version="2.5.2";
        internal const string Product="达达DaDa";
        internal const string MachineKey=@"SOFTWARE\DaDaIME";
        internal const string Client="DaDa.exe", Host="DaDaInput.exe", Tools="DaDaTools.exe";
        static readonly Dictionary<string,Dictionary<string,string>> PriorBuilds=
            new Dictionary<string,Dictionary<string,string>>{
            {"2.5.0",new Dictionary<string,string>{
                {Client,"998a1230a89c9856b4b6ea51da6b0e9e532ae119db7fae0a79d7797d75f8dfdb"},
                {Host,"ae7947f2bbbd7e9c0bd0e3514fe0bc8aef298e0f20d204fa027f19f2724c2c49"},
                {"DaDaTip32.dll","48c804791293759c498fe6565aa8a2ea492afb1586bb0f90c3c2602b91ea9c53"},
                {"DaDaTip64.dll","fb234fc3bc98b8cc620d0658f32ed7a3669d5b716cbc273ac04f1a725096e5e4"}
            }},
            {"2.5.1",new Dictionary<string,string>{
                {Client,"31f2f32a5738d60451d3d4d88315b651811dc59a03d297f10b206cd38ccf1c54"},
                {Host,"d4afc1457384b0cbf383cdce5793e2086ffa0e52d35ae919110042ee98d7769d"},
                {"DaDaTip32.dll","ee7156ece93d0c387b063864c60d9b662188ca4372b1e568fbcbecf7923d5f09"},
                {"DaDaTip64.dll","88db9ca79213d2599d3ec4f66b2322d0a4c0977703528103a6fb09da872c1f2b"}
            }},
            // The 2.5.2.0 preview preceded the menu focus fix. Only this
            // exact preview can be upgraded within the same product version.
            {"2.5.2",new Dictionary<string,string>{
                {Client,"a304b629ff1769cab612c38c75670d4a9ead218da77ca21a3b12fae74dd13c23"},
                {Host,"848577e7bc8e60e350409a278a6093dec424037f0db3678b424ea64807953348"},
                {"DaDaTip32.dll","613d98c82b5e576e6f62eb154eca4c69a0d1566119eaf917cb8160d7c96fd667"},
                {"DaDaTip64.dll","d045af716fbbebe5f074d0d7f208ebd29e723169cce4b0e4675d8ae58ec90e63"}
            }}
        };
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
        static string Package(string version){
            string dir=Registered();
            if(dir==null||!Path.GetFileName(dir).StartsWith(version+"-",StringComparison.Ordinal))return null;
            foreach(var name in new[]{Client,Host,Tools,"DaDaTip32.dll","DaDaTip64.dll","rime.dll",@"data\default.yaml"})
                if(!File.Exists(Path.Combine(dir,name)))return null;
            return dir;
        }
        internal static string Installed(){
            string dir=Package(Version);
            return dir==null||PreviousVersion(dir)!=null?null:dir;
        }
        internal static string PreviousVersion(string dir){
            string name=Path.GetFileName(dir);
            if(!SafeFolderName(name))return null;
            string version=name.Substring(0,name.IndexOf('-'));
            if(version==Version){
                string exe=Path.Combine(dir,Client);
                if(!File.Exists(exe)||FileVersionInfo.GetVersionInfo(exe).FileVersion!="2.5.2.0")return null;
            }
            return PriorBuilds.ContainsKey(version)?version:null;
        }
        internal static string Previous(){
            string version=PreviousVersion(Registered());
            return version==null?null:Package(version);
        }
        // Only hand off or stop components belonging to the released build.
        // Unrecognized installations, including custom builds, are left alone.
        internal static bool PreviousFiles(string dir){
            if(dir==null||!Same(dir,Previous()))return false;
            return PriorBuilds[PreviousVersion(dir)].All(f=>HashFile(Path.Combine(dir,f.Key))==f.Value);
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
                    if(process.SessionId!=session)continue;
                    var module=process.MainModule;
                    if(module!=null&&Same(module.FileName,Path.Combine(dir,exe)))found=true;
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
        // An interrupted upgrade (or a still-loaded older TIP) can leave
        // the prior host serving this session after registration has changed.
        internal static void StopPreviousHost(){
            foreach(string prior in Directory.EnumerateDirectories(Base)){
                string version=PreviousVersion(prior);
                if(version==null||!Active(prior,Host))continue;
                string file=Path.Combine(prior,Host);
                if(((File.GetAttributes(prior)|File.GetAttributes(file))&FileAttributes.ReparsePoint)!=0||
                   HashFile(file)!=PriorBuilds[version][Host])throw new IOException("请先退出旧版输入服务，再重启达达。");
                Stop(prior,Host);
            }
        }
        internal static void Start(bool restart=false){
            string dir=Installed();
            if(dir==null)throw new IOException("请先安装达达输入法。");
            if(Active(Stock,"WeaselServer.exe")){
                if(!Setup.StockServer())throw new IOException("检测到其他版本的输入服务，请先退出该服务。");
                Stop(Stock,"WeaselServer.exe");
            }
            if(restart)Stop(dir,Host);
            if(!Active(dir,Host))StopPreviousHost();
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
            throw new IOException("输入服务未能连接，请从「输入法设置」重启服务。");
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
