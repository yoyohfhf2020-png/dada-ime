using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace DaDa {
    internal enum ImeState { Missing, Incomplete, Disabled, Available, Pending, Legacy, InputUpdate, Ready, Unknown }

    internal static class Weasel {
        const string Installer="weasel-0.17.4.0-installer.exe";
        const string Digest="cf509534a8f5f8af9c98ed7cbb8f135439f145a8cbe7e50ede42bb5b5ab45c29";
        const string Profile="DaDa.profile";
        const int InputVersion=3;
        const string Script="DaDa.script",ScriptPrefix="DaDa/1:";
        const string Dictionary="dada_wanxiang.dict.yaml",Schema="dada_wanxiang.schema.yaml";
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
        // The upstream /S switch can also uninstall an old version. Never use it for upgrades.
        static bool HasInstallation(){
            foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
                using(var h=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
                using(var uninstall=h.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Weasel"))
                using(var installed=h.OpenSubKey(@"SOFTWARE\Rime\Weasel")){
                    if(uninstall!=null||installed!=null)return true;
                }
            }
            return Directory.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Rime"));
        }
        internal static ImeState Inspect(string root){
            try{
                bool? enabled=Native.WeaselEnabled();
                bool installed=Deployer()!=null;
                return Inspect(root,installed,enabled,!installed&&HasInstallation());
            }catch(IOException){return ImeState.Unknown;}
             catch(UnauthorizedAccessException){return ImeState.Unknown;}
             catch(System.Security.SecurityException){return ImeState.Unknown;}
        }
        internal static ImeState Inspect(string root,bool installed,bool? enabled,bool prior){
            if(enabled==null)return ImeState.Unknown;
            if(!installed)return prior||enabled.Value?ImeState.Incomplete:ImeState.Missing;
            if(!enabled.Value)return ImeState.Disabled;
            if(!Enabled(root))return ImeState.Available;
            return Deployed(root);
        }
        // A profile is written before /deploy. Verify an active compiled schema for this channel.
        static ImeState Deployed(string root){
            string build=Path.Combine(root,"build"),list=Path.Combine(build,"default.yaml");
            string patch=Path.Combine(root,"luna_pinyin.custom.yaml");
            if(File.Exists(Path.Combine(root,Schema))&&File.Exists(patch)&&
               (!File.ReadLines(patch).Any(line=>line.Trim()=="\"dada/input_version\": "+InputVersion)||
                !File.Exists(Path.Combine(root,Script))))return ImeState.InputUpdate;
            if(!File.Exists(list)||!File.Exists(Path.Combine(root,"DaDa.channel"))||
               !File.Exists(Path.Combine(root,@"lua\dada.lua")))return ImeState.Pending;
            string channel=Channel(root);
            if(!Regex.IsMatch(channel,@"\ADaDa_[0-9a-f]{8,48}\z"))return ImeState.Pending;
            bool inList=false,legacy=false;
            foreach(string line in File.ReadLines(list)){
                if(!inList){inList=line.TrimEnd()=="schema_list:";continue;}
                if(line.Length>0&&!Char.IsWhiteSpace(line[0]))break;
                var entry=Regex.Match(line,"^\\s*-\\s*schema:\\s*\"?(luna_pinyin(?:_simp)?|dada_wanxiang)\"?\\s*$");
                if(!entry.Success)continue;
                string path=Path.Combine(build,entry.Groups[1].Value+".schema.yaml");
                if(!File.Exists(path))continue;
                string yaml=File.ReadAllText(path);
                if(!yaml.Contains("lua_processor@*dada*key")||!yaml.Contains("lua_filter@*dada*translate")||
                   !Regex.IsMatch(yaml,"(?m)^  channel: \"?"+channel+"\"?\\r?$"))continue;
                if(entry.Groups[1].Value!="dada_wanxiang"){legacy=true;continue;}
                if(yaml.Contains("dictionary: dada_wanxiang")&&yaml.Contains("simplifier@dada_traditional")&&
                   Regex.IsMatch(yaml,@"(?m)^  input_version: "+InputVersion+@"\r?$")&&
                   File.Exists(Path.Combine(build,"dada_wanxiang.table.bin"))&&
                   File.Exists(Path.Combine(build,"dada_wanxiang.prism.bin")))return ImeState.Ready;
            }
            if(legacy&&!File.Exists(Path.Combine(root,Schema)))return ImeState.Legacy;
            return ImeState.Pending;
        }
        internal static string ExtractInstaller(){
            var bytes=Assets.Data("weasel-installer.exe");
            if(Assets.Hash(bytes)!=Digest)throw new InvalidDataException("内置小狼毫校验失败，请重新下载达达。");
            var file=Path.Combine(Assets.Folder,"setup-"+Guid.NewGuid().ToString("N"),Installer);
            Assets.Create(file,bytes);
            return file;
        }
        internal static void InstallWeasel(){
            if(Deployer()!=null||HasInstallation())throw new IOException("检测到安装状态变化，已停止自动安装。请重新检测。");
            string file=ExtractInstaller();
            using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(Assets.Hash(stream)!=Digest)throw new InvalidDataException("小狼毫安装包校验失败。");
                var start=new ProcessStartInfo(file,"/S"){UseShellExecute=true,Verb="runas",WorkingDirectory=Path.GetDirectoryName(file)};
                using(var process=Process.Start(start)){
                    if(process==null)throw new IOException("小狼毫安装程序未启动。");
                    process.WaitForExit();
                    if(process.ExitCode!=0)throw new IOException("小狼毫安装未完成，请检查 Windows 安装权限后重试。");
                }
            }
        }
        internal static void Deploy(){
            string exe=Deployer();
            if(exe==null)throw new IOException("请先安装小狼毫，再点击接入。");
            using(var process=Process.Start(new ProcessStartInfo(exe,"/deploy"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)})){
                if(!process.WaitForExit(300000)||process.ExitCode!=0)throw new IOException("请在小狼毫托盘菜单中手动选择「重新部署」。");
            }
        }
        static string Quote(string s){return "\""+s.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
        static byte[] Wanxiang(){
            using(var archive=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(Dictionary+".gz"))
            using(var gzip=new GZipStream(archive,CompressionMode.Decompress))
            using(var data=new MemoryStream(51*1024*1024)){
                gzip.CopyTo(data);
                return data.ToArray();
            }
        }
        static Dictionary<string,byte[]> Content(string channel){
            if(!Regex.IsMatch(channel,@"\ADaDa_[0-9a-f]{8,48}\z"))throw new InvalidDataException("候选通道格式无效。");
            var dict=new StringBuilder();
            foreach(var line in Assets.Text("phrases.tsv").Split('\n')){
                var pair=line.Trim().Split('\t');
                if(pair.Length==2)dict.Append("  ["+Quote(pair[0])+"] = "+Quote(pair[1])+",\n");
            }
            var entries=new Dictionary<string,byte[]>{
                {"DaDa.ico",Assets.Data("DA.ico")},{"DaDa.channel",Assets.Utf8.GetBytes(channel)},
                {Schema,Assets.Data(Schema)},{Dictionary,null},
                {@"lua\dada.lua",Assets.Utf8.GetBytes(Assets.Text("dada.lua").Replace("  -- DADA_DICTIONARY",dict.ToString()))}
            };
            foreach(var name in Patches)entries[name]=Assets.Utf8.GetBytes(Assets.Text(name).Replace("DaDa_CHANNEL",channel));
            return entries;
        }
        internal static bool Enabled(string root){return File.Exists(Path.Combine(root,Profile));}
        internal static string Channel(string root){return File.ReadAllText(Path.Combine(root,"DaDa.channel")).Trim();}
        // A mutable user preference, deliberately independent of the immutable profile manifest.
        // D follows the original schema default. S and T override it for all DaDa schemes.
        internal static char InputScript(string root,bool toggle=false){
            string path=Path.Combine(root,Script);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException(Conflict(Script));
            using(var file=File.Open(path,FileMode.Open,toggle?FileAccess.ReadWrite:FileAccess.Read,FileShare.ReadWrite)){
                byte[] data=new byte[ScriptPrefix.Length+1];
                if(file.Length!=data.Length||file.Read(data,0,data.Length)!=data.Length||
                   Encoding.ASCII.GetString(data,0,ScriptPrefix.Length)!=ScriptPrefix)throw new IOException(Conflict(Script));
                char mode=(char)data[ScriptPrefix.Length];
                if(mode!='D'&&mode!='S'&&mode!='T')throw new IOException(Conflict(Script));
                if(toggle){
                    if(!Enabled(root))throw new IOException("请先接入达达。");
                    mode=mode=='T'?'S':'T';
                    file.Position=ScriptPrefix.Length;
                    file.WriteByte((byte)mode);
                    file.Flush(true);
                }
                return mode;
            }
        }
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
            string script=Path.Combine(root,Script);
            if(Directory.Exists(script))throw new IOException(Conflict(Script));
            bool hasScript=File.Exists(script);
            if(hasScript)InputScript(root);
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
            // F4 and the three candidate menus have separate page sizes. Leave
            // personal defaults untouched when DaDa doesn't own the schema list.
            if(entries.ContainsKey("default.custom.yaml")){
                const string patch="luna_pinyin.custom.yaml";
                entries[patch]=Assets.Utf8.GetBytes(Assets.Utf8.GetString(entries[patch])
                    .Replace("# DADA_CANDIDATE_PAGE","\"menu/page_size\": 7"));
            }
            string id=Guid.NewGuid().ToString("N");
            string suffix=".before-"+id;
            var record=new StringBuilder().AppendLine(id);
            try{
                if(!hasScript){
                    CreateEntry(script,Assets.Utf8.GetBytes(ScriptPrefix+"D"),id);
                    made.Add(script);
                }
                foreach(var e in entries){
                    string path=Path.Combine(root,e.Key);
                    if(empty.Contains(e.Key)){
                        File.Move(path,path+suffix);
                        moved.Add(path);
                    }
                    var data=e.Key==Dictionary?Wanxiang():e.Value;
                    CreateEntry(path,data,id);
                    made.Add(path);
                    record.AppendLine(e.Key+"\t"+Assets.Hash(data)+"\t"+(empty.Contains(e.Key)?"empty":"new"));
                }
                CreateEntry(profile,Assets.Utf8.GetBytes(record.ToString()),id);
            }catch{
                foreach(var path in made)File.Move(path,path+".incomplete-"+id);
                foreach(var path in moved)File.Move(path+suffix,path);
                throw;
            }
        }
        static void CreateEntry(string path,byte[] data,string id){
            // A failed write must never block restoration of a previous empty patch.
            string temp=path+".incomplete-"+id;
            Assets.Create(temp,data);
            File.Move(temp,path);
        }
        internal static void Upgrade(string root){
            string channel=Channel(root);
            var rollback=Archive(root,true);
            try{InstallTo(root,channel);}
            catch{rollback();throw;}
        }
        internal static void Restore(string root){Archive(root);}
        static Action Archive(string root,bool upgrading=false){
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
                if(!File.Exists(path))throw new IOException(Conflict(parts[0]));
                using(var file=File.OpenRead(path))if(Assets.Hash(file)!=parts[1])throw new IOException(Conflict(parts[0]));
                if(parts[2]=="empty"){
                    if(!File.Exists(path+before)||new FileInfo(path+before).Length!=0)throw new IOException(Conflict(parts[0]));
                    empty.Add(path);
                }
                paths.Add(path);
            }
            // 2.1.0 recorded neither Wanxiang file. Never archive an unrelated dictionary.
            if(entries.ContainsKey(Dictionary)&&entries.ContainsKey(Schema)){
                foreach(var name in new[]{Schema,Dictionary}){
                    string path=Path.Combine(root,name);
                    if(upgrading&&(File.Exists(path)||Directory.Exists(path)))throw new IOException(Conflict(name));
                    entries.Remove(name);
                }
            }
            if(entries.Keys.Any(k=>k!="default.custom.yaml"&&k!="weasel.custom.yaml"))throw new IOException(Conflict(Profile));
            var archived=new List<string>();
            var restored=new List<string>();
            Action rollback=()=>{
                foreach(var path in restored)File.Move(path,path+before);
                foreach(var path in archived)File.Move(path+after,path);
            };
            try{
                foreach(var path in paths){File.Move(path,path+after);archived.Add(path);}
                foreach(var path in empty){File.Move(path+before,path);restored.Add(path);}
                File.Move(profile,profile+after);
                archived.Add(profile);
                return rollback;
            }catch{
                rollback();
                throw;
            }
        }
    }
}
