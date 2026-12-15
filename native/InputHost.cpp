// DaDa 2.5.1, 2026-12-15. Based on WeaselServer 0.17.4 (GPL-3.0).
// The TSF language button is the only icon. Settings live in the WPF panel.
#include "stdafx.h"
#include <resource.h>
#include <WeaselIPC.h>
#include <WeaselUI.h>
#include <RimeWithWeasel.h>
#include <WeaselUtility.h>
#include <ShellScalingApi.h>
#include <shellapi.h>
#pragma comment(lib, "Shcore.lib")

CAppModule _Module;

static bool open_panel() {
  // Opening a running panel needs no second process or notification icon.
  HANDLE wake = OpenEventW(EVENT_MODIFY_STATE, FALSE, L"Local\\DaDa.Input.Desktop.2.Open");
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
      nullptr, L"open", (dir / "DaDa.exe").c_str(), L"--panel", dir.c_str(), SW_SHOWNORMAL)) > 32;
}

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
  // Already running applications may still send 2.5.0 and older commands.
  // Never run a settings action directly from the language bar.
  for (UINT cmd : {ID_DADA_PANEL, ID_WEASELTRAY_SETTINGS,
                   ID_WEASELTRAY_DICT_MANAGEMENT, ID_WEASELTRAY_DEPLOY,
                   ID_WEASELTRAY_SYNC, ID_WEASELTRAY_CHECKUPDATE, ID_WEASELTRAY_QUIT})
    server.AddMenuHandler(cmd, open_panel);
  if (!server.Start())
    return 1;
  ui.Create(server.GetHWnd());
  handler.Initialize();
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
