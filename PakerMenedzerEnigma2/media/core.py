# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Siec, pliki i ustawienia Radia, IPTV i Wideo na dekodery Enigma2. Python 2.7 i 3, bez ekranu."""
from __future__ import absolute_import, unicode_literals
import glob
import json
import os
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import zlib
try:
    import ssl
except ImportError:
    ssl = None
try:
    import ipaddress
except ImportError:
    ipaddress = None
try:
    from urllib.parse import urlsplit, urlencode, quote, unquote, parse_qs
    from urllib.error import HTTPError
    from urllib.request import Request, build_opener, HTTPSHandler, HTTPRedirectHandler
except ImportError:
    from urlparse import urlsplit, parse_qs
    from urllib import urlencode, quote, unquote
    from urllib2 import HTTPError, Request, build_opener, HTTPSHandler, HTTPRedirectHandler

PY2 = sys.version_info[0] == 2
if PY2:
    text_type = unicode
    strings = (basestring,)
else:
    text_type = str
    strings = (str,)


def memory():
    """Pamiec RAM dekodera w MB."""
    try:
        with open("/proc/meminfo") as f:
            return int(f.readline().split()[1]) // 1024
    except (IOError, OSError, ValueError, IndexError):
        return 256


# Stare dekodery maja 64-256 MB pamieci, wiec dlugosc list zalezy od pamieci, a nie od wersji Pythona.
RAM = memory()
MAX_BYTES = 2 * 1024 * 1024 if RAM < 300 else 16 * 1024 * 1024   # male odpowiedzi czytane w calosci
MAX_STREAM = 1024 * 1024 * 1024                                  # listy czytane po kawalku
MAX_ITEMS = 6000 if RAM < 200 else 15000 if RAM < 450 else 50000
CERTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "certs.pem")
AGENT = "PakerSoft-Enigma2/0.3 (pakersoft.com)"
MEDIA = (".mp4", ".mkv", ".avi", ".ts", ".m2ts", ".mts", ".mov", ".webm", ".mpg", ".mpeg", ".vob",
         ".m4v", ".wmv", ".flv", ".3gp", ".divx",
         ".mp3", ".aac", ".flac", ".ogg", ".wav", ".m4a", ".wma", ".opus")
# Na koncu http: spis stacji jest publiczny, a najstarsze obrazy nie maja dzialajacego HTTPS.
RADIO_SERVERS = ("https://all.api.radio-browser.info", "https://de1.api.radio-browser.info",
                 "https://de2.api.radio-browser.info", "http://all.api.radio-browser.info")
IPTV_DIR = "/etc/enigma2/pakeriptv"
LEGACY_IPTV_PLAYLISTS = ("/etc/enigma2/Iptv by Paker/playlists.txt", "/etc/Iptv by Paker/playlists.txt")
IPTV_PLAYLISTS = os.path.join(IPTV_DIR, "playlists.txt")
MAX_SOURCES = 50


def text(value):
    if isinstance(value, text_type):
        return value
    if isinstance(value, bytes):
        return value.decode("utf-8", "replace")
    return "" if value is None else text_type(value)


def native(value):
    """SWIG on Python 2 expects UTF-8 str; on Python 3 it expects Unicode."""
    value = text(value)
    return value.encode("utf-8") if PY2 else value


def folded(value):
    value = text(value)
    return value.casefold() if hasattr(value, "casefold") else value.lower()


def clean(value, limit=180):
    return " ".join(text(value).split())[:limit]


def public_host(host):
    host = text(host).rstrip(".").lower()
    if host == "localhost" or host.endswith(".localhost") or "." not in host and ":" not in host:
        return False
    if ":" in host:
        # Legacy stdlib lacks ipaddress; fail closed for raw IPv6 literals there.
        if ipaddress is None:
            return False
        try:
            return ipaddress.ip_address(native(host)).is_global
        except (ValueError, TypeError):
            return False
    try:
        # inet_aton also identifies octal, hex and shortened IPv4 forms.
        raw = socket.inet_aton(native(host))
        parts = [ord(c) if not isinstance(c, int) else c for c in raw]
        if host != ".".join(str(p) for p in parts):
            return False
        a, b, c, d = parts
        if a in (0, 10, 127) or a >= 224 or (a == 100 and 64 <= b <= 127):
            return False
        if a == 169 and b == 254 or a == 172 and 16 <= b <= 31 or a == 192 and b in (0, 168):
            return False
        if a == 198 and b in (18, 19) or a == 198 and b == 51 and c == 100 or a == 203 and b == 0 and c == 113:
            return False
        return True
    except (socket.error, ValueError, UnicodeError):
        return any(ch.isalpha() for ch in host) and bool(re.match(r"^[a-z0-9.-]+$", host))


