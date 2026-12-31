# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Nagrywanie strumieni i obrazki z internetu. Dziala tez po zamknieciu ekranu programu."""
from __future__ import absolute_import, unicode_literals
import hashlib
import os
import re
import struct
import threading
import time

from . import core
from .core import native, text


class Recorder(object):
    """Zapis nadawanego strumienia na dysk albo pendrive, bez przetwarzania obrazu."""
    LONGEST, SPARE = 8 * 3600, 300   # najwyzej 8 godzin i zawsze 300 MB wolnego

    def __init__(self):
        self.name, self.path, self.active, self.reason, self.stopping = "", "", False, "", False

    def start(self, name, url, ua="", ref="", radio=False, until=0):
        folder = core.record_folder()
        if self.active or not folder or core.free_mb(folder) < self.SPARE + 100:
            return False
        self.name, self.path, self.reason, self.active, self.stopping = name, "", "", True, False
        thread = threading.Thread(target=self.run, args=(folder, name, url, ua, ref, radio, until or time.time() + self.LONGEST))
        thread.daemon = True
        thread.start()
        return True

    def stop(self):
        self.stopping = True

    def run(self, folder, name, url, ua, ref, radio, until):
        response = None
        try:
            head = dict((k, v) for k, v in (("User-Agent", ua), ("Referer", ref)) if v)
            response = core.open_url(url, head, timeout=20)
            kind = text(response.headers.get("Content-Type") or "").lower() if response.headers else ""
            data = response.read(8192)
            if "mpegurl" in kind or data[:7] == b"#EXTM3U":
                self.reason = "rec_hls"
                return
            if not data or data[:1] == b"<" or "text/html" in kind:
                self.reason = "rec_fail"
                return
            ext = ".ts" if not radio else ".aac" if "aac" in kind else ".ogg" if "ogg" in kind else ".mp3"
            safe = re.sub(r'[\\/:*?"<>|\x00-\x1f\s]+', " ", name, flags=re.U).strip(" .")[:60] or "Paker"
            stamp = text(time.strftime(native("%Y-%m-%d %H-%M"), time.localtime()))
            self.path = "%s/%s %s%s" % (folder, stamp, safe, ext)
            count = 0
            with open(native(self.path), "wb") as f:
                while data and not self.stopping and time.time() < until:
                    f.write(data)
                    count += 1
                    if count % 200 == 0 and core.free_mb(folder) < self.SPARE:
                        self.reason = "rec_space"
                        break
                    data = response.read(65536)
        except (IOError, OSError, ValueError):
            self.reason = self.reason or ("" if self.path else "rec_fail")
        finally:
            if response:
                response.close()
            self.active = False


RECORDER = Recorder()
PICTURES = "/tmp/paker-obrazki"


def picture_size(data):
    """(typ, szerokosc, wysokosc) tylko dla PNG i JPG; inne formaty stare dekodery potrafia zawiesic."""
    if data[:8] == b"\x89PNG\r\n\x1a\n" and len(data) > 24:
        return (".png",) + struct.unpack(native("!II"), data[16:24])
    if data[:2] == b"\xff\xd8":
        i = 2
        while i + 9 < len(data):
            if data[i:i + 1] != b"\xff":
                return None
            mark = ord(data[i + 1:i + 2])
            if 0xC0 <= mark <= 0xCF and mark not in (0xC4, 0xC8, 0xCC):
                h, w = struct.unpack(native("!HH"), data[i + 5:i + 9])
                return ".jpg", w, h
            i += 2 + struct.unpack(native("!H"), data[i + 2:i + 4])[0]
    return None


def picture(url):
    """Pobiera logo albo okladke i oddaje sciezke; pusty napis, gdy to nie jest rozsadny obrazek."""
    base = os.path.join(PICTURES, hashlib.md5(url.encode("utf-8")).hexdigest())
    for ext in (".png", ".jpg"):
        if os.path.exists(base + ext):
            return base + ext
    response = core.open_url(url, timeout=10, tries=1)
    try:
        data = b"".join(core.chunks(response, 1024 * 1024))
    finally:
        response.close()
    size = picture_size(data)
    if not size or not (8 <= size[1] <= 1600 and 8 <= size[2] <= 2400):
        return ""
    if not os.path.isdir(PICTURES):
        os.makedirs(PICTURES)
    try:   # /tmp to pamiec RAM, trzymamy najwyzej kilkadziesiat; plik mogl juz skasowac drugi watek
        old = sorted((os.path.getmtime(os.path.join(PICTURES, f)), f) for f in os.listdir(PICTURES))
        for _t, f in old[:-60]:
            os.unlink(os.path.join(PICTURES, f))
    except OSError:
        pass
    with open(base + size[0], "wb") as f:
        f.write(data)
    return base + size[0]
