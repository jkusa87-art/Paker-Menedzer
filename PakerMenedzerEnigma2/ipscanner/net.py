# -*- coding: utf-8 -*-
# Skanowanie sieci lokalnej bez dodatkowych programow.
from __future__ import absolute_import
import fcntl
import os
import re
import socket
import struct
import threading
import time

PORTS = ((21, "FTP"), (22, "SSH"), (23, "Telnet"), (53, "DNS"), (80, "WWW"), (139, "NetBIOS"), (443, "HTTPS"), (445, "SMB"),
         (554, "RTSP"), (631, "IPP"), (1883, "MQTT"), (3389, "RDP"), (5000, "UPnP/NAS"), (8001, "Enigma2 stream"), (8006, "Proxmox"),
         (8080, "WWW"), (8123, "Home Assistant"), (9100, "RAW print"))


def to_int(ip):
    return struct.unpack("!I", socket.inet_aton(ip))[0]


def to_ip(n):
    return socket.inet_ntoa(struct.pack("!I", n))


def own():
    """(interfejs, ip, maska, mac) karty z brama domyslna, a bez bramy - pierwszej czynnej."""
    names = []
    try:
        with open("/proc/net/route") as f:
            names = [x.split()[0] for x in f if len(x.split()) > 2 and x.split()[1] == "00000000"]
    except (IOError, OSError):
        pass
    names += [n for n in sorted(os.listdir("/sys/class/net")) if n not in names and n != "lo"]
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        for n in names:
            try:
                req = struct.pack("256s", n.encode("ascii")[:15])
                ip = socket.inet_ntoa(fcntl.ioctl(s.fileno(), 0x8915, req)[20:24])
                mask = socket.inet_ntoa(fcntl.ioctl(s.fileno(), 0x891b, req)[20:24])
                with open("/sys/class/net/%s/address" % n) as f:
                    return n, ip, mask, f.read().strip().upper()
            except (IOError, OSError):
                continue
    finally:
        s.close()
    return None


def hosts(ip, mask):
    """Adresy do sprawdzenia; duze sieci zawezamy do /24 wokol dekodera."""
    m = to_int(mask) | 0xffffff00
    first = to_int(ip) & m
    last = first | (~m & 0xffffffff)
    return [to_ip(n) for n in range(first + 1, last)]


def arp(path="/proc/net/arp", dev=None):
    out = {}
    try:
        with open(path) as f:
            for line in f.readlines()[1:]:
                p = line.split()
                if len(p) >= 6 and int(p[2], 16) & 2 and p[3] != "00:00:00:00:00:00" and (dev is None or p[5] == dev):
                    out[p[0]] = p[3].upper()
    except (IOError, OSError, ValueError):
        pass
    return out


def netbios(ip, timeout=1.0):
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.settimeout(timeout)
    try:
        s.sendto(struct.pack("!HHHHHH", 0x504b, 0, 1, 0, 0, 0) + b"\x20CK" + b"A" * 30 + b"\x00" + struct.pack("!HH", 0x21, 1), (ip, 137))
        return netbios_name(s.recv(1024))
    except (socket.error, OSError):
        return ""
    finally:
        s.close()


def netbios_name(d):
    if len(d) < 57:
        return ""
    for i in range(struct.unpack("B", d[56:57])[0]):
        r = d[57 + i * 18:75 + i * 18]
        if len(r) == 18 and r[15:16] == b"\x00" and not struct.unpack("!H", r[16:18])[0] & 0x8000:
            return r[:15].decode("ascii", "replace").strip()
    return ""


def name(ip):
    try:
        n = socket.gethostbyaddr(ip)[0]
        if n and n != ip:
            return re.sub(r"\.(home|lan|local|localdomain|fritz\.box)$", "", n)
    except (socket.error, OSError):
        pass
    return netbios(ip)


def scan(task):
    """Pakiet UDP do kazdego adresu zmusza system do zapytania ARP, a na ARP odpowiada kazde urzadzenie, takze za zapora."""
    me = own()
    if not me:
        return False
    dev, ip, mask, mac = me
    found = {ip: mac}
    task.emit((ip, mac, None))
    targets = [h for h in hosts(ip, mask) if h != ip]

    def ask(h):
        try:
            found_name = name(h)
        except Exception:
            found_name = ""
        task.emit((h, found[h], found_name))

    def collect():
        for h, m in arp(dev=dev).items():
            if h in wanted and h not in found:
                found[h] = m
                task.emit((h, m, None))
                t = threading.Thread(target=ask, args=(h,))
                t.daemon = True
                t.start()
                threads.append(t)

    wanted, threads = set(targets), []
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.setblocking(False)
    try:
        for _round in range(2):  # drugi raz: urzadzenia uspione na Wi-Fi
            for i, h in enumerate(targets):
                if task.cancelled:
                    return True
                if h not in found:
                    try:
                        s.sendto(b"\x00", (h, 9))
                    except (socket.error, OSError):
                        pass
                if i % 16 == 15:
                    time.sleep(0.05)
                    collect()
            for _i in range(6):
                time.sleep(0.25)
                collect()
    finally:
        s.close()
    end = time.time() + 6
    for t in threads:
        t.join(max(0, end - time.time()))
    return True


def open_ports(ip, timeout=1.0):
    out = []

    def probe(port, label):
        s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        s.settimeout(timeout)
        try:
            if s.connect_ex((ip, port)) == 0:
                out.append((port, label))
        except (socket.error, OSError):
            pass
        finally:
            s.close()
    threads = [threading.Thread(target=probe, args=p) for p in PORTS]
    for t in threads:
        t.daemon = True
        t.start()
    for t in threads:
        t.join(timeout + 1)
    return sorted(out)


def magic(mac):
    return b"\xff" * 6 + bytes(bytearray(int(x, 16) for x in mac.split(":"))) * 16


def wake(mac, ip, mask):
    m = to_int(mask)
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        s.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
        for target in ("255.255.255.255", to_ip(to_int(ip) & m | (~m & 0xffffffff))):
            s.sendto(magic(mac), (target, 9))
    finally:
        s.close()
