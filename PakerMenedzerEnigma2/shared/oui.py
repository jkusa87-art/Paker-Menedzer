# -*- coding: utf-8 -*-
# Producent urzadzenia z adresu MAC (ta sama lista IEEE co w skanerach na telefon i komputer).
from __future__ import absolute_import
import gzip
import os

DATA = {}


def table():
    if "raw" not in DATA:
        try:
            f = gzip.open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "oui.gz"), "rb")
            try:
                DATA["raw"] = f.read()
            finally:
                f.close()
        except (IOError, OSError):
            DATA["raw"] = b""
    return DATA["raw"]


def private(mac):
    """Adres losowy albo nadany recznie, np. telefon z ochrona prywatnosci."""
    try:
        return bool(int(mac[:2], 16) & 2)
    except ValueError:
        return False


def vendor(mac):
    if not mac or private(mac):
        return ""
    raw, key = table(), b"\n" + mac.replace(":", "")[:6].upper().encode("ascii") + b";"
    i = raw.find(key)
    return raw[i + 8:raw.find(b"\n", i + 8)].decode("utf-8", "replace").strip() if i >= 0 else ""


def free():
    DATA.clear()
