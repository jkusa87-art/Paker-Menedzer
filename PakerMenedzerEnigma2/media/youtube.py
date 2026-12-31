# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Miniatury w cudzej wtyczce YouTube (Taapat), gdy otwiera sie ja z Wideo.
Ona pobiera je po kolei w glownym watku i oddaje obrazek surowy, przez co na czesci dekoderow lista jest bez obrazkow.
My pobieramy w tle, a dekodujemy ta sama droga co logo stacji. Plikow tamtej wtyczki nie zmieniamy; gdy ma inna budowe, zostaje po staremu."""
from __future__ import absolute_import, unicode_literals

import re

from .core import text
from .paker import Task
from .shelf import Decoder

NEEDED = ("setEntryList", "updateThumbnails", "decodeThumbnail")


def better(url):
    """Zamiast 120x90 z czarnymi paskami obrazek 320x180."""
    return re.sub(r"(/vi(?:_webp)?/[\w-]+/)(?:default|hqdefault)(\.jpg)(?:\?.*)?$", r"\1mqdefault\2", text(url))


class Pictures(object):
    def __init__(self, screen, load):
        self.screen, self.load, self.decoder, self.tasks, self.ready, self.closed = screen, load, Decoder(), [], {}, False
        screen.onClose.append(self.close)

    def close(self):
        self.closed = True
        self.stop()
        self.decoder.close()

    def stop(self):
        for task in self.tasks:
            task.cancel()
        self.tasks = []

    def size(self):
        try:
            box = self.screen["thumbnail"].instance.size()
            if box.width() > 20 and box.height() > 20:
                return box.width(), box.height()
        except Exception as e:
            print("[Paker] rozmiar miniatury: %s" % e)
        from enigma import getDesktop
        return (150, 108) if getDesktop(0).size().width() >= 1900 else (100, 72)

    def wanted(self):
        """Wiersze z obrazkiem z sieci. Do czasu pobrania maja obrazek domyslny, wiec tamta wtyczka sama nic nie pobiera."""
        out, known = [], self.screen.thumbnails
        if len(self.ready) > 200:   # pamiec dekodera; zostaja obrazki z biezacej listy
            here = set(e[0] for e in self.screen.yts[0].get("entry_list", []))
            for name in [n for n in self.ready if n not in here]:
                del self.ready[name]
                known.pop(name, None)
        for entry in self.screen.yts[0].get("entry_list", []):
            name, url = entry[0], entry[1]
            if url and name not in self.ready and (not entry[2] or known.get(name) is True):
                known[name] = True
                out.append((name, url))
        return out

    def start(self, rows):
        self.stop()
        rows = list(rows)

        def work(task):
            while rows and not task.cancelled:
                try:
                    name, url = rows.pop(0)
                except IndexError:
                    break
                for address in (better(url), text(url)):
                    try:
                        path = self.load(address)
                    except Exception as e:
                        print("[Paker] miniatura: %s" % e)
                        path = ""
                    if path:
                        task.emit((name, path))
                        break
        self.tasks = [Task(work, lambda result, error: None, self.loaded) for _i in range(min(3, len(rows)))]

    def loaded(self, news):
        w, h = self.size()
        for name, path in news:
            self.decoder.add(path, w, h, "#00000000", lambda data, name=name: self.show(name, data))

    def show(self, name, data):
        if not self.closed:
            self.ready[name] = data
            self.put(name)

    def put(self, name):
        self.screen.thumbnails[name] = self.ready[name]
        self.screen.updateThumbnails(name)

    def refresh(self):
        for entry in list(self.screen.yts[0].get("entry_list", [])):
            if entry[0] in self.ready:
                self.put(entry[0])


def improve(ui, load):
    """ui: modul YouTubeUi; load(adres) -> sciezka pobranego obrazka albo ""."""
    main = getattr(ui, "YouTubeMain", None)
    if main is None or getattr(main, "paker_pictures", False) or not all(hasattr(main, n) for n in NEEDED):
        return False
    before = main.setEntryList

    def set_entries(screen):
        rows, mine = [], getattr(screen, "paker_loader", None)
        try:
            if mine is None:
                mine = screen.paker_loader = Pictures(screen, load)
            rows = mine.wanted()
        except Exception as e:
            print("[Paker] miniatury YouTube: %s" % e)
        before(screen)
        try:
            mine.refresh()
            mine.start(rows)
        except Exception as e:
            print("[Paker] miniatury YouTube: %s" % e)
    main.setEntryList = set_entries
    main.paker_pictures = True
    ui.copy = lambda value: value   # kopia uchwytu obrazka bywa pusta
    return True
