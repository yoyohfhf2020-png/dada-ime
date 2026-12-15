# 构建与测试

## 构建

在 Windows x64 上运行 Windows PowerShell 5.1 或 PowerShell 7，需要 .NET Framework 4.8 的 C# 编译器和 WPF 组件、Python 3.10+ x64、7-Zip（`7z.exe` 在 PATH 中）、Visual Studio 2022 C++ 工具集 v143、x64 与 x86 的 ATL 及 Windows SDK。请使用较短的本地工作路径。克隆仓库后从根目录执行以下命令。

```powershell
.\build.ps1
```

默认输出位于 `out\<时间>\DaDa-Windows-x64.exe`。用户下载时只需这个 EXE。它包含从源码编译的达达键盘组件、Rime 引擎、万象词库、界面、图标、短语表、配置模板、许可和简繁转换组件。构建时仅从校验过的上游安装包提取 x64 `rime.dll` 和 `data`。构建不执行上游安装程序、不注册键盘、不读取个人 Rime 目录或模型设置。发布时请在下载入口同时提供[第三方声明、源码及构建入口](../THIRD_PARTY.md)。

构建脚本获取 [OpenCC 1.4.2 x64 便携版](https://github.com/BYVoid/OpenCC/releases/tag/ver.1.4.2)、[小狼毫 0.17.4](https://github.com/rime/weasel/releases/tag/0.17.4) 和[万象拼音 Lite v18.4.0](https://github.com/amzxyz/rime-wanxiang/releases/tag/v18.4.0)。远程与本地文件均先校验 SHA-256。万象中文词库提取 `zi`、`jichu`、`cuoyin`、`duoyin`、`diming`、`mingren` 和 `yiren` 的无声调词条，合并后用 gzip 压缩。另从 `en.dict.yaml` 筛选 70,640 个小写英文拼写，结合 416 个拼音音节计算候选位置，构建时嵌入 Lua。

### 复用原生构建与离线缓存

`DaDa-Native-Source-2.5.2.zip` 中的 `deps` 已提供构建原生组件所需的三个归档。也可以直接从 Git 仓库运行，脚本会下载缺少的文件并检查摘要。可给 `build.ps1` 传 `-NativeCache .\deps`。如果目录较深或要多次打包，建议在短路径下单独编译一次，然后用 `-NativeDir` 指向新生成的 `bin`。请只用自行编译并核对过的组件，打包时会检查架构、版本和测试标记。

以下示例从含源码及 `deps` 的项目根目录运行。离线时请将上方三个打包依赖也放到 `deps` 中。

```powershell
python.exe -B -X utf8 .\native\build.py --cache .\deps --out .\out\native
$resources = @{
    NativeDir = '.\out\native\bin'
    OpenCCArchive = '.\deps\OpenCC-1.4.2-windows-x64-portable.zip'
    WeaselInstaller = '.\deps\weasel-0.17.4.0-installer.exe'
    WanxiangArchive = '.\deps\rime-wanxiang-lite.zip'
}
.\build.ps1 @resources -OutDir .\out\local
```

每次指定新的输出目录，防止覆盖已有构建。Windows 下载版当前没有代码签名。核对发行包时请用同一个版本发布页中的 `SHA256SUMS.txt`，重新编译时编译器写入的元数据可能不同。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\DaDa-Windows-x64.exe
```

## 测试

发行程序支持独立离线自检。它会在临时目录生成测试文件并保留，不打开主窗口，不安装键盘，不接管输入法或快捷键。退出码 0 表示目标框架和系统 TLS 默认设置、查词、简繁转换、内置键盘文件校验、万象词库解压、接入与撤销、界面加载通过。

```powershell
$check = Start-Process -FilePath .\DaDa-Windows-x64.exe -ArgumentList '--self-test' -Wait -PassThru -WindowStyle Hidden
$check.ExitCode
```

系统自带的 `csc.exe` 不会自动生成目标框架声明。请保留 `src/DaDa.cs` 中的 `TargetFramework(".NETFramework,Version=v4.8")`，让 Windows 按[当前系统策略选择 TLS 协议](https://learn.microsoft.com/en-us/dotnet/framework/network-programming/tls)。缺少声明时，即使电脑已安装 .NET 4.8，程序仍可能在 TLS 初始化时抛出参数错误。回环 HTTP 测试无法触发该问题。

可选的 `--check-deepseek` 会用正式包的网络代码访问 [GET /models](https://api-docs.deepseek.com/zh-cn/api/list-models/) 和 [POST /chat/completions](https://api-docs.deepseek.com/zh-cn/api/create-chat-completion/)。此命令无须打开面板，不读取用户配置或密钥。POST 仅发送空对象 `{}`。两个端点均返回预期的未认证响应 HTTP 401 时退出码为 0。退出码 7 表示运行时 TLS 默认设置不符合预期，8 或 9 表示模型列表或对话接口未按预期响应。此检查仅验证连接，无法确认账户权限、余额或翻译结果。

```powershell
$network = Start-Process -FilePath .\DaDa-Windows-x64.exe -ArgumentList '--check-deepseek' -Wait -PassThru -WindowStyle Hidden
$network.ExitCode
```

完整测试使用 Python 标准库。测试会启动一个回环 HTTP 模拟服务，检查词典、OpenCC、Windows 转换、配置冲突保护、剪贴板时效、WPF 面板及模型接口。OpenCC 测试要求系统具备其所需的 Visual C++ x64 运行库。

`-Checks` 构建中的 API 客户端只连接测试进程的回环端口。测试使用随机生成的占位密钥和独立目录，覆盖八家预设及自定义网关、模型列表、固定短句测试、用户范围加密、错误与超时处理、切换时的密钥隔离、剪贴板授权和本机回退。正式包单独构建并运行 `--self-test`，不包含测试接口或测试凭证。无需在仓库或环境变量中填写任何 API Key。

```powershell
.\build.ps1 -Checks -OutDir .\out\checks
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe
```

可选的原生候选测试使用打包后的 `rime.dll` 和共享数据，无须预先在系统安装任何 Rime 输入法。测试只使用新生成的临时 Rime 配置，通过 librime 接口模拟输入，验证万象词库、简繁方案、图标配置、英文候选上屏、保留原文、取消候选和 AI 候选往返。测试不会向当前应用发送按键，也不会更改 Windows 键盘图标。

```powershell
python.exe .\tests\integration.py .\out\checks\DaDa.Checks.exe --rime
```

测试还会检查新装、旧键盘迁移、从 2.5.0 和 2.5.1 升级后的注册项及回退（内存模拟）、多尺寸 DA 图标资源、版本与菜单、2.1 至 2.4.1 配置升级、修改冲突与回退、主面板和输入法设置中的简繁切换、隐藏和恢复主面板、关窗后的离线和 AI 快捷翻译（进程内模拟剪贴板）、三个方案的英文排序、32 个标点键以及 F4 简繁转换。翻页测试比较 `-` / `=` 和 Page Up / Page Down 的结果，覆盖横排 7 项、数字选词、首末页、按键释放、斜杠排序和 `/fh` 符号菜单。测试数据和界面截图位于测试程序旁的 `check-<随机编号>` 目录。模拟响应只验证请求与候选处理流程，翻译质量需用实际模型评估。

### DA 左右键和部署测试

在同一个 PowerShell 窗口中，使用上面创建的 `$resources`，也可在普通构建中提供相同的原生组件。此测试另行编译测试专用程序，为输入服务、用户目录和进程通信分配隔离名称。请勿安装测试目录中的程序。

```powershell
.\build.ps1 @resources -Checks -OutDir .\out\isolated-checks
python.exe -B -X utf8 .\tests\integration.py .\out\isolated-checks\DaDa.Checks.exe --rime
$fixture = (Get-ChildItem .\out\isolated-checks -Directory -Filter 'check-*' | Select-Object -First 1).FullName
python.exe -B -X utf8 .\tests\native_smoke.py --out .\out\smoke --cache .\deps --native .\out\native --fixture $fixture
```

[旧菜单测试](../tests/legacy_menu_probe.cpp)使用固定版本的上游菜单资源，在自己的 32 位和 64 位测试进程分别弹出简中、繁中和英文菜单。每次应仅请求一次主面板，不能执行原命令。测试还会核对三个不匹配的菜单、重复订阅、进程启动时间和退出清理。主程序测试验证旧菜单的五个操作只定位目标按钮。测试不会订阅真实应用的菜单。

测试版 DLL 构造真实语言栏按钮，检查 32 位与 64 位的名称、提示、图标和按钮样式。连续左键两次后分别读取隔离 Rime 会话的中英文状态和按钮提示。每次右键都需经隔离的输入服务打开一次 WPF 主面板。另检查初次部署、服务存活、运行中重新部署、三个管理窗口的标题及图标和正常退出。该流程不在 Windows 注册键盘。系统级安装、升级与卸载仍需在对应的 Windows 环境中独立验证。
