"""Source changes against the pinned Weasel 0.17.4 release, before compilation.

DaDa 2.5.2, 2026-12-15. These adaptations and the resulting native components
are distributed under GPL-3.0. No installed binary or system DLL is edited.
"""
from pathlib import Path
import shutil


HERE = Path(__file__).resolve().parent
VERSION = "2.5.2"


def splice(text, start, end, replacement=""):
    i = text.index(start)
    return text[:i] + replacement + text[text.index(end, i + len(start)):]


def edit(path, transform, encoding="utf-8-sig"):
    old = path.read_text(encoding=encoding)
    new = transform(old)
    if new == old:
        raise ValueError(f"Upstream layout changed in {path.name}")
    path.write_text(f"// Modified by DaDa {VERSION} on 2026-12-15 (GPL-3.0)\n" + new, encoding=encoding)


def language_bar(text):
    text = text.replace("#include <shellapi.h>", "#include <shellapi.h>\n#include <shlobj.h>")
    text = splice(text, "static LPCWSTR GetWeaselRegName()", "CLangBarItemButton::CLangBarItemButton")
    text = text.replace("WeaselTSF Button", "达达DaDa")
    text = text.replace("TF_LBI_STYLE_BTN_BUTTON | TF_LBI_STYLE_BTN_MENU |", "TF_LBI_STYLE_BTN_BUTTON |")
    text = text.replace("if (click == TF_LBI_CLK_LEFT) {",
                        "if (click == TF_LBI_CLK_LEFT) {\n    if (!_pTextService->_EnsureServerConnected()) return S_FALSE;")
    text = text.replace("OnUpdate(TF_LBI_STATUS | TF_LBI_ICON)",
                        "OnUpdate(TF_LBI_STATUS | TF_LBI_ICON | TF_LBI_TOOLTIP)")
    text = splice(text, "  LANGID langid = get_language_id();", "  return (*pbstrToolTip", '''
  *pbstrToolTip = SysAllocString(ascii_mode
      ? L"达达DaDa · 英文\\n左键切换中文，右键打开达达主面板"
      : L"达达DaDa · 中文\\n左键切换英文，右键打开达达主面板");
''')
    text = splice(text, "    /* Open menu */", "  }\n  return S_OK;", '''
    _pTextService->_HandleLangBarMenuSelect(ID_DADA_PANEL);
''')
    return splice(text, "std::wstring WeaselTSF::_GetRootDir()", "HWND WeaselTSF::_GetFocusedContextWindow()", '''
std::wstring WeaselTSF::_GetRootDir() {
  wchar_t path[MAX_PATH] = {};
  auto n = GetModuleFileNameW(g_hInst, path, MAX_PATH);
  if (!n || n >= MAX_PATH) return {};
  return fs::path(path).parent_path().wstring();
}

void WeaselTSF::_HandleLangBarMenuSelect(UINT id) {
  switch (id) {
    case ID_WEASELTRAY_SETTINGS:
    case ID_DADA_PANEL:
      if (!_EnsureServerConnected()) {
        const auto dir = _GetRootDir();
        if (!dir.empty() && !IsUserAnAdmin()) {
          auto panel = fs::path(dir) / L"DaDa.exe";
          ShellExecuteW(nullptr, L"open", panel.c_str(), L"--panel",
                        dir.c_str(), SW_SHOWNORMAL);
        }
        return;
      }
      m_client.TrayCommand(ID_DADA_PANEL);
      break;
    case ID_WEASELTRAY_ENABLE_ASCII:
    case ID_WEASELTRAY_DISABLE_ASCII:
      m_client.TrayCommand(id);
      break;
  }
}

''')


def service_recovery(text):
    # Don't capture a TSF object on a detached worker. A subsequent key event
    # reconnects normally. Never start a user service from a privileged client.
    text = text.replace("#include <shellapi.h>", "#include <shellapi.h>\n#include <shlobj.h>")
    return splice(text, "        std::wstring dir = _GetRootDir();", "      }\n      if (hMutex)", r'''
        const auto dir = _GetRootDir();
        if (!dir.empty() && !IsUserAnAdmin()) {
          ShellExecuteW(nullptr, L"open", (dir + L"\\DaDaInput.exe").c_str(),
                        L"/ensure", dir.c_str(), SW_HIDE);
        }
''')


