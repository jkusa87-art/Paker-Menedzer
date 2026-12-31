# -*- coding: utf-8 -*-
# SPDX-License-Identifier: GPL-3.0-or-later
"""Okno z polami i klawiatura "Paker" pod spodem, taka sama jak w naszych programach na Android TV (paker-pilot.js).
Wszystko na jednym ekranie: jedno pole (szukanie, adres, PIN) albo kilka (Xtream Codes: adres, login, haslo)."""
from __future__ import absolute_import, division, unicode_literals

from Components.ActionMap import ActionMap, NumberActionMap
from Screens.Screen import Screen

from .board import BG, CARD, DARK, MUTED, ORANGE, WHITE, Page
from .paker import lang, native

# spacja, wyczysc, szukaj, gotowe, dalej, zamknij, zapisz, podpowiedz, usun znak
WORDS = {"pl": ["Spacja", "Wyczyść", "Szukaj", "Gotowe", "Dalej", "Zamknij", "Zapisz", "Strzałką w górę przejdziesz do pól: tam lewo i prawo przesuwa kursor, a OK wraca do klawiatury. Pole zmienisz też CH+ i CH-.", "Usuń znak"], "en": ["Space", "Clear", "Search", "Done", "Next", "Close", "Save", "Press up to reach the fields: left and right move the cursor there, OK returns to the keyboard. CH+ and CH- also change the field.", "Delete character"], "de": ["Leerzeichen", "Leeren", "Suchen", "Fertig", "Weiter", "Schließen", "Speichern", "Mit der Pfeiltaste nach oben zu den Feldern: links und rechts bewegen den Cursor, OK kehrt zur Tastatur zurück. CH+ und CH- wechseln das Feld.", "Zeichen löschen"], "fr": ["Espace", "Effacer", "Rechercher", "OK", "Suivant", "Fermer", "Enregistrer", "Flèche haut pour aller aux champs : gauche et droite déplacent le curseur, OK revient au clavier. CH+ et CH- changent aussi de champ.", "Effacer un caractère"], "es": ["Espacio", "Borrar", "Buscar", "Listo", "Siguiente", "Cerrar", "Guardar", "Flecha arriba para ir a los campos: izquierda y derecha mueven el cursor, OK vuelve al teclado. CH+ y CH- también cambian de campo.", "Borrar carácter"], "it": ["Spazio", "Cancella", "Cerca", "Fine", "Avanti", "Chiudi", "Salva", "Freccia su per andare ai campi: sinistra e destra spostano il cursore, OK torna alla tastiera. Anche CH+ e CH- cambiano campo.", "Cancella carattere"], "pt": ["Espaço", "Limpar", "Pesquisar", "Concluir", "Seguinte", "Fechar", "Guardar", "Seta para cima para ir aos campos: esquerda e direita movem o cursor, OK volta ao teclado. CH+ e CH- também mudam de campo.", "Apagar carácter"], "nl": ["Spatie", "Wissen", "Zoeken", "Klaar", "Volgende", "Sluiten", "Opslaan", "Pijl omhoog naar de velden: links en rechts verplaatsen de cursor, OK keert terug naar het toetsenbord. CH+ en CH- wisselen ook van veld.", "Teken wissen"], "cs": ["Mezera", "Vymazat", "Hledat", "Hotovo", "Další", "Zavřít", "Uložit", "Šipkou nahoru přejdete k polím: vlevo a vpravo posouvá kurzor, OK se vrátí na klávesnici. Pole mění i CH+ a CH-.", "Smazat znak"], "sk": ["Medzera", "Vymazať", "Hľadať", "Hotovo", "Ďalej", "Zavrieť", "Uložiť", "Šípkou nahor prejdete k poliam: vľavo a vpravo posúva kurzor, OK sa vráti na klávesnicu. Pole mení aj CH+ a CH-.", "Zmazať znak"], "uk": ["Пробіл", "Очистити", "Шукати", "Готово", "Далі", "Закрити", "Зберегти", "Стрілка вгору веде до полів: вліво і вправо рухають курсор, OK повертає до клавіатури. Поле змінюють також CH+ і CH-.", "Стерти символ"], "ru": ["Пробел", "Очистить", "Найти", "Готово", "Далее", "Закрыть", "Сохранить", "Стрелка вверх ведёт к полям: влево и вправо двигают курсор, OK возвращает к клавиатуре. Поле меняют также CH+ и CH-.", "Стереть символ"], "tr": ["Boşluk", "Temizle", "Ara", "Bitti", "İleri", "Kapat", "Kaydet", "Yukarı okla alanlara geçin: sol ve sağ imleci taşır, OK klavyeye döner. CH+ ve CH- de alanı değiştirir.", "Karakter sil"], "zh": ["空格", "清除", "搜索", "完成", "下一项", "关闭", "保存", "按上键进入字段：左右键移动光标，OK 返回键盘。CH+ 和 CH- 也可切换字段。", "删除字符"]}
MORE = {"pl": "ąćęłńóśźż", "de": "äöüß", "fr": "àâæçéèêëîïôœùûüÿ", "es": "áéíñóúü¿¡", "it": "àèéìòù", "pt": "áâãàçéêíóôõú", "nl": "áéëïóöü", "cs": "áčďéěíňóřšťúůýž", "sk": "áäčďéíĺľňóôŕšťúýž", "tr": "çğıöşü"}   # znaki narodowe w pasku nad literami
QWERTY = {"": "qwertyuiop|asdfghjkl|zxcvbnm", "de": "qwertzuiop|asdfghjkl|yxcvbnm", "cs": "qwertzuiop|asdfghjkl|yxcvbnm", "sk": "qwertzuiop|asdfghjkl|yxcvbnm", "fr": "azertyuiop|qsdfghjklm|wxcvbn"}
CYRILLIC = {"ru": "йцукенгшщзхъ|фывапролджэё|ячсмитьбю", "uk": "йцукенгшщзхї|фівапролджєґ|ячсмитьбю"}
NUM = ("1234567890", "@#$&_-()=%", "\"*':/!?+")
SYM = ("~`|^[]{}<>", "€£§°;\\„”«»", "–…¿¡•×÷")
KEY, LIT = "#0023314f", "#00ffffff"
SLOTS, STRIP, TOP, HIGH = 12, 16, 310, 58


