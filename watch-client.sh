#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.local/bin:$HOME/.dotnet:$PATH"

exec python3 - "$@" <<'PY'
import os
import select
import signal
import subprocess
import sys
import time

ROOT = os.getcwd()
CLIENT_DIR = os.path.join(ROOT, "src", "ChenxianJi.Client")
CLIENT_CSPROJ = os.path.join(CLIENT_DIR, "ChenxianJi.Client.csproj")
WATCH_DIRS = [
    os.path.join(ROOT, "src", "ChenxianJi.Core"),
    CLIENT_DIR,
]
WATCH_EXTS = {".cs", ".csproj", ".tscn", ".gdshader", ".glb", ".png"}
IGNORE_DIRS = {"bin", "obj", ".godot", ".git"}

EXTRA_ARGS = sys.argv[1:] if len(sys.argv) > 1 else ["--", "--autoconnect"]


def scan_files():
    snap = {}
    for base in WATCH_DIRS:
        for dirpath, dirnames, filenames in os.walk(base):
            dirnames[:] = [d for d in dirnames if d not in IGNORE_DIRS]
            for fn in filenames:
                ext = os.path.splitext(fn)[1].lower()
                if ext in WATCH_EXTS:
                    full = os.path.join(dirpath, fn)
                    try:
                        snap[full] = os.stat(full).st_mtime_ns
                    except FileNotFoundError:
                        pass
    return snap


def run_build(need_import: bool) -> bool:
    if need_import:
        print("[热重载] 检测到模型/贴图更新，正在导入 Godot 资产...", flush=True)
        subprocess.run(
            ["godot", "--headless", "--path", CLIENT_DIR, "--import"],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
    print("[热重载] 正在增量编译 C# 客户端...", flush=True)
    res = subprocess.run(["dotnet", "build", CLIENT_CSPROJ, "-v", "minimal"])
    return res.returncode == 0


child = None


def stop_child():
    global child
    if child is not None and child.poll() is None:
        child.terminate()
        try:
            child.wait(timeout=2.5)
        except subprocess.TimeoutExpired:
            child.kill()
    child = None


def start_child():
    global child
    stop_child()
    cmd = ["godot", "--path", CLIENT_DIR, *EXTRA_ARGS]
    print(f"[热重载] 启动新窗口: {' '.join(cmd)}", flush=True)
    child = subprocess.Popen(cmd)


def handle_exit(_sig, _frame):
    print("\n[热重载] 正在关闭客户端窗口并退出...", flush=True)
    stop_child()
    sys.exit(0)


signal.signal(signal.SIGINT, handle_exit)
signal.signal(signal.SIGTERM, handle_exit)

print("=======================================================", flush=True)
print("  《尘仙纪》客户端自动热重启已启动", flush=True)
print("  - 修改任意 .cs / .gdshader / .glb / .png 自动重编译并重启窗口", flush=True)
print("  - 终端里直接按 Enter 也可随时手动触发重编译重启", flush=True)
print("  - 按 Ctrl+C 退出", flush=True)
print("=======================================================", flush=True)

last = scan_files()
if run_build(need_import=not os.path.isdir(os.path.join(CLIENT_DIR, ".godot", "imported"))):
    start_child()
else:
    print("[热重载] 首次编译失败，修复后保存文件会自动重试。", flush=True)

while True:
    # Non-blocking check for Enter key in terminal
    manual_trigger = False
    if sys.stdin.isatty():
        rlist, _, _ = select.select([sys.stdin], [], [], 0.35)
        if rlist:
            sys.stdin.readline()
            manual_trigger = True
    else:
        time.sleep(0.35)

    cur = scan_files()
    changed = [p for p, mt in cur.items() if last.get(p) != mt]
    deleted = [p for p in last if p not in cur]

    if manual_trigger or changed or deleted:
        # Short debounce so multi-file saves only trigger one rebuild
        if changed or deleted:
            time.sleep(0.45)
            cur = scan_files()
            changed = [p for p, mt in cur.items() if last.get(p) != mt]
            deleted = [p for p in last if p not in cur]
        last = cur
        need_import = any(os.path.splitext(p)[1].lower() in {".glb", ".png"} for p in changed)
        if manual_trigger:
            print("[热重载] 收到手动回车指令，重新编译并重启窗口...", flush=True)
        else:
            rel = [os.path.relpath(p, ROOT) for p in (changed + deleted)[:3]]
            print(f"[热重载] 检测到改动: {', '.join(rel)}", flush=True)

        if run_build(need_import):
            start_child()
        else:
            print("[热重载] 编译报错，保留当前窗口；修复保存后自动重跑。", flush=True)
PY
