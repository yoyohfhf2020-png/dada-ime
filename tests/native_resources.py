"""Read both architectures as resources. Do not register or execute a keyboard."""
import ctypes as c
from ctypes import wintypes as w
from pathlib import Path
import struct
import sys


def check(folder):
    folder = Path(folder)
    kernel = c.WinDLL("kernel32", use_last_error=True)
    user = c.WinDLL("user32", use_last_error=True)

    def api(dll, name, result, *args):
        call = getattr(dll, name)
        call.restype, call.argtypes = result, args
        return call

    load = api(kernel, "LoadLibraryExW", w.HMODULE, w.LPCWSTR, w.HANDLE, w.DWORD)
    free = api(kernel, "FreeLibrary", w.BOOL, w.HMODULE)
    find = api(kernel, "FindResourceW", w.HANDLE, w.HMODULE, c.c_void_p, c.c_void_p)
    read = api(kernel, "LoadResource", w.HANDLE, w.HMODULE, w.HANDLE)
    lock = api(kernel, "LockResource", c.c_void_p, w.HANDLE)
    size = api(kernel, "SizeofResource", w.DWORD, w.HMODULE, w.HANDLE)
    menu = api(user, "LoadMenuW", w.HMENU, w.HMODULE, c.c_void_p)
    submenu = api(user, "GetSubMenu", w.HMENU, w.HMENU, c.c_int)
    menu_id = api(user, "GetMenuItemID", w.UINT, w.HMENU, c.c_int)
    menu_count = api(user, "GetMenuItemCount", c.c_int, w.HMENU)
    menu_text = api(user, "GetMenuStringW", c.c_int, w.HMENU, w.UINT, w.LPWSTR, c.c_int, w.UINT)
    destroy = api(user, "DestroyMenu", w.BOOL, w.HMENU)
    logo = (Path(__file__).resolve().parents[1] / "assets/DA.ico").read_bytes()
    count = struct.unpack_from("<H", logo, 4)[0]
    images = []
    for i in range(count):
        length, start = struct.unpack_from("<II", logo, 6 + i * 16 + 8)
        images.append(logo[start:start+length])

    for name in ("DaDaTip32.dll", "DaDaTip64.dll", "DaDaInput.exe", "DaDaTools.exe", "DaDa.exe"):
        path = folder / name
        data = path.read_bytes()
        pe = struct.unpack_from("<I", data, 60)[0]
        assert struct.unpack_from("<H", data, pe+4)[0] == (0x14c if "32" in name else 0x8664)
        module = load(str(path), None, 0x22)  # LOAD_LIBRARY_AS_DATAFILE | LOAD_LIBRARY_AS_IMAGE_RESOURCE
        assert module, c.get_last_error()
        try:
            def resource(number, kind):
                info = find(module, number, kind)
                assert info, (name, number, kind, c.get_last_error())
                return c.string_at(lock(read(module, info)), size(module, info))

            groups = {"DaDaTools.exe": (131,), "DaDa.exe": (32512,)}.get(name, (100, 101, 102, 103))
            for group in groups:
                raw = resource(group, 14)
                n = struct.unpack_from("<H", raw, 4)[0]
                assert n == count, (name, n, count)
                available = [resource(struct.unpack_from("<H", raw, 6 + i * 14 + 12)[0], 3) for i in range(n)]
                assert sorted(available) == sorted(images), (name, group)
            print(f"PASS {name} DA artwork, {count} sizes, {len(groups)} groups")
            if name.startswith("DaDaTip"):
                main = menu(module, 105)
                assert main
                try:
                    popup = submenu(main, 0)
                    assert menu_count(popup) == 1
                    for index, (command, label) in enumerate(((40100, "打开达达主面板"),)):
                        buf = c.create_unicode_buffer(64)
                        menu_text(popup, index, buf, len(buf), 0x400)
                        assert menu_id(popup, index) == command and buf.value == label, (buf.value, command)
                finally:
                    destroy(main)
                assert "右键打开达达主面板".encode("utf-16-le") in data
                assert "右键打开输入法工具".encode("utf-16-le") not in data
                assert "--ime-tools".encode("utf-16-le") not in data
                assert b"DllRegisterServer" in data and b"DllUnregisterServer" in data
                assert b"FixtureButton" not in data
                print("PASS", name, "language bar commands, tooltip and registration exports")
            if name == "DaDaInput.exe":
                assert "--panel".encode("utf-16-le") in data
                assert "DaDa.Input.Desktop.2.Open".encode("utf-16-le") in data
                assert "--ime-tools".encode("utf-16-le") not in data
                for target in ("dictionary", "deploy", "sync", "update", "exit"):
                    assert ("--legacy-" + target).encode("utf-16-le") in data
                assert b"RmGetList" in data and b"RmShutdown" not in data and b"RmRestart" not in data
                assert b"SetWinEventHook" in data and b"UnhookWinEvent" in data
                assert b"SetWindowsHookEx" not in data
                print("PASS scoped legacy menu compatibility and fixed navigation targets")
            if name == "DaDa.exe":
                assert b"NotifyIcon" not in data and b"ContextMenuStrip" not in data
                assert b"System.Windows.Forms" not in data
                print("PASS no second tray icon or WinForms menu in panel")
            if name == "DaDaTools.exe":
                for number in (129, 130, 132):
                    assert "小狼毫".encode("utf-16-le") not in resource(number, 5)
            if name != "DaDa.exe":
                assert b"shell_notifyicon" not in data.lower()
                assert b"winsparkle.dll" not in data.lower()
                assert "小狼毫".encode("utf-16-le") not in data
        finally:
            free(module)


if __name__ == "__main__":
    check(sys.argv[1])