def valid_url(url, public=False):
    if not isinstance(url, strings) or not url or len(url) > 8192 or re.search(r"[\s\x00-\x1f\x7f\\]", url):
        return False
    try:
        p = urlsplit(url)
        if p.scheme.lower() not in ("http", "https") or not p.hostname or p.username or p.password or p.fragment:
            return False
        port = p.port
        if port is not None and not 1 <= port <= 65535:
            return False
        if port is None and re.search(r":\d+$", p.netloc):  # Python 2 oddaje None przy zbyt duzym numerze
            return False
        return not public or public_host(p.hostname)
    except (ValueError, UnicodeError, TypeError):
        return False


STREAM = re.compile(r"^(https?|rtmps?|rtmpe|rtsp|rtp|udp|mms|mmsh)://[^\s/]", re.I)


def valid_stream(url):
    """Adres do odtworzenia: takze rtmp, rtsp, udp i login w adresie, jak u czesci dostawcow."""
    return isinstance(url, strings) and len(url) <= 8192 and bool(STREAM.match(url)) and not re.search(r"[\s\x00-\x1f\x7f]", url)


def item(name, url, group=""):
    return {"name": clean(name) or "Media", "url": text(url), "group": clean(group)}


class Redirect(HTTPRedirectHandler):
    """Przekierowania takze 308 i z https na http (tak robi czesc dostawcow list). Klucze dostepu nie ida na obcy serwer."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        newurl = quote(native(newurl), safe=native("%/:=&?~#+!$,;'@()*[]"))
        if not valid_url(text(newurl).split("#")[0]):
            raise ValueError("Invalid redirect")
        same = urlsplit(req.get_full_url()).netloc == urlsplit(newurl).netloc
        keep = dict((k, v) for k, v in req.headers.items() if k.lower() not in ("content-length", "content-type", "host")
                    and (same or k.lower() not in ("authorization", "cookie")))
        return Request(newurl, headers=keep, unverifiable=True)

    def http_error_308(self, req, fp, code, msg, headers):
        return self.http_error_302(req, fp, 302, msg, headers)


class HttpStatus(IOError):
    """Sam numer bledu, bez adresu, bo w adresie bywa login i haslo."""

    def __init__(self, code):
        IOError.__init__(self, "HTTP %d" % code)
        self.code = code


def curl_config(url, headers, timeout):
    def esc(value):
        return re.sub(r"[\r\n]", "", text(value)).replace("\\", "\\\\").replace('"', '\\"')
    conf = ["silent", "fail", "location", 'proto = "=http,https"', 'proto-redir = "=http,https"',
            "connect-timeout = %d" % timeout, "speed-time = %d" % timeout, "speed-limit = 1"]
    if os.path.exists(CERTS):
        conf.append('cacert = "%s"' % esc(CERTS))
    conf += ['header = "%s: %s"' % (esc(k), esc(v)) for k, v in sorted(headers.items())]
    return "\n".join(conf + ['url = "%s"' % esc(url)]) + "\n"


class CurlResponse(object):
    """Python bez sprawdzania certyfikatow (przed 2.7.9): HTTPS przez program curl.
    Adres idzie przez wejscie, zeby login nie byl widoczny w spisie procesow."""

    def __init__(self, url, headers, timeout):
        self.p = subprocess.Popen(["curl", "-K", "-"], stdin=subprocess.PIPE, stdout=subprocess.PIPE, close_fds=True)
        self.p.stdin.write(curl_config(url, headers, timeout).encode("utf-8"))
        self.p.stdin.close()
        self.headers = {}

    def read(self, n=-1):
        data = self.p.stdout.read(n)
        if not data and self.p.wait():
            raise IOError("curl %d" % self.p.returncode)
        return data

    def close(self):
        if self.p.poll() is None:
            self.p.kill()
        self.p.stdout.close()
        self.p.wait()


def tls_context():
    if ssl is None or not hasattr(ssl, "create_default_context"):
        return None
    context = ssl.create_default_context()
    if os.path.exists(CERTS):  # stare obrazy maja nieaktualny albo pusty spis urzedow certyfikacji
        try:
            context.load_verify_locations(cafile=native(CERTS))
        except (IOError, OSError, ValueError):
            pass
    return context


def open_url(url, headers=None, timeout=20, tries=3):
    if not valid_url(url):
        raise ValueError("Invalid address")
    head = {"User-Agent": AGENT, "Accept": "*/*"}
    head.update(headers or {})
    head = dict((native(k), native(v)) for k, v in head.items())
    context = tls_context()
    if urlsplit(url).scheme.lower() == "https" and context is None:
        try:
            return CurlResponse(url, head, timeout)
        except OSError:
            raise ValueError("Verified TLS unavailable")
    handlers = [Redirect()]
    if context is not None:
        handlers.append(HTTPSHandler(context=context))
    while True:
        tries -= 1
        try:
            return build_opener(*handlers).open(Request(native(url), headers=head), timeout=timeout)
        except HTTPError as e:
            code = e.code
            e.close()
            if code not in (429, 502, 503) or tries < 1:  # zajety serwer: probujemy jeszcze raz
                raise HttpStatus(code)
        time.sleep(2)


def chunks(response, limit=MAX_STREAM):
    """Kawalki odpowiedzi, rozpakowane z gzip, gdy trzeba."""
    size, unzip, first = 0, None, True
    while True:
        data = response.read(65536)
        if not data:
            break
        if first:
            first = False
            if data[:2] == b"\x1f\x8b":
                unzip = zlib.decompressobj(47)
        if unzip:
            data = unzip.decompress(data)
        size += len(data)
        if size > limit:
            raise ValueError("Size limit")
        if data:
            yield data


def read_url(url, limit=None, headers=None, timeout=20):
    response = open_url(url, headers, timeout)
    try:
        content = b"".join(chunks(response, limit or MAX_BYTES))
    finally:
        response.close()
    return content.decode("utf-8-sig", "replace")


def lines(parts):
    """Wiersze tekstu z kawalkow bajtow; bardzo dlugi wiersz jest bledem, a nie powodem do zajecia calej pamieci."""
    rest, first = b"", True
    for part in parts:
        rest += part
        if first and len(rest) >= 3:
            first = False
            if rest[:3] == b"\xef\xbb\xbf":
                rest = rest[3:]
        rows = rest.split(b"\n")
        rest = rows.pop()
        if len(rest) > 1024 * 1024:
            raise ValueError("Size limit")
        for row in rows:
            yield row.decode("utf-8", "replace").strip()
    if rest:
        yield rest.decode("utf-8", "replace").strip()


def error_text(error):
    """Krotki powod bledu do pokazania; nigdy nie zawiera adresu ani hasla."""
    if isinstance(error, HttpStatus):
        return "HTTP %d" % error.code
    reason = getattr(error, "reason", None) or error
    if "CERTIFICATE" in repr(reason).upper() or "Verified TLS" in repr(reason):
        return "TLS"
    if isinstance(reason, socket.timeout) or "timed out" in repr(reason):
        return "timeout"
    if isinstance(reason, socket.gaierror):
        return "DNS"
    return ""


def open_local_playlist(path):
    path = native(path)  # Python 2 bez ustawionego LANG nie otworzy sciezki unicode z polskimi znakami
    if not os.path.isfile(path) or not text(path).lower().endswith((".m3u", ".m3u8")):
        raise ValueError("Select an M3U file")
    return open(path, "rb")


def ensure_iptv_playlists(path=None):
    """Create the editable config once and copy the previous version's file."""
    path = native(path or IPTV_PLAYLISTS)
    directory = os.path.dirname(path)
    try:
        os.makedirs(directory, 0o700)
    except OSError:
        if not os.path.isdir(directory):
            raise
    try:
        fd = os.open(path, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    except OSError:
        if os.path.isfile(path):
            return
        raise
    try:
        with os.fdopen(fd, "wb") as f:
            legacy = next((native(old) for old in LEGACY_IPTV_PLAYLISTS
                           if os.path.isfile(native(old))), None) if path == native(IPTV_PLAYLISTS) else None
            if legacy:
                with open(legacy, "rb") as source:
                    shutil.copyfileobj(source, f, 65536)
            else:
                f.write(b"# IPTV by Paker: one M3U URL per line, or paste a complete M3U playlist.\n")
    except (OSError, IOError):
        # The old file remains intact; allow another migration attempt.
        os.unlink(path)
        raise


def read_iptv_playlists(path=None):
    path = native(path or IPTV_PLAYLISTS)
    with open(path, "rb") as f:
        data = f.read(MAX_BYTES + 1)
    if len(data) > MAX_BYTES:
        raise ValueError("Size limit")
    return data.decode("utf-8-sig", "replace")


def is_full_m3u(value):
    return any(line.strip().startswith(("#EXTM3U", "#EXTINF:")) for line in value.splitlines())


def configured_playlists(path=None):
    """One local full M3U or a bounded list of M3U URL/file sources."""
    path = path or IPTV_PLAYLISTS
    ensure_iptv_playlists(path)
    value = read_iptv_playlists(path)
    if is_full_m3u(value):
        return [path]
    sources, seen = [], set()
    for line in value.splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        if not valid_url(line):
            if not line.startswith("/") or not line.lower().endswith((".m3u", ".m3u8")) or not os.path.isfile(native(line)):
                continue  # jeden bledny wiersz nie blokuje pozostalych list
        if line not in seen:
            sources.append(line)
            seen.add(line)
            if len(sources) >= MAX_SOURCES:
                break
    return sources


def xtream_url(server, username, password):
    """Build the provider's Xtream M3U endpoint from separate credentials."""
    server = text(server).strip()
    if not server or server.lower() in ("http://", "https://"):
        raise ValueError("Invalid server")
    if "://" not in server:
        server = "https://" + server
    if not valid_url(server):
        raise ValueError("Invalid server")
    server = server.rstrip("/")
    parts = urlsplit(server)
    if parts.query or "?" in server or "#" in server:
        raise ValueError("Enter server address without query")
    username, password = text(username), text(password)
    if not username.strip() or not password.strip() or len(username) > 1024 or len(password) > 1024:
        raise ValueError("Invalid credentials")
    if re.search(r"[\x00-\x1f\x7f]", username + password):
        raise ValueError("Invalid credentials")
    if server.endswith("/get.php") or server.endswith("/player_api.php"):
        server = server.rsplit("/", 1)[0]
    query = urlencode([(native("username"), native(username)), (native("password"), native(password)),
                       (native("type"), native("m3u_plus")), (native("output"), native("ts"))])
    url = server + "/get.php?" + text(query)
    if not valid_url(url):
        raise ValueError("Invalid address")
    return url


def xtream_path():
    return os.path.join(os.path.dirname(IPTV_PLAYLISTS), "xtream.json")


def xtream_sources(path=None):
    path = native(path or xtream_path())
    if not os.path.exists(path):
        return []
    with open(path, "rb") as f:
        raw = f.read(MAX_BYTES + 1)
    if len(raw) > MAX_BYTES:
        raise ValueError("Size limit")
    sources = json.loads(raw.decode("utf-8"))
    if not isinstance(sources, list) or len(sources) > MAX_SOURCES or not all(valid_url(s) for s in sources):
        raise ValueError("Invalid Xtream configuration")
    return sources


def add_xtream_source(url, path=None):
    """Only called after a successful import; keep independent of playlists.txt."""
    if not valid_url(url):
        raise ValueError("Invalid address")
    path = native(path or xtream_path())
    ensure_iptv_playlists()
    sources = xtream_sources(path)
    if url in sources:
        return
    if len(sources) >= MAX_SOURCES:
        raise ValueError("Too many sources")
    save_state(path, sources + [url])  # atomic mode 0600; no provider credentials in logs


def remove_xtream_source(url, path=None):
    path = native(path or xtream_path())
    sources = xtream_sources(path)
    if url in sources:
        save_state(path, [s for s in sources if s != url])


def walk_media(folder, query, limit=500, stop=lambda: False):
    """Szukanie plikow po nazwie, takze w podfolderach (z rozsadnym ograniczeniem)."""
    want, out, seen = folded(query), [], 0
    base = os.path.realpath(native(folder))
    for path, dirs, names in os.walk(base):
        dirs[:] = sorted(d for d in dirs if not d.startswith(native(".")) and text(d) not in ("lost+found", "picon", "timeshift"))
        if path[len(base):].count(native(os.sep)) >= 8:
            del dirs[:]
        for name in sorted(names):
            seen += 1
            if text(name).lower().endswith(MEDIA) and not name.startswith(native(".")) and want in folded(name):
                out.append(item(name, os.path.join(path, name), os.path.basename(path)))
        if len(out) >= limit or seen > 50000 or stop():
            break
    return out[:limit]


def media_entries(folder):
    roots = [native(root) for root in ("/media", "/mnt", "/hdd")]
    real = os.path.realpath(native(folder))
    allowed_roots = [os.path.realpath(root) for root in roots if os.path.isdir(root)]
    def allowed(path):
        return any(path == root or path.startswith(root + native(os.sep)) for root in allowed_roots)
    if not allowed(real) or not os.path.isdir(real):
        raise ValueError("Select a media directory")
    result = []
    # os.scandir is unavailable on Python 2; use the portable directory API.
    for name in os.listdir(real):
        if name.startswith(native(".")):
            continue
        target = os.path.realpath(os.path.join(real, name))
        if not allowed(target):
            continue
        if os.path.isdir(target):
            result.append({"name": text(name), "url": text(target), "group": "", "directory": True})
        elif os.path.isfile(target) and text(name).lower().endswith(MEDIA):
            row = item(name, target)
            try:
                st = os.stat(target)
                row["size"], row["time"] = st.st_size, int(st.st_mtime)
            except OSError:
                pass
            result.append(row)
        if len(result) >= MAX_ITEMS:
            break
    return sorted(result, key=lambda x: (not x.get("directory"), folded(x["name"])))


def playlists():
    """Pliki .m3u z pendrive'a, dysku i typowych folderow dekodera (bez przeszukiwania calego dysku)."""
    found = []
    for folder in ("/media/*", "/media/*/*", "/hdd", "/tmp", "/etc/enigma2", IPTV_DIR):
        for path in sorted(glob.glob(native(folder + "/*"))):
            if text(path).lower().endswith((".m3u", ".m3u8")) and os.path.isfile(path) and os.path.realpath(path) not in [os.path.realpath(f) for f in found]:
                found.append(path)
    return [text(p) for p in found[:50]]


def service_type(url):
    """Nagrania .ts odtwarza sam dekoder (1), reszte i strumienie - GStreamer (4097)."""
    return 1 if url.startswith("/") and url.lower().endswith(".ts") else 4097


EXTRA = ("id", "logo", "tvg", "ua", "ref", "cu", "cud", "cus", "sid", "src", "no", "folder", "live", "vod")


def valid_record(record):
    if not isinstance(record, dict):
        return False
    url = record.get("url")
    return isinstance(url, strings) and (valid_stream(url) or url.startswith(("stalker:", "series:")) or
           (url.startswith(("/media/", "/mnt/", "/hdd/")) and url.lower().endswith(MEDIA)))


def record(r):
    out = item(r.get("name"), r.get("url"), r.get("group"))
    for key in EXTRA:
        value = r.get(key)
        if value and (isinstance(value, strings) and len(value) < 4096 or isinstance(value, int)):
            out[key] = value
    return out


def load_state(path):
    """Ulubione, ostatnie i ustawienia. Uszkodzony plik nie blokuje programu."""
    try:
        with open(path, "rb") as f:
            state = json.loads(f.read(8 * 1024 * 1024).decode("utf-8"))
        if isinstance(state, dict):
            out = dict((k, [record(r) for r in state.get(k) or [] if valid_record(r)][:MAX_ITEMS]) for k in ("favorites", "catalog", "recent"))
            out["songs"] = [[text(x) for x in s[:3]] for s in state.get("songs") or [] if isinstance(s, list) and len(s) >= 3][:500]
            for k in ("settings", "resume"):
                out[k] = state.get(k) if isinstance(state.get(k), dict) else {}
            return out
    except (OSError, IOError, ValueError, TypeError, AttributeError):
        pass
    return {}


def save_state(path, state):
    payload = json.dumps(state, ensure_ascii=False, separators=(native(","), native(":")))
    payload = payload if isinstance(payload, bytes) else payload.encode("utf-8")
    fd, tmp = tempfile.mkstemp(prefix=".paker-", dir=os.path.dirname(path))
    try:
        with os.fdopen(fd, "wb") as file:
            file.write(payload)
            file.flush()
            os.fsync(file.fileno())
        # Linux rename is atomic within the same filesystem; available on Py2.
        os.rename(tmp, path)
    finally:
        if os.path.exists(tmp):
            os.unlink(tmp)


def groups(rows):
    """[(grupa, ile pozycji)] w kolejnosci z listy, jak w programie na telefon."""
    count, order = {}, []
    for r in rows:
        g = r.get("group") or ""
        if g not in count:
            order.append(g)
        count[g] = count.get(g, 0) + 1
    return [(g, count[g]) for g in order]


def record_folder():
    """Pierwszy zamontowany dysk albo pendrive; nigdy pamiec wewnetrzna dekodera."""
    for base in ["/media/hdd", "/hdd", "/media/usb"] + [text(p) for p in sorted(glob.glob(native("/media/*")))]:
        real = os.path.realpath(native(base))
        if os.path.isdir(real) and os.path.ismount(real) and os.access(real, os.W_OK):
            movie = os.path.join(real, native("movie"))
            return text(movie if os.path.isdir(movie) else real)
    return ""


def free_mb(folder):
    s = os.statvfs(native(folder))
    return s.f_bavail * s.f_frsize // 1048576
