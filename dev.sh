#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$HOME/.local/bin:$HOME/.dotnet:$PATH"

exec python3 - "$@" <<'PY'
import argparse
import json
import os
import re
import select
import shlex
import shutil
import signal
import subprocess
import sys
import tempfile
import threading
import time

ROOT = os.getcwd()
CORE_DIR = os.path.join(ROOT, "src", "ChenxianJi.Core")
SERVER_DIR = os.path.join(ROOT, "src", "ChenxianJi.Server")
CLIENT_DIR = os.path.join(ROOT, "src", "ChenxianJi.Client")

SERVER_CSPROJ = os.path.join(SERVER_DIR, "ChenxianJi.Server.csproj")
CLIENT_CSPROJ = os.path.join(CLIENT_DIR, "ChenxianJi.Client.csproj")
SERVER_DLL = os.path.join(SERVER_DIR, "bin", "Debug", "net8.0", "ChenxianJi.Server.dll")
WINDOW_STATE_PATH = os.path.join(ROOT, ".dev-window.json")

SERVER_WATCH_EXTS = {".cs", ".csproj", ".json", ".cfg", ".ini", ".toml", ".yaml", ".yml"}
CLIENT_WATCH_EXTS = {
    ".cs", ".csproj", ".tscn", ".tres", ".gdshader", ".glb", ".png",
    ".godot", ".json", ".cfg", ".ini", ".toml", ".yaml", ".yml",
}
CLIENT_BUILD_EXTS = {".cs", ".csproj"}
CLIENT_IMPORT_EXTS = {".glb", ".png"}
IGNORE_DIRS = {"bin", "obj", ".godot", ".git"}

IS_TTY = sys.stdout.isatty()
C_RESET = "\033[0m" if IS_TTY else ""
C_CYAN = "\033[36m" if IS_TTY else ""
C_GREEN = "\033[32m" if IS_TTY else ""
C_YELLOW = "\033[33m" if IS_TTY else ""
C_MAGENTA = "\033[35m" if IS_TTY else ""
C_RED = "\033[31m" if IS_TTY else ""

print_lock = threading.Lock()


def log(tag: str, msg: str, color: str = C_CYAN):
    with print_lock:
        print(f"{color}[{tag}]{C_RESET} {msg}", flush=True)


def parse_args(argv):
    # Split optional `--` godot user args
    if "--" in argv:
        idx = argv.index("--")
        own_argv = argv[:idx]
        godot_user_args = argv[idx + 1:]
    else:
        own_argv = argv
        godot_user_args = []

    p = argparse.ArgumentParser(
        prog="./dev.sh",
        description="《尘仙纪》一键开发启动器（服务端 + 客户端热更新 + 窗口位置固定）",
    )
    p.add_argument("--port", type=int, default=7777, help="服务端 UDP 端口（默认 7777）")
    p.add_argument("-w", "--workspace", type=int, default=None, help="固定客户端到指定 Hyprland 工作区编号")
    p.add_argument("-m", "--monitor", type=str, default=None, help="固定客户端到指定显示器名称（如 DP-1 / HDMI-A-1 / eDP-1）")
    p.add_argument(
        "--float",
        dest="float_geom",
        type=str,
        default=None,
        help="以浮动窗口固定，格式 WxH 或 WxH+X+Y（X/Y 为相对所在显示器的坐标，如 1280x720+80+60）",
    )
    p.add_argument("--tile", action="store_true", help="以平铺窗口模式固定")
    p.add_argument("--pin", action="store_true", help="浮动窗口跨工作区置顶（Hyprland pin）")
    p.add_argument("--lock", action="store_true", help="锁定窗口位置，防止手动拖拽覆盖已保存的位置")
    p.add_argument("--reset-window", action="store_true", help="清除已保存的窗口位置记录 (.dev-window.json)")
    p.add_argument("--client-only", action="store_true", help="仅启动并监听客户端")
    p.add_argument("--server-only", action="store_true", help="仅启动并监听服务端")
    args = p.parse_args(own_argv)

    if args.client_only and args.server_only:
        p.error("--client-only 和 --server-only 不能同时指定")

    if not godot_user_args:
        godot_user_args = ["--autoconnect"]
    if args.port != 7777 and "--host" not in godot_user_args:
        godot_user_args = ["--host", f"127.0.0.1:{args.port}", *godot_user_args]

    return args, godot_user_args


def parse_float_geom(spec: str):
    m = re.fullmatch(r"(\d+)x(\d+)(?:([+-]\d+)([+-]\d+))?", spec.strip())
    if not m:
        raise ValueError(f"无效的 --float 几何参数: {spec}（示例: 1280x720 或 1280x720+80+60）")
    w, h = int(m.group(1)), int(m.group(2))
    x = int(m.group(3)) if m.group(3) is not None else None
    y = int(m.group(4)) if m.group(4) is not None else None
    return w, h, x, y


