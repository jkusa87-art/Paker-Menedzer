# -*- coding: utf-8 -*-
# Pasek na dole ekranu: inne programy Paker na zmiane, tak samo jak w programach na telefon i komputer (banners.json na stronie).
# Na dekoderze niczego nie otwiera. banner_data.py i ui/ad-*.png robi build.py.
from __future__ import absolute_import
import os

from Components.Label import Label
from Components.Pixmap import Pixmap
from Tools.LoadPixmap import LoadPixmap

from .banner_data import ADS
from .paker import esc, make_timer, native, pick

BACK, TEXT, ORANGE, DARK, LINE = "#0018263f", "#00e8eef8", "#00f08a24", "#00110b04", "#002a3a57"
UI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ui")
TOP = 668   # wysokosc 52 z 720
SEE = {"pl": "Zobacz na PakerSoft.com", "en": "See on PakerSoft.com", "de": "Auf PakerSoft.com ansehen", "fr": "Voir sur PakerSoft.com", "es": "Ver en PakerSoft.com", "it": "Vedi su PakerSoft.com", "pt": "Ver em PakerSoft.com", "nl": "Bekijk op PakerSoft.com", "cs": "Zobrazit na PakerSoft.com", "sk": "Zobraziť na PakerSoft.com", "uk": "Переглянути на PakerSoft.com", "ru": "Открыть на PakerSoft.com", "tr": "PakerSoft.com’da gör", "zh": "在 PakerSoft.com 查看"}


def size_of(k):
    return "fhd" if k >= 1.4 else "hd"


def xml(k):
    def at(x, y, w, h):
        return 'position="%d,%d" size="%d,%d"' % tuple(int(round(v * k)) for v in (x, y, w, h))
    label = '<widget name="%s" %s font="Regular;%d" foregroundColor="%s" backgroundColor="%s" valign="center" halign="%s" zPosition="%d"/>'
    return "".join((
        '<eLabel %s backgroundColor="%s" zPosition="-1"/><eLabel %s backgroundColor="%s" zPosition="0"/>' % (at(0, TOP, 1280, 52), BACK, at(0, TOP, 1280, 1), LINE),
        '<widget name="ad_icon" %s zPosition="2" alphatest="on" scale="1"/>' % at(36, TOP + 5, 42, 42),
        label % ("ad_text", at(92, TOP + 4, 830, 44), max(10, int(round(20 * k))), TEXT, BACK, "left", 2),
        '<widget name="ad_pill" %s zPosition="1" alphatest="on" scale="1" pixmap="%s"/>' % (at(944, TOP + 8, 300, 36), esc(os.path.join(UI, "ad-pill-%s.png" % size_of(k)))),
        label % ("ad_more", at(960, TOP + 11, 268, 30), max(10, int(round(17 * k))), DARK, ORANGE, "center", 2)))


class Banner(object):
    def __init__(self, screen, k):
        self.screen, self.size, self.at = screen, size_of(k), 0
        for name in ("ad_text", "ad_more"):
            screen[name] = Label("")
        for name in ("ad_icon", "ad_pill"):
            screen[name] = Pixmap()
        self.timer = make_timer(self, self.turn)
        screen.onLayoutFinish.append(self.start)
        screen.onClose.append(self.timer.stop)

    def start(self):
        self.screen["ad_more"].setText(pick(SEE))
        self.turn()
        self.timer.start(10000, False)

    def turn(self):
        ad = ADS[self.at % len(ADS)]
        self.at += 1
        from .paker import lang
        text = native(ad["text"].get(lang(), ""))   # bez podstawiania angielskiego: haslo moglo byc za dlugie
        self.screen["ad_text"].setText(pick(ad["title"]) + ("  -  " + text if text else ""))
        icon = self.screen["ad_icon"]
        picture = LoadPixmap(native(os.path.join(UI, "ad-%s-%s.png" % (ad["id"], self.size)))) if getattr(icon, "instance", None) else None
        if picture is None:
            icon.hide()
        else:
            icon.instance.setPixmap(picture)
            icon.show()
