using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Security.Principal;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DaDa {
    internal static class Native {
        // msctf.h: the first three methods of ITfInputProcessorProfileMgr, in vtable order.
        [ComImport,Guid("71C6E74C-0F28-11D8-A82A-00065B84435C"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ProfileManager {
            [PreserveSig] int ActivateProfile(uint type,ushort language,ref Guid service,ref Guid profile,IntPtr layout,uint flags);
            [PreserveSig] int DeactivateProfile(uint type,ushort language,ref Guid service,ref Guid profile,IntPtr layout,uint flags);
            [PreserveSig] int GetProfile(uint type,ushort language,ref Guid service,ref Guid profile,IntPtr layout,out InputProfile info);
        }
        [StructLayout(LayoutKind.Sequential)]
        struct InputProfile {
            public uint type;
            public ushort language;
            public Guid service,profile,category;
            public IntPtr substitute;
            public uint capabilities;
            public IntPtr layout;
            public uint flags;
        }
        internal static bool? WeaselEnabled(){
            // Weasel registers the same profile under five Chinese language IDs.
            var service=new Guid("A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A");
            var profile=new Guid("3D02CAB6-2B8E-4781-BA20-1C9267529467");
            const uint InputProcessor=1, Enabled=2;
            try{
                var cls=Type.GetTypeFromCLSID(new Guid("33C53A50-F456-4884-B049-85FD643ECFED"));
                var manager=(ProfileManager)Activator.CreateInstance(cls);
                foreach(var lang in new ushort[]{0x0804,0x0404,0x0c04,0x1004,0x1404}){
                    InputProfile info;
                    if(manager.GetProfile(InputProcessor,lang,ref service,ref profile,IntPtr.Zero,out info)==0
                        && (info.flags&Enabled)!=0)return true;
                }
                return false;
            }catch(COMException){return null;}
             catch(InvalidCastException){return null;}
        }

        [DllImport("user32.dll",SetLastError=true)] internal static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
        internal static string ReadText(){return System.Windows.Clipboard.GetText();}
        [DllImport("user32.dll")] internal static extern bool AddClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool RemoveClipboardFormatListener(IntPtr h);
        [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("user32.dll")] static extern IntPtr SetClipboardData(uint format, IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags,UIntPtr bytes);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)] internal static extern int SetCurrentProcessExplicitAppUserModelID(string id);
        internal static bool TryWrite(IntPtr owner, string text, uint? expected, out uint seq) {
            seq=0;
            if(String.IsNullOrEmpty(text) || text.IndexOf('\0')>=0) return false;
            var data=Encoding.Unicode.GetBytes(text+"\0");
            var h=GlobalAlloc(0x42,(UIntPtr)data.Length);
            if(h==IntPtr.Zero) return false;
            try {
                var p=GlobalLock(h);
                if(p==IntPtr.Zero) return false;
                try {Marshal.Copy(data,0,p,data.Length);} finally {GlobalUnlock(h);}
                if(!OpenClipboard(owner)) return false;
                try {
                    // Compare under the clipboard lock, immediately before replacing the captured text.
                    if(expected.HasValue && expected.Value!=GetClipboardSequenceNumber()) return false;
                    if(!EmptyClipboard() || SetClipboardData(13,h)==IntPtr.Zero) return false;
                    h=IntPtr.Zero;
                    seq=GetClipboardSequenceNumber();
                    return true;
                } finally {CloseClipboard();}
            } finally { if(h!=IntPtr.Zero) GlobalFree(h); }
        }
        internal static bool Register(IntPtr hwnd,int id,string spec) {
            uint mod=0x4000,key=0;
            foreach(string raw in spec.ToLowerInvariant().Split('+')){
                string s=raw.Trim();
                if(s=="ctrl"||s=="control") mod|=2;
                else if(s=="shift") mod|=4;
                else if(s=="alt") mod|=1;
                else if(s=="win") mod|=8;
                else if(key!=0) return false;
                else if(Regex.IsMatch(s,@"^[a-z0-9]$")) key=(uint)char.ToUpperInvariant(s[0]);
                else if(Regex.IsMatch(s,@"^f([1-9]|10|11)$")) key=(uint)(111+int.Parse(s.Substring(1)));
                else {
                    var codes=new Dictionary<string,uint>{{"slash",191},{"/",191},{"space",32},{"tab",9},{"comma",188},{"period",190},{"semicolon",186},{"grave",192},{"backslash",220},{"minus",189},{"equal",187}};
                    if(!codes.TryGetValue(s,out key)) return false;
                }
            }
            return key!=0 && mod!=0x4000 && RegisterHotKey(hwnd,id,mod,key);
        }
    }

    internal class Freshness {
        private uint seen;
        private long changed=-1;
        readonly long duration;
        internal Freshness(uint initial,int seconds) {seen=initial; duration=(long)seconds*Stopwatch.Frequency;}
        internal void Observe(uint seq,long now) {
            if(seq!=seen) {seen=seq; changed=now;}
        }
        internal void Own(uint seq) { seen=seq; changed=-1; }
        internal bool Allows(uint seq,long now) {
            return seq==seen && changed>=0 && now>=changed && now-changed<=duration;
        }
    }

    // Lua writes only on explicit Ctrl+Y. A separate, single-use reply pipe is opened
    // after inference finishes. Never wait for an HTTP response on Weasel's input thread.
    internal sealed class CandidateServer {
        readonly string channel;
        readonly Action<string,string,bool> notify;
        readonly Func<bool> enabled;
        readonly PipeSecurity acl = new PipeSecurity();
        int active;
        internal CandidateServer(string name, Action<string,string,bool> display, Func<bool> isEnabled=null) {
            if(!Regex.IsMatch(name,@"\ADaDa_[0-9a-f]{8,48}\z")) throw new FormatException();
            channel=name; notify=display; enabled=isEnabled;
            acl.SetAccessRuleProtection(true,false);
            acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,AccessControlType.Deny));
            acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        }
        NamedPipeServerStream Server(string name,PipeDirection direction) {
            return new NamedPipeServerStream(name,direction,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl);
        }
        internal void Start() {
            var first=Server(channel,PipeDirection.In);
            var thread=new Thread(()=> Listen(first)){IsBackground=true};
            thread.Start();
        }
        void Listen(NamedPipeServerStream next) {
            for(;;) {
                try {
                    using(var pipe=next ?? Server(channel,PipeDirection.In)) {
                        next=null;
                        pipe.WaitForConnection();
                        byte[] buf=new byte[512];
                        var read=pipe.ReadAsync(buf,0,buf.Length);
                        if(!read.Wait(1000) || read.Result==0 || read.Result>=buf.Length) continue;
                        var parts=new UTF8Encoding(false,true).GetString(buf,0,read.Result).Split('\t');
                        if(parts.Length!=2 || !Regex.IsMatch(parts[0],"^[0-9a-f]{12,24}$") ||
                           parts[1].Length>128 || String.IsNullOrWhiteSpace(parts[1]) || Regex.IsMatch(parts[1],@"\p{Cc}")) continue;
                        if(enabled!=null&&!enabled())continue;
                        if(Interlocked.CompareExchange(ref active,1,0)==0){
                            var translate=Engine.Prepare("to-english",parts[1],true);
                            Task.Run(()=>Respond(parts[0],translate));
                        }
                        else notify("正在翻译上一条","请稍后再试",true);
                    }
                } catch { Thread.Sleep(200); }
            }
        }
        async Task Respond(string id,Func<Answer> translate) {
            bool released=false;
            try {
                notify("正在翻译候选","可以继续打字，原文不会自动替换",false);
                var ans=translate();
                var output=Regex.Replace(ans.output??"", @"\s+"," ").Trim();
                bool valid=ans.ok && output.Length>0 && Encoding.UTF8.GetByteCount(output)<=1024 && !Regex.IsMatch(output,@"\p{Cc}");
                using(var reply=Server(channel+"_"+id,PipeDirection.Out)) {
                    var wait=Task.Factory.FromAsync(reply.BeginWaitForConnection,reply.EndWaitForConnection,null);
                    if(valid) notify("英文候选已就绪","再按 Ctrl + Y 查看，空格确认",false);
                    else notify("未能生成英文候选",ans.ok?"请用面板处理长句":ans.Problem(),true);
                    // Don't block future requests while this result waits for selection.
                    Interlocked.Exchange(ref active,0);released=true;
                    if(await Task.WhenAny(wait,Task.Delay(41000))==wait) {
                        await wait;
                        byte[] data=Encoding.UTF8.GetBytes(valid?"+"+output:"-");
                        reply.Write(data,0,data.Length);
                    } else {
                        reply.Close();
                        try {await wait;} catch(ObjectDisposedException){} catch(IOException){}
                    }
                }
            } catch { if(!released)Interlocked.Exchange(ref active,0); }
        }
    }
}
