# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Listy M3U, Xtream Codes, portale Stalker i przewodnik TV. Te same zasady co w IPTV by Paker na telefon i komputer (shared/core.js)."""
from __future__ import absolute_import, unicode_literals
import base64
import calendar
import json
import os
import re
import time
import unicodedata

from . import core
from .core import native, quote, text

SE = re.compile(r"\bS(\d{1,2})\s*E(\d{1,3})\b", re.I)
VOD = re.compile(r"/(movie|movies|series|vod)/|\.(mp4|mkv|avi|mov|wmv|m4v)(\?|$)", re.I)
ATTR = re.compile(r"""([\w-]+)\s*=\s*(?:"([^"]*)"|'([^']*)'|([^\s"',]+))""")
ADULT = re.compile(r"(^|[^a-z0-9])(xxx|18 ?\+|\+ ?18|adults?(?! ?swim)|porn\w*|eroti\w*|erotyk\w*|erotycz\w*|sex|sexy|sekso?\w*|dorosl(i|ych|e)|erwachsene\w*|hentai|playboy|brazzers|hustler|dorcel)($|[^a-z0-9])")
MAG = ("Mozilla/5.0 (QtEmbedded; U; Linux; C) AppleWebKit/533.3 (KHTML, like Gecko) "
       "MAG200 stbapp ver: 2 rev: 250 Safari/533.3")


def fold(value):
    value = unicodedata.normalize("NFD", text(value).lower().replace("ł", "l"))
    return "".join(c for c in value if not unicodedata.combining(c))


def adult(name):
    return bool(ADULT.search(fold(name)))


def enc(value):
    return text(quote(native(value), safe=native("")))


# --- M3U ---------------------------------------------------------------------
def attrs(value):
    return dict((m.group(1).lower(), m.group(2) or m.group(3) or m.group(4) or "") for m in ATTR.finditer(value))


def split_extinf(line):
    quoted = None
    for i, char in enumerate(line):
        if quoted:
            if char == quoted:
                quoted = None
        elif char in "'\"":
            quoted = char
        elif char == ",":
            return line[:i], line[i + 1:]
    return line, ""


def number(value):
    try:
        return int(float(value))
    except (TypeError, ValueError):
        return 0


class Playlist(object):
    """Kanaly, filmy i seriale z jednej listy."""

    def __init__(self):
        self.channels, self.movies, self.series, self.epg = [], [], [], []
        self.truncated = False


