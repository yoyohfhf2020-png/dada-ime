"""Build the Win32/x64 TSF clients and x64 input engine using MSVC and ATL."""
import os
from pathlib import Path
import subprocess


def checked(*args, cwd, env):
    result = subprocess.run(args, cwd=cwd, env=env, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT)
    # MSVC prints a line per source file even in quiet mode.
    if result.returncode:
        lines = result.stdout.decode("utf-8", "replace").splitlines()
        print("\n".join(line for line in lines if line.strip() and not line.endswith(".cpp")))
        raise RuntimeError(f"{Path(args[0]).name} failed in {cwd.name}: {result.returncode}")


def toolchain():
    vc = os.getenv("VCToolsInstallDir")
    if not vc:
        finder = Path(os.environ["ProgramFiles(x86)"]) / "Microsoft Visual Studio/Installer/vswhere.exe"
        vs = subprocess.check_output([finder, "-latest", "-products", "*", "-requires",
                                      "Microsoft.VisualStudio.Component.VC.ATL",
                                      "-property", "installationPath", "-utf8"]).decode("utf-8-sig").strip()
        if not vs:
            raise RuntimeError("Install Visual Studio 2022 C++ tools with ATL and the Windows SDK.")
        vc_root = Path(vs) / "VC"
        version = (vc_root / "Auxiliary/Build/Microsoft.VCToolsVersion.default.txt").read_text().strip()
        vc = vc_root / "Tools/MSVC" / version
    sdk = Path(os.getenv("WindowsSdkDir", os.environ["ProgramFiles(x86)"] + r"\Windows Kits\10"))
    version = os.getenv("WindowsSDKVersion", "").rstrip("\\/") or max(
        d.name for d in (sdk / "Include").iterdir() if (d / "um/msctf.h").exists())
    return Path(vc), sdk, version


class Compiler:
    def __init__(self, arch, out, boost):
        vc, sdk, version = toolchain()
        self.out = out / arch
        self.out.mkdir(parents=True)
        self.boost = boost
        self.arch = arch
        self.env = os.environ.copy()
        tools = vc / "bin/Hostx64" / arch
        host = vc / "bin/Hostx64/x64"
        rc = sdk / "bin" / version / "x64"
        include = sdk / "Include" / version
        lib = sdk / "Lib" / version
        if not lib.exists():
            lib = sdk  # Microsoft.Windows.SDK.CPP.{x64,x86}
        self.cl, self.link, self.lib, self.rc = tools / "cl.exe", tools / "link.exe", tools / "lib.exe", rc / "rc.exe"
        self.env["PATH"] = os.pathsep.join(map(str, (tools, host, rc, self.env["PATH"])))
        self.env["INCLUDE"] = os.pathsep.join(map(str, (
            vc / "include", vc / "atlmfc/include", include / "ucrt", include / "shared",
            include / "um", include / "winrt", boost)))
        self.env["LIB"] = os.pathsep.join(map(str, (
            vc / "lib" / arch, vc / "atlmfc/lib" / arch, lib / "ucrt" / arch, lib / "um" / arch)))
        self.flags = ["/nologo", "/c", "/MP6", "/O2", "/Gy", "/EHsc", "/MT", "/utf-8", "/std:c++17",
                      "/GS", "/DUNICODE", "/D_UNICODE", "/DNDEBUG", "/DBOOST_ALL_NO_LIB",
                      "/DBOOST_USE_WINAPI_VERSION=0x0603"]

    def compile(self, obj, files, *flags):
        # __FILE__ occurs in upstream diagnostics, including Boost headers.
        # Pass relative names so a release never embeds the builder's home.
        def local(path):
            try:
                return os.path.relpath(path, obj)
            except ValueError:  # SDK on a different volume
                return str(path)
        env = self.env.copy()
        env["INCLUDE"] = os.pathsep.join(local(p) for p in env["INCLUDE"].split(os.pathsep))
        checked(self.cl, *self.flags, *flags, *map(local, sorted(files)), cwd=obj, env=env)

    def library(self, name, files, *flags):
        obj = self.out / name
        obj.mkdir()
        print(f"{self.arch}  {name}", flush=True)
        self.compile(obj, files, *flags)
        result = self.out / (name + ".lib")
        checked(self.lib, "/nologo", "/out:" + str(result), *sorted(obj.glob("*.obj")), cwd=obj, env=self.env)
        return result

    def boost_libraries(self):
        # Only the serialization and Win32 thread components are used.
        serialization = self.boost / "libs/serialization/src"
        self.library("serialization", [p for p in serialization.glob("*.cpp")
                                       if not any(x in p.name for x in ("xml", "binary", "polymorphic"))])
        thread = self.boost / "libs/thread/src"
        self.library("thread", [thread / "future.cpp", thread / "win32/thread.cpp",
                                thread / "win32/thread_primitives.cpp", thread / "win32/tss_pe.cpp"],
                     "/DBOOST_THREAD_BUILD_LIB")

    def binary(self, target, resource, sources, libraries, *options):
        obj = self.out / target.stem
        obj.mkdir()
        print(f"{self.arch}  {target.name}", flush=True)
        res = obj / (target.stem + ".res")
        checked(self.rc, "/nologo", "/fo", res, resource.name, cwd=resource.parent, env=self.env)
        self.compile(obj, sources)
        # ATL uses selectany window module initializers. /OPT:REF can discard
        # their .CRT entries when linking static libraries without LTCG.
        checked(self.link, "/nologo", "/opt:noref,icf", "/dynamicbase", "/nxcompat", "/manifest:embed",
                "/out:" + str(target), *sorted(obj.glob("*.obj")), res, *options, *libraries,
                "kernel32.lib", "user32.lib", "gdi32.lib", "shell32.lib", "advapi32.lib", "atls.lib",
                "ole32.lib", "oleaut32.lib", "comctl32.lib", "comdlg32.lib", "imm32.lib", "uuid.lib",
                "shlwapi.lib", "version.lib", "uxtheme.lib", "winmm.lib", cwd=obj, env=self.env)
