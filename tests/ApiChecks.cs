using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DaDa {
    sealed partial class App {
        void WaitForApi(){
            var timer=Stopwatch.StartNew();
            while((apiPending||busy||statusPending)&&timer.ElapsedMilliseconds<16000){
                win.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                Thread.Sleep(10);
            }
            Require(!apiPending&&!busy&&!statusPending,"API UI remained responsive");
        }
        static void InvalidEndpoint(Provider p,string url){
            try{p.Normalize(url);}
            catch(ApiProblem){return;}
            throw new Exception("Untrusted endpoint accepted");
        }
        void CheckApi(string qa,int port){
            Require(ApiClient.ModernTlsDefaults,"target .NET Framework 4.8 and use Windows TLS defaults");
            var tls=new WebException("raw diagnostics",new ArgumentException("private detail","sslProtocolType"),
                WebExceptionStatus.ReceiveFailure,null);
            var problem=ApiClient.ConnectionError(tls).Message;
            Require(problem.Contains("TLS")&&!problem.Contains("private")&&!problem.Contains("raw"),"recognize legacy TLS initialization failure without exposing details");
            Require(ApiClient.ConnectionError(new WebException("",WebExceptionStatus.NameResolutionFailure)).Message.Contains("DNS"),"identify DNS failure");
            Require(ApiClient.ConnectionError(new WebException("",WebExceptionStatus.ProxyNameResolutionFailure)).Message.Contains("代理"),"identify proxy failure");
            Require(ApiClient.ConnectionError(new WebException("",WebExceptionStatus.TrustFailure)).Message.Contains("证书"),"identify certificate failure");
            ApiClient.FixturePort=port;
            var custom=Provider.Find("custom");
            foreach(var url in new[]{"http://example.com/v1","file:///C:/example","https://user@example.com/v1",
                        "https://example.com/v1?key=hidden","https://example.com/#test","https://example.com/v1\r\nFake: header"})
                InvalidEndpoint(custom,url);
            InvalidEndpoint(Provider.Find("deepseek"),"https://unrelated.example/v1");
            InvalidEndpoint(Provider.Find("qwen"),"https://dashscope.aliyuncs.com.example/compatible-mode/v1");
            Require(custom.Normalize("https://gateway.example/gateway/v1/chat/completions/")=="https://gateway.example/gateway/v1",
                "normalize full completion endpoint without duplicate suffix");
            foreach(var provider in Provider.All.Where(p=>p.Id!="custom"))Require(provider.Normalize(provider.Base)==provider.Base,"validate preset "+provider.Id);
            Require(Provider.Find("qwen").Normalize("https://test.cn-beijing.maas.aliyuncs.com/compatible-mode/v1/").EndsWith("/v1"),"Qwen workspace domain");
            Require(ApiSettings.Active==null&&!ApiSettings.Unreadable,"API default off");
            var folder=Assets.Folder;
            try{
                Assets.Folder=Path.Combine(qa,"invalid-settings");
                var damaged=Path.Combine(Assets.Folder,"api-profiles.dat");
                var fixture=new byte[]{0,1,2,3};
                Assets.Create(damaged,fixture);
                ApiSettings.Load();
                bool refused=false;
                try{ApiSettings.Remove("deepseek");}catch(ApiProblem){refused=true;}
                Require(refused&&ApiSettings.Unreadable&&ApiSettings.Active==null&&
                    File.ReadAllBytes(damaged).SequenceEqual(fixture),"preserve unreadable encrypted settings");
            }finally{Assets.Folder=folder;ApiSettings.Load();}
            Engine.Select(new Model(port,"fixture"));
            Options(true);
            Btn("ApiOpen").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var key=Ui<PasswordBox>("ApiKey");
            var providers=Ui<ComboBox>("ApiProvider");
            var models=Ui<ComboBox>("ApiModel");
            var address=Ui<TextBox>("ApiAddress");
            var flags=Ui<CheckBox>("ApiCandidates");
            Require(Ui<Grid>("ApiPage").IsVisible&&EditingProvider.Id=="deepseek"&&address.IsReadOnly&&
                flags.IsChecked==true&&Ui<CheckBox>("ApiShortcuts").IsChecked==false,"DeepSeek page and explicit API scopes");
            Shot(win,Path.Combine(qa,"api.png"));
            Require(Ui<ScrollViewer>("ApiScroll").ScrollableHeight<1,"all API inputs visible");
            Require(Btn("ApiHelp").IsVisible&&EditingProvider.HelpUrl.StartsWith("https://api-docs.deepseek.com/"),"fixed provider documentation");
            Btn("ApiTest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!apiPending&&Txt("ApiStatus").Text.Contains("API Key"),"block test without key");
            string sample=Guid.NewGuid().ToString("N");
            key.Password=sample;
            Ui<ComboBox>("ApiStyle").SelectedIndex=1;
            Btn("ApiList").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitForApi();
            Require(models.Items.Count==2&&models.Text=="deepseek-flash","fetch and deduplicate model IDs");
            Btn("ApiTest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            WaitForApi();
            Require(Txt("ApiStatus").Text.Contains("测试成功")&&Txt("ApiStatus").Text.Contains("Lovely weather today.")&&
                !Txt("ApiStatus").Text.Contains("private")&&ApiSettings.Active==null,"fixed test request and translation preview without activating provider");
            confirmApiTest=question=>false;
            SaveApi();
            Require(ApiSettings.Active==null,"declined activation does not persist");
            confirmApiTest=question=>!question.Contains(sample);
            flags.IsChecked=false;
            SaveApi();
            Require(key.Password==""&&ApiSettings.Active!=null&&ApiSettings.Active.Secret==sample,"activate and clear password field");
            var storage=Path.Combine(Assets.Folder,"api-profiles.dat");
            var stored=Assets.Utf8.GetString(File.ReadAllBytes(storage));
            Require(!stored.Contains(sample)&&!stored.Contains("deepseek-flash")&&!stored.Contains("api.deepseek.com"),"no plaintext profile in storage");
            Engine.Load();
            Require(ApiSettings.Active!=null&&ApiSettings.Active.Secret==sample&&!ApiSettings.Active.Candidates,"DPAPI round trip");
            CheckService();
            Require(Txt("Status").Text=="API 已启用"&&!statusPending,"no polling of API services");
            Require(Engine.Run("to-english","你好",false).engine.Contains("离线"),"dictionary before API");
            Require(Engine.Run("s2t","网络",false).output=="網絡","conversion stays offline");
            Require(Engine.Run("to-english","sk-"+sample,false).Problem().Contains("API Key"),"block pasted credential in panel");
            Require(Engine.Run("to-english","中国",true).engine=="本机 AI","candidate cloud scope off");
            Require(Engine.Run("translate-auto","A new sentence.",false,true).engine=="本机 AI","clipboard cloud scope off");
            Engine.Select(null);
            Require(!Engine.Run("to-english","中国",true).ok&&!Engine.Run("translate-auto","A new sentence.",false,true).ok,
                "no implicit cloud use without local fallback");
            Engine.Select(new Model(port,"fixture"));
            Options(false);Choose(0);input.Text="A new sentence.";
            Manual();WaitForApi();
            Require(output.Text=="新的句子。"&&Txt("Caption").Text.Contains("DeepSeek"),"panel calls active API and shows source");
            Shot(win,Path.Combine(qa,"api-result.png"));
            OpenApi();
            Require(ReadProfile(true).Secret==sample&&key.Password==""&&Ui<ComboBox>("ApiStyle").SelectedIndex==1,"reuse saved key only on original endpoint");
            var queued=Engine.Prepare("to-english","中国",true);
            var clip=Engine.Prepare("translate-auto","A new sentence.",false,true);
            providers.SelectedItem=Provider.Find("qwen");
            Require(key.Password==""&&models.Text=="qwen-plus"&&!address.IsReadOnly,"provider switch clears credential and changes model");
            address.Text="https://test.cn-beijing.maas.aliyuncs.com/compatible-mode/v1";
            key.Password=Guid.NewGuid().ToString("N");
            Ui<CheckBox>("ApiShortcuts").IsChecked=true;
            SaveApi();
            Require(queued().Problem().Contains("设置已更改")&&clip().Problem().Contains("设置已更改"),"no queued text forwarded after changing provider");
            Require(Engine.Run("to-english",sample,false,true).Problem().Contains("API Key"),"block clipboard credential belonging to another service");
            Shot(win,Path.Combine(qa,"api-qwen.png"));
            Require(Ui<ScrollViewer>("ApiScroll").ScrollableHeight<1,"Qwen settings fit after enabling both shortcuts");
            Require(Engine.Run("to-english","发票已收到。",false,true).output=="Invoice received.","Qwen shortcut via workspace endpoint");
            CheckHiddenShortcut("发票已收到。","Invoice received.","hidden authorized API shortcut");
            ShowMain();OpenApi();
            providers.SelectedItem=custom;
            Require(!Btn("ApiHelp").IsVisible&&key.Password==""&&models.Text=="","fresh custom gateway has no inferred data or external links");
            address.Text="https://gateway.example/gateway/v1/chat/completions";
            key.Password=Guid.NewGuid().ToString("N");
            models.Text="org/example";
            SaveApi();
            Require(Engine.Run("to-english","发票已收到。",false).output=="Invoice received.","custom endpoint and manual model");
            address.Text="https://different.example/v1";
            bool blocked=false;
            try{ReadProfile(true);}catch(ApiProblem){blocked=true;}
            Require(blocked,"never reuse saved key on changed endpoint");
            providers.SelectedItem=Provider.Find("openai");
            key.Password=Guid.NewGuid().ToString("N");
            SaveApi();
            Require(Engine.Run("to-english","发票已收到。",false).output=="Invoice received.","OpenAI token parameter");
            providers.SelectedItem=Provider.Find("qwen");
            ForgetApi();ApiSettings.Load();
            Require(ApiSettings.Get("qwen")==null&&ApiSettings.Get("deepseek")!=null&&ApiSettings.Active.Service=="openai","forget one provider without affecting others");
            foreach(var service in new[]{"glm","ark","siliconflow","gemini","openrouter"}){
                providers.SelectedItem=Provider.Find(service);
                key.Password=Guid.NewGuid().ToString("N");
                if(service=="ark")models.Text="ep-0001";
                if(service=="openrouter")models.Text="org/example";
                Ui<ComboBox>("ApiStyle").SelectedIndex=2;
                SaveApi();
                Require(Engine.Run("to-english","发票已收到。",false).output=="Invoice received.","conversational preset "+service);
            }
            providers.SelectedItem=Provider.Find("deepseek");
            foreach(var id in new[]{"fail-400","fail-401","fail-402","fail-403","fail-404","fail-429","fail-500","fail-307",
                      "invalid","empty","only-thoughts","truncated","echo","oversize","timeout"}){
                models.Text=id;
                SaveApi();
                if(id=="timeout")ApiClient.FixtureTimeout=500;
                var res=Engine.Run("translate-auto","A new sentence.",false);
                ApiClient.FixtureTimeout=0;
                Require(!res.ok&&!res.Problem().Contains(sample)&&!res.Problem().Contains("raw server details"),"safe failure "+id);
                if(id=="fail-401")Require(res.Problem().Contains("认证"),"authentication error feedback");
                if(id=="fail-402")Require(res.Problem().Contains("余额"),"balance error feedback");
                if(id=="fail-307")Require(res.Problem().Contains("跳转"),"redirect rejected");
                if(id=="timeout")Require(res.Problem().Contains("超时"),"bounded API wait");
            }
            models.Text="fail-500";
            Ui<CheckBox>("ApiFallback").IsChecked=true;SaveApi();
            var fallback=Engine.Run("translate-auto","A new sentence.",false);
            Require(fallback.ok&&fallback.output=="一个新句子。"&&fallback.engine.Contains("本机"),"explicit local fallback");
            DisableApi();ApiSettings.Load();
            Require(ApiSettings.Active==null&&ApiSettings.Get("deepseek")!=null&&Engine.Selected!=null,"disable API while retaining local model");
            WaitForApi();
            models.Text="deepseek-flash";flags.IsChecked=true;
            Ui<CheckBox>("ApiFallback").IsChecked=false;SaveApi();ApiSettings.Load();
            Require(ApiSettings.Active.Candidates&&ApiSettings.Active.ModelId=="deepseek-flash","API candidate request enabled");
            Options(true);Shot(win,Path.Combine(qa,"api-settings.png"));
        }
    }
}