def parse_m3u(rows, limit=None):
    """Lista czytana wiersz po wierszu, bo z filmami miewa kilkaset MB."""
    limit = limit or core.MAX_ITEMS
    out, shows, seen, same = Playlist(), {}, set(), {}
    name, at, group, opts, known, default = "", {}, "", {}, False, ""

    def shared(value):  # ta sama nazwa grupy tylko raz w pamieci
        return same.setdefault(value, value)

    for line in rows:
        if not line:
            continue
        if line[0] == "#":
            up = line[:12].upper()
            if up.startswith("#EXTM3U"):
                head = attrs(line)
                for key in ("url-tvg", "x-tvg-url", "tvg-url"):
                    for u in head.get(key, "").split(","):
                        if core.valid_url(u.strip()) and u.strip() not in out.epg:
                            out.epg.append(u.strip())
                default = head.get("catchup", "")
            elif up.startswith("#EXTINF:"):
                a, name = split_extinf(line[8:])
                at, known = attrs(a), True
                name = name.strip() or at.get("tvg-name", "")
            elif up.startswith("#EXTGRP:"):
                group = line[8:].strip()
            elif up.startswith("#EXTVLCOPT:"):
                m = re.search(r"http-user-agent=(.*)$", line, re.I)
                if m:
                    opts["ua"] = m.group(1).strip()
                m = re.search(r"http-referrer=(.*)$", line, re.I)
                if m:
                    opts["ref"] = m.group(1).strip()
            elif up.startswith("#EXT-X-"):
                raise ValueError("HLS manifest; enter as a single stream")
            continue
        url, bar, tail = line.partition("|")   # zapis z Kodi: adres|User-Agent=...&Referer=...
        for part in tail.split("&") if bar else ():
            key, _eq, value = part.partition("=")
            if key.lower() in ("user-agent", "referer"):
                opts["ua" if key.lower() == "user-agent" else "ref"] = text(core.unquote(native(value)))
        url = url.split("#")[0].strip()
        if core.valid_stream(url):
            where = shared(core.clean(at.get("group-title") or group))
            title = name if known else ""
            show = SE.search(title)
            if show or VOD.search(url):
                if show or "/series/" in url.lower():
                    base = title[:show.start()].strip(" -–:_.|") if show else title
                    key = fold(base or title)
                    if key not in shows and len(shows) < limit:
                        shows[key] = {"name": core.clean(base or title), "url": "series:m3u", "group": where, "logo": at.get("tvg-logo", ""), "eps": []}
                        out.series.append(shows[key])
                    if key in shows:
                        eps = shows[key]["eps"]
                        eps.append((int(show.group(1)) if show else 1, int(show.group(2)) if show else len(eps) + 1, core.clean(title), url))
                elif len(out.movies) < limit:
                    row = core.item(title or url.rsplit("/", 1)[-1], url, "")
                    row.update(group=where, logo=at.get("tvg-logo", ""), vod=1)
                    row.update(opts)
                    out.movies.append(row)
                else:
                    out.truncated = True
            elif url not in seen:
                if len(out.channels) >= limit:
                    out.truncated = True
                else:
                    seen.add(url)
                    row = core.item(title or "TV %d" % (len(out.channels) + 1), url, "")
                    row.update(group=where, live=1)
                    row.update(opts)
                    for key, source in (("logo", "tvg-logo"), ("tvg", "tvg-id"), ("cus", "catchup-source")):
                        if at.get(source):
                            row[key] = at[source]
                    if number(at.get("tvg-chno")):
                        row["no"] = number(at["tvg-chno"])
                    catchup = at.get("catchup") or at.get("catchup-type") or default or ("default" if number(at.get("tvg-rec")) else "")
                    if catchup:
                        row["cu"], row["cud"] = catchup, number(at.get("catchup-days") or at.get("timeshift") or at.get("tvg-rec")) or 1
                    out.channels.append(row)
        name, at, group, opts, known = "", {}, "", {}, False
    if not (out.channels or out.movies or out.series):
        raise ValueError("Empty playlist")
    return out


def load_m3u(source):
    if core.valid_url(source):
        response = core.open_url(source, timeout=60)
    elif source == core.IPTV_PLAYLISTS:
        response = open(native(source), "rb")
    else:
        response = core.open_local_playlist(source)
    try:
        return parse_m3u(core.lines(core.chunks(response)))
    finally:
        response.close()


def m3u_seasons(show):
    out = {}
    for season, episode, name, url in show["eps"]:
        out.setdefault(season, []).append((episode, name, url))
    return [(n, [dict(core.item(name, url, show["name"]), vod=1) for _e, name, url in sorted(out[n])]) for n in sorted(out)]


# --- JSON czytany po kawalku -------------------------------------------------
def json_items(parts):
    """Pozycje z duzej tablicy JSON jedna po drugiej: lista filmow u dostawcy miewa ponad 100 MB."""
    decoder = json.JSONDecoder()
    buf, opened, more = "", False, iter(parts)
    import codecs
    decode = codecs.getincrementaldecoder("utf-8")("replace").decode
    while True:
        if not opened:
            buf = buf.lstrip("\ufeff \r\n\t")
            if buf:
                if buf[0] != "[":
                    raise ValueError("Login" if buf[0] == "{" else "Invalid data")
                opened, buf = True, buf[1:]
        if opened:
            pos = 0
            while True:
                while pos < len(buf) and buf[pos] in " ,\r\n\t":
                    pos += 1
                if pos < len(buf) and buf[pos] == "]":
                    return
                try:
                    value, pos = decoder.raw_decode(buf, pos)
                except ValueError:
                    break
                if isinstance(value, dict):
                    yield value
            buf = buf[pos:]
            if len(buf) > 4 * 1024 * 1024:
                raise ValueError("Size limit")
        try:
            buf += decode(next(more))
        except StopIteration:
            return


# --- Xtream Codes ------------------------------------------------------------
def b64(value):
    try:
        return base64.b64decode(native(value or "")).decode("utf-8", "replace").strip()
    except (TypeError, ValueError):
        return text(value).strip()


