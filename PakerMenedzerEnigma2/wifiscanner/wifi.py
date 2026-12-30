# -*- coding: utf-8 -*-
# Odczyt wynikow iw/iwlist i ocena kanalow. Te same zasady co w Skanerze Wi-Fi na telefon i komputer.
from __future__ import absolute_import, division
import math
import os
import re

BANDS = ("2.4 GHz", "5 GHz", "6 GHz")


def cards(root="/sys/class/net"):
    """Karty Wi-Fi dekodera."""
    try:
        names = sorted(os.listdir(root))
    except OSError:
        return []
    out = [n for n in names if any(os.path.exists(os.path.join(root, n, x)) for x in ("wireless", "phy80211"))]
    try:
        with open("/proc/net/wireless") as f:
            out += [n for n in re.findall(r"^\s*([\w.-]+):", f.read(), re.M) if n not in out and n in names]
    except (IOError, OSError):
        pass
    return [n for n in out if re.match(r"^[\w.-]{1,15}\Z", n)]


def command(card):
    """iw podaje wiecej (szerokosc kanalu, WPA3), iwlist jest na starszych obrazach. Na koncu: z czym dekoder jest polaczony."""
    path = "PATH=$PATH:/sbin:/usr/sbin:/usr/local/sbin; "
    return (path + "ifconfig %s up 2>/dev/null; r=$(iw dev %s scan 2>/dev/null); if [ -n \"$r\" ]; then echo \"$r\"; else iwlist %s scan 2>&1; fi; "
            "echo; echo =PAKER=; iw dev %s link 2>/dev/null; iwconfig %s 2>/dev/null") % ((card,) * 5)


def channel_of(f):
    if f == 2484:
        return 14
    if 2412 <= f <= 2472:
        return (f - 2407) // 5
    if f == 5935:
        return 2
    if 5955 <= f <= 7115:
        return (f - 5950) // 5
    return (f - 5000) // 5 if 5005 <= f <= 5895 else 0


def band_of(f):
    return BANDS[0] if 2400 < f < 2500 else BANDS[1] if 5000 <= f <= 5895 else BANDS[2] if 5925 <= f <= 7125 else ""


def name_of(raw):
    """Nazwa z ucieczkami \\xc5\\x82 -> tekst."""
    raw = raw if isinstance(raw, bytes) else raw.encode("utf-8")
    raw = re.sub(br"\\x([0-9a-fA-F]{2})", lambda m: bytes(bytearray([int(m.group(1), 16)])), raw)
    value = raw.decode("utf-8", "replace")
    return "" if not value.strip("\0 ") else value.replace("\0", "")


def security(text, private):
    """(nazwa, poziom): 0 otwarta lub WEP, 1 slabe, 2 dobre, 3 najlepsze."""
    if re.search(r"\bOWE\b", text):
        return "Enhanced Open", 2
    sae, psk = re.search(r"\bSAE\b|WPA3", text), re.search(r"\bPSK\b", text)
    rsn = re.search(r"^\s*(RSN:|IE: *IEEE 802\.11i/WPA2|IE: *WPA2)", text, re.M)
    if sae:
        return ("WPA2/WPA3" if psk else "WPA3"), 3
    if rsn:
        return "WPA2", 2
    if re.search(r"^\s*(WPA:|IE: *WPA Version)", text, re.M):
        return "WPA", 1
    return ("WEP", 0) if private else ("", 0)


def net(bssid, ssid, freq, dbm, text, private, width=0, center=0):
    label, level = security(text, private)
    mode = "Wi-Fi 7" if re.search(r"EHT ", text) else "Wi-Fi 6" if re.search(r"^\s*HE (cap|PHY|op)", text, re.M | re.I) else "Wi-Fi 5" if "VHT cap" in text or "VHT operation" in text else "Wi-Fi 4" if "HT cap" in text or "HT operation" in text else ""
    return {"bssid": bssid.upper(), "ssid": name_of(ssid), "freq": freq, "channel": channel_of(freq), "band": band_of(freq), "dbm": max(-110, min(0, int(dbm))),
            "security": label, "level": level, "width": width, "center": center, "standard": mode, "connected": False}


def parse_iw(text):
    out = []
    for block in re.split(r"^BSS (?=[0-9a-f]{2}:)", text, flags=re.M)[1:]:
        f, s = re.search(r"^\s*freq: *(\d+)", block, re.M), re.search(r"^\s*signal: *(-?[\d.]+)", block, re.M)
        if not f or not s:
            continue
        ssid = re.search(r"^\s*SSID: ?(.*)$", block, re.M)
        cap = re.search(r"^\s*capability:.*$", block, re.M)
        freq, width, center = int(f.group(1)), 20, 0
        if re.search(r"secondary channel offset: *(above|below)", block):
            width = 40
            center = freq + (10 if "offset: above" in re.sub(r": +", ": ", block) else -10)
        vht = re.search(r"VHT operation:(.*?)(?:^\t\S|\Z)", block, re.S | re.M)
        wide = re.search(r"channel width: *(\d)", vht.group(1)) if vht else None
        if wide and wide.group(1) in "123":
            c1, c2 = [int(x.group(1)) if x else 0 for x in (re.search(r"center freq segment %d: *(\d+)" % n, vht.group(1)) for n in (1, 2))]
            width = 160 if wide.group(1) == "2" or c2 and abs(c2 - c1) == 8 else 80
            center = 5000 + 5 * (c2 if width == 160 and c2 else c1) if c1 else 0
        out.append(net(block[:17], ssid.group(1) if ssid else "", freq, float(s.group(1)), block, bool(cap and "Privacy" in cap.group(0)), width, center))
    return out


