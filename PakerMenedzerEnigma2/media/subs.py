# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Napisy z osobnego pliku: SRT, WebVTT, ASS/SSA, MicroDVD, MPL2, TMPlayer i SubViewer. Bez ekranu, zeby dalo sie testowac osobno."""
from __future__ import absolute_import, division, unicode_literals

import os
import re

from .core import folded, native, text

EXTENSIONS = (".srt", ".txt", ".sub", ".ass", ".ssa", ".vtt")
FOLDERS = ("subs", "subtitles", "sub", "napisy", "titulky", "untertitel")
MAX_BYTES = 3 * 1024 * 1024
TIME = r"(\d{1,3}):(\d{1,2}):(\d{1,2})[.,:](\d{1,3})"
CHARSETS = {"pl": "cp1250", "cs": "cp1250", "sk": "cp1250", "ru": "cp1251", "uk": "cp1251", "tr": "cp1254", "zh": "gb18030"}


def decode(data, lang="pl"):
    """Bajty -> tekst. Starsze napisy nie maja UTF-8, a polskie bywaja w dwoch roznych kodowaniach."""
    if data[:2] in (b"\xff\xfe", b"\xfe\xff"):
        return data.decode("utf-16", "replace")
    try:
        return data.decode("utf-8-sig")
    except UnicodeDecodeError:
        pass
    charset = CHARSETS.get(lang, "cp1252")
    if charset == "cp1250":   # a, s, z z ogonkami maja inne kody w Windows i w ISO
        windows = sum(data.count(c) for c in (b"\xb9", b"\x9c", b"\x9f", b"\xa5", b"\x8c", b"\x8f"))
        iso = sum(data.count(c) for c in (b"\xb1", b"\xb6", b"\xbc", b"\xa1", b"\xa6", b"\xac"))
        charset = "iso-8859-2" if iso > windows else charset
    return data.decode(charset, "replace")


def ms(h, m, s, part="0"):
    return (int(h) * 3600 + int(m) * 60 + int(s)) * 1000 + int((part + "00")[:3])


def clean(value, bars=False):
    """Sam tekst: bez znacznikow HTML, ASS i MicroDVD."""
    value = re.sub(r"\{[^}]*\}|</?[a-zA-Z][^>]*>", "", value)
    if bars:
        value = value.replace("|", "\n")
    for a, b in (("&lt;", "<"), ("&gt;", ">"), ("&quot;", '"'), ("&nbsp;", " "), ("&amp;", "&")):
        value = value.replace(a, b)
    lines = [re.sub(r"^/", "", x.strip()) if bars else x.strip() for x in value.split("\n")]   # "/" to kursywa w MPL2
    return "\n".join(x for x in lines if x)


def blocks(source):
    """SRT, WebVTT, SubViewer: wiersz z czasem, a pod nim tekst do pustego wiersza."""
    out, now = [], None
    arrow = re.compile(r"^\s*(?:(\d{1,3}):)?(\d{1,2}):(\d{1,2})[.,](\d{1,3})\s*(?:-->|,)\s*(?:(\d{1,3}):)?(\d{1,2}):(\d{1,2})[.,](\d{1,3})")
    for line in source.split("\n"):
        m = arrow.match(line)
        if m:
            if now and now[2] and re.match(r"^\d+$", now[2][-1]):
                now[2].pop()   # numer nastepnego napisu, gdy zabraklo pustego wiersza
            g = m.groups()
            now = [ms(g[0] or 0, *g[1:4]), ms(g[4] or 0, *g[5:8]), []]
            out.append(now)
        elif now is not None:
            if line.strip():
                now[2].append(line)
            elif now[2]:
                now = None
    return [(a, b, clean("\n".join(rows).replace("[br]", "\n"))) for a, b, rows in out]


def script(source):
    """ASS/SSA: kolejnosc pol podaje wiersz Format."""
    out, order, events = [], [], False
    for line in source.split("\n"):
        line = line.strip()
        if line.startswith("["):
            events = line.lower() == "[events]"
        elif events and line.lower().startswith("format:"):
            order = [x.strip().lower() for x in line[7:].split(",")]
        elif events and line.lower().startswith("dialogue:") and order:
            row = dict(zip(order, line[9:].split(",", len(order) - 1)))
            a, b = (re.match(r"\s*" + TIME, row.get(k, "")) for k in ("start", "end"))
            words = row.get("text", "")
            if a and b and not re.search(r"\{[^}]*\\p[1-9]", words):   # \p to rysunki, nie tekst
                out.append((ms(*a.groups()), ms(*b.groups()), clean(re.sub(r"\\[Nn]", "\n", words).replace("\\h", " "))))
    return out


