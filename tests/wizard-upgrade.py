"""Drive only the pinned English NSIS test installer in a disposable Windows job."""
import ctypes as c
from ctypes import wintypes as w
import hashlib
import os
from pathlib import Path
import subprocess
import time

if (os.getenv("GITHUB_ACTIONS"), os.getenv("RUNNER_OS")) != ("true", "Windows"):
    raise SystemExit("Windows CI only")
path = Path(os.environ["RUNNER_TEMP"]) / "PakerReleaseSmoke" / "preview13.exe"
if hashlib.sha256(path.read_bytes()).hexdigest() != "daa990966054707f4ad61e22efa166c2fefae332d0980b07d482c287ddec3bc5":
    raise SystemExit("Unexpected preview executable")

ui = c.WinDLL("user32", use_last_error=True)
visit = c.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
def bind(name, result, *args):
    func = getattr(ui, name)
    func.argtypes = args
    func.restype = result
    return func

enum = bind("EnumWindows", w.BOOL, visit, w.LPARAM)
children = bind("EnumChildWindows", w.BOOL, w.HWND, visit, w.LPARAM)
owner = bind("GetWindowThreadProcessId", w.DWORD, w.HWND, c.POINTER(w.DWORD))
visible = bind("IsWindowVisible", w.BOOL, w.HWND)
enabled = bind("IsWindowEnabled", w.BOOL, w.HWND)
control_id = bind("GetDlgCtrlID", c.c_int, w.HWND)
klass = bind("GetClassNameW", c.c_int, w.HWND, w.LPWSTR, c.c_int)
send = bind("SendMessageTimeoutW", c.c_ssize_t, w.HWND, w.UINT, w.WPARAM,
            w.LPARAM, w.UINT, w.UINT, c.POINTER(c.c_size_t))
post = bind("PostMessageW", w.BOOL, w.HWND, w.UINT, w.WPARAM, w.LPARAM)
proc = subprocess.Popen([str(path)])
def belongs(hwnd):
    pid = w.DWORD()
    owner(hwnd, c.byref(pid))
    return pid.value == proc.pid and visible(hwnd)

def windows(parent=None):
    found = []
    @visit
    def add(hwnd, _):
        if belongs(hwnd):
            found.append(hwnd)
        return True
    if parent is None:
        enum(add, 0)
    else:
        children(parent, add, 0)
    return found

def message(hwnd, code, word=0, param=0):
    result = c.c_size_t()
    if not belongs(hwnd) or not send(hwnd, code, word, param, 2, 1500, c.byref(result)):
        return None
    return result.value

def describe(hwnd):
    cls = c.create_unicode_buffer(128)
    klass(hwnd, cls, len(cls))
    text = c.create_unicode_buffer(512)
    message(hwnd, 13, len(text), c.addressof(text))  # WM_GETTEXT
    return (hwnd, cls.value.lower(), text.value.replace("&","").strip(), control_id(hwnd))

def click(hwnd):
    if not belongs(hwnd) or not enabled(hwnd) or not post(hwnd, 0xF5, 0, 0):
        raise RuntimeError("Installer button unavailable")

def page(step, wanted, marker):
    until = time.monotonic() + 95
    seen = []
    while time.monotonic() < until:
        if proc.poll() is not None:
            raise RuntimeError(f"Exited before {step}, code {proc.returncode}")
        for parent in windows():
            rows = [describe(win) for win in windows(parent)]
            if not rows:
                continue
            seen = [(k,t[:60],i) for _,k,t,i in rows if k in ("button","static","combobox","edit")]
            btn = [win for win,k,t,i in rows if k=="button" and i==1 and t==wanted and enabled(win)]
            if len(btn) == 1 and marker(rows):
                print("PASS: NSIS", step, flush=True)
                return btn[0], rows
        time.sleep(0.20)
    raise RuntimeError(f"Timeout waiting for {step}: {seen}")

try:
    btn, _ = page("welcome", "Next >", lambda r: any("Paker App Manager" in t for _,k,t,i in r if k=="static"))
    click(btn)
    btn, _ = page("language", "Next >", lambda r: any(k=="combobox" for _,k,t,i in r))
    click(btn)
    btn, _ = page("project license", "I Agree", lambda r: any("richedit" in k for _,k,t,i in r))
    click(btn)
    folder = str(Path(os.environ["LOCALAPPDATA"]) / "Programs" / "Paker Menedzer")
    btn, _ = page("existing directory", "Install", lambda r: any(t.lower()==folder.lower() for _,k,t,i in r if k=="edit"))
    click(btn)
    label = "Run Paker App Manager"
    btn, rows = page("finish", "Finish", lambda r: any(t==label for _,k,t,i in r))
    check, = [win for win,k,t,i in rows if k=="button" and t==label]
    if message(check, 0xF0) == 1:  # BM_GETCHECK
        click(check)
        time.sleep(0.4)
    if message(check, 0xF0) != 0:
        raise RuntimeError("Cannot clear launch checkbox")
    click(btn)
    if proc.wait(timeout=30) != 0:
        raise RuntimeError("Interactive upgrade failed")
finally:
    if proc.poll() is None:
        proc.terminate()
