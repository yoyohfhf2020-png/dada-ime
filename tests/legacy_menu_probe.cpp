// The two probe binaries contain only the pinned upstream menu resources.
// Use our own test process and window. Never interact with other applications.
#include "../native/LegacyMenu.h"
#include <cstdio>

static int opened = 0;
static bool expired = false;

static bool panel() {
  ++opened;
  return true;
}

static void CALLBACK finish(HWND owner, UINT, UINT_PTR timer, DWORD) {
  KillTimer(owner, timer);
  expired = true;
  EndMenu();
}

static int show_menus() {
  HINSTANCE self = GetModuleHandleW(nullptr);
  HWND owner = CreateWindowW(L"STATIC", L"DaDa menu fixture", WS_POPUP,
                             0, 0, 1, 1, nullptr, nullptr, self, nullptr);
  if (!owner) return 10;
  // The first three are real menus. Every variant after that must stay open
  // until its own timer cancels it, even when the first command is identical.
  for (int index = 0; index < 6; ++index) {
    const int resource = index == 1 ? 108 : index == 2 ? 105 : 109;
    HMENU base = LoadMenuW(self, MAKEINTRESOURCEW(resource));
    HMENU menu = GetSubMenu(base, 0);
    if (!menu) return 11;
    if (index == 3) ModifyMenuW(menu, 5, MF_BYPOSITION | MF_STRING, 40099, L"Test");
    if (index == 4) ModifyMenuW(menu, 15, MF_BYPOSITION | MF_STRING, 40001, L"Test");
    if (index == 5) RemoveMenu(menu, 9, MF_BYPOSITION);
    if (legacy_menu::matches(menu) != (index < 3)) return 12;
    expired = false;
    if (!SetTimer(owner, 12, index < 3 ? 1000 : 160, finish)) return 13;
    UINT command = TrackPopupMenuEx(menu, TPM_NONOTIFY | TPM_RETURNCMD | TPM_NOANIMATION,
                                     2, 2, owner, nullptr);
    KillTimer(owner, 12);
    DestroyMenu(base);
    if (command != 0 || expired != (index >= 3)) return 20 + index;
  }
  DestroyWindow(owner);
  return 0;
}

int wmain(int argc, wchar_t** argv) {
  if (argc == 2 && !wcscmp(argv[1], L"--child")) return show_menus();
  if (argc != 2) return 1;
  std::wstring cmd = L"\"" + std::wstring(argv[1]) + L"\" --child";
  STARTUPINFOW start{sizeof(start)};
  PROCESS_INFORMATION child{};
  if (!CreateProcessW(argv[1], cmd.data(), nullptr, nullptr, FALSE,
                      CREATE_NO_WINDOW | CREATE_SUSPENDED, nullptr, nullptr, &start, &child))
    return 2;
  legacy_menu::Monitor binding(panel);
  bool found = false;
  for (auto item : legacy_menu::users({argv[1]})) {
    if (item.Process.dwProcessId != child.dwProcessId) continue;
    auto wrong = item.Process;
    wrong.ProcessStartTime.dwLowDateTime ^= 1;
    binding.watch(wrong);
    if (binding.active()) break;
    binding.watch(item.Process);
    binding.watch(item.Process);
    found = binding.active();
  }
  ResumeThread(child.hThread);
  CloseHandle(child.hThread);
  while (WaitForSingleObject(child.hProcess, 1) == WAIT_TIMEOUT) {
    MSG message;
    while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
      TranslateMessage(&message);
      DispatchMessageW(&message);
    }
  }
  DWORD result = 1;
  GetExitCodeProcess(child.hProcess, &result);
  CloseHandle(child.hProcess);
  binding.prune();
  if (!found || binding.active() || result != 0 || opened != 3) {
    std::printf("Client found %d, child status %lu, main requests %d\n", found, result, opened);
    return 3;
  }
  std::puts("PASS legacy Simplified, Traditional and English popups, three exclusions, client cleanup");
  return 0;
}
