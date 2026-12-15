"""Run a private DaDa input host, never the user's active input service.

Build with the same source and compiler as release, changing IPC names, the
user data directory and mutexes in a separate temporary copy. Use the synthetic
profile and WPF receiver from tests/integration.py. Never install these files.
"""
import argparse
import ctypes as c
from ctypes import wintypes as w
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import time
import uuid
import zipfile

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "native"))
from build import WEASEL, COMMIT, compile_arch, dependency
from compiler import Compiler, checked
from customize import customize, splice, edit


def probe(work, arch, boost):
    cc = Compiler(arch, work / "probe", boost)
    exe = cc.out / "Probe.exe"
    checked(cc.cl, "/nologo", "/utf-8", "/std:c++17", "/EHsc", "/O2", "/MT", "/DUNICODE", "/D_UNICODE",
            HERE / "tsf_probe.cpp", "/Fe:" + str(exe), "/link", "ole32.lib", "oleaut32.lib", "uuid.lib",
            "user32.lib", "atls.lib", "advapi32.lib", cwd=cc.out, env=cc.env)
    return exe


def legacy_menus(work, src, boost):
    # Compile only the menu resources from the pinned distribution. No stock
    # DLL, registry edits, real user process subscriptions or key events.
    text = (src / "WeaselTSF/WeaselTSF.rc").read_text(encoding="utf-16")
    menus = re.findall(r"^IDR_MENU_POPUP(?:_HAN[ST])? MENU\b.*?^END\b", text, re.M | re.S)
    assert len(menus) == 3
    defines = (src / "include/resource.h").read_text(encoding="utf-8-sig")
    header = "\n".join(line for line in defines.splitlines()
                       if line.startswith(("#define IDR_MENU_POPUP", "#define ID_WEASELTRAY_")))
    binaries = []
    for arch in ("x64", "x86"):
        cc = Compiler(arch, work / "menus", boost)
        exe = cc.out / "Menus.exe"
        resource = cc.out / "fixture.rc"
        resource.write_text(header + "\n" + "\n".join(menus) + "\n", encoding="utf-16")
        checked(cc.rc, "/nologo", "/fo", "fixture.res", "fixture.rc", cwd=cc.out, env=cc.env)
        checked(cc.cl, "/nologo", "/utf-8", "/std:c++17", "/EHsc", "/O2", "/MT",
                "/DUNICODE", "/D_UNICODE", HERE / "legacy_menu_probe.cpp",
                "/Fe:" + str(exe), "/link", "fixture.res", "user32.lib", cwd=cc.out, env=cc.env)
        binaries.append(exe)
    for child in binaries:
        print("Testing legacy client", child.parent.name, flush=True)
        result = subprocess.run([binaries[0], child], cwd=work, timeout=35, stdout=subprocess.PIPE,
                                creationflags=subprocess.CREATE_NO_WINDOW)
        print(result.stdout.decode("utf-8", "replace").strip())
        result.check_returncode()


def isolate(src):
    tag = "DaDaFixture" + uuid.uuid4().hex
    edit(src / "include/WeaselUtility.h", lambda data: splice(data, "inline std::wstring getUsername()",
         "// data directories", 'inline std::wstring getUsername() { return L"' + tag + '"; }\n\n'))
    edit(src / "RimeWithWeasel/WeaselUtility.cpp", lambda data: splice(data, "fs::path WeaselUserDataPath()",
         "fs::path WeaselSharedDataPath()", 'fs::path WeaselUserDataPath() {\n'
         '  return WeaselSharedDataPath().parent_path() / L"Rime";\n}\n\n'))
    for file in ("RimeWithWeasel/RimeWithWeasel.cpp", "WeaselTSF/WeaselTSF.cpp",
                 "WeaselDeployer/Configurator.cpp", "WeaselDeployer/WeaselDeployer.cpp"):
        edit(src / file, lambda data: data.replace('L"WeaselDeployer', 'L"' + tag + 'Deployer'))
    edit(src / "include/WeaselIPC.h", lambda data: data.replace("WeaselIPCWindow_1.0", tag)
         .replace("WeaselNamedPipe", tag))
    # The isolated keyboard must never wake the real user's WPF panel.
    edit(src / "WeaselServer/InputHost.cpp", lambda data: data.replace("DaDa.Input.Desktop.2.Open", tag + ".Open"))
    edit(src / "WeaselTSF/WeaselTSF.h", lambda data: data.replace(
        "  weasel::Client m_client;", "  weasel::Client m_client;\n public:\n"
        "  weasel::Client& FixtureClient() { return m_client; }\n private:"))
    shutil.copyfile(HERE / "ButtonFixture.cpp", src / "WeaselTSF/ButtonFixture.cpp")
    with (src / "WeaselTSF/WeaselTSF.def").open("a", encoding="utf-8") as definitions:
        definitions.write("\n    FixtureButton PRIVATE\n")
    return tag


