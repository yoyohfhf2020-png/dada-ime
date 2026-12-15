using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace DaDa {
    // The 0.17.4 TSF client and the DaDa build of that client use the same
    // profile. A version change must not remove and re-add a user's keyboard.
    internal class MachineSettings {
        internal virtual object Read(bool x86,string path,string name){
            using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,x86?RegistryView.Registry32:RegistryView.Registry64))
            using(var key=hive.OpenSubKey(path)){
                if(key==null)return null;
                return key.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
        }
        internal virtual void Write(bool x86,string path,string name,object value){
            using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,x86?RegistryView.Registry32:RegistryView.Registry64))
            using(var key=value==null?hive.OpenSubKey(path,true):hive.CreateSubKey(path)){
                if(value==null){if(key!=null)key.DeleteValue(name,false);}
                else if(value is string||value is int)key.SetValue(name,value);
                else throw new InvalidDataException("不支持的注册信息类型。");
            }
        }
    }

    internal sealed class Registration {
        internal const string Service="{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}";
        internal const string Profile="{3D02CAB6-2B8E-4781-BA20-1C9267529467}";
        internal const string Com=@"SOFTWARE\Classes\CLSID\"+Service;
        internal const string InProc=Com+@"\InprocServer32";
        internal const string Rime=@"SOFTWARE\Rime\Weasel";
        internal const string Current=@"SOFTWARE\Microsoft\Windows\CurrentVersion\";
        internal const string Startup=Current+"Run";
        internal const string OldEntry=Current+@"Uninstall\Weasel",Entry=Current+@"Uninstall\DaDaIME";
        internal const string Project="https://github.com/yoyohfhf2020-png/dada-ime";
        internal static readonly string[] Languages={"0804","0404","0C04","1004","1404"};
        internal static string Tip(string lang){
            return @"SOFTWARE\Microsoft\CTF\TIP\"+Service+@"\LanguageProfile\0x0000"+lang+@"\"+Profile;
        }
        internal static string StockTip(bool x86){
            return Path.Combine(Environment.GetFolderPath(x86?Environment.SpecialFolder.SystemX86:Environment.SpecialFolder.System),"weasel.dll");
        }
        internal static string NewTip(string dir,bool x86){return Path.Combine(dir,x86?"DaDaTip32.dll":"DaDaTip64.dll");}
        internal static bool RecognizedIcon(string path,object index){
            return Object.Equals(index,0)&&(Keyboard.Same(path,StockTip(false))||Keyboard.Same(path,StockTip(true))||
                Keyboard.Same(path,Path.Combine(Keyboard.Base,"DaDa-2.ico"))||Keyboard.Same(path,Path.Combine(Keyboard.Base,"DaDaIcons.dll")));
        }
        internal static bool RecognizedStock(MachineSettings m){
            string command=m.Read(false,Startup,"WeaselServer") as string;
            if(command!=null&&!Keyboard.Same(command.Trim('"'),Path.Combine(Keyboard.Stock,"WeaselServer.exe")))return false;
            if(!Keyboard.Same(m.Read(true,Rime,"WeaselRoot") as string,Keyboard.Stock)||
               !Object.Equals(m.Read(true,OldEntry,"DisplayVersion"),"0.17.4.0")||
               !Keyboard.Same((m.Read(true,OldEntry,"UninstallString") as string??"").Trim('"'),Path.Combine(Keyboard.Stock,"uninstall.exe")))return false;
            foreach(bool x86 in new[]{false,true}){
                if(!Keyboard.Same(m.Read(x86,InProc,"") as string,StockTip(x86))||
                   !Object.Equals(m.Read(x86,InProc,"ThreadingModel"),"Apartment"))return false;
                foreach(string lang in Languages){
                    string key=Tip(lang);
                    if(!new[]{"小狼毫","Weasel",Keyboard.Product}.Contains(m.Read(x86,key,"Description") as string)||
                       !RecognizedIcon(m.Read(x86,key,"IconFile") as string,m.Read(x86,key,"IconIndex")))return false;
                }
            }
            return true;
        }
        internal static bool MatchesKeyboard(MachineSettings machine,string dir){
            foreach(bool x86 in new[]{false,true}){
                if(!Keyboard.Same(machine.Read(x86,InProc,"") as string,NewTip(dir,x86)))return false;
                foreach(string lang in Languages){
                    string path=Tip(lang);
                    if(!Object.Equals(machine.Read(x86,path,"Description"),Keyboard.Product)||
                       !Keyboard.Same(machine.Read(x86,path,"IconFile") as string,NewTip(dir,false))||
                       !Object.Equals(machine.Read(x86,path,"IconIndex"),0))return false;
                }
            }
            return true;
        }
        internal static bool Vacant(MachineSettings machine){
            foreach(bool x86 in new[]{false,true}){
                if(machine.Read(x86,InProc,"")!=null||machine.Read(x86,Rime,"WeaselRoot")!=null||
                   machine.Read(x86,OldEntry,"UninstallString")!=null||machine.Read(x86,Entry,"UninstallString")!=null||
                   machine.Read(x86,Startup,"WeaselServer")!=null||machine.Read(x86,Startup,"DaDaIME")!=null)return false;
                foreach(string lang in Languages)if(machine.Read(x86,Tip(lang),"Description")!=null)return false;
            }
            return true;
        }

        sealed class Item {
            public bool X86;
            public string Key,Name;
            public object Value;
            public string Id {get{return (X86?"32":"64")+"|"+Key+"|"+Name;}}
        }
        readonly MachineSettings machine;
        readonly List<Item> items=new List<Item>();
        void Set(bool x86,string key,string name,object value){
            items.Add(new Item{X86=x86,Key=key,Name=name,Value=value});
        }
        internal Registration(MachineSettings store,string dir,bool stock,string version=Keyboard.Version,bool relocate=false){
            machine=store;
            string app=Path.Combine(dir,Keyboard.Client),quoted="\""+app+"\"";
            // For a migration keep the original application's uninstall slot so
            // Windows lists exactly one product. Preserve its fields for removal.
            string entry=stock?OldEntry:Entry;
            Set(stock,entry,"DisplayName",Keyboard.Product);
            Set(stock,entry,"DisplayIcon",quoted+",0");
            Set(stock,entry,"DisplayVersion",version);
            Set(stock,entry,"InstallLocation",dir);
            Set(stock,entry,"Publisher","DaDa");
            Set(stock,entry,"URLInfoAbout",Project);
            Set(stock,entry,"HelpLink",Project+"/blob/main/docs/guide.md");
            Set(stock,entry,"UninstallString",quoted+" --uninstall");
            Set(stock,entry,"NoModify",1);
            Set(stock,entry,"NoRepair",1);
            if(stock)Set(false,Startup,"WeaselServer",null);
            if(stock||relocate){
                // Existing TSF profiles keep their enabled/default state.
                // A fresh install alone needs DllRegisterServer.
                foreach(bool x86 in new[]{false,true}){
                    Set(x86,Com,"","DaDa");
                    Set(x86,InProc,"",NewTip(dir,x86));
                }
            }
            foreach(bool x86 in new[]{false,true}){
                foreach(string lang in Languages){
                    Set(x86,Tip(lang),"Description",Keyboard.Product);
                    Set(x86,Tip(lang),"IconFile",NewTip(dir,false));
                    Set(x86,Tip(lang),"IconIndex",0);
                }
            }
            Set(false,Startup,"DaDaIME",quoted+(version==Keyboard.PreviousVersion?" --tray":" --background"));
            Set(false,Keyboard.MachineKey,"Package",Path.GetFileName(dir));
        }
        internal Dictionary<string,object> Snapshot(){
            return items.ToDictionary(i=>i.Id,i=>machine.Read(i.X86,i.Key,i.Name));
        }
        internal Dictionary<string,object> Desired(){return items.ToDictionary(i=>i.Id,i=>i.Value);}
        internal bool Matches(){
            return items.All(i=>Object.Equals(machine.Read(i.X86,i.Key,i.Name),i.Value));
        }
        internal void Validate(Dictionary<string,object> values){
            // The backup contains data only. All keys and value names are fixed
            // by the installer, never taken from a file or command-line argument.
            if(values==null||values.Count!=items.Count||items.Any(i=>!values.ContainsKey(i.Id)||
               !(values[i.Id]==null||values[i.Id] is string||values[i.Id] is int)))
                throw new InvalidDataException("安装记录不完整。");
        }
        internal void Write(Dictionary<string,object> values){
            Validate(values);
            foreach(var i in items){
                if(!Object.Equals(machine.Read(i.X86,i.Key,i.Name),values[i.Id]))
                    machine.Write(i.X86,i.Key,i.Name,values[i.Id]);
            }
            if(items.Any(i=>!Object.Equals(machine.Read(i.X86,i.Key,i.Name),values[i.Id])))
                throw new IOException("Windows 注册结果与预期不符。");
        }
        internal void Apply(Dictionary<string,object> target,Action finish){
            var before=Snapshot();
            try{Write(target);finish();}
            catch{Write(before);throw;}
        }
        internal static bool PreviousMatches(MachineSettings store,string dir,bool stock){
            return Keyboard.SafeFolderName(Path.GetFileName(dir))&&
                Path.GetFileName(dir).StartsWith(Keyboard.PreviousVersion+"-",StringComparison.Ordinal)&&
                store.Read(!stock,stock?Entry:OldEntry,"UninstallString")==null&&
                store.Read(true,Startup,"DaDaIME")==null&&
                MatchesKeyboard(store,dir)&&new Registration(store,dir,stock,Keyboard.PreviousVersion).Matches();
        }
    }
}
