#!/usr/bin/env python3
"""Llama Desktop 发布打包脚本。

功能：
  1. 检查 dist 目录完整性并清理缓存/私有残留（data/webview2、data/logs、runtime/ui/backup 等）
  2. 校验版本号与文档中的文件名一致（README / RELEASE_NOTES / installer*.iss / csproj）
  3. 重新打包轻量版与含运行时版 zip（根目录统一为 LlamaDesktop/）
  4. 调用 ISCC 重新编译两个 Inno Setup 安装程序
  5. 生成 dist/SHA256SUMS.txt，并自动更新 RELEASE_NOTES.md 中的 SHA-256 表
  6. 打印需要上传到 GitHub Release 的附件清单

用法：
  python scripts/release.py              # 完整打包
  python scripts/release.py --check-only # 只做校验与清理检查，不打包
  python scripts/release.py --skip-installers  # 跳过 ISCC（没有安装 Inno Setup 时）

要求：Windows + Python 3 + Inno Setup 7（ISCC.exe；可用环境变量 ISCC 指定路径）。
"""
import argparse
import hashlib
import os
import re
import shutil
import subprocess
import sys
import time
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIST = os.path.join(ROOT, "dist")
FULL_DIR = os.path.join(DIST, "LlamaDesktop")
LITE_DIR = os.path.join(DIST, "LlamaDesktop-lite")
INSTALLER_DIR = os.path.join(DIST, "installer")
RELEASE_NOTES = os.path.join(ROOT, "RELEASE_NOTES.md")
README = os.path.join(ROOT, "README.md")


def read_version():
    p = os.path.join(ROOT, "client", "LlamaDesktop", "LlamaDesktop.csproj")
    m = re.search(r"<Version>([^<]+)</Version>", open(p, encoding="utf-8").read())
    if not m:
        raise SystemExit("无法从 LlamaDesktop.csproj 读取 <Version>")
    return m.group(1).strip()


VERSION = read_version()
SETUP_LITE = "LlamaDesktop-Setup-%s.exe" % VERSION
SETUP_FULL = "LlamaDesktop-Setup-%s-with-runtime.exe" % VERSION
ZIP_LITE = "LlamaDesktop-win-x64.zip"
ZIP_FULL = "LlamaDesktop-win-x64-with-runtime.zip"


def log(msg):
    print("[release] " + msg, flush=True)


def fail(msg):
    raise SystemExit("[release] ERROR: " + msg)


def require(cond, msg):
    if not cond:
        fail(msg)


# ---------------------------------------------------------------------------
# 校验与清理
# ---------------------------------------------------------------------------

def junk_files(ui_dir):
    """找出 runtime/ui 中不该打包的私有残留/杂物。"""
    bad = []
    for dp, dn, fn in os.walk(ui_dir):
        for d in dn:
            if d.lower() in ("backup", "__pycache__"):
                bad.append(os.path.join(dp, d) + os.sep)
        for f in fn:
            low = f.lower()
            if low.endswith((".bat", ".cmd", ".ps1", ".lnk")) or f in ("说明.txt", "Thumbs.db", ".DS_Store"):
                bad.append(os.path.join(dp, f))
    return bad


def validate_dirs():
    require(os.path.isdir(FULL_DIR), "缺少 dist/LlamaDesktop 目录")
    require(os.path.isdir(LITE_DIR), "缺少 dist/LlamaDesktop-lite 目录")

    for name, d, need_runtime in (("完整版", FULL_DIR, True), ("轻量版", LITE_DIR, False)):
        for rel in ("LlamaDesktop.exe", "LlamaDesktop.exe.config", "panel/index.html",
                    "runtime/ui/index.html", "LICENSE", "THIRD-PARTY-NOTICES.txt",
                    "data/config.json", "使用说明.txt"):
            p = os.path.join(d, rel.replace("/", os.sep))
            require(os.path.isfile(p), "%s 缺少文件：%s" % (name, rel))
        runtime_bin = os.path.join(d, "runtime", "bin")
        if need_runtime:
            require(os.path.isfile(os.path.join(runtime_bin, "llama-server.exe")),
                    "%s 缺少 runtime/bin/llama-server.exe" % name)
        else:
            require(not os.path.isdir(runtime_bin), "%s 不应包含 runtime/bin（应仅含 runtime/ui）" % name)

        junk = junk_files(os.path.join(d, "runtime", "ui"))
        require(not junk, "%s runtime/ui 发现不应打包的文件：\n  %s" % (name, "\n  ".join(junk)))

    # 文档与版本一致性
    readme = open(README, encoding="utf-8").read()
    notes = open(RELEASE_NOTES, encoding="utf-8").read()
    for fn in (SETUP_LITE, SETUP_FULL, ZIP_LITE, ZIP_FULL):
        require(fn in readme, "README.md 未包含附件名：%s（升级版本后请同步更新 README）" % fn)
        require(fn in notes, "RELEASE_NOTES.md 未包含附件名：%s" % fn)
    for iss in ("installer.iss", "installer-lite.iss"):
        txt = open(os.path.join(ROOT, iss), encoding="utf-8").read()
        require(('#define MyAppVersion "%s"' % VERSION) in txt, "%s 的 MyAppVersion 与 csproj 版本 %s 不一致" % (iss, VERSION))
    log("校验通过：版本 %s，附件名与文档/脚本一致" % VERSION)


