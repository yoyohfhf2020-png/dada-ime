using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace DaDa {
    sealed partial class App {
        sealed class ModelStore:MachineSettings {
            readonly Dictionary<string,object> db=new Dictionary<string,object>();
            public int failAt=-1;
            static string Key(bool x86,string path,string name){return (x86?"32":"64")+"|"+path+"|"+name;}
            internal override object Read(bool x86,string path,string name){
                object value;
                return db.TryGetValue(Key(x86,path,name),out value)?value:null;
            }
            internal override void Write(bool x86,string path,string name,object value){
                if(--failAt==0)throw new IOException("simulated write error");
                if(value==null)db.Remove(Key(x86,path,name));else db[Key(x86,path,name)]=value;
            }
            internal string State(){return new JavaScriptSerializer().Serialize(db.OrderBy(p=>p.Key).ToArray());}
            internal void SeedKeyboard(string dir){
                foreach(bool x86 in new[]{false,true}){
                    Write(x86,Registration.InProc,"",dir==null?Registration.StockTip(x86):Registration.NewTip(dir,x86));
                    Write(x86,Registration.InProc,"ThreadingModel","Apartment");
                    foreach(string lang in Registration.Languages){
                        string path=Registration.Tip(lang);
                        Write(x86,path,"Enable",lang=="0804"?1:0);
                        Write(x86,path,"IconFile",dir==null?Registration.StockTip(false):Registration.NewTip(dir,x86));
                        Write(x86,path,"Description",dir==null?"小狼毫":"达达DaDa");
                        Write(x86,path,"IconIndex",0);
                    }
                }
            }
            internal void Stock(){
                SeedKeyboard(null);
                Write(false,Registration.Startup,"WeaselServer",Path.Combine(Keyboard.Stock,"WeaselServer.exe"));
                Write(true,Registration.OldEntry,"DisplayVersion","0.17.4.0");
                Write(true,Registration.OldEntry,"UninstallString","\""+Path.Combine(Keyboard.Stock,"uninstall.exe")+"\"");
                Write(true,Registration.Rime,"WeaselRoot",Keyboard.Stock);
            }
        }
        static void CheckSetup(string qa){
            Require(Setup.Failure(412).Contains("32 位键盘")&&Setup.Failure(511).Contains("64 位键盘")&&
                Setup.Failure(712).Contains("712")&&Setup.Failure(11).Contains("权限"),
                "privacy-safe installer stage and reason");
            string absent=Path.Combine(qa,"clean-profile");
            Weasel.Preflight(absent);
            Require(!Directory.Exists(absent),"fresh install preflight has no user writes");
            string conflict=Path.Combine(absent,"luna_pinyin.custom.yaml");
            Assets.Create(conflict,Assets.Utf8.GetBytes("# personal"));
            bool blocked=false;
            try{Weasel.Preflight(absent);}catch(IOException){blocked=true;}
            Require(blocked&&Directory.GetFiles(absent).Length==1&&File.ReadAllText(conflict)=="# personal",
                "stop before elevation on personal patch conflict");
            string dir=Path.Combine(qa,"Keyboard");
            Keyboard.Extract(dir);
            Require(Keyboard.HashFile(Path.Combine(dir,"rime.dll"))=="2d8f1bc3737635a11d9fb1bfca4dc9e70533633930a8a0142a81ca879c39c45b",
                "packaged Rime 1.13.1 and native manifest");
            Require(!Directory.GetFiles(dir,"Weasel*.exe",SearchOption.AllDirectories).Any()&&
                !File.Exists(Path.Combine(dir,"WinSparkle.dll"))&&
                !System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames().Contains("weasel-installer.exe"),
                "single installer without legacy app or independent updater");
            Require(Keyboard.SafeFolderName("2.5.0-0123456789abcdef")&&!Keyboard.SafeFolderName(@"..\DaDaIME")&&
                !Keyboard.SafeFolderName(@"C:\outside"),"restrict installation paths");
            var m=new ModelStore();
            Require(Registration.Vacant(m),"empty machine");
            m.SeedKeyboard(dir);
            var clean=new Registration(m,dir,false);
            string unconfigured=m.State();
            var before=clean.Snapshot();
            clean.Apply(clean.Desired(),()=>{});
            Require(clean.Matches()&&Registration.MatchesKeyboard(m,dir)&&
                m.Read(false,Registration.Entry,"DisplayName").Equals(Keyboard.Product)&&
                m.Read(true,Registration.OldEntry,"DisplayName")==null,"fresh Windows app and keyboard");
            clean.Apply(before,()=>{});
            Require(unconfigured==m.State(),"fresh uninstall restores app settings");
            m=new ModelStore();m.Stock();
            Require(Registration.RecognizedStock(m)&&!Registration.Vacant(m),"recognize official keyboard");
            m.Write(true,Registration.Tip("0804"),"IconFile",@"C:\personal.ico");
            Require(!Registration.RecognizedStock(m),"reject a custom icon in either registry view");
            m.Write(true,Registration.Tip("0804"),"IconFile",Path.Combine(Keyboard.Base,"DaDaIcons.dll"));
            m.Write(true,Registration.Tip("0804"),"Description",Keyboard.Product);
            m.Write(false,Registration.Startup,"OtherIME","unrelated");
            Require(Registration.RecognizedStock(m),"recognize previous DA keyboard branding");
            var upgrade=new Registration(m,dir,true);
            string previous=m.State();
            before=upgrade.Snapshot();
            bool rollback=true;
            for(int i=1;i<=upgrade.Desired().Count;i++){
                m.failAt=i;
                try{upgrade.Apply(upgrade.Desired(),()=>{m.failAt=-1;throw new IOException("verification failure");});}
                catch(IOException){}
                m.failAt=-1;
                if(previous!=m.State()){rollback=false;break;}
            }
            Require(rollback,"rollback failed writes and readback on upgrade");
            upgrade.Apply(upgrade.Desired(),()=>{});
            Require(Registration.MatchesKeyboard(m,dir)&&upgrade.Matches()&&
                m.Read(false,Registration.Startup,"WeaselServer")==null&&
                ((string)m.Read(false,Registration.Startup,"DaDaIME")).EndsWith("DaDa.exe\" --tray")&&
                m.Read(false,Registration.Startup,"OtherIME").Equals("unrelated"),"one DaDa login entry, preserve other keyboards");
            Require(Registration.Languages.All(lang=>(int)m.Read(true,Registration.Tip(lang),"Enable")==
                (lang=="0804"?1:0)),"retain language enable flags");
            var json=new JavaScriptSerializer();
            upgrade.Apply(json.Deserialize<Dictionary<string,object>>(json.Serialize(before)),()=>{});
            Require(previous==m.State(),"uninstall restores original keyboard registration");
            string settings=Path.Combine(qa,"settings-profile");
            Weasel.InstallTo(settings,"DaDa_a3b4c5d6");
            var finish=Weasel.SettingsBackup(settings);
            string personal=Path.Combine(settings,"default.custom.yaml");
            File.AppendAllText(personal,"\n# personal\n");
            finish();
            Weasel.Restore(settings);
            Require(File.ReadAllText(personal).Contains("# personal")&&Directory.GetFiles(settings,"default.custom.yaml.settings-*").Length==1,
                "preserve edited schema selection and archive generated settings");
        }
    }
}
