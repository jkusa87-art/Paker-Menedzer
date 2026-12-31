# -*- coding: utf-8 -*-
# Katalog, wersje, pobieranie i sprawdzanie pakietow. Bez ekranu, zeby dalo sie testowac osobno.
from __future__ import absolute_import
import base64
import hashlib
import json
import os
import re
import sys

try:
    from urllib.request import Request, urlopen as system_open
except ImportError:
    from urllib2 import Request, urlopen as system_open

HERE = os.path.dirname(os.path.abspath(__file__))
BUNDLE = os.path.join(HERE, "packages")
CATALOG_URL = "https://pakersoft.com/enigma2/catalog.json"
ICONS = "/tmp/paker-ikony"
OPKG = "/usr/bin/opkg"
OPKG_STATUS = ("/var/lib/opkg/status", "/usr/lib/opkg/status", "/var/opkg/status")
DPKG_STATUS = ("/var/lib/dpkg/status",)
MAX_CATALOG, MAX_PACKAGE = 3 * 1024 * 1024, 64 * 1024 * 1024


def urlopen(request, timeout):
    """Stare obrazy maja nieaktualny spis urzedow certyfikacji, wiec dokladamy wlasny."""
    try:
        import ssl
        context = ssl.create_default_context()
        context.load_verify_locations(cafile=os.path.join(HERE, "certs.pem"))
    except Exception:   # Python przed 2.7.9; paczki i tak sprawdza suma SHA-256
        return system_open(request, timeout=timeout)
    return system_open(request, timeout=timeout, context=context)


class CatalogError(Exception):
    pass


class NoSpace(Exception):
    pass


class BadPackage(Exception):
    pass


def version_key(v):
    return tuple(int(x) for x in re.findall(r"\d+", str(v).split("-r")[0]))


def check(app):
    """Wpis z katalogu trafia do polecenia instalacji, wiec wpuszczamy tylko scisle okreslony ksztalt."""
    ok = (isinstance(app, dict)
          and re.match(r"^[a-z0-9-]{1,40}\Z", app.get("id") or "")
          and re.match(r"^enigma2-plugin-[a-z0-9-]{1,80}\Z", app.get("package") or "")
          and re.match(r"^[A-Za-z0-9_]{1,60}\Z", app.get("folder") or "")
          and re.match(r"^\d+(\.\d+){1,3}\Z", app.get("version") or "")
          and re.match(r"^[0-9a-f]{64}\Z", app.get("sha256") or "")
          and re.match(r"^(https://[^\s]+|[a-z0-9._-]+\.ipk)\Z", app.get("url") or "")
          and isinstance(app.get("size"), int) and 0 < app["size"] <= MAX_PACKAGE
          and isinstance(app.get("names"), dict) and isinstance(app.get("desc"), dict))
    return bool(ok)


def parse(raw):
    try:
        d = json.loads(raw.decode("utf-8"))
        if d["format"] != 1:
            raise CatalogError("format")
        apps = [a for a in d["apps"] if check(a)]
    except (ValueError, KeyError, TypeError) as e:
        raise CatalogError(str(e))
    if not apps:
        raise CatalogError("empty")
    return apps


def fetch(url, limit, timeout=20):
    r = urlopen(Request(url, headers={"User-Agent": "Paker-Enigma2"}), timeout=timeout)
    try:
        data = r.read(limit + 1)
    finally:
        r.close()
    if len(data) > limit:
        raise CatalogError("size")
    return data


def bundled():
    try:
        with open(os.path.join(BUNDLE, "catalog.json"), "rb") as f:
            return parse(f.read())
    except (IOError, OSError, CatalogError):
        return []


def load_catalog():
    """(lista, czy_z_internetu). Lista wbudowana dziala tez bez internetu; z obu wygrywa nowsza wersja."""
    local, online = bundled(), True
    try:
        remote = parse(fetch(CATALOG_URL, MAX_CATALOG))
    except Exception as e:
        print("[PakerManager] katalog: %s" % e)
        remote, online = [], False
    out = list(remote)
    for a in local:
        same = [i for i, b in enumerate(out) if b["id"] == a["id"]]
        if not same:
            out.append(a)
        elif version_key(a["version"]) > version_key(out[same[0]]["version"]):
            out[same[0]] = a
    out.sort(key=lambda a: a["id"] != "manager")  # menedzer zawsze na gorze
    return out, online