def registration(text):
    # A clean TSF install ships no legacy IMM keyboard to substitute. Do not
    # scan for or bind to any orphaned third-party keyboard layout.
    text = splice(text, "HKL FindIME(LANGID langid)", "BOOL RegisterProfiles()")
    for mode in ("HANS", "HANT"):
        text = text.replace(f"FindIME(TEXTSERVICE_LANGID_{mode})", "HKL{}")
    text = text.replace("text_service_desc.size() * sizeof(wchar_t)", "static_cast<ULONG>(text_service_desc.size())")
    # RegisterProfiles is only used for clean installs. Explicitly enable the
    # selected profile just as the upstream installer does, never on migration.
    text = text.replace("#undef CHECK_HR", '''  CComPtr<ITfInputProcessorProfiles> profiles;
  CHECK_HR(profiles.CoCreateInstance(CLSID_TF_InputProcessorProfiles, nullptr, CLSCTX_INPROC_SERVER));
  LANGID lang = hantEnable ? TEXTSERVICE_LANGID_HANT : TEXTSERVICE_LANGID_HANS;
  profiles->EnableLanguageProfile(c_clsidTextService, lang, c_guidProfile, TRUE);
  profiles->EnableLanguageProfileByDefault(c_clsidTextService, lang, c_guidProfile, TRUE);
#undef CHECK_HR''')
    text = text.replace("char achFileName[MAX_PATH]", "wchar_t achFileName[MAX_PATH]")
    return splice(text, "      dw = GetModuleFileNameA(", "      fRet &= RegSetValueExA(hSubKey, c_szModelName", '''
      dw = GetModuleFileNameW(g_hInst, achFileName, ARRAYSIZE(achFileName));
      fRet &= dw && dw < ARRAYSIZE(achFileName) &&
              RegSetValueExW(hSubKey, nullptr, 0, REG_SZ, (BYTE*)achFileName,
                             (dw + 1) * sizeof(wchar_t)) == ERROR_SUCCESS;
''')


def deployer_resources(text):
    text = text.replace("小狼毫", "达达DaDa").replace("WeaselDeployer", "DaDaTools").replace("Weasel", "DaDa")
    text = text.replace("weasel.ico", "DA.ico").replace("【达达DaDa】", "达达DaDa · ")
    text = text.replace('CAPTION "Dictionary Manager"', 'CAPTION "DaDa · Dictionary Manager"')
    text = text.replace("达达DaDa部署应用", "达达DaDa 输入法工具").replace("达达DaDa部署應用", "達達DaDa 輸入法工具")
    text = text.replace("DaDa Deployer", "DaDa Input Tools")
    text = text.replace('CAPTION "Select a Theme"', 'CAPTION "DaDa · Select a Theme"')
    text = text.replace('CAPTION "Select Schemas"', 'CAPTION "DaDa · Select Schemas"')
    text = text.replace("达达DaDa不是这般用法", "达达DaDa · 请选择输入方案")
    text = text.replace("达达DaDa不是這般用法", "达达DaDa · 請選擇輸入方案")
    text = text.replace("DaDa is not used in this way.", "DaDa · Select a schema")
    # The original button runs a separate recipe installer. Do not offer it.
    text = "\n".join(line for line in text.splitlines() if "IDC_GET_SCHEMATA" not in line)
    return '#include "version.h"\n' + text + "\n"


def dialog(text):
    marker = "::OnInitDialog(UINT, WPARAM, LPARAM, BOOL&) {"
    if text.count(marker) != 1:
        raise ValueError("Unexpected tool initialization")
    # Modal dialogs do not inherit the executable icon automatically.
    return text.replace(marker, marker + '''
  for (bool large : {false, true}) {
    auto icon = (HICON)::LoadImageW(::GetModuleHandleW(nullptr), MAKEINTRESOURCEW(IDI_DEPLOY),
        IMAGE_ICON, ::GetSystemMetrics(large ? SM_CXICON : SM_CXSMICON),
        ::GetSystemMetrics(large ? SM_CYICON : SM_CYSMICON), LR_SHARED);
    if (icon) SetIcon(icon, large);
  }''').replace("delete selection;", "delete[] selection;")


