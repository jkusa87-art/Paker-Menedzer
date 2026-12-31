# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Formularz konta: wszystkie pola naraz na jednym ekranie (Xtream Codes: adres, login, haslo; Stalker: adres, MAC)."""
from __future__ import absolute_import, unicode_literals

from Components.ActionMap import ActionMap
from Screens.Screen import Screen
from Screens.VirtualKeyBoard import VirtualKeyBoard

from .board import CARD, MUTED, WHITE, BLUE, Page
from .core import native, text


class PakerForm(Screen):
    """fields: [(podpis, wartosc poczatkowa)]; check(wartosci) oddaje "" albo opis bledu; zamyka sie z lista wartosci albo None."""

    def __init__(self, session, title, fields, check, words):
        p = self.page = Page(self, native(title), BLUE)
        p.head(right=False)
        self.fields, self.check, self.words = [f[0] for f in fields], check, words
        self.typed, self.at = [f[1] for f in fields], 0
        for i in range(len(fields)):
            y = 96 + i * 124
            p.label("cap%d" % i, 190, y, 900, 32, 20, MUTED)
            p.pic("box%d" % i, 190, y + 36, 900, 64, 1)
            p.label("val%d" % i, 214, y + 44, 852, 48, 24, WHITE, CARD)
        p.label("note", 190, 486, 900, 80, 20, MUTED, valign="top")
        p.keys()
        self.skin = p.xml()
        Screen.__init__(self, session)
        p.create()
        self["actions"] = ActionMap([native(c) for c in ("OkCancelActions", "ColorActions", "DirectionActions")], {
            "ok": self.edit, "cancel": self.leave, "red": self.leave, "green": self.save, "up": self.up, "down": self.down}, -1)
        self.onLayoutFinish.append(self.begin)

    def begin(self):
        for i, name in enumerate(self.fields):
            self["cap%d" % i].setText(native(name))
        self["red"].setText(native(self.words["close"]))
        self["green"].setText(native(self.words["save"]))
        self["note"].setText(native(self.words["hint"]))
        self.draw()

    def draw(self):
        for i, value in enumerate(self.typed):
            self.page.put("box%d" % i, "field-on" if i == self.at else "field")
            self["val%d" % i].setText(native(value[-60:]))

    def up(self):
        self.at = max(0, self.at - 1)
        self.draw()

    def down(self):
        self.at = min(len(self.fields) - 1, self.at + 1)
        self.draw()

    def leave(self):
        self.close(None)

    def edit(self):
        self.session.openWithCallback(self.edited, VirtualKeyBoard, title=native(self.fields[self.at]), text=native(self.typed[self.at]))

    def edited(self, value):
        if value is not None:
            self.typed[self.at] = text(value).strip()
            self["note"].setText(native(self.words["hint"]))
            self.down()   # od razu nastepne pole

    def save(self):
        problem = self.check(self.typed)
        if problem:
            self["note"].setText(native(problem))
        else:
            self.close(self.typed)