# ---------------- Hyprland Window Pinning ----------------

IS_HYPRLAND = bool(os.environ.get("HYPRLAND_INSTANCE_SIGNATURE") and shutil.which("hyprctl"))


def hyprctl(*args: str, timeout: float = 2.0) -> str:
    if not IS_HYPRLAND:
        return ""
    try:
        res = subprocess.run(
            ["hyprctl", *args],
            stdout=subprocess.PIPE,
            stderr=subprocess.DEVNULL,
            text=True,
            timeout=timeout,
        )
        return res.stdout or ""
    except Exception:
        return ""


def hyprctl_json(*args: str):
    out = hyprctl("-j", *args)
    if not out.strip():
        return None
    try:
        return json.loads(out)
    except Exception:
        return None


def get_monitors():
    return hyprctl_json("monitors") or []


def get_monitor_by_id(monitors, mon_id):
    for m in monitors:
        if m.get("id") == mon_id:
            return m
    return None


def get_monitor_by_name(monitors, name):
    for m in monitors:
        if m.get("name") == name:
            return m
    return None


def find_client_by_pid(pid: int):
    if not pid or not IS_HYPRLAND:
        return None
    clients = hyprctl_json("clients") or []
    for c in clients:
        if c.get("pid") == pid and c.get("mapped"):
            return c
    return None


def load_window_state() -> dict:
    if not os.path.isfile(WINDOW_STATE_PATH):
        return {}
    try:
        with open(WINDOW_STATE_PATH, "r", encoding="utf-8") as f:
            data = json.load(f)
            return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def save_window_state(state: dict):
    try:
        tmp = WINDOW_STATE_PATH + ".tmp"
        with open(tmp, "w", encoding="utf-8") as f:
            json.dump(state, f, ensure_ascii=False, indent=2)
        os.replace(tmp, WINDOW_STATE_PATH)
    except Exception as e:
        log("窗口", f"保存窗口位置失败: {e}", C_YELLOW)


def format_window_state(state: dict) -> str:
    if not state:
        return "未记录"
    mon = state.get("monitor") or "默认显示器"
    ws = state.get("workspace")
    ws_str = f"工作区 {ws}" if ws is not None else "当前工作区"
    mode = "浮动" if state.get("floating", True) else "平铺"
    if state.get("floating", True):
        w = state.get("width", 1280)
        h = state.get("height", 720)
        rx = state.get("rel_x")
        ry = state.get("rel_y")
        pos = f" @ ({rx}, {ry})" if rx is not None and ry is not None else ""
        pin = " [置顶]" if state.get("pinned") else ""
        detail = f"{mode} {w}x{h}{pos}{pin}"
    else:
        detail = mode
    lock = " [已锁定]" if state.get("locked") else ""
    return f"{mon} / {ws_str} / {detail}{lock}"


def capture_live_window_state(pid: int, prev_state: dict) -> dict | None:
    c = find_client_by_pid(pid)
    if not c:
        return None
    monitors = get_monitors()
    mon = get_monitor_by_id(monitors, c.get("monitor"))
    at = c.get("at") or [0, 0]
    size = c.get("size") or [1280, 720]
    ws = (c.get("workspace") or {}).get("id")
    if mon:
        mon_name = mon.get("name")
        rel_x = int(at[0]) - int(mon.get("x", 0))
        rel_y = int(at[1]) - int(mon.get("y", 0))
    else:
        mon_name = prev_state.get("monitor")
        rel_x = int(at[0])
        rel_y = int(at[1])

    return {
        "monitor": mon_name,
        "workspace": ws,
        "floating": bool(c.get("floating", False)),
        "pinned": bool(c.get("pinned", False)),
        "fullscreen": int(c.get("fullscreen", 0) or 0),
        "rel_x": rel_x,
        "rel_y": rel_y,
        "abs_x": int(at[0]),
        "abs_y": int(at[1]),
        "width": int(size[0]),
        "height": int(size[1]),
        "locked": bool(prev_state.get("locked", False)),
    }


def window_geom_changed(a: dict, b: dict) -> bool:
    keys = ("monitor", "workspace", "floating", "pinned", "fullscreen")
    if any(a.get(k) != b.get(k) for k in keys):
        return True
    if b.get("floating", False):
        for k in ("rel_x", "rel_y", "width", "height"):
            va, vb = a.get(k), b.get(k)
            if va is None or vb is None or abs(int(va) - int(vb)) > 3:
                return True
    return False


