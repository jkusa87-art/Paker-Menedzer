# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Muzyka w Calym Twoim Wideo: utwory z dyskow i otwarty serwis Audius (bez konta). Te same zasady co w programie na telefon i komputer."""
from __future__ import absolute_import, unicode_literals
import json
import os
import re

from . import core
from .core import clean, native, quote, text

API, APP = "https://api.audius.co/v1/tracks/", "app_name=PakerMusic"
AUDIO = (".mp3", ".aac", ".flac", ".ogg", ".wav", ".m4a", ".wma", ".opus")
LIMIT = 30 if core.RAM < 300 else 50
SONGS = 1000 if core.RAM < 300 else 5000


def is_audio(row):
    url = text(row.get("url"))
    return not row.get("directory") and (url.startswith(API) or url.startswith("/") and url.lower().endswith(AUDIO))


def track(row):
    """Platne, ukryte i usuniete pomijamy: bez konta i tak by nie zagraly."""
    if not isinstance(row, dict):
        return None
    number, access = text(row.get("id")), row.get("access")
    if not re.match(r"^[A-Za-z0-9]{3,16}$", number) or not clean(row.get("title")) or row.get("is_streamable") is False or row.get("is_stream_gated") \
            or row.get("is_delete") or row.get("is_unlisted") or isinstance(access, dict) and access.get("stream") is False:
        return None
    user, art = [v if isinstance(v, dict) else {} for v in (row.get("user"), row.get("artwork"))]
    out = core.item(row["title"], API + number + "/stream?" + APP, clean(user.get("name")) or clean(user.get("handle")))
    out["id"] = "x" + number
    for size in ("150x150", "480x480"):
        if text(art.get(size)).startswith("https://"):
            out["logo"] = text(art[size])
            break
    try:
        seconds = int(float(row.get("duration") or 0))
    except (TypeError, ValueError):
        seconds = 0
    if seconds > 0:
        out["info"] = "%d:%02d" % divmod(seconds, 60)
    return out


def tracks(query=""):
    """Bez zapytania: utwory popularne w tej chwili."""
    path = "search?query=%s&" % text(quote(native(clean(query, 100)), safe=native(""))) if query else "trending?"
    data = json.loads(core.read_url("%s%slimit=%d&%s" % (API, path, LIMIT, APP), timeout=15))
    out, seen = [], set()
    for row in (data.get("data") if isinstance(data, dict) else None) or []:
        found = track(row)
        if found and found["id"] not in seen:
            seen.add(found["id"])
            out.append(found)
    return out


def songs(folders, stop=lambda: False):
    """Wszystkie utwory z dyskow i podfolderow; pod nazwa widac folder, czyli zwykle album."""
    out, seen = [], set()
    for folder in folders:
        base = os.path.realpath(native(folder))
        for path, dirs, names in os.walk(base):
            dirs[:] = sorted(d for d in dirs if not d.startswith(native(".")) and text(d) not in ("lost+found", "picon", "timeshift"))
            if path[len(base):].count(native(os.sep)) >= 8:
                del dirs[:]
            for name in sorted(names):
                full = os.path.join(path, name)
                if text(name).lower().endswith(AUDIO) and not name.startswith(native(".")) and full not in seen:
                    seen.add(full)
                    out.append(core.item(name, full, os.path.basename(path)))
            if len(out) >= SONGS or stop():
                return out[:SONGS]
    return out
