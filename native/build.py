"""Build a private, self-contained DaDa keyboard distribution. See docs/build.md."""
import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import urllib.request
import zipfile

from compiler import Compiler
from customize import customize, resources, VERSION


COMMIT = "9cc96e20dc71b80876b12f689bb5863c76c2a7ed"
WEASEL = ("weasel-0.17.4.zip", f"https://codeload.github.com/rime/weasel/zip/{COMMIT}",
          "9ee40fd422544b186ee347f3472295a655d6c6c158265d87de45b5663b454525")
RIME = ("rime-1c23358-Windows-msvc-x64.7z",
        "https://github.com/rime/librime/releases/download/1.13.1/rime-1c23358-Windows-msvc-x64.7z",
        "05fcf8cc2d058a0186dd9f04d6e021ad41687db50dc81e85cf655dfabfdf0009")
BOOST = ("boost_1_84_0.7z", "https://archives.boost.io/release/1.84.0/source/boost_1_84_0.7z",
         "81a4d10075731966477276c47324ecd9cac02da49899d36c48eba66e40014f25")


def dependency(package, cache, out):
    filename, url, digest = package
    archive = cache / filename
    if not archive.exists():
        archive = out / filename
        print("Downloading", filename, flush=True)
        with urllib.request.urlopen(url, timeout=180) as response, archive.open("xb") as f:
            shutil.copyfileobj(response, f)
    if hashlib.sha256(archive.read_bytes()).hexdigest() != digest:
        raise ValueError("SHA-256 mismatch: " + filename)
    return archive


def extract(archive, target, *files):
    subprocess.run(["7z.exe", "x", "-aos", "-y", "-o" + str(target), archive, *files],
                   stdout=subprocess.DEVNULL, check=True)


def compile_arch(root, work, dist, rime, boost, arch, libs=None):
    cc = Compiler(arch, work, boost)
    if libs is None:
        cc.boost_libraries()
    lib = libs / arch if libs else cc.out
    common = [lib / "thread.lib", lib / "serialization.lib"]
    cc.env["INCLUDE"] = os.pathsep.join(map(str, (root / "include", root / "include/wtl",
                                                 rime / "include", cc.env["INCLUDE"])))
    cc.flags.extend("/DVERSION_" + key + "=" + number for key, number in
                    zip(("MAJOR", "MINOR", "PATCH"), VERSION.split(".")))

    def sources(name):
        return [file for file in (root / name).glob("*.cpp") if file.name != "stdafx.cpp"]

    common.append(cc.library("WeaselIPC", sources("WeaselIPC")))
    ui = cc.library("WeaselUI", sources("WeaselUI"))
    tip = "DaDaTip64.dll" if arch == "x64" else "DaDaTip32.dll"
    cc.binary(dist / tip, resources(root, tip, "达达DaDa 输入法"), sources("WeaselTSF"), common + [ui],
              "/dll", "/def:" + str(root / "WeaselTSF/WeaselTSF.def"))
    if arch == "x86":
        return
    common += [cc.library("RimeWithWeasel", sources("RimeWithWeasel")), rime / "lib/rime.lib"]
    ipc_server = cc.library("WeaselIPCServer", sources("WeaselIPCServer"))
    cc.binary(dist / "DaDaInput.exe", resources(root, "DaDaInput.exe", "达达DaDa 输入服务"),
              [root / "WeaselServer/InputHost.cpp"], common + [ui, ipc_server], "/subsystem:windows")
    cc.binary(dist / "DaDaTools.exe", resources(root, "DaDaTools.exe", "达达DaDa 输入法工具"),
              sources("WeaselDeployer"), common, "/subsystem:windows")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--cache", type=Path, help="Directory of the three pinned source/SDK archives")
    args = parser.parse_args()
    work = args.out.resolve()
    work.mkdir(parents=True)
    dist = work / "bin"
    dist.mkdir()
    cache = args.cache or work
    weasel = dependency(WEASEL, cache, work)
    with zipfile.ZipFile(weasel) as archive:
        archive.extractall(work)
    root = work / ("weasel-" + COMMIT)
    customize(root)
    extract(dependency(RIME, cache, work), work / "rime", "dist/include/*", "dist/lib/rime.lib")
    extract(dependency(BOOST, cache, work), work, "boost_1_84_0/boost/*", "boost_1_84_0/libs/serialization/src/*",
            "boost_1_84_0/libs/thread/src/*", "boost_1_84_0/LICENSE_1_0.txt")
    for arch in ("x64", "x86"):
        compile_arch(root, work, dist, work / "rime/dist", work / "boost_1_84_0", arch)
    print("Native components ready", dist)


if __name__ == "__main__":
    main()