def resolve_target_workspace(state: dict) -> tuple[int | None, dict | None]:
    monitors = get_monitors()
    mon = get_monitor_by_name(monitors, state.get("monitor")) if state.get("monitor") else None
    ws = state.get("workspace")
    if ws is None and mon is not None:
        ws = (mon.get("activeWorkspace") or {}).get("id")
    if ws is None:
        active_ws = hyprctl_json("activeworkspace")
        if active_ws:
            ws = active_ws.get("id")
            if mon is None:
                mon = get_monitor_by_name(monitors, active_ws.get("monitor"))
    if mon is None and ws is not None:
        # Try finding which monitor currently hosts this workspace
        for m in monitors:
            if (m.get("activeWorkspace") or {}).get("id") == ws:
                mon = m
                break
        if mon is None:
            ws_list = hyprctl_json("workspaces") or []
            for w in ws_list:
                if w.get("id") == ws:
                    mon = get_monitor_by_name(monitors, w.get("monitor"))
                    break
    return ws, mon


def build_hypr_rules(state: dict, is_reload: bool) -> list[str]:
    rules: list[str] = []
    ws, _ = resolve_target_workspace(state)
    if ws is not None:
        rules.append(f"workspace {ws} silent")

    has_target = bool(state.get("workspace") is not None or state.get("monitor") or state.get("abs_x") is not None or state.get("rel_x") is not None)
    if is_reload or has_target:
        rules.append("no_initial_focus on")

    floating = state.get("floating", True)
    if floating:
        rules.append("float on")
        w = int(state.get("width") or 1280)
        h = int(state.get("height") or 720)
        rules.append(f"size {w} {h}")
        if state.get("rel_x") is not None and state.get("rel_y") is not None:
            rules.append(f"move {int(state['rel_x'])} {int(state['rel_y'])}")
        if state.get("pinned"):
            rules.append("pin on")
    else:
        rules.append("tile on")
        fs = int(state.get("fullscreen") or 0)
        if fs == 1:
            rules.append("maximize on")
        elif fs >= 2:
            rules.append("fullscreen on")

    return rules


def enforce_hypr_window(pid: int, state: dict, enforce_exact: bool, on_ready):
    """Wait for the Godot window to map, enforce exact saved geometry silently if needed, then signal ready."""
    deadline = time.time() + 10.0
    client = None
    while time.time() < deadline:
        if not pid_alive(pid):
            on_ready(pid, None)
            return
        client = find_client_by_pid(pid)
        if client is not None:
            break
        time.sleep(0.1)

    if client is None:
        on_ready(pid, None)
        return

    # Give Godot a brief beat to finish initial configure commit
    time.sleep(0.15)
    client = find_client_by_pid(pid) or client
    addr = client.get("address")

    if enforce_exact and addr and state:
        target_ws, target_mon = resolve_target_workspace(state)
        target_floating = bool(state.get("floating", True))
        target_pinned = bool(state.get("pinned", False))

        batch: list[str] = []
        cur_ws = (client.get("workspace") or {}).get("id")
        if target_ws is not None and cur_ws != target_ws:
            batch.append(f"dispatch movetoworkspacesilent {target_ws},address:{addr}")

        cur_floating = bool(client.get("floating", False))
        if cur_floating != target_floating:
            if target_floating:
                batch.append(f"dispatch setfloating address:{addr}")
            else:
                batch.append(f"dispatch settiled address:{addr}")

        if target_floating:
            tw = int(state.get("width") or 1280)
            th = int(state.get("height") or 720)
            cur_size = client.get("size") or [0, 0]
            if abs(int(cur_size[0]) - tw) > 4 or abs(int(cur_size[1]) - th) > 4 or cur_floating != target_floating:
                batch.append(f"dispatch resizewindowpixel exact {tw} {th},address:{addr}")

            tx = ty = None
            if target_mon is not None and state.get("rel_x") is not None and state.get("rel_y") is not None:
                tx = int(target_mon.get("x", 0)) + int(state["rel_x"])
                ty = int(target_mon.get("y", 0)) + int(state["rel_y"])
            elif state.get("abs_x") is not None and state.get("abs_y") is not None:
                tx = int(state["abs_x"])
                ty = int(state["abs_y"])

            if tx is not None and ty is not None:
                cur_at = client.get("at") or [0, 0]
                if abs(int(cur_at[0]) - tx) > 4 or abs(int(cur_at[1]) - ty) > 4 or cur_floating != target_floating:
                    batch.append(f"dispatch movewindowpixel exact {tx} {ty},address:{addr}")

            if bool(client.get("pinned", False)) != target_pinned:
                batch.append(f"dispatch pin address:{addr}")

        if batch:
            hyprctl("--batch", "; ".join(batch))
            time.sleep(0.08)

    captured = capture_live_window_state(pid, state)
    on_ready(pid, captured)


