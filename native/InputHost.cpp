// DaDa 2.5.0, 2026-12-15. Based on WeaselServer 0.17.4 (GPL-3.0).
// Only the per-user input service runs here. The WPF panel owns the tray,
// settings, updates and all confirmation dialogs.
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

static bool open_panel(const wchar_t* page) {
  wchar_t path[MAX_PATH] = {};
  const auto count = GetModuleFileNameW(nullptr, path, MAX_PATH);
  if (!count || count >= MAX_PATH)
    return false;
  auto dir = fs::path(path).parent_path();
  return reinterpret_cast<INT_PTR>(ShellExecuteW(
      nullptr, L"open", (dir / "DaDa.exe").c_str(), page, dir.c_str(), SW_SHOWNORMAL)) > 32;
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
  server.AddMenuHandler(ID_WEASELTRAY_SETTINGS, [] { return open_panel(L"--ime-tools"); });
  server.AddMenuHandler(ID_DADA_TRANSLATE, [] { return open_panel(L"--panel"); });
  // Earlier clients can remain loaded in open applications after migration.
  // Their commands also go through the panel, including its sync confirmation.
  for (UINT cmd : {ID_WEASELTRAY_DICT_MANAGEMENT, ID_WEASELTRAY_DEPLOY,
                   ID_WEASELTRAY_SYNC, ID_WEASELTRAY_CHECKUPDATE, ID_WEASELTRAY_QUIT})
    server.AddMenuHandler(cmd, [] { return open_panel(L"--ime-tools"); });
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
