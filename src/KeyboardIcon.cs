using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace DaDa {
    // The switcher uses the registered TSF profile, separately from Rime's schema icons.
    internal static class KeyboardIcon {
        const string Profile=@"SOFTWARE\Microsoft\CTF\TIP\{A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A}\LanguageProfile\0x00000804\{3D02CAB6-2B8E-4781-BA20-1C9267529467}";
        static readonly string Original=Path.Combine(Environment.SystemDirectory,"weasel.dll");
        static readonly string Icon=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"DaDaIME","DaDa-2.ico");
        internal static bool? Recognize(string path,int index){
            if(index!=0)return null;
            if(String.Equals(path,Original,StringComparison.OrdinalIgnoreCase))return false;
            if(String.Equals(path,Icon,StringComparison.OrdinalIgnoreCase))return true;
            return null;
        }
        static bool? Read(RegistryKey key){
            if(key==null||key.GetValueKind("IconFile")!=RegistryValueKind.String)return null;
            return Recognize(key.GetValue("IconFile") as string,(int)key.GetValue("IconIndex",-1));
        }
        internal static bool? Applied(){
            try{using(var key=Registry.LocalMachine.OpenSubKey(Profile))return Read(key);}
            catch{return null;}
        }
        internal static bool Request(bool apply){
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                apply?"--apply-da-icon":"--restore-weasel-icon"){UseShellExecute=true,Verb="runas"};
            using(var proc=Process.Start(start)){
                if(proc==null)return false;
                proc.WaitForExit();
                return proc.ExitCode==0&&Applied()==apply;
            }
        }
        // Fixed paths only. Do not rewrite descriptions, enable flags, custom icons or system DLLs.
        internal static int Set(bool apply){
            try{
                using(var key=Registry.LocalMachine.OpenSubKey(Profile,true)){
                    bool? previous=Read(key);
                    if(!previous.HasValue||previous.Value==apply||!File.Exists(Original))return 1;
                    if(apply){
                        var dir=Path.GetDirectoryName(Icon);
                        Directory.CreateDirectory(dir);
                        if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return 1;
                        byte[] bytes=Assets.Data("DA.ico");
                        if(!File.Exists(Icon))Assets.Create(Icon,bytes);
                        if((File.GetAttributes(Icon)&FileAttributes.ReparsePoint)!=0||
                           Assets.Hash(File.ReadAllBytes(Icon))!=Assets.Hash(bytes))return 1;
                    }
                    key.SetValue("IconFile",apply?Icon:Original,RegistryValueKind.String);
                    return Read(key)==apply?0:1;
                }
            }catch{return 1;}
        }
    }
}