# ---------------- Process & Watcher Helpers ----------------

def pid_alive(pid: int | None) -> bool:
    if not pid:
        return False
    try:
        os.kill(pid, 0)
        return True
    except OSError:
        return False


def kill_pid(pid: int | None, timeout: float = 2.5):
    if not pid or not pid_alive(pid):
        return
    try:
        os.kill(pid, signal.SIGTERM)
    except OSError:
        return
    deadline = time.time() + timeout
    while time.time() < deadline:
        if not pid_alive(pid):
            return
        time.sleep(0.05)
    try:
        os.kill(pid, signal.SIGKILL)
    except OSError:
        pass


def scan_dir(base: str, exts: set[str]) -> dict[str, int]:
    snap: dict[str, int] = {}
    if not os.path.isdir(base):
        return snap
    for dirpath, dirnames, filenames in os.walk(base):
        dirnames[:] = [d for d in dirnames if d not in IGNORE_DIRS]
        for fn in filenames:
            ext = os.path.splitext(fn)[1].lower()
            if ext in exts:
                full = os.path.join(dirpath, fn)
                try:
                    snap[full] = os.stat(full).st_mtime_ns
                except FileNotFoundError:
                    pass
    return snap


def diff_snaps(old: dict[str, int], new: dict[str, int]) -> tuple[list[str], list[str]]:
    changed = [p for p, mt in new.items() if old.get(p) != mt]
    deleted = [p for p in old if p not in new]
    return changed, deleted


def stream_pipe(pipe, tag: str, color: str):
    try:
        for line in iter(pipe.readline, ""):
            text = line.rstrip("\r\n")
            if text:
                log(tag, text, color)
    except Exception:
        pass


def tail_file(path: str, stop_event: threading.Event, tag: str, color: str):
    # Wait briefly for file to exist
    deadline = time.time() + 5.0
    while not os.path.exists(path) and not stop_event.is_set() and time.time() < deadline:
        time.sleep(0.05)
    if not os.path.exists(path):
        return
    try:
        with open(path, "r", encoding="utf-8", errors="replace") as f:
            while not stop_event.is_set():
                line = f.readline()
                if line:
                    text = line.rstrip("\r\n")
                    if text:
                        log(tag, text, color)
                else:
                    time.sleep(0.08)
            # Drain remaining lines
            for line in f:
                text = line.rstrip("\r\n")
                if text:
                    log(tag, text, color)
    except Exception:
        pass