def text(value):
    return value if isinstance(value, type("")) else value.decode("utf-8", "replace") if isinstance(value, bytes) else "%s" % value


class PakerForm(Screen):
    """fields: [(podpis, wartosc, rodzaj)], rodzaj: text, url, pin; check(wartosci) oddaje "" albo opis bledu. Zamyka sie z lista wartosci albo None."""

    def __init__(self, session, title, fields, check=None, search=False):
        p = self.page = Page(self, native(title), ORANGE)
        self.names, self.kinds = [text(f[0]) for f in fields], [f[2] for f in fields]
        self.typed, self.at, self.caret = [text(f[1]) for f in fields], 0, 0   # caret: miejsce kursora w polu
        self.check, self.search = check, search
        self.code = lang() if lang() in WORDS else "en"
        self.words = WORDS[self.code]
        self.wide = 24 if self.code in CYRILLIC else 20   # szerokosc klawiatury w polowkach klawisza
        self.unit, self.kit = (38, "kc") if self.wide == 24 else (46, "kl")
        self.left = (1280 - self.wide * self.unit) // 2
        p.head(right=False)
        many = len(fields) > 1
        for i in range(len(fields)):
            y = 84 + i * 58 if len(fields) > 2 else 108 + i * 66
            if many:
                p.label("cap%d" % i, 180, y, 230, 50, 19, MUTED)
            p.pic("box%d" % i, 420 if many else 180, y, 680 if many else 920, 50, 1)
            p.label("val%d" % i, 436 if many else 196, y + 6, 648 if many else 888, 38, 21, WHITE, CARD)
        for i in range(STRIP):
            for n, fg, bg in (("st", MUTED, BG), ("so", DARK, LIT)):
                p.label("%s%d" % (n, i), 180, TOP - 44, 56, 36, 21, fg, bg, "center")
        for r in range(4):
            for i in range(SLOTS):
                n = "%d_%d" % (r, i)
                p.pic("kb" + n, self.left, TOP + r * HIGH, 2 * self.unit - 6, HIGH - 6, 1)
                for kind, fg, bg in (("kt", WHITE, KEY), ("ko", DARK, LIT)):
                    p.label(kind + n, self.left, TOP + r * HIGH + 8, 60, 36, 24, fg, bg, "center")
        p.label("kgo", 0, TOP + 3 * HIGH + 8, 60, 36, 19, DARK, ORANGE, "center")
        p.label("note", 180, 546, 920, 56, 18, MUTED, halign="center")
        p.keys()
        self.skin = p.xml()
        Screen.__init__(self, session)
        p.create()
        self["actions"] = ActionMap([native(c) for c in ("OkCancelActions", "ColorActions", "DirectionActions", "ChannelSelectBaseActions")], {
            "ok": self.press, "cancel": self.leave, "red": self.leave, "green": self.save, "yellow": self.erase, "blue": self.wipe,
            "up": self.up, "down": self.down, "left": self.left_key, "right": self.right_key,
            "upRepeated": self.up, "downRepeated": self.down, "leftRepeated": self.left_key, "rightRepeated": self.right_key,
            "nextBouquet": self.field_up, "prevBouquet": self.field_down}, -1)
        self["numbers"] = NumberActionMap([native("NumberActions")], dict((native("%d" % i), self.digit) for i in range(10)), -1)
        self.plane, self.big, self.rows, self.row, self.col, self.ready = "", 0, [], 2, 0, False
        self.onLayoutFinish.append(self.begin)

    def begin(self):
        self.ready = True
        for i, name in enumerate(self.names):
            if len(self.names) > 1:
                self["cap%d" % i].setText(native(name))
        for name, word in (("red", self.words[5]), ("green", self.words[2 if self.search else 6]), ("yellow", self.words[8]), ("blue", self.words[1]), ("note", self.words[7])):
            self[name].setText(native(word))
        self.pick_field(0)

    # klawisze na ekranie: kazdy to (id, napis, szerokosc, poczatek), liczone w polowkach klawisza ------------------
    def layout(self):
        def row(keys, start):
            out = []
            for key, label, width in keys:
                out.append((key, label, width, start))
                start += width
            return out
        letters, kind, w = self.plane in ("abc", "cyr"), self.kinds[self.at], self.wide
        lines = NUM if self.plane == "num" else SYM if self.plane == "sym" else (CYRILLIC[self.code] if self.plane == "cyr" else QWERTY.get(self.code, QWERTY[""])).split("|")
        strip = ["@", ".com", ".%s" % {"en": "net", "cs": "cz", "uk": "ua", "zh": "cn"}.get(self.code, self.code), "www.", ":8080", "/", "-", "_"] if kind == "url" else list("" if kind == "pin" else MORE.get(self.code, "-'!?:()"))
        rows = [[("c" + c, self.upper(c), 1, i) for i, c in enumerate(strip[:STRIP])]]
        for i, line in enumerate(lines):
            keys = [("c" + c, self.upper(c), 2) for c in line]
            side = min((w - 2 * len(line)) // 2, 3)
            if i == 2:
                keys = [("up", "", side) if letters else ("set", self.next_name(), side)] + keys + [("del", "", side)]
            rows.append(row(keys, (w - sum(k[2] for k in keys)) // 2))
        last = self.at == len(self.names) - 1
        go = self.words[2] if self.search else self.words[3] if last else self.words[4]
        rows.append(row([("set", self.next_name(), 2) if letters else ("abc", "абв" if self.code in CYRILLIC else "abc", 2), ("c@", "@", 2), ("c,", ",", 2),
                         ("c ", "Paker", w - 16), ("c.", ".", 2), ("left", "", 2), ("right", "", 2), ("go", go, 4)], 0))
        return rows

    def planes(self):
        return (["cyr"] if self.code in CYRILLIC else []) + ["abc", "num", "sym"]

    def next_plane(self):
        all_ = self.planes()
        return all_[(all_.index(self.plane) + 1) % len(all_)]

    def next_name(self):
        return {"cyr": "абв", "abc": "abc", "num": "123", "sym": "{&="}[self.next_plane()]

    def upper(self, c):
        if not self.big or len(c) > 1 or c == "ß":
            return c
        return "İ" if c == "i" and self.code == "tr" else c.upper()

    def keep_place(self, before):
        """Po zmianie strony zostajemy w tym samym miejscu klawiatury."""
        row = self.rows[self.row]
        if row:
            self.col = min(range(len(row)), key=lambda i: abs(row[i][3] + row[i][2] / 2.0 - before))

    def middle(self):
        """Srodek zaznaczonego klawisza w polowkach klawisza; pasek na gorze ma wlasny podzial."""
        key = self.rows[self.row][self.col]
        return (key[3] + .5) * self.wide / len(self.rows[0]) if self.row == 0 else key[3] + key[2] / 2.0

    def draw(self):
        if not self.ready:
            return
        page = self.page
        self.rows = self.layout()
        if self.row >= 0:   # -1: pilot jest w polu, a nie na klawiaturze
            if not self.rows[self.row]:
                self.row = 1
            self.col = min(self.col, len(self.rows[self.row]) - 1)
        many = len(self.names) > 1
        for i, value in enumerate(self.typed):
            on = i == self.at
            page.put("box%d" % i, ("one" if not many else "field") + ("-on" if on else ""))
            shown, fits = "*" * len(value) if self.kinds[i] == "pin" else value, 50 if many else 70
            if on:
                shown = shown[:self.caret] + "|" + shown[self.caret:]
                first = max(0, min(self.caret - fits + 8, len(shown) - fits))   # dlugi tekst przesuwa sie razem z kursorem
            else:
                first = max(0, len(shown) - fits)
            self["val%d" % i].setText(native(shown[first:first + fits]))
        strip = self.rows[0]
        size = self.wide * self.unit / float(max(8, len(strip)))
        for i in range(STRIP):
            on = self.row == 0 and self.col == i
            for n, lit in (("st", False), ("so", True)):
                if i < len(strip):
                    page.place("%s%d" % (n, i), self.left + (self.wide * self.unit - size * len(strip)) / 2 + i * size, TOP - 44, size - 4, 36)
                page.write("%s%d" % (n, i), strip[i][1] if i < len(strip) else "", i < len(strip) and on == lit)
        for r, row in enumerate(self.rows[1:]):
            for i in range(SLOTS):
                self.draw_key(r, i, row[i] if i < len(row) else None, self.row == r + 1 and self.col == i)

    def draw_key(self, r, i, key, on):
        page, n = self.page, "%d_%d" % (r, i)
        if key is None:
            page.put("kb" + n, "")
            page.see("kt" + n, False)
            page.see("ko" + n, False)
            return
        name, label, width, start = key
        x, y, w = self.left + start * self.unit, TOP + r * HIGH, width * self.unit - 6
        art = "%s%d" % (self.kit, width) + ("-" + name if name in ("up", "del", "go", "left", "right") else "") + ("-on" if on else "-lit" if name == "up" and self.big else "")
        page.place("kb" + n, x, y, w, HIGH - 6)
        page.put("kb" + n, art)
        for kind in ("kt", "ko"):
            if label:
                page.place(kind + n, x + 6, y + 8, w - 12, 36)
        page.write("kt" + n, label, bool(label) and not on and name != "go")
        page.write("ko" + n, label, bool(label) and on)
        if name == "go":
            page.place("kgo", x + 6, y + 8, w - 12, 36)
            page.write("kgo", label, not on)

    # pilot ---------------------------------------------------------------------------------------------------
    def move(self, by):
        self.caret = max(0, min(len(self.typed[self.at]), self.caret + by))
        self.draw()

    def side(self, by):
        if self.row < 0:
            self.move(by)
            return
        self.col = (self.col + by) % len(self.rows[self.row])
        self.draw()

    def left_key(self):
        self.side(-1)

    def right_key(self):
        self.side(1)

    def climb(self, by):
        if self.row < 0:   # w polach: gora i dol zmienia pole, a z ostatniego schodzi na klawiature
            if by > 0 and self.at == len(self.names) - 1:
                self.pick_field(self.at, self.caret)
            elif 0 <= self.at + by:
                self.pick_field(self.at + by)
                self.row = -1
                self.draw()
            return
        at, row = self.middle(), self.row + by
        if row == 0 and not self.rows[0]:
            row = -1
        if row < 0:
            self.row = -1
            self.draw()
            return
        if row >= len(self.rows):
            return
        self.row = row
        if row == 0:
            self.col = max(0, min(len(self.rows[0]) - 1, int(at * len(self.rows[0]) / self.wide)))
        else:
            self.keep_place(at)
        self.draw()

    def up(self):
        self.climb(-1)

    def down(self):
        self.climb(1)

    def pick_field(self, i, caret=None):
        self.at = max(0, min(len(self.names) - 1, i))
        self.caret = len(self.typed[self.at]) if caret is None else caret
        self.big = 0
        self.plane = "num" if self.kinds[self.at] == "pin" else self.planes()[0] if self.kinds[self.at] != "url" else "abc"
        self.row, self.col = 1 if self.plane == "num" else 2, 0
        self.draw()

    def field_up(self):
        self.pick_field(self.at - 1)

    def field_down(self):
        self.pick_field(self.at + 1)

    def insert(self, value):
        now = self.typed[self.at]
        self.typed[self.at] = now[:self.caret] + value + now[self.caret:]
        self.move(len(value))

    def digit(self, number):
        self.insert("%d" % number)

    def erase(self):
        now = self.typed[self.at]
        if self.caret:
            self.typed[self.at] = now[:self.caret - 1] + now[self.caret:]
            self.move(-1)

    def wipe(self):
        self.typed[self.at], self.caret = "", 0
        self.draw()

    def press(self):
        if self.row < 0:   # OK w polu: piszemy w tym miejscu
            self.pick_field(self.at, self.caret)
            return
        name = self.rows[self.row][self.col][0]
        if name == "up":   # raz: jedna wielka litera, dwa razy: wszystkie
            self.big = (self.big + 1) % 3
            self.draw()
        elif name == "del":
            self.erase()
        elif name in ("left", "right"):
            self.move(-1 if name == "left" else 1)
        elif name in ("set", "abc"):
            at = self.middle()
            self.plane, self.big = self.planes()[0] if name == "abc" else self.next_plane(), 0
            self.rows = self.layout()
            self.keep_place(at)
            self.draw()
        elif name == "go":
            self.field_down() if self.at < len(self.names) - 1 else self.save()
        else:
            value = self.upper(name[1:])
            if self.big == 1:
                self.big = 0
            self.insert(value)

    def leave(self):
        self.close(None)

    def save(self):
        out = [v.strip() for v in self.typed]
        problem = self.check(out) if self.check else ""
        if problem:
            self["note"].setText(native(problem))
        else:
            self.close(out)