def configure(text):
    # Preserve the end-maintenance notification even if librime cannot sync.
    text = text.replace("    // initialize default config, preset schemas\n    rime->deploy();",
                        "    ok = rime->deploy();")
    text = text.replace("int Configurator::UpdateWorkspace(bool report_errors) {",
                        "int Configurator::UpdateWorkspace(bool report_errors) {\n  bool ok = false;")
    text = text.replace("  return 0;\n}\n\nint Configurator::DictManagement()",
                        "  return ok ? 0 : 1;\n}\n\nint Configurator::DictManagement()")
    text = text.replace("      CloseHandle(hMutex);\n      return 1;\n    }\n    rime->join_maintenance_thread();",
                        "      CloseHandle(hMutex);\n      if (client.Connect()) client.EndMaintenance();\n"
                        "      return 1;\n    }\n    rime->join_maintenance_thread();")
    if "return ok ? 0 : 1;" not in text or "ok = rime->deploy();" not in text:
        raise ValueError("Unexpected deployment implementation")
    return text


def customize(root):
    tsf, tools = root / "WeaselTSF", root / "WeaselDeployer"
    shutil.copyfile(HERE.parent / "assets/DA.ico", root / "resource/DA.ico")
    shutil.copyfile(HERE / "InputHost.cpp", root / "WeaselServer/InputHost.cpp")
    shutil.copyfile(HERE / "LegacyMenu.h", root / "WeaselServer/LegacyMenu.h")
    edit(root / "include/resource.h", lambda text: text + "\n#define ID_DADA_PANEL 40100\n")
    edit(root / "include/WeaselConstants.h", lambda text: text.replace('"Weasel"', '"DaDa"'))
    edit(root / "include/WeaselUtility.h",
         lambda text: splice(text, "  LANGID langId = GetUserDefaultUILanguage();\n\n  if (langId ==",
                             "inline LONG RegGetStringValue", '  return L"达达DaDa";\n}\n\n'))
    edit(tsf / "LanguageBar.cpp", language_bar)
    edit(tsf / "WeaselTSF.cpp", service_recovery)
    edit(tsf / "Register.cpp", registration)
    # The panel owns status reporting. Keep pre-existing diagnostic logs intact.
    edit(root / "RimeWithWeasel/RimeWithWeasel.cpp", lambda text: text.replace(
         "  // Dangerous, don't touch", "  if (!_UpdateUICallback) return;").replace("  CleanOldLogs();", ""))
    # The client lives inside other applications. Leave their exception
    # handlers and crash reporting untouched.
    edit(tsf / "dllmain.cpp", lambda text: splice(text, "#include <stdio.h>", "BOOL WINAPI DllMain")
         .replace("      SetUnhandledExceptionFilter(_UnhandledExceptionFilter);\n", ""))
    edit(tools / "WeaselDeployer.rc", deployer_resources, "utf-16")
    edit(tools / "WeaselDeployer.cpp", lambda text: text.replace('L"Weasel Deployer"', 'L"达达DaDa"')
         .replace("WeaselDeployer.exe", "DaDaTools.exe").replace("Install Weasel", "Install DaDa"))
    edit(tools / "SwitcherSettingsDialog.cpp", lambda text:
         splice(splice(text, "  get_schemata_.Attach(", "  Populate();"),
                "  HKEY hKey;", "LRESULT SwitcherSettingsDialog::OnOK(", "  return 0;\n}\n\n"))
    for name in ("SwitcherSettingsDialog.cpp", "UIStyleSettingsDialog.cpp", "DictManagementDialog.cpp"):
        edit(tools / name, dialog)
    edit(tools / "Configurator.cpp", configure)


def resources(root, name, label):
    module = root / ("WeaselDeployer" if name == "DaDaTools.exe" else name.split(".")[0])
    module.mkdir(exist_ok=True)
    major, minor, patch = VERSION.split(".")
    kind = "VFT_DLL" if name.endswith(".dll") else "VFT_APP"
    (module / "version.h").write_text(f'''#define VERSION_MAJOR {major}
#define VERSION_MINOR {minor}
#define VERSION_PATCH {patch}
#define FILE_VERSION "{VERSION}.0"
#define PRODUCT_VERSION {VERSION}.0
#define DADA_VERSION "{VERSION}.0"
#define DADA_FILE_VERSION {major},{minor},{patch},0
#define DADA_NAME "{name}"
#define DADA_DESCRIPTION "{label}"
#define DADA_TYPE {kind}
''', encoding="utf-8-sig")
    if name == "DaDaTools.exe":
        return module / "WeaselDeployer.rc"
    return Path(shutil.copyfile(HERE / "Brand.rc", module / "Brand.rc"))
