// DaDa 2.5.2, 2026-12-15. Based on WeaselServer 0.17.4 (GPL-3.0).
// The TSF language button is the only icon. Settings live in the WPF panel.
#include "stdafx.h"
#include <resource.h>
#include <WeaselIPC.h>
#include <WeaselUI.h>
#include <RimeWithWeasel.h>
#include <WeaselUtility.h>
#include <ShellScalingApi.h>
#include <shellapi.h>
#include "LegacyMenu.h"
#pragma comment(lib, "Shcore.lib")

CAppModule _Module;

// Only the registered host handles old menus. Test deployments and copies
// running outside the installed package must not observe the desktop.
static bool is_installed_host() {
  wchar_t path[MAX_PATH] = {}, package[64] = {};
  DWORD size = sizeof(package);
  const auto count = GetModuleFileNameW(nullptr, path, MAX_PATH);
  if (!count || count >= MAX_PATH ||
      RegGetValueW(HKEY_LOCAL_MACHINE, L"SOFTWARE\\DaDaIME", L"Package",
                   RRF_RT_REG_SZ, nullptr, package, &size) != ERROR_SUCCESS)
    return false;
  const auto dir = fs::path(path).parent_path();
  return dir.filename() == package && dir.parent_path().filename() == L"DaDaIME";
}

static bool open_command(const wchar_t* choice) {
  // Opening a running panel needs no second process or notification icon.
  std::wstring signal = L"Local\\DaDa.Input.Desktop.2.Open";
  if (choice) signal += choice;
  HANDLE wake = OpenEventW(EVENT_MODIFY_STATE, FALSE, signal.c_str());
  if (wake) {
    BOOL sent = SetEvent(wake);
    CloseHandle(wake);
    if (sent) return true;
  }
  wchar_t path[MAX_PATH] = {};
  const auto count = GetModuleFileNameW(nullptr, path, MAX_PATH);
  if (!count || count >= MAX_PATH)
    return false;
  auto dir = fs::path(path).parent_path();
  return reinterpret_cast<INT_PTR>(ShellExecuteW(
      nullptr, L"open", (dir / "DaDa.exe").c_str(), choice ? choice : L"--panel",
      dir.c_str(), SW_SHOWNORMAL)) > 32;
}

static bool open_panel() { return open_command(nullptr); }

static int run_service(const wchar_t* command) {
  if (!wcscmp(command, L"/status")) {
    weasel::Client client;
    return client.Connect() ? 0 : 1;
  }
  const bool quit = !wcscmp(command, L"/q");
  const bool ensure = !*command || !wcscmp(command, L"/ensure");
  if (!quit && !ensure)
    return 2;
  {
    weasel::Client client;
    if (client.Connect()) {
      if (quit)
        client.ShutdownServer();
      return 0;
    }
    if (quit)
      return 0;
  }
  CreateDirectoryW(WeaselUserDataPath().c_str(), nullptr);
  weasel::UI ui;
  RimeWithWeaselHandler handler(&ui);
  weasel::Server server;
  server.SetRequestHandler(&handler);
  server.AddMenuHandler(ID_DADA_PANEL, open_panel);
  server.AddMenuHandler(ID_WEASELTRAY_SETTINGS, open_panel);  // 2.5.0 right click
  // If an older window already had a menu open, route its selection to the
  // matching control. Never execute actions (including sync) across IPC.
  server.AddMenuHandler(ID_WEASELTRAY_DICT_MANAGEMENT, [] { return open_command(L"--legacy-dictionary"); });
  server.AddMenuHandler(ID_WEASELTRAY_DEPLOY, [] { return open_command(L"--legacy-deploy"); });
  server.AddMenuHandler(ID_WEASELTRAY_SYNC, [] { return open_command(L"--legacy-sync"); });
  server.AddMenuHandler(ID_WEASELTRAY_CHECKUPDATE, [] { return open_command(L"--legacy-update"); });
  server.AddMenuHandler(ID_WEASELTRAY_QUIT, [] { return open_command(L"--legacy-exit"); });
  if (!server.Start())
    return 1;
  ui.Create(server.GetHWnd());
  handler.Initialize();
  legacy_menu::Bridge legacy(is_installed_host(), open_panel);
  int result = server.Run();
  handler.Finalize();
  ui.Destroy();
  return result;
}

int WINAPI wWinMain(HINSTANCE instance, HINSTANCE, LPWSTR command, int) {
  SetProcessDpiAwareness(PROCESS_PER_MONITOR_DPI_AWARE);
  ImmDisableIME(-1);
  if (FAILED(CoInitialize(nullptr)))
    return 1;
  AtlInitCommonControls(ICC_BAR_CLASSES);
  if (FAILED(_Module.Init(nullptr, instance))) {
    CoUninitialize();
    return 1;
  }
  int result = 1;
  try {
    result = run_service(command);
  } catch (...) {
    result = 1;
  }
  _Module.Term();
  CoUninitialize();
  return result;
}
