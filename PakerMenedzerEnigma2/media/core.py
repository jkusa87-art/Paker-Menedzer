# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Native Enigma2 media helpers, compatible with Python 2.7 and 3."""
from __future__ import absolute_import, unicode_literals
import glob
import json
import os
import re
import shutil
import socket
import sys
import tempfile
try:
    import ssl
except ImportError:
    ssl = None
try:
    import ipaddress
except ImportError:
    ipaddress = None
try:
    from urllib.parse import urlsplit, urlencode
    from urllib.request import Request, build_opener, HTTPSHandler, HTTPRedirectHandler
except ImportError:
    from urlparse import urlsplit
    from urllib import urlencode
    from urllib2 import Request, build_opener, HTTPSHandler, HTTPRedirectHandler

PY2 = sys.version_info[0] == 2
if PY2:
    text_type = unicode
    strings = (basestring,)
else:
    text_type = str
    strings = (str,)

# Legacy receivers can have 64–128 MB RAM. Bound downloads and lists more tightly.
MAX_BYTES = 2 * 1024 * 1024 if PY2 else 32 * 1024 * 1024
MAX_ITEMS = 3000 if PY2 else 10000
MEDIA = (".mp4", ".mkv", ".avi", ".ts", ".m2ts", ".mov", ".webm", ".mpg", ".mpeg",
         ".m4v", ".wmv", ".flv", ".mp3", ".aac", ".flac", ".ogg", ".wav")
RADIO_SERVERS = ("https://de1.api.radio-browser.info", "https://de2.api.radio-browser.info",
                 "https://all.api.radio-browser.info")
IPTV_DIR = "/etc/enigma2/pakeriptv"
LEGACY_IPTV_PLAYLISTS = ("/etc/enigma2/Iptv by Paker/playlists.txt", "/etc/Iptv by Paker/playlists.txt")
IPTV_PLAYLISTS = os.path.join(IPTV_DIR, "playlists.txt")
MAX_SOURCES = 50



def text(value):
    if isinstance(value, text_type):
        return value
    if isinstance(value, bytes):
        return value.decode("utf-8", "replace")
    return text_type(value or "")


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
        return not public or public_host(p.hostname)
    except (ValueError, UnicodeError, TypeError):
        return False


def item(name, url, group=""):
    return {"name": clean(name) or "Media", "url": text(url), "group": clean(group)}


class VerifiedRedirect(HTTPRedirectHandler):
    def __init__(self, tls):
        self.tls = tls

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not valid_url(newurl):
            raise ValueError("Invalid redirect")
        target = urlsplit(newurl).scheme.lower()
        source = urlsplit(req.get_full_url()).scheme.lower()
        if (source == "https" and target != "https") or (target == "https" and not self.tls):
            raise ValueError("Unsafe TLS redirect")
        return HTTPRedirectHandler.redirect_request(self, req, fp, code, msg, headers, newurl)


def read_url(url, limit=MAX_BYTES):
    if not valid_url(url):
        raise ValueError("Invalid address")
    # Python 2 before 2.7.9 did not verify HTTPS by default. Never silently
    # downgrade to HTTP or switch SSL verification off on a legacy receiver.
    context = None
    if ssl is not None and hasattr(ssl, "create_default_context"):
        context = ssl.create_default_context()
    if urlsplit(url).scheme.lower() == "https" and context is None:
        raise ValueError("Verified TLS unavailable")
    handlers = [VerifiedRedirect(context is not None)]
    if context is not None:
        handlers.append(HTTPSHandler(context=context))
    req = Request(native(url), headers={native("User-Agent"): native("PakerSoft-Enigma2/0.1 (pakersoft.com)"),
                                        native("Accept"): native("*/*")})
    response = build_opener(*handlers).open(req, timeout=8)
    try:
        if not valid_url(text(response.geturl())):
            raise ValueError("Invalid redirect")
        content = response.read(limit + 1)
    finally:
        response.close()
    if len(content) > limit:
        raise ValueError("Size limit")
    return content.decode("utf-8-sig", "replace")


def read_local_playlist(path):
    path = native(path)  # Python 2 bez ustawionego LANG nie otworzy sciezki unicode z polskimi znakami
    if not os.path.isfile(path) or not text(path).lower().endswith((".m3u", ".m3u8")):
        raise ValueError("Select an M3U file")
    with open(path, "rb") as f:
        data = f.read(MAX_BYTES + 1)
    if len(data) > MAX_BYTES:
        raise ValueError("Size limit")
    return data.decode("utf-8-sig", "replace")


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
                raise ValueError("Invalid playlist source")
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