class DevRunner:
    def __init__(self, args, godot_user_args):
        self.args = args
        self.godot_user_args = godot_user_args
        self.run_server = not args.client_only
        self.run_client = not args.server_only

        self.tmp_dir = tempfile.mkdtemp(prefix="chenxianji-dev-")
        self.server_proc: subprocess.Popen | None = None
        self.client_proc: subprocess.Popen | None = None
        self.client_pid: int | None = None
        self.client_log_stop: threading.Event | None = None
        self.client_ready_for_capture = False
        self.client_launch_count = 0
        self.client_exited_notified = False
        self.state_lock = threading.Lock()
        self.shutting_down = False

        if args.reset_window and os.path.isfile(WINDOW_STATE_PATH):
            os.remove(WINDOW_STATE_PATH)
            log("窗口", "已清除历史窗口位置记录", C_YELLOW)

        self.window_state = load_window_state()
        self.cli_specified_window = False
        self._apply_cli_window_overrides()

    def _apply_cli_window_overrides(self):
        a = self.args
        changed = False
        if a.monitor is not None:
            self.window_state["monitor"] = a.monitor
            if a.workspace is None:
                self.window_state.pop("workspace", None)
            changed = True
        if a.workspace is not None:
            self.window_state["workspace"] = a.workspace
            changed = True
        if a.float_geom is not None:
            w, h, x, y = parse_float_geom(a.float_geom)
            self.window_state["floating"] = True
            self.window_state["width"] = w
            self.window_state["height"] = h
            if x is not None and y is not None:
                self.window_state["rel_x"] = x
                self.window_state["rel_y"] = y
                self.window_state.pop("abs_x", None)
                self.window_state.pop("abs_y", None)
            changed = True
        if a.tile:
            self.window_state["floating"] = False
            changed = True
        if a.pin:
            self.window_state["pinned"] = True
            self.window_state["floating"] = True
            changed = True
        if a.lock:
            self.window_state["locked"] = True
            changed = True
        if changed:
            self.cli_specified_window = True
            save_window_state(self.window_state)

    # ---- Builds ----

    def build_server(self) -> bool:
        log("构建", "正在增量编译服务端...", C_CYAN)
        res = subprocess.run(["dotnet", "build", SERVER_CSPROJ, "-v", "minimal"])
        return res.returncode == 0

    def import_client_assets(self):
        log("构建", "检测到模型/贴图更新，正在导入 Godot 资产...", C_CYAN)
        subprocess.run(
            ["godot", "--headless", "--path", CLIENT_DIR, "--import"],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )

    def build_client(self, need_import: bool) -> bool:
        if need_import:
            self.import_client_assets()
        log("构建", "正在增量编译 C# 客户端...", C_CYAN)
        res = subprocess.run(["dotnet", "build", CLIENT_CSPROJ, "-v", "minimal"])
        return res.returncode == 0

    # ---- Server lifecycle ----

    def stop_server(self):
        proc = self.server_proc
        self.server_proc = None
        if proc is not None and proc.poll() is None:
            proc.terminate()
            try:
                proc.wait(timeout=2.5)
            except subprocess.TimeoutExpired:
                proc.kill()
                proc.wait(timeout=1.0)

    def start_server(self):
        self.stop_server()
        if not os.path.isfile(SERVER_DLL):
            if not self.build_server():
                log("服务端", "服务端编译失败，修复保存后自动重试。", C_RED)
                return
        cmd = ["dotnet", SERVER_DLL, str(self.args.port)]
        log("服务端", f"启动权威服务端 (127.0.0.1:{self.args.port})...", C_GREEN)
        proc = subprocess.Popen(
            cmd,
            stdout=subprocess.PIPE,
            stderr=subprocess.STDOUT,
            text=True,
            bufsize=1,
        )
        self.server_proc = proc
        threading.Thread(target=stream_pipe, args=(proc.stdout, "服务端", C_GREEN), daemon=True).start()

    # ---- Client lifecycle ----

    def snapshot_client_geometry(self, force: bool = False, quiet: bool = False) -> bool:
        if not IS_HYPRLAND or not self.client_pid or not pid_alive(self.client_pid):
            return False
        with self.state_lock:
            if not force and (not self.client_ready_for_capture or self.window_state.get("locked")):
                return False
            prev = dict(self.window_state)
        captured = capture_live_window_state(self.client_pid, prev)
        if not captured:
            return False
        with self.state_lock:
            changed = window_geom_changed(self.window_state, captured)
            if changed or force:
                self.window_state = captured
                save_window_state(self.window_state)
                if not quiet and changed:
                    log("窗口", f"已记住窗口位置: {format_window_state(self.window_state)}", C_MAGENTA)
                return True
        return False

    def stop_client(self):
        # Capture last user-adjusted window geometry right before closing
        self.snapshot_client_geometry(force=False, quiet=True)
        self.client_ready_for_capture = False

        if self.client_log_stop is not None:
            self.client_log_stop.set()
            self.client_log_stop = None

        proc = self.client_proc
        self.client_proc = None
        pid = self.client_pid
        self.client_pid = None

        if proc is not None:
            if proc.poll() is None:
                proc.terminate()
                try:
                    proc.wait(timeout=2.5)
                except subprocess.TimeoutExpired:
                    proc.kill()
                    proc.wait(timeout=1.0)
        elif pid is not None:
            # Prefer graceful window close on Hyprland so Godot runs clean shutdown without SIGTERM spam
            if IS_HYPRLAND and pid_alive(pid):
                c = find_client_by_pid(pid)
                if c and c.get("address"):
                    hyprctl("dispatch", "closewindow", f"address:{c['address']}")
                    deadline = time.time() + 1.5
                    while time.time() < deadline and pid_alive(pid):
                        time.sleep(0.05)
            kill_pid(pid, timeout=2.0)

    def _on_client_window_ready(self, pid: int, captured: dict | None):
        with self.state_lock:
            if pid != self.client_pid:
                return
            if captured and not self.window_state.get("locked"):
                if not self.window_state or self.window_state.get("rel_x") is None:
                    self.window_state = captured
                    save_window_state(self.window_state)
                    log("窗口", f"已固定在: {format_window_state(self.window_state)}", C_MAGENTA)
            self.client_ready_for_capture = True

    def start_client(self):
        self.stop_client()
        self.client_exited_notified = False
        self.client_launch_count += 1
        is_reload = self.client_launch_count > 1

        godot_cmd = ["godot", "--path", CLIENT_DIR]

        with self.state_lock:
            target_state = dict(self.window_state)

        has_saved = bool(target_state.get("workspace") is not None or target_state.get("monitor") or target_state.get("rel_x") is not None)

        if IS_HYPRLAND:
            rules = build_hypr_rules(target_state, is_reload=is_reload)
            rules_str = "; ".join(rules)
            godot_cmd.extend(["--", *self.godot_user_args])

            launch_id = f"{os.getpid()}-{self.client_launch_count}"
            pid_file = os.path.join(self.tmp_dir, f"client-{launch_id}.pid")
            log_file = os.path.join(self.tmp_dir, f"client-{launch_id}.log")
            launcher_sh = os.path.join(self.tmp_dir, f"launch-{launch_id}.sh")

            quoted_cmd = " ".join(shlex.quote(x) for x in godot_cmd)
            script_body = (
                "#!/usr/bin/env bash\n"
                f"echo $$ > {shlex.quote(pid_file)}\n"
                f"export DOTNET_ROOT={shlex.quote(os.environ.get('DOTNET_ROOT', ''))}\n"
                f"export PATH={shlex.quote(os.environ.get('PATH', ''))}\n"
                f"cd {shlex.quote(ROOT)}\n"
                f"exec {quoted_cmd} >> {shlex.quote(log_file)} 2>&1\n"
            )
            with open(launcher_sh, "w", encoding="utf-8") as f:
                f.write(script_body)
            os.chmod(launcher_sh, 0o700)

            stop_ev = threading.Event()
            self.client_log_stop = stop_ev
            threading.Thread(target=tail_file, args=(log_file, stop_ev, "客户端", C_YELLOW), daemon=True).start()

            if has_saved:
                log("客户端", f"启动窗口（固定位置：{format_window_state(target_state)}，不抢焦点）", C_YELLOW)
            else:
                log("客户端", "启动窗口（拖动/调整好位置后，后续热更新会自动固定在原地）", C_YELLOW)

            exec_arg = f"[{rules_str}] exec {shlex.quote(launcher_sh)}"
            hyprctl("dispatch", "exec", exec_arg)

            # Wait briefly for pidfile
            pid = None
            deadline = time.time() + 4.0
            while time.time() < deadline:
                if os.path.isfile(pid_file):
                    try:
                        raw = open(pid_file, "r", encoding="utf-8").read().strip()
                        if raw.isdigit():
                            pid = int(raw)
                            break
                    except Exception:
                        pass
                time.sleep(0.03)

            if pid is None:
                log("客户端", "通过 Hyprland 启动失败，回退为直接启动 Godot", C_RED)
                proc = subprocess.Popen(
                    godot_cmd,
                    stdout=subprocess.PIPE,
                    stderr=subprocess.STDOUT,
                    text=True,
                    bufsize=1,
                )
                self.client_proc = proc
                self.client_pid = proc.pid
                threading.Thread(target=stream_pipe, args=(proc.stdout, "客户端", C_YELLOW), daemon=True).start()
            else:
                self.client_pid = pid
                enforce_exact = bool(has_saved or is_reload or self.cli_specified_window)
                threading.Thread(
                    target=enforce_hypr_window,
                    args=(pid, target_state, enforce_exact, self._on_client_window_ready),
                    daemon=True,
                ).start()
        else:
            # Non-Hyprland fallback (X11 / other compositors)
            if target_state.get("floating", True):
                w = target_state.get("width")
                h = target_state.get("height")
                if w and h:
                    godot_cmd.extend(["--resolution", f"{int(w)}x{int(h)}"])
                rx = target_state.get("rel_x")
                ry = target_state.get("rel_y")
                if rx is not None and ry is not None:
                    godot_cmd.extend(["--position", f"{int(rx)},{int(ry)}"])
            godot_cmd.extend(["--", *self.godot_user_args])
            log("客户端", f"启动客户端窗口: {' '.join(godot_cmd)}", C_YELLOW)
            proc = subprocess.Popen(
                godot_cmd,
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                text=True,
                bufsize=1,
            )
            self.client_proc = proc
            self.client_pid = proc.pid
            self.client_ready_for_capture = True
            threading.Thread(target=stream_pipe, args=(proc.stdout, "客户端", C_YELLOW), daemon=True).start()

    # ---- Interactive terminal commands ----

    def handle_command(self, line: str):
        cmd = line.strip().lower()
        if cmd == "":
            if self.run_client:
                log("热重载", "收到回车指令，重新编译并重启客户端窗口...", C_CYAN)
                if self.build_client(need_import=False):
                    self.start_client()
                else:
                    log("热重载", "客户端编译失败，保留当前窗口。", C_RED)
            elif self.run_server:
                log("热重载", "收到回车指令，重新编译并重启服务端...", C_CYAN)
                if self.build_server():
                    self.start_server()
        elif cmd in ("s", "server"):
            if self.run_server:
                log("热重载", "手动重编译并重启服务端（客户端将自动重连）...", C_CYAN)
                if self.build_server():
                    self.start_server()
        elif cmd in ("a", "all", "r", "restart"):
            log("热重载", "手动重编译并重启全部进程...", C_CYAN)
            ok = True
            if self.run_server:
                ok = self.build_server()
            if ok and self.run_client:
                ok = self.build_client(need_import=False)
            if ok:
                if self.run_server:
                    self.start_server()
                if self.run_client:
                    self.start_client()
        elif cmd in ("l", "lock"):
            if not IS_HYPRLAND:
                log("窗口", "当前非 Hyprland 环境，无法自动采集窗口坐标。", C_YELLOW)
                return
            captured = capture_live_window_state(self.client_pid, self.window_state) if self.client_pid else None
            with self.state_lock:
                if captured:
                    self.window_state = captured
                self.window_state["locked"] = True
                save_window_state(self.window_state)
                log("窗口", f"已锁定窗口位置：{format_window_state(self.window_state)}", C_MAGENTA)
        elif cmd in ("u", "unlock"):
            with self.state_lock:
                self.window_state["locked"] = False
                save_window_state(self.window_state)
                log("窗口", "已解除锁定（后续拖拽窗口将自动更新记住的位置）", C_MAGENTA)
        elif cmd == "reset":
            with self.state_lock:
                self.window_state = {}
                if os.path.isfile(WINDOW_STATE_PATH):
                    os.remove(WINDOW_STATE_PATH)
                log("窗口", "已清除已保存的窗口位置记录", C_MAGENTA)
        elif cmd in ("w", "where", "status"):
            if self.client_pid and pid_alive(self.client_pid):
                live = capture_live_window_state(self.client_pid, self.window_state)
                if live:
                    log("窗口", f"当前实时位置：{format_window_state(live)}", C_MAGENTA)
            with self.state_lock:
                log("窗口", f"已保存目标位置：{format_window_state(self.window_state)}", C_MAGENTA)
        elif cmd in ("h", "help", "?"):
            self.print_banner()
        else:
            log("提示", f"未知指令 '{cmd}'。可用指令: Enter(重启客户端) | s(重启服务端) | a(全重启) | lock(锁定窗口) | unlock(解锁) | reset(清除位置) | status(查看窗口)", C_CYAN)

    def print_banner(self):
        mode = "服务端 + 客户端" if (self.run_server and self.run_client) else ("仅客户端" if self.run_client else "仅服务端")
        wm = "Hyprland（原生无焦固定）" if IS_HYPRLAND else "通用窗口模式"
        print("===============================================================", flush=True)
        print(f"  《尘仙纪》一键开发热更新启动器  [{mode}]", flush=True)
        print(f"  窗口管理: {wm}", flush=True)
        if self.window_state:
            print(f"  窗口固定: {format_window_state(self.window_state)}", flush=True)
        print("  自动更新: 改 Core/Server/Client 代码、着色器、场景、模型、贴图、配置自动重载", flush=True)
        print("  快捷指令: Enter=重启客户端 | s=重启服务端 | a=全部重启", flush=True)
        print("            lock=锁定当前窗口位置 | unlock=解锁 | reset=重置位置 | Ctrl+C=退出", flush=True)
        print("===============================================================", flush=True)

    def shutdown(self):
        if self.shutting_down:
            return
        self.shutting_down = True
        log("退出", "正在安全关闭客户端与服务端...", C_CYAN)
        self.stop_client()
        self.stop_server()
        shutil.rmtree(self.tmp_dir, ignore_errors=True)

    def run(self):
        self.print_banner()

        core_snap = scan_dir(CORE_DIR, SERVER_WATCH_EXTS)
        server_snap = scan_dir(SERVER_DIR, SERVER_WATCH_EXTS) if self.run_server else {}
        client_snap = scan_dir(CLIENT_DIR, CLIENT_WATCH_EXTS) if self.run_client else {}

        # Initial build (sequential so Core never races)
        server_ok = True
        if self.run_server:
            server_ok = self.build_server()
            if server_ok:
                self.start_server()
            else:
                log("构建", "服务端首次编译失败，修复保存后自动重试。", C_RED)

        if self.run_client:
            need_import = not os.path.isdir(os.path.join(CLIENT_DIR, ".godot", "imported"))
            if self.build_client(need_import=need_import):
                self.start_client()
            else:
                log("构建", "客户端首次编译失败，修复保存后自动重试。", C_RED)

        last_geom_poll = time.time()

        while not self.shutting_down:
            # Non-blocking terminal command input
            if sys.stdin.isatty():
                rlist, _, _ = select.select([sys.stdin], [], [], 0.35)
                if rlist:
                    line = sys.stdin.readline()
                    if line == "":
                        break
                    self.handle_command(line)
            else:
                time.sleep(0.35)

            now = time.time()

            # Periodically remember client window position if user moved/resized it
            if self.run_client and now - last_geom_poll >= 1.5:
                last_geom_poll = now
                if self.client_pid:
                    if pid_alive(self.client_pid):
                        self.snapshot_client_geometry(force=False, quiet=False)
                    elif not self.client_exited_notified:
                        self.client_exited_notified = True
                        log("客户端", "窗口已关闭（修改代码或按 Enter 可按原固定位置重新拉起）", C_YELLOW)

            # Scan for code / config / asset changes
            new_core = scan_dir(CORE_DIR, SERVER_WATCH_EXTS)
            new_server = scan_dir(SERVER_DIR, SERVER_WATCH_EXTS) if self.run_server else {}
            new_client = scan_dir(CLIENT_DIR, CLIENT_WATCH_EXTS) if self.run_client else {}

            core_ch, core_del = diff_snaps(core_snap, new_core)
            srv_ch, srv_del = diff_snaps(server_snap, new_server)
            cli_ch, cli_del = diff_snaps(client_snap, new_client)

            if core_ch or core_del or srv_ch or srv_del or cli_ch or cli_del:
                # Short debounce for multi-file saves
                time.sleep(0.45)
                new_core = scan_dir(CORE_DIR, SERVER_WATCH_EXTS)
                new_server = scan_dir(SERVER_DIR, SERVER_WATCH_EXTS) if self.run_server else {}
                new_client = scan_dir(CLIENT_DIR, CLIENT_WATCH_EXTS) if self.run_client else {}

                core_ch, core_del = diff_snaps(core_snap, new_core)
                srv_ch, srv_del = diff_snaps(server_snap, new_server)
                cli_ch, cli_del = diff_snaps(client_snap, new_client)

                core_snap, server_snap, client_snap = new_core, new_server, new_client

                core_dirty = bool(core_ch or core_del)
                server_dirty = self.run_server and (core_dirty or bool(srv_ch or srv_del))
                client_dirty = self.run_client and (core_dirty or bool(cli_ch or cli_del))

                all_changed = core_ch + core_del + srv_ch + srv_del + cli_ch + cli_del
                rel = [os.path.relpath(p, ROOT) for p in all_changed[:4]]
                more = f" 等 {len(all_changed)} 个文件" if len(all_changed) > 4 else ""
                log("热重载", f"检测到改动: {', '.join(rel)}{more}", C_CYAN)

                # 1. Server update (if needed)
                if server_dirty:
                    if self.build_server():
                        self.start_server()
                        if not client_dirty:
                            log("热重载", "仅服务端更新完成，客户端窗口保持原位并自动重连。", C_GREEN)
                    else:
                        log("热重载", "服务端编译报错，保留旧服务端；修复保存后自动重跑。", C_RED)
                        if core_dirty:
                            # Don't waste time rebuilding client if Core doesn't compile
                            continue

                # 2. Client update (if needed)
                if client_dirty:
                    changed_client_files = core_ch + core_del + cli_ch + cli_del
                    need_import = any(os.path.splitext(p)[1].lower() in CLIENT_IMPORT_EXTS for p in cli_ch)
                    need_dotnet = core_dirty or any(os.path.splitext(p)[1].lower() in CLIENT_BUILD_EXTS for p in changed_client_files)

                    if need_dotnet:
                        ok = self.build_client(need_import=need_import)
                    else:
                        if need_import:
                            self.import_client_assets()
                        log("热重载", "配置/资源/着色器更新（无需重编译 C#），直接快速重载客户端...", C_CYAN)
                        ok = True

                    if ok:
                        self.start_client()
                    else:
                        log("热重载", "客户端编译报错，保留当前窗口；修复保存后自动重跑。", C_RED)


def main():
    args, godot_user_args = parse_args(sys.argv[1:])
    runner = DevRunner(args, godot_user_args)

    def handle_signal(_sig, _frame):
        runner.shutdown()
        sys.exit(0)

    signal.signal(signal.SIGINT, handle_signal)
    signal.signal(signal.SIGTERM, handle_signal)

    try:
        runner.run()
    finally:
        runner.shutdown()


if __name__ == "__main__":
    main()
PY