class Xtream(object):
    def __init__(self, server, user, password, fmt="ts"):
        self.server, self.user, self.password, self.fmt = server.rstrip("/"), user, password, fmt
        self.names = {}

    @staticmethod
    def from_url(url):
        """Adres get.php zawiera dane Xtream: kategorie i programy sa wtedy lzejsze i pelniejsze niz jeden wielki plik M3U."""
        if not core.valid_url(url):
            return None
        p = core.urlsplit(url)
        if not p.path.lower().endswith("/get.php"):
            return None
        q = core.parse_qs(native(p.query))
        user, password = [text((q.get(native(k)) or [""])[0]) for k in ("username", "password")]
        if not user or not password:
            return None
        hls = text((q.get(native("output")) or [""])[0]).lower() in ("hls", "m3u8")
        return Xtream("%s://%s%s" % (p.scheme, p.netloc, p.path[:-len("/get.php")]), user, password, "m3u8" if hls else "ts")

    def api(self, action="", **extra):
        url = "%s/player_api.php?username=%s&password=%s" % (self.server, enc(self.user), enc(self.password))
        if action:
            url += "&action=" + action
        return url + "".join("&%s=%s" % (k, enc(v)) for k, v in sorted(extra.items()))

    def get(self, action="", **extra):
        return json.loads(core.read_url(self.api(action, **extra), timeout=30))

    def check(self):
        """{'exp': data waznosci, 'max': ile polaczen}; zle haslo to blad."""
        data = self.get()
        info = data.get("user_info") if isinstance(data, dict) else None
        if not isinstance(info, dict) or not number(info.get("auth", 1)):
            raise ValueError("Login")
        return {"exp": number(info.get("exp_date")), "max": number(info.get("max_connections"))}

    def categories(self, kind):
        action = {"live": "get_live_categories", "movie": "get_vod_categories", "series": "get_series_categories"}[kind]
        rows = self.get(action)
        rows = [(text(c.get("category_id")), core.clean(c.get("category_name"))) for c in rows if isinstance(c, dict)] if isinstance(rows, list) else []
        self.names[kind] = dict(rows)
        return rows

    def link(self, folder, stream, ext):
        return "%s/%s/%s/%s/%s.%s" % (self.server, folder, enc(self.user), enc(self.password), stream, ext)

    def items(self, kind, category=None, query=""):
        action = {"live": "get_live_streams", "movie": "get_vod_streams", "series": "get_series"}[kind]
        if kind not in self.names:
            self.categories(kind)
        extra = {"category_id": category} if category else {}
        response = core.open_url(self.api(action, **extra), timeout=60)
        out, want, names = [], fold(query), self.names[kind]
        try:
            for s in json_items(core.chunks(response)):
                name = core.clean(s.get("name")) or "#%s" % s.get("stream_id", s.get("series_id"))
                if want and want not in fold(name):
                    continue
                row = {"name": name, "group": names.get(text(s.get("category_id")), ""), "logo": text(s.get("stream_icon") or s.get("cover") or "")}
                if kind == "live":
                    row.update(url=self.link("live", s.get("stream_id"), self.fmt), sid=text(s.get("stream_id")), live=1)
                    if number(s.get("num")):
                        row["no"] = number(s["num"])
                    if number(s.get("tv_archive")):
                        row["cu"], row["cud"] = "xc", number(s.get("tv_archive_duration")) or 1
                elif kind == "movie":
                    row.update(url=self.link("movie", s.get("stream_id"), s.get("container_extension") or "mp4"), sid=text(s.get("stream_id")), vod=1)
                else:
                    row.update(url="series:%s" % s.get("series_id"), sid=text(s.get("series_id")), plot=text(s.get("plot") or ""))
                out.append(row)
                if len(out) >= core.MAX_ITEMS:
                    break
        finally:
            response.close()
        return out

    def movie(self, sid):
        data = self.get("get_vod_info", vod_id=sid)
        info = data.get("info") if isinstance(data, dict) else None
        info = info if isinstance(info, dict) else {}
        return text(info.get("plot") or info.get("description") or "").strip()

    def seasons(self, show):
        data = self.get("get_series_info", series_id=show["sid"])
        eps = data.get("episodes") if isinstance(data, dict) else None
        parts = eps.values() if isinstance(eps, dict) else eps if isinstance(eps, list) else []
        out = {}
        for part in parts:
            for e in part if isinstance(part, list) else [part]:
                if isinstance(e, dict) and e.get("id"):
                    row = core.item(e.get("title") or "%s %s" % (show["name"], e.get("episode_num")), self.link("series", e["id"], e.get("container_extension") or "mp4"), show["name"])
                    row["vod"] = 1
                    out.setdefault(number(e.get("season")) or 1, []).append((number(e.get("episode_num")), row))
        return [(n, [r for _e, r in sorted(out[n], key=lambda x: x[0])]) for n in sorted(out)]

    def programmes(self, row, full=False):
        data = self.get("get_simple_data_table" if full else "get_short_epg", stream_id=row["sid"], **({} if full else {"limit": 6}))
        rows = data.get("epg_listings") if isinstance(data, dict) else None
        out = []
        for e in rows if isinstance(rows, list) else []:
            start, stop = number(e.get("start_timestamp")), number(e.get("stop_timestamp"))
            if stop > start > 0:
                out.append((start, stop, core.clean(b64(e.get("title"))), core.clean(b64(e.get("description")), 600), text(e.get("start") or "")))
        return sorted(out)

    def epg_url(self):
        return "%s/xmltv.php?username=%s&password=%s" % (self.server, enc(self.user), enc(self.password))