def icon_path(app, size=56):
    path = os.path.join(ICONS, "%s-%s-%d.png" % (app["id"], app["version"], size))
    if not os.path.exists(path):
        try:
            data = base64.b64decode(app["icons"][str(size)])
            if not data.startswith(b"\x89PNG"):
                return os.path.join(HERE, "icon.png")
            if not os.path.isdir(ICONS):
                os.makedirs(ICONS)
            with open(path, "wb") as f:
                f.write(data)
        except Exception:
            return os.path.join(HERE, "icon.png")
    return path


def installed(paths=None):
    """{pakiet: wersja} z bazy opkg (OpenATV, OpenPLi...) albo dpkg (DreamOS)."""
    out = {}
    for path in paths or (OPKG_STATUS + DPKG_STATUS):
        try:
            with open(path, "rb") as f:
                text = f.read().decode("utf-8", "replace")
        except (IOError, OSError):
            continue
        for block in text.split("\n\n"):
            f = dict(re.findall(r"^(Package|Version|Status): *(.*?)\s*$", block, re.M))
            if f.get("Status", "").split()[-1:] == ["installed"] and "Package" in f:
                out[f["Package"]] = f.get("Version", "")
    return out


def state(app, have):
    v = have.get(app["package"])
    if v is None:
        return "new"
    return "update" if version_key(app["version"]) > version_key(v) else "ok"


def free(path):
    s = os.statvfs(path)
    return s.f_bavail * s.f_frsize


def download(app, task=None, folder="/tmp"):
    """Pobiera pakiet i oddaje sciezke dopiero, gdy suma SHA-256 zgadza sie z katalogiem."""
    size, path = app["size"], os.path.join(folder, app["package"] + ".ipk")
    if free(folder) < size + 1024 * 1024 or free(HERE) < size * 2 + 1024 * 1024:
        raise NoSpace()
    digest, done = hashlib.sha256(), 0
    if app["url"].startswith("https://"):
        src = urlopen(Request(app["url"], headers={"User-Agent": "Paker-Enigma2"}), timeout=30)
    else:
        src = open(os.path.join(BUNDLE, app["url"]), "rb")
    try:
        with open(path, "wb") as out:
            while not (task and task.cancelled):
                chunk = src.read(65536)
                if not chunk:
                    break
                done += len(chunk)
                if done > size:
                    break
                digest.update(chunk)
                out.write(chunk)
                if task:
                    task.emit(done * 100 // size)
    finally:
        src.close()
    if done != size or digest.hexdigest() != app["sha256"]:
        os.unlink(path)
        raise BadPackage()
    return path


def commands(package, path=None):
    dpkg = not os.path.exists(OPKG) and os.path.exists("/usr/bin/dpkg")
    if path:
        return "dpkg -i %s" % path if dpkg else "opkg install --force-reinstall %s" % path
    return "dpkg -r %s" % package if dpkg else "opkg remove %s" % package


def about_box(have):
    """Jeden wiersz do zgloszenia bledu: dekoder, oprogramowanie, Python i wersje programow Paker. Bez danych uzytkownika."""
    def first(*paths):
        for path in paths:
            try:
                with open(path) as f:
                    line = f.readline().strip()
                if line:
                    return line[:40]
            except (IOError, OSError, UnicodeError):
                pass
        return ""
    system = {}
    for path in ("/etc/image-version", "/usr/lib/enigma.info", "/etc/os-release"):
        try:
            with open(path) as f:
                for line in f:
                    key, _eq, value = line.strip().partition("=")
                    system.setdefault(key.lower(), value.strip("\"' "))
        except (IOError, OSError, UnicodeError):
            pass
    box = system.get("displaymodel") or first("/proc/stb/info/vumodel", "/proc/stb/info/boxtype", "/etc/hostname", "/proc/stb/info/model")
    image = system.get("displaydistro") or system.get("creator") or system.get("pretty_name") or first("/etc/issue")
    version = system.get("imageversion") or ("" if system.get("pretty_name") == image else system.get("version", ""))
    parts = [box, ("%s %s" % (image[:40], version[:20])).strip(), "Python %d.%d" % sys.version_info[:2]]
    parts += ["%s %s" % (name.rsplit("-", 1)[-1].replace("paker", "") or name, have[name]) for name in sorted(have) if "paker" in name]
    return ", ".join(p for p in parts if p)
