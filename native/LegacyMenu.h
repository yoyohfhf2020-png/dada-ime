// DaDa 2.5.2. Compatibility for a Weasel 0.17.4 TIP already loaded before
// migration. Only the input host uses this file. GPL-3.0.
#pragma once
#include <windows.h>
#include <RestartManager.h>
#include <iterator>
#include <string>
#include <thread>
#include <vector>
#pragma comment(lib, "Rstrtmgr.lib")

namespace legacy_menu {

// Never identify a menu by its title, its window class, or a single command.
// These positions and command IDs come from the three original WeaselTSF
// menus, including all four separators. The normal DaDa button has no popup.
inline bool matches(HMENU menu) {
  constexpr UINT ids[] = {40008, 40010, 40012, 0, 40007, 40006, 40016, 0,
                          40009, 40004, 0, 40003, 40002, 0, 40015, 40001};
  if (!menu || GetMenuItemCount(menu) != static_cast<int>(std::size(ids)))
    return false;
  for (UINT i = 0; i < std::size(ids); ++i) {
    if (GetMenuItemID(menu, i) != ids[i]) return false;
    const UINT flags = GetMenuState(menu, i, MF_BYPOSITION);
    if (flags == UINT(-1) || (flags & (MF_POPUP | MF_OWNERDRAW)) ||
        ((flags & MF_SEPARATOR) != 0) != (ids[i] == 0)) return false;
  }
  wchar_t first[64] = {}, last[64] = {};
  if (!GetMenuStringW(menu, 0, first, std::size(first), MF_BYPOSITION) ||
      !GetMenuStringW(menu, 15, last, std::size(last), MF_BYPOSITION)) return false;
  return (!wcscmp(first, L"输入法设定 (&S)") && !wcscmp(last, L"退出算法服务 (&Q)")) ||
         (!wcscmp(first, L"輸入法設定 (&S)") && !wcscmp(last, L"退出算法服務 (&Q)")) ||
         (!wcscmp(first, L"Settings (&S)") && !wcscmp(last, L"Exit (&Q)"));
}

// The owner of TrackPopupMenuEx, not the popup itself, handles WM_CANCELMODE.
// Do not send keystrokes, close an application, or invoke a legacy menu action.
inline bool cancel(HWND popup, DWORD thread) {
  constexpr UINT get_menu = 0x01e1;  // MN_GETHMENU
  wchar_t cls[16] = {};
  GUITHREADINFO gui = {sizeof(gui)};
  if (!popup || GetWindowThreadProcessId(popup, nullptr) != thread ||
      !GetClassNameW(popup, cls, std::size(cls)) || wcscmp(cls, L"#32768") ||
      !GetGUIThreadInfo(thread, &gui) || !gui.hwndMenuOwner ||
      GetWindowThreadProcessId(gui.hwndMenuOwner, nullptr) != thread) return false;
  DWORD_PTR handle = 0;
  if (!SendMessageTimeoutW(popup, get_menu, 0, 0, SMTO_BLOCK | SMTO_ABORTIFHUNG,
                           50, &handle) ||
      !matches(reinterpret_cast<HMENU>(handle))) return false;
  GUITHREADINFO latest = {sizeof(latest)};
  if (!GetGUIThreadInfo(thread, &latest) || gui.hwndMenuOwner != latest.hwndMenuOwner ||
      !IsWindowVisible(popup) || GetWindowThreadProcessId(popup, nullptr) != thread ||
      !PostMessageW(gui.hwndMenuOwner, WM_CANCELMODE, 0, 0)) return false;
  // Opening the panel inside the menu loop lets TrackPopupMenuEx take focus
  // back immediately afterwards. Only this compatibility worker waits.
  const auto start = GetTickCount64();
  do {
    Sleep(8);
    if (!IsWindowVisible(popup) && (!GetGUIThreadInfo(thread, &latest) ||
        !(latest.flags & GUI_INMENUMODE))) return true;
  } while (GetTickCount64() - start < 200);
  return !IsWindowVisible(popup);
}

// Ask Windows which processes still have those specific files open. This
// read-only Restart Manager session never requests a shutdown or restart.
inline std::vector<RM_PROCESS_INFO> users(std::vector<LPCWSTR> files) {
  if (files.empty()) return {};
  DWORD session = 0, flags = 0;
  wchar_t key[CCH_RM_SESSION_KEY + 1] = {};
  if (RmStartSession(&session, 0, key) != ERROR_SUCCESS) return {};
  struct End {
    DWORD id;
    ~End() { RmEndSession(id); }
  } end{session};
  if (RmRegisterResources(session, static_cast<UINT>(files.size()), files.data(),
                          0, nullptr, 0, nullptr) != ERROR_SUCCESS) return {};
  std::vector<RM_PROCESS_INFO> result;
  for (int attempt = 0; attempt < 4; ++attempt) {
    UINT needed = 0, count = static_cast<UINT>(result.size());
    DWORD status = RmGetList(session, &needed, &count, result.data(), &flags);
    if (status == ERROR_SUCCESS) {
      result.resize(count);
      return result;
    }
    if (status != ERROR_MORE_DATA) return {};
    result.resize(needed);
  }
  return {};
}

using OpenPanel = bool (*)();
inline thread_local OpenPanel open = nullptr;

inline void CALLBACK on_popup(HWINEVENTHOOK, DWORD event, HWND window, LONG object,
                              LONG child, DWORD thread, DWORD time) noexcept {
  try {
    if (open && event == EVENT_SYSTEM_MENUPOPUPSTART && object == OBJID_CLIENT &&
        child == 0 && GetTickCount() - time < 500 && cancel(window, thread))
      open();
  } catch (...) {}  // Never interrupt typing on a panel launch failure.
}

// Install out-of-process popup notifications for existing legacy clients only.
// The desktop, keyboard, mouse, clipboard and other processes are not watched.
class Monitor {
  struct Client {
    HANDLE process;
    HWINEVENTHOOK hook;
  };
  std::vector<Client> clients;
 public:
  explicit Monitor(OpenPanel action) { open = action; }
  Monitor(const Monitor&) = delete;
  Monitor& operator=(const Monitor&) = delete;
  void watch(const RM_UNIQUE_PROCESS& target) {
    DWORD pid = target.dwProcessId, here = 0, there = 0;
    if (!pid || pid == GetCurrentProcessId() ||
        !ProcessIdToSessionId(GetCurrentProcessId(), &here) ||
        !ProcessIdToSessionId(pid, &there) || here != there) return;
    for (const auto& item : clients)
      if (GetProcessId(item.process) == pid) return;
    HANDLE process = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
    if (!process) return;
    FILETIME start{}, end{}, kernel{}, user{};
    if (GetProcessTimes(process, &start, &end, &kernel, &user) &&
        CompareFileTime(&start, &target.ProcessStartTime) == 0) {
      auto hook = SetWinEventHook(EVENT_SYSTEM_MENUPOPUPSTART, EVENT_SYSTEM_MENUPOPUPSTART,
          nullptr, on_popup, pid, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
      if (hook) {
        try {
          clients.push_back({process, hook});
          return;
        } catch (...) { UnhookWinEvent(hook); }
      }
    }
    CloseHandle(process);
  }
  bool active() const { return !clients.empty(); }
  void prune(bool all = false) {
    for (auto i = clients.begin(); i != clients.end();) {
      if (all || WaitForSingleObject(i->process, 0) != WAIT_TIMEOUT) {
        UnhookWinEvent(i->hook);
        CloseHandle(i->process);
        i = clients.erase(i);
      } else ++i;
    }
  }
  ~Monitor() { prune(true); open = nullptr; }
};

inline void run(HANDLE stop, OpenPanel action) {
  wchar_t system[MAX_PATH] = {}, wow[MAX_PATH] = {};
  GetSystemDirectoryW(system, MAX_PATH);
  GetSystemWow64DirectoryW(wow, MAX_PATH);
  std::wstring native = std::wstring(system) + L"\\weasel.dll";
  std::wstring x86 = std::wstring(wow) + L"\\weasel.dll";
  std::vector<LPCWSTR> files;
  if (*system && GetFileAttributesW(native.c_str()) != INVALID_FILE_ATTRIBUTES)
    files.push_back(native.c_str());
  if (*wow && GetFileAttributesW(x86.c_str()) != INVALID_FILE_ATTRIBUTES)
    files.push_back(x86.c_str());
  Monitor bindings(action);
  for (const auto& item : users(files)) bindings.watch(item.Process);
  while (bindings.active()) {
    DWORD rc = MsgWaitForMultipleObjects(1, &stop, FALSE, 15000, QS_ALLINPUT);
    if (rc == WAIT_OBJECT_0 || rc == WAIT_FAILED) break;
    MSG message;
    while (PeekMessageW(&message, nullptr, 0, 0, PM_REMOVE)) {
      TranslateMessage(&message);
      DispatchMessageW(&message);
    }
    bindings.prune();
  }
}

class Bridge {
  HANDLE stop = nullptr;
  std::thread worker;
 public:
  Bridge(bool installed, OpenPanel action) {
    if (!installed || !(stop = CreateEventW(nullptr, TRUE, FALSE, nullptr))) return;
    try {
      worker = std::thread([this, action]() {
        const HRESULT com = CoInitialize(nullptr);
        try { run(stop, action); } catch (...) {}
        if (SUCCEEDED(com)) CoUninitialize();
      });
    } catch (...) {}
  }
  ~Bridge() {
    if (stop) SetEvent(stop);
    if (worker.joinable()) worker.join();
    if (stop) CloseHandle(stop);
  }
};

}  // namespace legacy_menu