# --- portal Stalker / Ministra -----------------------------------------------
def norm_mac(value):
    digits = re.sub(r"[^0-9A-F]", "", text(value).upper())
    return ":".join(digits[i:i + 2] for i in range(0, 12, 2)) if len(digits) == 12 and not re.search(r"[^0-9A-Fa-f:\-.\s]", text(value)) else ""


def fix_url(url):
    """Adres bez poczatku: z wlasnym portem to u dostawcow zwykle http, bez portu https."""
    url = re.sub(r"\s+", "", text(url))
    if not url or "://" in url:
        return url
    m = re.match(r"^[^/?#]+:(\d+)", url)
    return ("http://" if m and m.group(1) not in ("443", "8443") else "https://") + url


class Stalker(object):
    def __init__(self, server, mac):
        self.server, self.mac, self.token, self.base = server, mac, "", ""

    def apis(self):
        p = core.urlsplit(self.server)
        origin, path = "%s://%s" % (p.scheme, p.netloc), p.path
        own = [origin + path] if path.lower().endswith(".php") else []
        path = re.sub(r"/[^/]*\.(php|html?)$", "/", path, flags=re.I).rstrip("/")
        root = origin + re.sub(r"/(server|c)$", "", re.sub(r"/server$", "", path, flags=re.I), flags=re.I)
        rest = ["/server/load.php", "/portal.php"] if "stalker_portal" in root else ["/portal.php", "/server/load.php", "/stalker_portal/server/load.php"]
        return own + [root + r for r in rest if root + r not in own]

    def ask(self, base, query, timeout=30):
        head = {"User-Agent": MAG, "X-User-Agent": "Model: MAG250; Link: WiFi", "Referer": self.server,
                "Cookie": "mac=%s; stb_lang=en; timezone=Europe%%2FWarsaw" % enc(self.mac)}
        if self.token:
            head["Authorization"] = "Bearer " + self.token
        data = json.loads(core.read_url("%s?%s&JsHttpRequest=1-xml" % (base, query), core.MAX_BYTES * 2, head, timeout))
        return data.get("js") if isinstance(data, dict) else None

    def login(self):
        error = ValueError("Login")
        for base in self.apis():
            try:
                self.token = ""
                js = self.ask(base, "type=stb&action=handshake&prehash=0&token=")
                if isinstance(js, dict) and js.get("token"):
                    self.token, self.base = text(js["token"]), base
                    try:
                        self.ask(base, "type=stb&action=get_profile&hd=1&num_banks=2&stb_type=MAG250&image_version=218&video_out=hdmi"
                                       "&auth_second_step=1&hw_version=1.7-BD-00&not_valid_token=0&sn=&device_id=&device_id2=&signature=")
                    except (IOError, OSError, ValueError):
                        pass
                    return
            except (IOError, OSError, ValueError) as e:
                error = e
        raise error

    def get(self, query, timeout=30):
        if not self.token:
            self.login()
        try:
            js = self.ask(self.base, query, timeout)
            if js:
                return js
        except (IOError, OSError, ValueError):
            pass
        self.login()   # sesja wygasla
        return self.ask(self.base, query, timeout)

    def categories(self, kind="live"):
        rows = self.get("type=itv&action=get_genres")
        return [(text(g.get("id")), core.clean(g.get("title"))) for g in rows if isinstance(g, dict) and text(g.get("id")) != "*"] if isinstance(rows, list) else []

    def items(self, kind="live", category=None, query=""):
        names = dict(self.categories())
        out, page, pages = [], 1, 1
        while page <= pages and page <= 400 and len(out) < core.MAX_ITEMS:
            js = self.get("type=itv&action=get_ordered_list&genre=%s&force_ch_link_check=&fav=0&sortby=number&hd=0&p=%d%s"
                          % (enc(category or "*"), page, "&search=" + enc(query) if query else ""))
            rows = js.get("data") if isinstance(js, dict) else None
            if not rows:
                break
            for c in rows:
                cmd = text(c.get("cmd") or "")
                if cmd:
                    logo = text(c.get("logo") or "")
                    row = {"name": core.clean(c.get("name")) or "#%s" % c.get("id"), "url": "stalker:" + cmd, "sid": text(c.get("id")), "live": 1,
                           "group": names.get(text(c.get("tv_genre_id")), ""), "ua": MAG, "logo": logo if logo.startswith("http") else ""}
                    if number(c.get("number")):
                        row["no"] = number(c["number"])
                    out.append(row)
            pages = -(-number(js.get("total_items")) // max(1, number(js.get("max_page_items")) or len(rows)))
            page += 1
        return out

    def play_url(self, row):
        """Adres kanalu jest jednorazowy, wiec pobieramy go dopiero przy wlaczaniu."""
        cmd = row["url"][len("stalker:"):]
        js = self.get("type=itv&action=create_link&cmd=%s&series=&forced_storage=undefined&disable_ad=0&download=0" % enc(cmd))
        found = text(js.get("cmd") or "") if isinstance(js, dict) else ""
        for value in (found, cmd):
            url = re.sub(r"^\S+\s+(?=[a-z]+://)", "", value.strip(), flags=re.I).split(" ")[0]
            m = re.search(r"/ch/(\d+)|[?&]stream=(\d+)", cmd)
            if m and re.search(r"[?&]stream=(&|$)", url):
                url = re.sub(r"([?&]stream=)(?=&|$)", lambda x: x.group(1) + (m.group(1) or m.group(2)), url)
            if core.valid_stream(url) and not re.match(r"https?://(localhost|127\.0\.0\.1)/", url, re.I):
                return url
        raise ValueError("No link")

    def programmes(self, row, full=False):
        rows = self.get("type=itv&action=get_short_epg&ch_id=%s&size=%d" % (enc(row["sid"]), 24 if full else 6))
        out = [(number(e.get("start_timestamp")), number(e.get("stop_timestamp")), core.clean(e.get("name")), core.clean(e.get("descr"), 600), "")
               for e in rows if isinstance(e, dict)] if isinstance(rows, list) else []
        return sorted(e for e in out if e[1] > e[0] > 0)


# --- archiwum ----------------------------------------------------------------
def catchup_url(row, programme, server=None):
    """Adres programu, ktory juz byl, albo pusty napis."""
    kind, start, stop = row.get("cu"), programme[0], programme[1]
    now = int(time.time())
    if not kind or start > now or start < now - (row.get("cud") or 1) * 86400 - 3600:
        return ""
    minutes = max(1, int(round((stop - start) / 60.0)))
    if kind == "xc":
        if not server:
            return ""
        m = re.match(r"(\d{4}-\d\d-\d\d)[ T](\d\d):(\d\d)", programme[4])   # godzina w czasie serwera
        when = "%s:%s-%s" % m.groups() if m else text(time.strftime(native("%Y-%m-%d:%H-%M"), time.localtime(start)))
        return "%s/timeshift/%s/%s/%d/%s/%s.ts" % (server.server, enc(server.user), enc(server.password), minutes, when, row.get("sid"))
    utc = time.gmtime(start)
    values = {"utc": start, "start": start, "end": stop, "utcend": stop, "lutc": now, "now": now, "timestamp": now, "duration": minutes * 60,
              "offset": now - start, "Y": "%04d" % utc[0], "m": "%02d" % utc[1], "d": "%02d" % utc[2], "H": "%02d" % utc[3], "M": "%02d" % utc[4], "S": "%02d" % utc[5]}
    url = row["url"]
    if row.get("cus"):
        tail = re.sub(r"\$\{(\w+)\}|\{(\w+)(?::[^}]*)?\}", lambda m: text(values.get(m.group(1) or m.group(2), m.group(0))), row["cus"])
        return tail if "://" in tail else url + tail
    if kind in ("append", "shift", "default", "timeshift"):
        return "%s%sutc=%d&lutc=%d" % (url, "&" if "?" in url else "?", start, now)
    if kind in ("flussonic", "fs", "flussonic-ts", "flussonic-hls"):
        new = re.sub(r"/(index|video|mono)(-[^/]*)?\.(m3u8|ts)(\?.*)?$", lambda m: "/%s-%d-%d.%s%s" % (m.group(1), start, minutes * 60, m.group(3), m.group(4) or ""), url)
        new = re.sub(r"/mpegts(\?.*)?$", lambda m: "/timeshift_abs-%d.ts%s" % (start, m.group(1) or ""), new)
        return new if new != url else ""
    return ""


# --- przewodnik XMLTV --------------------------------------------------------
QUALITY = re.compile(r"(^|[^a-z0-9])(fhd|uhd|hd|sd|4k|8k|hevc|h26[45]|raw|vip|backup|50fps|60fps|1080p?|2160p?|720p?)(?![a-z0-9])")


def epg_name(value):
    """„PL| TVP 2 FHD” i „TVP2 HD” to ten sam kanal: tvp2."""
    s = re.sub(r"^\s*(?:[^|]{0,14}\|)+", "", fold(value))
    s = re.sub(r"^\s*[\[(]?[a-z]{2}[\])]?\s*[:-]\s+", "", s)
    s = re.sub(r"\.[a-z]{2}$", "", s)
    s = re.sub(r"[\[(][^\])]*[\])]", " ", s)
    s = QUALITY.sub(r"\1", QUALITY.sub(r"\1", s)).replace("+", "plus")
    return re.sub(r"[^a-z0-9]+", "", s)


def xml_time(value):
    m = re.match(r"\s*(\d{4})(\d\d)(\d\d)(\d\d)(\d\d)(\d\d)?\s*([+-])?(\d\d)?(\d\d)?", value or "")
    if not m:
        return 0
    t = calendar.timegm((int(m.group(1)), int(m.group(2)), int(m.group(3)), int(m.group(4)), int(m.group(5)), int(m.group(6) or 0)))
    if m.group(7) and m.group(8):
        t -= (1 if m.group(7) == "+" else -1) * (int(m.group(8)) * 3600 + int(m.group(9) or 0) * 60)
    return t


ENTITY = {"amp": "&", "lt": "<", "gt": ">", "quot": '"', "apos": "'"}


def unescape(value):
    def one(m):
        e = m.group(1)
        if e[0] == "#":
            try:
                n = int(e[2:], 16) if e[1] in "xX" else int(e[1:])
                return ("\\U%08x" % n).encode("ascii").decode("unicode_escape")
            except (ValueError, UnicodeError):
                return ""
        return ENTITY.get(e, m.group(0))
    return re.sub(r"&(#[xX]?[0-9a-fA-F]+|\w+);", one, re.sub(r"<!\[CDATA\[(.*?)\]\]>", r"\1", value, flags=re.S))


BLOCK = re.compile(br"<(channel|programme)\b([^>]*)>(.*?)</\1>", re.S)
XATTR = re.compile(br"""([\w-]+)=(?:"([^"]*)"|'([^']*)')""")
DISPLAY = re.compile(br"<display-name[^>]*>(.*?)</display-name>", re.S)
TITLE = re.compile(br"<title[^>]*>(.*?)</title>", re.S)
DESC = re.compile(br"<desc[^>]*>(.*?)</desc>", re.S)


def read_xmltv(parts, rows, hours=12, back=2, pause=0.0):
    """{klucz kanalu: [(start, stop, tytul, opis, "")]} tylko dla kanalow z listy i najblizszych godzin."""
    ids, names = {}, {}
    for r in rows:
        key = r["url"]
        if r.get("tvg"):
            ids.setdefault(r["tvg"].lower(), []).append(key)
        names.setdefault(epg_name(r["name"]), []).append(key)
    now = time.time()
    low, high = now - back * 3600, now + hours * 3600
    match, out, buf = {}, {}, b""

    def dec(raw):
        return unescape(raw.decode("utf-8", "replace"))
    for part in parts:
        buf += part
        end = 0
        for m in BLOCK.finditer(buf):
            end = m.end()
            at = dict((a.group(1), a.group(2) or a.group(3) or b"") for a in XATTR.finditer(m.group(2)))
            if m.group(1) == b"channel":
                cid = dec(at.get(b"id", b""))
                found = list(ids.get(cid.lower(), ()))
                for name in [cid] + [dec(x) for x in DISPLAY.findall(m.group(3))]:
                    key = epg_name(name)
                    if key:
                        found += names.get(key, ())
                if found:
                    match[at.get(b"id", b"")] = sorted(set(found))
            else:
                keys = match.get(at.get(b"channel", b""))
                if keys is None and at.get(b"channel"):   # przewodnik bez opisow kanalow
                    cid = dec(at[b"channel"])
                    keys = match[at[b"channel"]] = ids.get(cid.lower(), []) or names.get(epg_name(cid), [])
                if keys:
                    start = xml_time(at.get(b"start", b"").decode("ascii", "replace"))
                    stop = xml_time(at.get(b"stop", b"").decode("ascii", "replace")) or start + 3600
                    if stop > low and start < high:
                        title, desc = TITLE.search(m.group(3)), DESC.search(m.group(3))
                        row = (start, stop, core.clean(dec(title.group(1))) if title else "", core.clean(dec(desc.group(1)), 300) if desc else "", "")
                        for key in keys:
                            out.setdefault(key, []).append(row)
        buf = buf[end:]
        if len(buf) > 4 * 1024 * 1024:
            raise ValueError("Size limit")
        if pause:
            time.sleep(pause)   # obraz i pilot maja pierwszenstwo
    for rows in out.values():
        rows.sort()
    return out


def load_xmltv(url, rows):
    response = core.open_url(url, timeout=60)
    try:
        return read_xmltv(core.chunks(response), rows, pause=0.01)
    finally:
        response.close()


def free_guides(country):
    """Te same darmowe przewodniki co w programie na telefon."""
    c = country.lower()
    out = ["https://epg.ovh/pl.gz"] if c == "pl" else []
    return out + (["https://iptv-epg.org/files/epg-%s.xml.gz" % c] if re.match(r"^[a-z]{2}$", c) else [])


def now_next(programmes, at=None):
    at = at or time.time()
    left = [p for p in programmes or [] if p[1] > at]
    now = left[0] if left and left[0][0] <= at else None
    return now, (left[1] if now and len(left) > 1 else None if now else left[0] if left else None)


# --- lista kanalow dekodera --------------------------------------------------
def bouquet(name, rows, kind=4097):
    """Zwykly bukiet Enigmy: kanaly IPTV widac wtedy obok satelitarnych, z przelaczaniem i nagrywaniem dekodera."""
    out = ["#NAME %s" % core.clean(name)]
    for r in rows:
        if core.valid_stream(r["url"]):
            url = r["url"] + ("#User-Agent=" + r["ua"] if r.get("ua") else "")
            title = core.clean(r["name"]).replace(":", " ")
            out += ["#SERVICE %d:0:1:0:0:0:0:0:0:0:%s:%s" % (kind, url.replace("%", "%25").replace(":", "%3a"), title), "#DESCRIPTION " + title]
    return "\n".join(out) + "\n", (len(out) - 1) // 2


def save_bouquet(name, rows, kind=4097, folder="/etc/enigma2"):
    body, count = bouquet(name, rows, kind)
    if not count:
        return 0
    slug = re.sub(r"[^a-z0-9]+", "_", fold(name)).strip("_")[:40] or "lista"
    file = "userbouquet.paker_%s.tv" % slug
    index = os.path.join(folder, "bouquets.tv")
    entry = '#SERVICE 1:7:1:0:0:0:0:0:0:0:FROM BOUQUET "%s" ORDER BY bouquet' % file
    with open(native(index), "rb") as f:
        old = f.read()
    write(os.path.join(folder, file), body.encode("utf-8"))
    if ('"%s"' % file).encode("ascii") not in old:
        write(index, old.rstrip(b"\n") + b"\n" + entry.encode("ascii") + b"\n")
    return count


def write(path, data):
    tmp = path + ".paker-tmp"
    with open(native(tmp), "wb") as f:
        f.write(data)
        f.flush()
        os.fsync(f.fileno())
    os.chmod(native(tmp), 0o644)
    os.rename(native(tmp), native(path))
