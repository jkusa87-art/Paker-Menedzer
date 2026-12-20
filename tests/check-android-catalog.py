"""Regression gate for the Android read-only catalogue design."""
import re
from pathlib import Path
from xml.etree import ElementTree as ET

base = Path(__file__).resolve().parents[1] / "PakerMenedzerAndroid"
ns = "{http://schemas.android.com/apk/res/android}"
root = ET.parse(base / "AndroidManifest.xml").getroot()
permissions = {p.get(ns + "name") for p in root.findall("uses-permission")}
assert permissions == {"android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE"}, permissions
assert root.find("application/provider") is None
assert root.find("application").get(ns + "usesCleartextTraffic") == "false"
for p in base.glob("*.cs"):
    if p.name == "Teksty.cs":
        continue
    body = p.read_text()
    assert not re.search(r"\b(PackageInstaller|SetRequireUserAction|CanRequestPackageInstalls|ActionManageUnknownAppSources|ActionInstallPackage|ActionDelete|ActionUninstallPackage|FileProvider|DownloadAndInstallAsync|DownloadManager|InstallResultReceiver|InstallFromAsync|SelfUpdate|UpdateAllAsync)\b", body), p
    assert "application/vnd.android.package-archive" not in body, p
    assert "ReleaseIntegrity.DownloadAsync" not in body, p
p = ET.parse(base / "PakerMenedzerAndroid.csproj").getroot()
assert p.find(".//ApplicationId").text == "io.github.jkusa87art.pakermenedzer"
major, minor, patch = map(int, p.find(".//ApplicationDisplayVersion").text.split("."))
assert int(p.find(".//ApplicationVersion").text) == major * 10000 + minor * 100 + patch >= 10216
assert "SafeLinks.IsPublisherPage" in (base / "MainActivity.cs").read_text()
print("Android catalogue: source permissions, installer API absence, link restrictions and update identity passed.")