def run(work, cache, native, fixture):
    if not (fixture / "Rime/dada-test-only").is_file() or not fixture.name.startswith("check-"):
        raise ValueError("Use a synthetic check-... directory")
    work.mkdir(parents=True)
    dist = work / "isolated"
    dist.mkdir()
    with zipfile.ZipFile(dependency(WEASEL, cache, work)) as archive:
        archive.extractall(work)
    src = work / ("weasel-" + COMMIT)
    boost = native / "boost_1_84_0"
    legacy_menus(work, src, boost)
    customize(src)
    tag = isolate(src)
    probes = []
    for arch in ("x64", "x86"):
        probes.append(probe(work, arch, boost))
        compile_arch(src, work, dist, native / "rime/dist", boost, arch, native)
    for name in ("DaDaInput.exe", "DaDaTip32.dll", "DaDaTip64.dll", "DaDaTools.exe"):
        assert tag.encode("utf-16-le") in (dist / name).read_bytes()
    assert "DaDa.Input.Desktop.2.Open".encode("utf-16-le") not in (dist / "DaDaInput.exe").read_bytes()
    shutil.copyfile(fixture.parent / "DaDa.Checks.exe", dist / "DaDa.exe")
    shutil.copyfile(fixture / "Keyboard/rime.dll", dist / "rime.dll")
    shutil.copytree(fixture / "Keyboard/data", dist / "data")
    shutil.copytree(fixture / "Rime", dist / "Rime", ignore=shutil.ignore_patterns(
        "build", "*.userdb", "*.log", "user.yaml", "installation.yaml", "sync"))
    (dist / "dada-isolated-test").touch(exist_ok=False)
    smoke(dist, probes)