class Subtitles(object):
    """rows: [(od, do, tekst)] w milisekundach, a w MicroDVD w klatkach (frames=True), przeliczanych przez fps."""

    def __init__(self, rows, frames=False, fps=0.0):
        rows = sorted((r for r in rows if r[2]), key=lambda r: r[0])
        self.rows = []
        for i, (start, end, words) in enumerate(rows):
            if end <= start:   # bez konca: do nastepnego napisu, ale nie dluzej, niz trwa czytanie
                read = max(1500, min(6000, 65 * len(words)))
                end = start + (read * 24 // 1000 if frames else read)
                if i + 1 < len(rows) and rows[i + 1][0] > start:
                    end = min(end, rows[i + 1][0])
            self.rows.append((start, end, words))
        self.frames, self.fps, self.fixed = frames, fps or 23.976, bool(fps)

    def at(self, where):
        """Tekst w chwili where (ms)."""
        if self.frames:
            where = where * self.fps / 1000.0
        low, high = 0, len(self.rows)
        while low < high:
            middle = (low + high) // 2
            if self.rows[middle][0] <= where:
                low = middle + 1
            else:
                high = middle
        out = []
        for start, end, words in self.rows[max(0, low - 8):low]:
            if where < end and words not in out:
                out.append(words)
        return "\n".join("\n".join(out).split("\n")[-5:])


def parse(source):
    source = source.replace("\r\n", "\n").replace("\r", "\n").replace("\x00", "")
    head = source[:20000]
    if re.search(r"^\s*\[script info\]|^\s*\[events\]", head, re.I | re.M):
        return Subtitles(script(source))
    if len(re.findall(r"^\s*\{\d+\}\{\d*\}", head, re.M)) > 1:
        rows, fps = [], 0.0
        for a, b, words in re.findall(r"^\s*\{(\d+)\}\{(\d*)\}(.*)$", source, re.M):
            speed = re.match(r"^\s*(\d{2}(?:[.,]\d+)?)\s*(?:fps)?\s*$", words, re.I)
            if speed and not rows and int(a) <= 1:
                fps = float(speed.group(1).replace(",", "."))
                fps = fps if 10 <= fps <= 120 else 0.0
                continue
            rows.append((int(a), int(b or 0), clean(words, True)))
        return Subtitles(rows, True, fps)
    if len(re.findall(r"^\s*\[\d+\]\[\d*\]", head, re.M)) > 1:
        return Subtitles([(int(a) * 100, int(b or 0) * 100, clean(words, True)) for a, b, words in re.findall(r"^\s*\[(\d+)\]\[(\d*)\](.*)$", source, re.M)])
    if re.search(r"\d{1,2}:\d{1,2}[.,]\d{1,3}\s*(-->|,)\s*(\d{1,3}:)?\d{1,2}:\d{1,2}[.,]\d", head):
        return Subtitles(blocks(source))
    return Subtitles([(ms(h, m, s), 0, clean(words, True)) for h, m, s, words in re.findall(r"^\s*(\d{1,2}):(\d{2}):(\d{2})(?:,\d)?[:=](.*)$", source, re.M)])


def load(path, lang="pl"):
    """Napisy z pliku albo None, gdy to nie sa napisy (na przyklad opis filmu w .txt albo obrazkowe .sub)."""
    with open(native(path), "rb") as f:
        data = f.read(MAX_BYTES + 1)
    if len(data) > MAX_BYTES or data[:4] == b"\x00\x00\x01\xba":
        return None
    found = parse(decode(data, lang))
    return found if len(found.rows) > 1 else None


def stem(path):
    return folded(os.path.splitext(os.path.basename(text(path)))[0])


def nearby(video):
    """(pliki z napisami w folderze filmu, ten pasujacy albo ""). Pasujace nazwa sa pierwsze."""
    folder = os.path.dirname(text(video))
    try:
        names = [text(n) for n in os.listdir(native(folder))]
    except (OSError, IOError):
        return [], ""
    places = [(folder, names)]
    for name in names:
        if folded(name) in FOLDERS:
            try:
                places.append((folder + "/" + name, [text(n) for n in os.listdir(native(folder + "/" + name))]))
            except (OSError, IOError):
                pass
    out = []
    for place, inside in places:
        lower = set(n.lower() for n in inside)
        for name in inside:
            base, ext = os.path.splitext(name.lower())
            if ext in EXTENSIONS and not name.startswith(".") and not (ext == ".sub" and base + ".idx" in lower):
                out.append(place + "/" + name)
    want = stem(video)

    def rank(path):
        name = stem(path)
        return 0 if name == want else 1 if re.match(re.escape(want) + r"[ ._-]", name) else 2
    out.sort(key=lambda p: (rank(p), folded(p)))
    return out[:60], out[0] if out and rank(out[0]) < 2 else ""
