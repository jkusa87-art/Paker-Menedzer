# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Katalog stacji Radio Browser: kraje, regiony, gatunki, szukanie. Te same zasady co w Radio by Paker na telefon i komputer."""
from __future__ import absolute_import, unicode_literals
import json
import re

from . import core
from .core import clean, native, quote, text
from .stations import EXTRA

# gatunek: tagi w katalogu
GENRES = (("pop", "pop"), ("rock", "rock"), ("dance", "dance"), ("discopolo", "disco polo"), ("dawne", "oldies"), ("info", "news"), ("klasyka", "classical"), ("jazz", "jazz"),
          ("hiphop", "hip hop"), ("reggae", "reggae"), ("latino", "latin"), ("folk", "folk"), ("spokojna", "chillout"), ("religia", "christian"), ("dzieci", "children"), ("sport", "sports"))
LIMIT = 200 if core.RAM < 300 else 500


def api(path, **params):
    query = "&".join("%s=%s" % (k, quote(native(text(v)), safe=native(""))) for k, v in sorted(params.items()))
    error = None
    for server in core.RADIO_SERVERS:
        try:
            rows = json.loads(core.read_url(server + path + ("?" + text(query) if query else ""), timeout=12))
            if isinstance(rows, list):
                return rows
        except (ValueError, OSError, IOError) as e:
            error = e
    raise error or IOError("Radio catalog unavailable")


def flat(value):
    return re.sub(r"[\W_]", "", core.folded(value), flags=re.U)


def station(row):
    url = row.get("url_resolved") or row.get("url")
    if not core.valid_url(url, public=True):
        return None
    tags = [clean(t) for t in text(row.get("tags") or "").split(",") if clean(t)][:4]
    out = core.item(row.get("name"), url, " · ".join(x for x in (clean(row.get("country")), clean(row.get("state")), ", ".join(tags)) if x))
    if row.get("stationuuid"):
        out["id"] = text(row["stationuuid"])
    if text(row.get("favicon") or "").startswith("http"):
        out["logo"] = text(row["favicon"])
    info = "%s %s" % (clean(row.get("codec")), "%d kbit/s" % row["bitrate"] if isinstance(row.get("bitrate"), int) and row["bitrate"] else "")
    out["info"] = "" if "UNKNOWN" in info else info.strip()
    return out


def extra(have, country="", query=""):
    """Stacje dodane na prosbe sluchaczy, gdy katalog ich nie ma."""
    q, known = flat(query), [flat(r["name"]) for r in have]
    found = [e for e in EXTRA if (len(q) >= 3 and q in flat(e["name"]) if q else e["cc"] == country) and not any(flat(e["name"]) in n for n in known)]
    rows = [r for r in (station({"name": e["name"], "url": e["url"], "favicon": e["logo"], "country": "Polska", "state": e["state"], "tags": e["tags"]}) for e in found) if r]
    return rows + have if q and len(rows) <= 5 else have + rows


def stations(country="", name="", tag="", state=""):
    params = {"hidebroken": "true", "order": "clickcount", "reverse": "true", "limit": LIMIT}
    for key, value in (("countrycode", country), ("name", clean(name, 100)), ("tag", tag), ("state", state)):
        if value:
            params[key] = value
    rows = api("/json/stations/search", **params)
    if name:   # „Melo radio” znajduje tez „Meloradio”, a „radiofest” - „Radio Fest”
        for other in (params["name"].replace(" ", ""), re.sub(r"^radio(?=\S{3})", "radio ", params["name"], flags=re.I)):
            if other and other != params["name"]:
                try:
                    rows += api("/json/stations/search", **dict(params, name=other))
                except (ValueError, OSError, IOError):
                    pass
    out, seen = [], set()
    for row in rows:
        row = station(row) if isinstance(row, dict) else None
        if row:
            key = (row["name"].lower(), re.sub(r"^https?://", "", row["url"]).rstrip("/"))
            if key not in seen:
                seen.add(key)
                out.append(row)
    return extra(out, country, name) if (name or country) and not (tag or state) else out


def countries():
    rows = api("/json/countries", hidebroken="true", order="stationcount", reverse="true", limit=250)
    return [(clean(r.get("name")), text(r["iso_3166_1"]), r.get("stationcount") or 0) for r in rows if isinstance(r, dict) and r.get("iso_3166_1")]


COUNTRY = {"PL": "Poland", "DE": "Germany", "CZ": "Czechia", "SK": "Slovakia", "AT": "Austria"}


def regions(country):
    names = COUNTRY.get(country)
    if not names:
        names = next((n for n, code, _c in countries() if code == country), "")
    rows = api("/json/states/%s/" % text(quote(native(names))), hidebroken="true") if names else []
    return [(clean(r.get("name")), r.get("stationcount") or 0) for r in rows if isinstance(r, dict) and clean(r.get("name")) and (r.get("stationcount") or 0) > 1]


def refresh(rows):
    """Nowe adresy ulubionych stacji, gdy stacja je zmienila."""
    ids = [r["id"] for r in rows if re.match(r"^[0-9a-f-]{36}$", r.get("id") or "")][:100]
    fresh = dict((r["id"], r) for r in (station(x) for x in api("/json/stations/byuuid", uuids=",".join(ids))) if r and r.get("id")) if ids else {}
    out = []
    for r in rows:
        new = fresh.get(r.get("id"))
        out.append(dict(r, url=new["url"], logo=new.get("logo", r.get("logo", ""))) if new else r)
    return out


def tidy(title):
    title = re.sub(r"^[-–—\s]+|[-–—\s]+$", "", clean(title))
    return "" if re.match(r"^(unknown|n/a|none|null|undefined|\.+)$", title, re.I) else title
