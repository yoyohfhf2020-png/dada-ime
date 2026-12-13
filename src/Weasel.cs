using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DaDa {
    internal static class Weasel {
        const string Installer="weasel-0.17.4.0-installer.exe";
        const string Url="https://github.com/rime/weasel/releases/download/0.17.4/"+Installer;
        const string Digest="cf509534a8f5f8af9c98ed7cbb8f135439f145a8cbe7e50ede42bb5b5ab45c29";
        const string Profile="DaDa.profile";
        static readonly string[] Patches={"luna_pinyin.custom.yaml","luna_pinyin_simp.custom.yaml","default.custom.yaml","weasel.custom.yaml"};
        static string Reg(RegistryHive hive,string name){
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
                using(var h=RegistryKey.OpenBaseKey(hive,view))
                using(var k=h.OpenSubKey(@"SOFTWARE\Rime\Weasel")){
                    var v=k==null?null:k.GetValue(name) as string;
                    if(!String.IsNullOrWhiteSpace(v)&&Path.IsPathRooted(v))return Path.GetFullPath(v);
                }
            }
            return null;
        }
        internal static string UserRoot(){
            return Reg(RegistryHive.CurrentUser,"RimeUserDir") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Rime");
        }
        internal static string Deployer(){
            var dir=Reg(RegistryHive.LocalMachine,"WeaselRoot") ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Rime","weasel-0.17.4");
            var exe=Path.Combine(dir,"WeaselDeployer.exe");
            return File.Exists(exe)?exe:null;
        }
        internal static void DownloadInstaller(){
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            string file=Path.Combine(Assets.Folder,Installer);
            if(!File.Exists(file)){
                using(var web=new WebClient()){
                    byte[] bytes=web.DownloadData(Url);
                    if(Assets.Hash(bytes)!=Digest)throw new InvalidDataException("小狼毫安装包校验失败，请从官方发布页获取。");
                    Assets.Create(file,bytes);
                }
            }
            if(Assets.Hash(File.ReadAllBytes(file))!=Digest)throw new InvalidDataException("小狼毫安装包校验失败，已停止运行。");
            using(var process=Process.Start(new ProcessStartInfo(file){UseShellExecute=true})){
                if(process!=null)process.WaitForExit();
            }
        }
        internal static void Deploy(){
            string exe=Deployer();
            if(exe==null)throw new IOException("请先安装小狼毫，再点击接入。");
            using(var process=Process.Start(new ProcessStartInfo(exe,"/deploy"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)})){
                if(!process.WaitForExit(120000)||process.ExitCode!=0)throw new IOException("请在小狼毫托盘菜单中手动选择「重新部署」。");
            }
        }
        static string Quote(string s){return "\""+s.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
        static Dictionary<string,byte[]> Content(string channel){
            if(!Regex.IsMatch(channel,@"\ADaDa_[0-9a-f]{8,48}\z"))throw new InvalidDataException("候选通道格式无效。");
            var dict=new StringBuilder();
            foreach(var line in Assets.Text("phrases.tsv").Split('\n')){
                var pair=line.Trim().Split('\t');
                if(pair.Length==2)dict.Append("  ["+Quote(pair[0])+"] = "+Quote(pair[1])+",\n");
            }
            var entries=new Dictionary<string,byte[]>{
                {"DaDa.ico",Assets.Data("DA.ico")},{"DaDa.channel",Assets.Utf8.GetBytes(channel)},
                {@"lua\dada.lua",Assets.Utf8.GetBytes(Assets.Text("dada.lua").Replace("  -- DADA_DICTIONARY",dict.ToString()))}
            };
            foreach(var name in Patches)entries[name]=Assets.Utf8.GetBytes(Assets.Text(name).Replace("DaDa_CHANNEL",channel));
            return entries;
        }
        internal static bool Enabled(string root){return File.Exists(Path.Combine(root,Profile));}
        internal static string Channel(string root){return File.ReadAllText(Path.Combine(root,"DaDa.channel")).Trim();}
        static string Conflict(string name){return name+" 已有自定义内容，已停止操作。请保留原配置并参照仓库说明。";}
        static void ValidateFolder(string root){
            if(!Path.IsPathRooted(root))throw new ArgumentException();
            string lua=Path.Combine(root,"lua");
            if(Directory.Exists(lua)&&(File.GetAttributes(lua)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("lua 是目录链接，请手动接入。");
        }
        // Preflight all destinations. Never edit a non-empty patch, dictionary or rime.lua.
        internal static void InstallTo(string root,string channel){
            ValidateFolder(root);
            string profile=Path.Combine(root,Profile);
            if(File.Exists(profile)||Directory.Exists(profile))throw new IOException(Conflict(Profile));
            var entries=Content(channel);
            var empty=new HashSet<string>();
            foreach(string name in entries.Keys.ToList()){
                string path=Path.Combine(root,name);
                if(Directory.Exists(path))throw new IOException(Conflict(name));
                if(!File.Exists(path))continue;
                if(Patches.Contains(name)&&new FileInfo(path).Length==0)empty.Add(name);
                else if(name=="default.custom.yaml"||name=="weasel.custom.yaml")entries.Remove(name);
                else throw new IOException(Conflict(name));
            }
            var moved=new List<string>();
            var made=new List<string>();
            string id=Guid.NewGuid().ToString("N");
            string suffix=".before-"+id;
            var record=new StringBuilder().AppendLine(id);
            try{
                foreach(var e in entries){
                    string path=Path.Combine(root,e.Key);
                    if(empty.Contains(e.Key)){
                        File.Move(path,path+suffix);
                        moved.Add(path);
                    }
                    Assets.Create(path,e.Value);
                    made.Add(path);
                    record.AppendLine(e.Key+"\t"+Assets.Hash(e.Value)+"\t"+(empty.Contains(e.Key)?"empty":"new"));
                }
                Assets.Create(profile,Assets.Utf8.GetBytes(record.ToString()));
            }catch{
                foreach(var path in made)File.Move(path,path+".incomplete-"+id);
                foreach(var path in moved)File.Move(path+suffix,path);
                throw;
            }
        }
        internal static void Restore(string root){
            ValidateFolder(root);
            string profile=Path.Combine(root,Profile);
            string[] lines=File.ReadAllLines(profile);
            if(lines.Length<2||!Regex.IsMatch(lines[0],@"\A[0-9a-f]{32}\z"))throw new IOException(Conflict(Profile));
            string before=".before-"+lines[0], after=".disabled-"+Guid.NewGuid().ToString("N");
            var entries=Content(Channel(root));
            var paths=new List<string>();
            var empty=new List<string>();
            foreach(var line in lines.Skip(1)){
                var parts=line.Split('\t');
                if(parts.Length!=3||!entries.Remove(parts[0])||!(parts[2]=="new"||parts[2]=="empty"))
                    throw new IOException(Conflict(Profile));
                string path=Path.Combine(root,parts[0]);
                if(!File.Exists(path)||Assets.Hash(File.ReadAllBytes(path))!=parts[1])throw new IOException(Conflict(parts[0]));
                if(parts[2]=="empty"){
                    if(!File.Exists(path+before)||new FileInfo(path+before).Length!=0)throw new IOException(Conflict(parts[0]));
                    empty.Add(path);
                }
                paths.Add(path);
            }
            if(entries.Keys.Any(k=>k!="default.custom.yaml"&&k!="weasel.custom.yaml"))throw new IOException(Conflict(Profile));
            var archived=new List<string>();
            var restored=new List<string>();
            try{
                foreach(var path in paths){File.Move(path,path+after);archived.Add(path);}
                foreach(var path in empty){File.Move(path+before,path);restored.Add(path);}
                File.Move(profile,profile+after);
            }catch{
                foreach(var path in restored)File.Move(path,path+before);
                foreach(var path in archived)File.Move(path+after,path);
                throw;
            }
        }
    }
}