def load_configured_playlist(source):
    if source == IPTV_PLAYLISTS:
        result = parse_m3u(read_iptv_playlists())
        if not result:
            raise ValueError("Empty playlist")
        return result
    return load_playlist(source)


def split_extinf(line):
    quote = None
    for i, char in enumerate(line):
        if quote:
            if char == quote:
                quote = None
        elif char in ("'", '"'):
            quote = char
        elif char == ",":
            return line[:i], line[i + 1:]
    return line, ""


def parse_m3u(value):
    if not isinstance(value, strings) or len(value) > MAX_BYTES:
        raise ValueError("Size limit")
    value = text(value)
    if any(line.startswith("#EXT-X-") for line in value.splitlines()):
        raise ValueError("HLS manifest; enter as a single stream")
    out, seen, name, group = [], set(), "", ""
    for line in value.splitlines():
        line = line.strip()
        if line.startswith("#EXTINF:"):
            attrs, name = split_extinf(line[len("#EXTINF:"):])
            match = re.search(r'group-title\s*=\s*(?:"([^"]*)"|\'([^\']*)\')', attrs, re.I)
            group = (match.group(1) or match.group(2) or "") if match else ""
        elif line.startswith("#EXTGRP:"):
            group = line.split(":", 1)[1]
        elif not line or line.startswith("#"):
            continue
        else:
            if valid_url(line) and line not in seen:
                seen.add(line)
                out.append(item(name or "TV %d" % (len(out) + 1), line, group))
                if len(out) >= MAX_ITEMS:
                    break
            name, group = "", ""
    return out


def load_playlist(source):
    value = read_url(source) if valid_url(source) else read_local_playlist(source)
    result = parse_m3u(value)
    if not result:
        raise ValueError("Empty playlist")
    return result


def radio_catalog(query="", country="PL"):
    params = {"hidebroken": "true", "order": "clickcount", "reverse": "true", "limit": 150 if PY2 else 300}
    if query:
        params["name"] = native(clean(query, 100))
    else:
        params["countrycode"] = country
    querystring = text(urlencode(dict((native(k), v if isinstance(v, int) else native(v)) for k, v in params.items())))
    for server in RADIO_SERVERS:
        try:
            rows = json.loads(read_url(server + "/json/stations/search?" + querystring))
            if not isinstance(rows, list):
                continue
            result, seen = [], set()
            for row in rows:
                if not isinstance(row, dict):
                    continue
                url = row.get("url_resolved") or row.get("url")
                if not valid_url(url, public=True) or url in seen:
                    continue
                seen.add(url)
                result.append(item(row.get("name"), url, row.get("country") or row.get("tags")))
            return result
        except (ValueError, OSError, IOError):
            continue
    raise IOError("Radio catalog unavailable")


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
            result.append(item(name, target))
        if len(result) >= MAX_ITEMS:
            break
    return sorted(result, key=lambda x: (not x.get("directory"), folded(x["name"])))


def playlists():
    """Pliki .m3u z pendrive'a, dysku i typowych folderow dekodera (bez przeszukiwania calego dysku)."""
    found = []
    for folder in ("/media/*", "/media/*/*", "/hdd", "/tmp", "/etc/enigma2"):
        for path in sorted(glob.glob(native(folder + "/*"))):
            if text(path).lower().endswith((".m3u", ".m3u8")) and os.path.isfile(path) and os.path.realpath(path) not in [os.path.realpath(f) for f in found]:
                found.append(path)
    return [text(p) for p in found[:50]]


def service_type(url):
    """Nagrania .ts odtwarza sam dekoder (1), reszte i strumienie - GStreamer (4097)."""
    return 1 if url.startswith("/") and url.lower().endswith((".ts", ".m2ts")) else 4097


def valid_record(record):
    if not isinstance(record, dict):
        return False
    url = record.get("url")
    return isinstance(url, strings) and (valid_url(url) or
           (url.startswith(("/media/", "/mnt/", "/hdd/")) and url.lower().endswith(MEDIA)))


def load_state(path):
    try:
        with open(path, "rb") as f:
            data = f.read(MAX_BYTES + 1)
        if len(data) > MAX_BYTES:
            return {}
        state = json.loads(data.decode("utf-8"))
        if isinstance(state, dict):
            return dict((key, [item(r.get("name"), r.get("url"), r.get("group")) for r in state.get(key, [])
                               if valid_record(r)][:MAX_ITEMS]) for key in ("favorites", "catalog"))
    except (OSError, IOError, ValueError, TypeError):
        pass
    return {}


def save_state(path, state):
    payload = json.dumps(state, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    if len(payload) > MAX_BYTES:
        raise ValueError("Size limit")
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
    return sorted(set(r["group"] for r in rows if r.get("group")), key=folded)
