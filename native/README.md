# 达达的 Windows 键盘组件

达达 2.5.2 基于 [Rime / Weasel 0.17.4](https://github.com/rime/weasel/tree/9cc96e20dc71b80876b12f689bb5863c76c2a7ed) 开发。感谢佛振和 Weasel 贡献者。原生组件及这里的源码改动按 [GNU GPL v3](../licenses/Weasel-0.17.4.txt) 提供。其他依赖和数据的许可见[第三方声明](../THIRD_PARTY.md)。

## 源码和构建

发布页中的 `DaDa-Native-Source-2.5.2.zip` 包含达达项目及 `deps` 下的上游源码、Boost 和 librime 开发包。执行[构建与测试](../docs/build.md)中的命令即可生成完整的修改后源码和四个键盘组件。无需修改系统已有的键盘文件。

- [build.py](build.py) 校验依赖归档，解压固定版本，按架构编译。修改后的上游代码位于输出目录的 `weasel-<commit>`，编译结果在 `bin`。
- [customize.py](customize.py) 按文件应用源码修改。包括 Windows 键盘注册、名称和图标、左右键动作、工具对话框、用户目录和服务恢复。
- [compiler.py](compiler.py) 调用 C++ 编译器、资源编译器和链接器。目标是 Windows 10 / 11 x64，含 32 位桌面程序使用的输入组件。
- [Brand.rc](Brand.rc) 及 [DA.ico](../assets/DA.ico) 提供键盘、工具和输入状态资源。

## 组件职责

`DaDaTip32.dll` 和 `DaDaTip64.dll` 由 Windows 文本服务框架加载。输入服务 [DaDaInput.exe](InputHost.cpp) 在当前登录会话中运行，使用同目录下的 `rime.dll` 和 `data`。语言栏只注册一个 DA 按钮。左键在当前输入会话中切换 `ascii_mode`。右键通知输入服务，通过当前登录会话的事件唤起主面板。若面板尚未运行，则启动同目录的 `DaDa.exe --panel`。登录启动使用 `--background`，隐藏窗口后继续接收快捷键和候选翻译请求。

[旧窗口兼容处理](LegacyMenu.h)使用 Windows Restart Manager 查询本会话中仍占用旧版 `weasel.dll` 的进程。核对进程启动时间后，仅订阅这些进程的 `EVENT_SYSTEM_MENUPOPUPSTART` 事件。识别 0.17.4 的命令顺序、分隔符和中英文首尾标签后，向对应菜单的所属窗口发送 `WM_CANCELMODE`，再唤起主面板。旧进程退出后取消订阅。达达不会向应用注入代码、模拟按键或替换正在使用的系统文件。对于已经提交的旧版词典、部署、同步、更新和退出命令，面板只定位对应按钮。

设置、词典管理、重新部署和同步使用同一份 `DaDaTools.exe`。同步操作由面板向用户确认。安装、升级、启动项和卸载由 [Setup.cs](../src/Setup.cs) 和 [Registration.cs](../src/Registration.cs) 统一管理。旧键盘的注册值只在识别出受支持的原版后迁移，卸载时用于恢复。

隔离测试通过 [native_smoke.py](../tests/native_smoke.py) 生成独立的测试组件和模拟用户资料。额外的按钮测试入口仅在测试版本中编译，发布包不包含该入口。