def dialogs(dist, flags):
    # Only examine top-level dialogs in our own isolated helper. Avoid physical
    # mouse/key events, clipboard, and any read of the real user's dictionary.
    if not (dist / "dada-isolated-test").is_file():
        raise ValueError("Expected an isolated tool")
    user = c.WinDLL("user32", use_last_error=True)
    callback = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
    user.EnumWindows.argtypes = (callback, w.LPARAM)
    user.GetWindowThreadProcessId.argtypes = (w.HWND, c.POINTER(w.DWORD))
    user.GetClassNameW.argtypes = (w.HWND, w.LPWSTR, c.c_int)
    user.GetWindowTextW.argtypes = (w.HWND, w.LPWSTR, c.c_int)
    user.PostMessageW.argtypes = (w.HWND, w.UINT, w.WPARAM, w.LPARAM)
    user.SendMessageTimeoutW.argtypes = (w.HWND, w.UINT, w.WPARAM, w.LPARAM,
                                        w.UINT, w.UINT, c.POINTER(c.c_size_t))
    start = subprocess.STARTUPINFO()
    start.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    start.wShowWindow = 0  # SW_HIDE
    for args, steps in ((["/dict"], [("词典", "詞典", "Dictionary")]),
                        ([], [("方案", "Schemas"), ("风格", "風格", "Theme")])):
        with subprocess.Popen([dist / "DaDaTools.exe", *args], startupinfo=start, **flags) as tool:
            try:
                for index, words in enumerate(steps):
                    found = []

                    @callback
                    def visit(hwnd, _):
                        pid, buf = w.DWORD(), c.create_unicode_buffer(128)
                        user.GetWindowThreadProcessId(hwnd, c.byref(pid))
                        if pid.value == tool.pid:
                            user.GetClassNameW(hwnd, buf, len(buf))
                            if buf.value == "#32770":
                                user.GetWindowTextW(hwnd, buf, len(buf))
                                if any(word in buf.value for word in words):
                                    found.append((hwnd, buf.value))
                        return True

                    for _ in range(200):
                        user.EnumWindows(visit, 0)
                        if found or tool.poll() is not None:
                            break
                        time.sleep(0.05)
                    assert len(found) == 1, (args, index, tool.poll())
                    hwnd, title = found[0]
                    assert "DaDa" in title and "小狼毫" not in title
                    for kind in (0, 1):  # WM_GETICON, small and large
                        result = c.c_size_t()
                        assert user.SendMessageTimeoutW(hwnd, 0x7f, kind, 0, 2, 5000, c.byref(result))
                        assert result.value, (title, kind)
                    print("PASS branded tool and both window icons", title)
                    if index + 1 < len(steps):
                        assert user.PostMessageW(hwnd, 0x111, 1, 0)  # IDOK without changing selection
                    else:
                        assert user.PostMessageW(hwnd, 0x10, 0, 0)  # WM_CLOSE
                assert tool.wait(timeout=45) == 0
            finally:
                if tool.poll() is None:
                    tool.terminate()


def smoke(dist, probes):
    assert (dist / "dada-isolated-test").is_file()
    env = dict(os.environ, TEMP=str(dist), TMP=str(dist), APPDATA=str(dist), LOCALAPPDATA=str(dist))
    flags = dict(cwd=dist, env=env, creationflags=subprocess.CREATE_NO_WINDOW)
    subprocess.run([dist / "DaDaTools.exe", "/deploy"], check=True, timeout=300, **flags)
    assert (dist / "Rime/build/dada_wanxiang.table.bin").exists()
    assert (dist / "Rime/build/weasel.yaml").exists()
    print("PASS native first deployment")
    host = dist / "DaDaInput.exe"
    server = subprocess.Popen([host, "/ensure"], **flags)
    try:
        time.sleep(1.5)
        assert server.poll() is None, server.returncode
        subprocess.run([host, "/status"], check=True, timeout=10, **flags)
        subprocess.run([host, "/ensure"], check=True, timeout=15, **flags)
        assert server.poll() is None
        for exe in probes:
            before = set(dist.glob("panel-*.png"))
            check = subprocess.run([exe, dist, "--right-click"], stdout=subprocess.PIPE, timeout=25, **flags)
            print(check.stdout.decode("utf-8", "replace").strip())
            check.check_returncode()
            for attempt in range(100):
                shots = set(dist.glob("panel-*.png")) - before
                if shots and all(p.stat().st_size for p in shots):
                    break
                time.sleep(0.1)
            assert len(shots) == 1, "Right-click did not open the WPF main page"
            print("PASS one WPF main page for", exe.parent.name)
        subprocess.run([dist / "DaDaTools.exe", "/deploy"], check=True, timeout=300, **flags)
        assert server.poll() is None, "Unexpected input service exit"
        print("PASS native redeploy with running host")
        dialogs(dist, flags)
        subprocess.run([host, "/status"], check=True, timeout=10, **flags)
    finally:
        if server.poll() is None:
            try:
                subprocess.run([host, "/q"], check=True, timeout=10, **flags)
                server.wait(timeout=12)
            finally:
                if server.poll() is None:
                    server.terminate()
    assert server.returncode == 0, server.returncode
    print("PASS isolated service shutdown")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    for name in ("out", "cache", "native", "fixture"):
        parser.add_argument("--" + name, type=Path, required=True)
    args = parser.parse_args()
    run(args.out.resolve(), args.cache.resolve(), args.native.resolve(), args.fixture.resolve())