def parse_iwlist(text):
    out = []
    for block in re.split(r"^\s*Cell \d+ - ", text, flags=re.M)[1:]:
        b = re.search(r"Address: *((?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2})", block)
        f = re.search(r"Frequency[:=] *([\d.]+) *GHz", block)
        c = re.search(r"Channel[:= ]*(\d+)", block)
        if not b or not (f or c):
            continue
        n = int(c.group(1)) if c else 0
        freq = int(round(float(f.group(1)) * 1000)) if f else 2484 if n == 14 else 2407 + 5 * n if n < 14 else 5000 + 5 * n
        s = re.search(r"Signal level[=:] *(-\d+) *(?:dBm)?", block)
        p = re.search(r"Signal level[=:] *(\d+)(?:/(\d+))?", block) or re.search(r"Quality[=:] *(\d+)(?:/(\d+))?", block)
        dbm = int(s.group(1)) if s else -100 + 50.0 * int(p.group(1)) / (int(p.group(2) or 100) or 100) if p else -100
        ssid = re.search(r'ESSID: *"(.*)"', block)
        out.append(net(b.group(1), ssid.group(1) if ssid else "", freq, dbm, block, "Encryption key:on" in block))
    return out


def parse(text):
    """(sieci, czy skan sie udal)"""
    text = text.decode("utf-8", "replace") if isinstance(text, bytes) else text
    scan, _sep, link = text.partition("=PAKER=")
    nets = parse_iw(scan) or parse_iwlist(scan)
    here = re.search(r"(?:Connected to|Access Point:) *((?:[0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2})", link)
    best = {}
    for n in nets:
        n["connected"] = bool(here) and here.group(1).upper() == n["bssid"]
        if n["channel"] and (n["bssid"] not in best or best[n["bssid"]]["dbm"] < n["dbm"]):
            best[n["bssid"]] = n
    good = bool(best) or bool(re.search(r"No scan results", scan))
    return sorted(best.values(), key=lambda n: (not n["connected"], -n["dbm"], n["bssid"])), good


def distance(dbm, freq):
    """Szacunek dla otwartej przestrzeni; sciany mocno go zmieniaja."""
    return max(1, int(round(math.pow(10, (27.55 - 20 * math.log10(freq) + abs(dbm)) / 20)))) if freq else 0


def quality(dbm):
    return 0 if dbm >= -67 else 1 if dbm >= -78 else 2


def bars(dbm):
    return 4 if dbm >= -60 else 3 if dbm >= -67 else 2 if dbm >= -78 else 1


def block_of(ch, width, band):
    step = max(1, (width or 20) // 20) * 4
    base = 1 if band == BANDS[2] else 149 if ch >= 149 else 100 if ch >= 100 else 36
    return base + (ch - base) // step * step


def freq_of(ch, band):
    return 5950 + ch * 5 if band == BANDS[2] else 2484 if ch == 14 else 2407 + ch * 5 if band == BANDS[0] else 5000 + ch * 5


def loads(nets, band):
    """[(kanal, obciazenie %, ile sieci)]"""
    mine = [n for n in nets if n["band"] == band]
    chans = list(range(1, 14)) if band == BANDS[0] else list(range(36, 65, 4)) + list(range(100, 145, 4)) + [149, 153, 157, 161, 165] if band == BANDS[1] else []
    out = []
    for ch in sorted(set(chans + [n["channel"] for n in mine])):
        total, count = 0.0, 0
        for n in mine:
            power = max(0.0, min(1.0, (n["dbm"] + 95) / 50.0))
            if band == BANDS[0]:
                reach = 2 if n["width"] > 20 else 0
                d = abs(ch - n["channel"])
                part = 0.0 if d >= 4 + reach else 1 - d / float(5 + reach)
            elif n["center"] and n["width"]:
                part = 1.0 if abs(freq_of(ch, band) - n["center"]) < n["width"] / 2.0 else 0.0
            else:
                part = 1.0 if block_of(ch, n["width"], band) == block_of(n["channel"], n["width"], band) else 0.0
            if part and power:
                total += part * power
                count += 1
        out.append((ch, int(round(100 * (1 - math.exp(-total / 1.2)))), count))
    return out


def best(nets, band):
    if not any(n["band"] == band for n in nets):
        return None
    used = set(n["channel"] for n in nets if n["band"] == band)
    ok = (1, 6, 11) if band == BANDS[0] else (36, 40, 44, 48) if band == BANDS[1] else used
    rows = [r for r in loads(nets, band) if r[0] in ok]
    return min(rows, key=lambda r: (r[1], r[2], r[0])) if rows else None
