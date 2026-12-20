"""Fail closed unless aapt reports precisely the expected manifest permissions."""
import re
import sys
from pathlib import Path

ALLOWED = {"android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE"}

def check_output(output):
    permissions = set()
    for line in output.splitlines():
        line = line.strip()
        if not line or line.startswith("package:"):
            continue
        match = re.fullmatch(r"uses-permission(?:-sdk-\d+)?: name='([^']+)'(?:\s.*)?", line)
        if not match:
            raise ValueError(f"Unexpected aapt permissions output: {line}")
        permissions.add(match.group(1))
    if permissions != ALLOWED:
        raise ValueError(f"Unexpected APK permissions: {sorted(permissions)}")

if __name__ == "__main__":
    good = "package: io.github.jkusa87art.pakermenedzer\n" + "\n".join(f"uses-permission: name='{p}'" for p in sorted(ALLOWED))
    check_output(good)
    for bad in (good + "\nuses-permission: name='android.permission.CAMERA'", good + "\nuses-permission-sdk-23: name='android.permission.REQUEST_INSTALL_PACKAGES'", good + "\npermission: name='unknown.permission'", "", "uses-permission: name='android.permission.INTERNET'"):
        try:
            check_output(bad)
        except ValueError:
            continue
        raise AssertionError("Invalid manifest fixture was accepted")
    if len(sys.argv) > 1:
        check_output(Path(sys.argv[1]).read_text())
    print("APK permission allowlist and 6 synthetic cases passed.")