def clean_dist():
    for d in (FULL_DIR, LITE_DIR):
        for sub in ("data/webview2", "data/logs"):
            p = os.path.join(d, sub.replace("/", os.sep))
            if os.path.isdir(p):
                shutil.rmtree(p, ignore_errors=True)
        logs = os.path.join(d, "data", "logs")
        os.makedirs(logs, exist_ok=True)
        os.makedirs(os.path.join(d, "models"), exist_ok=True)
    log("已清理 data/webview2 与 data/logs")


# ---------------------------------------------------------------------------
# 打包
# ---------------------------------------------------------------------------

def build_zip(src_dir, out_path):
    if os.path.exists(out_path):
        os.remove(out_path)
    t0 = time.time()
    with zipfile.ZipFile(out_path, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for dp, dn, fn in os.walk(src_dir):
            dn.sort()
            fn.sort()
            for f in fn:
                fp = os.path.join(dp, f)
                rel = os.path.relpath(fp, src_dir).replace("\\", "/")
                z.write(fp, "LlamaDesktop/" + rel)
    log("生成 %s（%.2f MB，%.1f s）" % (os.path.basename(out_path), os.path.getsize(out_path) / 1048576.0, time.time() - t0))


def find_iscc():
    env = os.environ.get("ISCC")
    candidates = [
        env,
        r"D:\InnoSetup\ISCC.exe",
        r"C:\Program Files (x86)\Inno Setup 7\ISCC.exe",
        r"C:\Program Files\Inno Setup 7\ISCC.exe",
        r"C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        r"C:\Program Files\Inno Setup 6\ISCC.exe",
    ]
    for c in candidates:
        if c and os.path.isfile(c):
            return c
    fail("未找到 ISCC.exe，请安装 Inno Setup 7 或通过环境变量 ISCC 指定路径（或加 --skip-installers）")


def build_installers(iscc):
    os.makedirs(INSTALLER_DIR, exist_ok=True)
    for script in ("installer-lite.iss", "installer.iss"):
        t0 = time.time()
        log("编译 %s …" % script)
        r = subprocess.run([iscc, script], cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        out = r.stdout.decode("utf-8", "replace")
        if r.returncode != 0 or "Successful compile" not in out:
            print(out[-2000:])
            fail("%s 编译失败" % script)
        log("%s 完成（%.1f s）" % (script, time.time() - t0))
    for fn in (SETUP_LITE, SETUP_FULL):
        require(os.path.isfile(os.path.join(INSTALLER_DIR, fn)), "安装程序未生成：" + fn)


# ---------------------------------------------------------------------------
# 校验和与文档同步
# ---------------------------------------------------------------------------

def artifact_sizes():
    return [
        (SETUP_LITE, os.path.join(INSTALLER_DIR, SETUP_LITE)),
        (SETUP_FULL, os.path.join(INSTALLER_DIR, SETUP_FULL)),
        (ZIP_LITE, os.path.join(DIST, ZIP_LITE)),
        (ZIP_FULL, os.path.join(DIST, ZIP_FULL)),
    ]


def write_checksums():
    lines, hashes = [], {}
    for name, path in artifact_sizes():
        require(os.path.isfile(path), "缺少产物：" + path)
        h = hashlib.sha256(open(path, "rb").read()).hexdigest()
        hashes[name] = h
        lines.append("%s  %s" % (h, name))
    out = os.path.join(DIST, "SHA256SUMS.txt")
    open(out, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    log("已写入 dist/SHA256SUMS.txt")
    return hashes


def update_release_notes(hashes):
    s = open(RELEASE_NOTES, encoding="utf-8").read()
    changed = 0
    for name, h in hashes.items():
        pat = re.compile(r"(\|\s*`" + re.escape(name) + r"`\s*\|\s*`)([0-9a-fA-F]{64})(`\s*\|)")
        if not pat.search(s):
            fail("RELEASE_NOTES.md 中找不到 %s 的 SHA-256 表格行" % name)
        s2 = pat.sub(lambda m: m.group(1) + h + m.group(3), s)
        if s2 != s:
            changed += 1
        s = s2
    open(RELEASE_NOTES, "w", encoding="utf-8", newline="\n").write(s)
    log("RELEASE_NOTES.md 哈希表已更新（%d 行变化）" % changed)


def main():
    ap = argparse.ArgumentParser(description="Llama Desktop 发布打包脚本")
    ap.add_argument("--check-only", action="store_true", help="只校验并清理缓存，不打包")
    ap.add_argument("--skip-installers", action="store_true", help="跳过 Inno Setup 安装程序编译")
    args = ap.parse_args()

    validate_dirs()
    clean_dist()
    if args.check_only:
        log("check-only 模式结束")
        return

    build_zip(LITE_DIR, os.path.join(DIST, ZIP_LITE))
    build_zip(FULL_DIR, os.path.join(DIST, ZIP_FULL))

    if not args.skip_installers:
        build_installers(find_iscc())

    hashes = write_checksums()
    update_release_notes(hashes)

    print("\n需要上传到 GitHub Release 的附件：")
    for name, path in artifact_sizes():
        print("  %-48s %12d bytes  %s" % (name, os.path.getsize(path), hashes[name]))
    print("  %-48s %12d bytes" % ("SHA256SUMS.txt", os.path.getsize(os.path.join(DIST, "SHA256SUMS.txt"))))
    print("\n下一步：在 GitHub Release 编辑页替换以上 4 个附件、补上 SHA256SUMS.txt，并粘贴最新 RELEASE_NOTES.md 正文。")


if __name__ == "__main__":
    main()
