using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DaDa {
    sealed partial class App {
        bool apiPending,loadingApi;
        int apiPageVersion;
        Provider EditingProvider {get{return Ui<ComboBox>("ApiProvider").SelectedItem as Provider;}}
        void BindApi(){
            var providers=Ui<ComboBox>("ApiProvider");
            providers.ItemsSource=Provider.All;
            Ui<ComboBox>("ApiStyle").ItemsSource=new[]{"自然准确","商务简洁","日常口语"};
            providers.SelectionChanged+=(o,e)=>{if(!loadingApi)LoadProvider();};
            Ui<TextBox>("ApiAddress").TextChanged+=(o,e)=>{
                if(loadingApi||EditingProvider==null)return;
                Ui<PasswordBox>("ApiKey").Clear();
                UpdateKeyHint();
                ApiMessage("地址已更改。请确认这是可信的服务，密钥仅能在原地址复用。");
            };
            Ui<PasswordBox>("ApiKey").PasswordChanged+=(o,e)=>UpdateKeyHint();
            Btn("ApiOpen").Click+=(o,e)=>OpenApi();
            Btn("ApiHelp").Click+=(o,e)=>{
                string url=EditingProvider==null?null:EditingProvider.HelpUrl;
                if(url==null)return;
                try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
                catch{ApiMessage("无法打开浏览器，请前往服务商官网查看 API 文档。",true);}
            };
            Btn("ApiBack").Click+=(o,e)=>Options(true);
            Btn("ApiList").Click+=(o,e)=>ProbeApi(true);
            Btn("ApiTest").Click+=(o,e)=>ProbeApi(false);
            Btn("ApiSave").Click+=(o,e)=>SaveApi();
            Btn("ApiOff").Click+=(o,e)=>DisableApi();
            Btn("ApiForget").Click+=(o,e)=>ForgetApi();
        }
        void ApiMessage(string message,bool error=false){
            var line=Txt("ApiStatus");
            line.Text=message;line.ToolTip=message;
            line.Foreground=Color(error?"#AF352A":"#385585");
        }
        void RefreshApiSummary(){
            var profile=ApiSettings.Active;
            string summary=profile==null?"已关闭 · 可选 DeepSeek、通义千问等服务":
                "已启用 · "+profile.Source.Name+" / "+profile.ModelId;
            if(ApiSettings.Unreadable)summary="原 API 设置无法解密，服务已停用";
            Txt("ApiSummary").Text=summary;Txt("ApiSummary").ToolTip=summary;
            Btn("ApiOpen").Content=profile==null?"配置 API":"管理 API";
            Btn("ApiOpen").IsEnabled=!installing;
        }
        void OpenApi(){
            if(installing||apiPending)return;
            Ui<Grid>("ToolsPage").Visibility=Visibility.Collapsed;
            apiPageVersion++;
            Ui<Grid>("Welcome").Visibility=Ui<Grid>("Body").Visibility=Ui<Grid>("Footer").Visibility=
                Ui<Border>("Options").Visibility=Btn("Setup").Visibility=Btn("Server").Visibility=Visibility.Collapsed;
            Ui<Grid>("ApiPage").Visibility=Visibility.Visible;
            var active=ApiSettings.Active;
            loadingApi=true;
            Ui<ComboBox>("ApiProvider").SelectedItem=active==null?Provider.All[0]:active.Source;
            loadingApi=false;
            LoadProvider();
            Ui<ScrollViewer>("ApiScroll").ScrollToTop();
        }
        void LeaveApi(){
            if(Ui<Grid>("ApiPage").Visibility==Visibility.Collapsed)return;
            apiPageVersion++;
            Ui<PasswordBox>("ApiKey").Clear();
            Ui<Grid>("ApiPage").Visibility=Visibility.Collapsed;
        }
        void LoadProvider(){
            var provider=EditingProvider;
            if(provider==null)return;
            loadingApi=true;
            var profile=ApiSettings.Get(provider.Id);
            Btn("ApiHelp").Visibility=provider.HelpUrl==null?Visibility.Collapsed:Visibility.Visible;
            Btn("ApiHelp").ToolTip=provider.HelpUrl;
            var address=Ui<TextBox>("ApiAddress");
            address.IsReadOnly=!provider.Editable;
            address.Text=profile==null?provider.Base:profile.Endpoint;
            address.ToolTip=provider.Hint;
            Ui<Border>("ApiAddressBox").Background=Color(provider.Editable?"#FFFFFF":"#F4F7FC");
            Ui<PasswordBox>("ApiKey").Clear();
            var models=Ui<ComboBox>("ApiModel");
            models.ItemsSource=provider.Models;
            models.Text=profile==null?provider.Models.FirstOrDefault()??"":profile.ModelId;
            Ui<ComboBox>("ApiStyle").SelectedIndex=profile==null?0:profile.Style;
            Ui<CheckBox>("ApiCandidates").IsChecked=profile==null||profile.Candidates;
            Ui<CheckBox>("ApiShortcuts").IsChecked=profile!=null&&profile.Shortcuts;
            Ui<CheckBox>("ApiFallback").IsChecked=profile!=null&&profile.LocalFallback;
            Ui<CheckBox>("ApiFallback").IsEnabled=Engine.Selected!=null;
            Ui<CheckBox>("ApiFallback").ToolTip=Engine.Selected==null?"先在「翻译与快捷键」中连接本机 AI":"仅在所选 API 失败时改用本机模型";
            loadingApi=false;
            UpdateKeyHint();ApiButtons();
            if(ApiSettings.Unreadable)ApiMessage("无法解密原 API 设置，已保留原文件。请使用原 Windows 账户。",true);
            else ApiMessage((profile!=null&&ApiSettings.Active==profile?"当前服务 · ":"")+provider.Hint);
        }
        void UpdateKeyHint(){
            var key=Ui<PasswordBox>("ApiKey");
            var hint=Txt("ApiKeyHint");
            using(var safe=key.SecurePassword)hint.Visibility=safe.Length==0?Visibility.Visible:Visibility.Collapsed;
            var provider=EditingProvider;
            var saved=provider==null?null:ApiSettings.Get(provider.Id);
            string normalized=null;
            if(saved!=null)try{normalized=provider.Normalize(Ui<TextBox>("ApiAddress").Text);}catch(ApiProblem){}
            hint.Text=saved!=null&&saved.Endpoint==normalized?"密钥已保存，留空继续使用":"粘贴服务商密钥";
        }
        void ApiButtons(){
            Ui<StackPanel>("ApiForm").IsEnabled=!apiPending;
            Btn("ApiSave").IsEnabled=!apiPending&&!ApiSettings.Unreadable;
            Btn("ApiOff").IsEnabled=!apiPending&&ApiSettings.Active!=null;
            Btn("ApiForget").IsEnabled=!apiPending&&EditingProvider!=null&&ApiSettings.Get(EditingProvider.Id)!=null;
            Btn("ApiBack").IsEnabled=!apiPending;
        }
        ApiProfile ReadProfile(bool needModel){
            var provider=EditingProvider;
            if(provider==null)throw new ApiProblem("请选择服务商。");
            string endpoint=provider.Normalize(Ui<TextBox>("ApiAddress").Text);
            if(ApiSettings.IncludesKey(endpoint)||ApiSettings.IncludesKey(Ui<ComboBox>("ApiModel").Text))
                throw new ApiProblem("请仅在 API Key 栏填写密钥。");
            var saved=ApiSettings.Get(provider.Id);
            string key=Ui<PasswordBox>("ApiKey").Password.Trim();
            if(key.Length==0&&saved!=null){
                if(saved.Endpoint!=endpoint)throw new ApiProblem("接口地址已修改，请为新地址重新填写密钥。");
                key=saved.Secret;
            }
            var profile=new ApiProfile{
                Service=provider.Id,Endpoint=endpoint,Secret=key,
                ModelId=Ui<ComboBox>("ApiModel").Text.Trim(),
                Style=Ui<ComboBox>("ApiStyle").SelectedIndex,
                Candidates=Ui<CheckBox>("ApiCandidates").IsChecked==true,
                Shortcuts=Ui<CheckBox>("ApiShortcuts").IsChecked==true,
                LocalFallback=Engine.Selected!=null&&Ui<CheckBox>("ApiFallback").IsChecked==true
            };
            profile.Validate(needModel);
            return profile;
        }
        async void ProbeApi(bool list){
            if(apiPending)return;
            int page=apiPageVersion;
            try{
                var p=ReadProfile(!list);
                apiPending=true;ApiButtons();
                if(list){
                    ApiMessage("正在获取模型列表…");
                    var ids=await Task.Run(()=>ApiClient.List(p));
                    if(page!=apiPageVersion)return;
                    if(ids.Length==0)throw new ApiProblem("没有可选模型，请手动填写模型 ID。");
                    var box=Ui<ComboBox>("ApiModel");
                    box.ItemsSource=ids;
                    box.Text=p.ModelId.Length==0?ids[0]:p.ModelId;
                    ApiMessage("已获取 "+ids.Length+" 个模型。"+
                        (p.ModelId.Length>0&&!ids.Contains(p.ModelId)?"列表中没有当前 ID，请核对或下拉选择。":"请选文字模型，也可手动填写。"));
                }else{
                    ApiMessage("正在用固定短句测试连接…");
                    string preview=await Task.Run(()=>ApiClient.Translate(p,"今天是个好天气。",true,false,true));
                    preview=System.Text.RegularExpressions.Regex.Replace(preview,@"[\s\p{C}]+"," ").Trim();
                    if(preview.Length>50)preview=preview.Substring(0,50)+"…";
                    if(page==apiPageVersion)ApiMessage("测试成功 · 译文「"+preview+"」\n点击「保存并启用」后生效。");
                }
            }catch(ApiProblem e){
                if(page==apiPageVersion)ApiMessage(e.Message,true);
            }
             catch{if(page==apiPageVersion)ApiMessage("请求未完成，请检查服务地址和模型设置。",true);}
            finally{apiPending=false;ApiButtons();}
        }
#if CHECKS
        internal Func<string,bool> confirmApiTest;
#endif
        bool AcceptApi(string question){
#if CHECKS
            if(confirmApiTest!=null)return confirmApiTest(question);
#endif
            return Confirm(question);
        }
        void SaveApi(){
            if(apiPending)return;
            try{
                var p=ReadProfile(true);
                string scope="翻译面板"+(p.Candidates?"、Ctrl + Y 候选":"")+(p.Shortcuts?"、剪贴板快捷翻译":"");
                if(!AcceptApi("启用 "+p.Source.Name+" 翻译？\n\n"+scope+"中词典未收录的待译文字将发送至 "+
                    new Uri(p.Endpoint).Host+"。服务商可能计费或保留内容。普通打字和简繁转换保持离线。\n\n密钥将由当前 Windows 账户加密保存。"))return;
                ApiSettings.Enable(p);
                ApiChanged("已启用 "+p.Source.Name+"，配置已加密保存。");
            }catch(ApiProblem e){ApiMessage(e.Message,true);}
             catch{ApiMessage("未能加密保存配置，原有设置保持不变。",true);}
        }
        void DisableApi(){
            try{
                ApiSettings.Disable();
                ApiChanged(Engine.Selected==null?"API 已关闭，保留加密配置。当前仅使用离线词典。":"API 已关闭，未收录的文字将交给已连接的本机模型。");
            }catch{ApiMessage("关闭未完成，请检查设置目录权限。",true);}
        }
        void ForgetApi(){
            var provider=EditingProvider;
            if(provider==null||!AcceptApi("清除 "+provider.Name+" 的密钥和模型设置？其他服务商的配置会保留。"))return;
            try{
                ApiSettings.Remove(provider.Id);
                ApiChanged("已清除此服务商的配置和密钥。");
            }catch{ApiMessage("清除未完成，请检查设置目录权限。",true);}
        }
        void ApiChanged(string message){
            LoadProvider();RefreshApiSummary();ModelStatus();CheckService();ApiMessage(message);
        }
    }
}
