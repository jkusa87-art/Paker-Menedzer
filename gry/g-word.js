'use strict';
const PLET = 'AĄBCĆDEĘFGHIJKLŁMNŃOÓPRSŚTUWYZŹŻ'.split('');
const WORDS_H = ('KOMPUTER KLAWIATURA MONITOR DRUKARKA SAMOCHÓD ROWER LOKOMOTYWA SAMOLOT OKRĘT PLECAK WALIZKA PARASOL ZEGAREK TELEFON TELEWIZOR LODÓWKA PRALKA ODKURZACZ ŻELAZKO CZAJNIK TOSTER MIKSER KUCHENKA PATELNIA GARNEK TALERZ WIDELEC ŁYŻKA NÓŻ SZKLANKA KUBEK BUTELKA ' +
  'KSIĄŻKA ZESZYT OŁÓWEK DŁUGOPIS GUMKA LINIJKA TORNISTER TABLICA KREDA SZKOŁA NAUCZYCIEL UCZEŃ LEKCJA PRZERWA BIBLIOTEKA ' +
  'JABŁKO GRUSZKA ŚLIWKA WIŚNIA CZEREŚNIA TRUSKAWKA MALINA BORÓWKA ARBUZ POMARAŃCZA CYTRYNA BANAN MARCHEWKA PIETRUSZKA CEBULA CZOSNEK POMIDOR OGÓREK SAŁATA KAPUSTA ZIEMNIAK ' +
  'KOT PIES KRÓWKA KONIK OWCA KOZA ŚWINIA KURCZAK KACZKA GĘŚ KRÓLIK ŻABA ŻÓŁW WIEWIÓRKA JEŻ BOCIAN SŁOŃ ŻYRAFA NIEDŹWIEDŹ WILK LIS JELEŃ SARNA MOTYL PSZCZOŁA BIEDRONKA MRÓWKA PAJĄK ' +
  'WARSZAWA KRAKÓW GDAŃSK WROCŁAW POZNAŃ LUBLIN SZCZECIN KATOWICE BIESZCZADY TATRY MAZURY BAŁTYK WISŁA ODRA ' +
  'GÓRA RZEKA JEZIORO MORZE LAS ŁĄKA POLE DROGA MOST ZAMEK KOŚCIÓŁ RYNEK PARK ' +
  'SŁOŃCE KSIĘŻYC GWIAZDA PLANETA CHMURA DESZCZ ŚNIEG BURZA WIATR TĘCZA ' +
  'PRZYGODA TAJEMNICA ZAGADKA SKARB LATARNIA ŚWIECA OGNISKO NAMIOT WYCIECZKA').split(' ').filter((w, i, a) => a.indexOf(w) === i);

const WORDS_W = ('KOTEK PIESEK DOMEK STOŁEK ŁÓŻKO FOTEL KANAPA SZAFA OKNO DRZWI PODŁOGA SUFIT ŚCIANA SCHODY BALKON KUCHNIA POKÓJ ŁAZIENKA ' +
  'CHLEB MASŁO SEROK SZYNKA KIEŁBASA ZUPA BARSZCZ PIEROGI NALEŚNIK SERNIK PĄCZEK CIASTO TORT LODY CUKIER SÓL PIEPRZ MLEKO HERBATA KAWA KAKAO SOK WODA ' +
  'LATO ZIMA WIOSNA JESIEŃ RANO WIECZÓR NOCNY DZIEŃ TYDZIEŃ MIESIĄC ROK ZEGAR ' +
  'MAMA TATA BRAT SIOSTRA BABCIA DZIADEK WUJEK CIOCIA KUZYN RODZINA PRZYJACIEL SĄSIAD ' +
  'KROWA BYCZEK KOGUT KURA GOŁĄB SOWA ORZEŁ SOKÓŁ WRONA SZPAK SKOWRONEK RYBA KARP SZCZUPAK ŚLIMAK ROBAK ŻUK KOMAR MUCHA OSA PSZCZOŁA ' +
  'DĄB BRZOZA SOSNA ŚWIERK BUK LIPA WIERZBA KLON TOPOLA KWIAT RÓŻA TULIPAN STOKROTKA MAK CHABER').split(' ').filter(w => w.length === 5);

const WORDS_X = 'AKTOR ALEJA BABKA BAJKA BALON BANAN BARKA BARWA BIEDA BLASK BLIZA BRAMA BRZEG BUDKA CEGŁA CHATA CZAPA DACHY DAMKA DEKOR DUSZA DZBAN FARBA FLAGA GLEBA GRZYB GŁOWA HAŁAS HEBEL JAJKO KARTA KASZA KLASA KLUCZ KOLOR KONIK KORAL KRATA KREDA KRZAK KULKA LAMPA LAZUR LISTA MAGIA MAPKA MASKA MEBEL MIARA MIEDŹ MLECZ MODEL NAPIS NIEBO NOSEK OBRAZ OGONY OKRĘG ORZEŁ OSADA OWOCE PALEC PARKA PASEK PEREŁ PIŁKA PLAŻA PTAKI PUDEŁ RAMKA REGAŁ RYNEK SAŁAT SCENA SMYCZ SOKÓŁ STADO STAWY STRAŻ SZKŁO SZLAK SŁOWO TABOR TARAS TAŃCE TEATR TEMAT TORBA TRAWA TROPY TUNEL UKŁAD ULICA WAGON WIATR WIEŻA WINDA WYSPA WĄWÓZ ZAGAJ ZAMEK ZBIÓR ZEBRA ZEGAR ZŁOTO ŁAWKA ŚWIAT ŻAGLE ŻEBRO'.split(' ');

// ───────── Wisielec ─────────
function hangman() {
  let word, guessed, wrong, done, keep; const MAX = 8;
  function fresh() { word = WORDS_H[Math.random() * WORDS_H.length | 0]; guessed = new Set(); wrong = 0; done = false; render(); }
  function guess(l) {
    if (done || guessed.has(l)) return; guessed.add(l); if (!word.includes(l)) wrong++;
    const win = [...word].every(c => guessed.has(c));
    if (win || wrong >= MAX) { done = true; render(); modal(win ? tr('Brawo!', 'Well done!') : tr('Przegrana', 'You lose'), tr('Hasło: ', 'Word: ') + word, [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); } else render();
  }
  function drawing() {
    const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'); s.setAttribute('viewBox', '0 0 160 170'); s.style.cssText = 'width:min(200px,40vw);height:auto'; const L = (a, b, c, d) => `<line x1="${a}" y1="${b}" x2="${c}" y2="${d}"/>`;
    const parts = [L(10, 160, 110, 160) + L(40, 160, 40, 10), L(40, 10, 110, 10) + L(40, 35, 65, 10), L(110, 10, 110, 30), '<circle cx="110" cy="42" r="12"/>', L(110, 54, 110, 100), L(110, 64, 92, 88) + L(110, 64, 128, 88), L(110, 100, 94, 130), L(110, 100, 126, 130)];
    s.innerHTML = `<g stroke="#f08a24" stroke-width="5" stroke-linecap="round" fill="none">${parts.slice(0, wrong).join('')}</g>`; return s;
  }
  function render() {
    $('#info').textContent = tr('Błędy ', 'Wrong ') + wrong + '/' + MAX;
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const top = el('div'); top.style.cssText = 'display:flex;gap:18px;align-items:center;justify-content:center;flex-wrap:wrap'; top.append(drawing());
    const sh = el('div'); sh.style.cssText = `display:flex;gap:6px;flex-wrap:wrap;justify-content:center;max-width:min(520px,90vw)`;
    [...word].forEach(c => { const b = el('div', null, guessed.has(c) || (done && wrong >= MAX) ? c : ''); b.style.cssText = `min-width:34px;height:44px;border-bottom:4px solid #f08a24;font-size:28px;font-weight:800;text-align:center;color:${!guessed.has(c) ? '#ff8a80' : '#f2f2f4'}`; sh.append(b); });
    top.append(sh); w.append(top, keyboard(guess, l => guessed.has(l) ? (word.includes(l) ? 'ok' : 'no') : ''));
  }
  keep = onKeys(e => { const l = e.key.toUpperCase(); if (e.key.length === 1 && PLET.includes(l)) guess(l); else return false; });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Wisielec', 'Hangman'), tr('Odgaduj hasło litera po literze. Masz 8 pomyłek. Hasła są po polsku – użyj klawiatury ekranowej lub fizycznej (także polskich liter).', 'Guess the Polish word letter by letter. You have 8 mistakes. Use the on-screen or physical keyboard (including Polish letters).'), [['OK']])));
  fresh();
  return { resize: render, stop() { keep(); } };
}

function keyboard(fn, stateOf, lock = true) {
  const kb = el('div', 'kb'); let row;
  PLET.forEach((l, i) => {
    if (i % 11 === 0) { row = el('div'); kb.append(row); }
    const s = stateOf(l), b = el('button', s || '', l); b.disabled = lock && (s === 'ok' || s === 'no'); b.onclick = () => fn(l); row.append(b);
  });
  return kb;
}

// ───────── Wordle ─────────
function wordle() {
  const POOL = [...new Set([...WORDS_W, ...WORDS_H.filter(w => w.length === 5), ...WORDS_X])]; let target, rows, cur, done, keep;
  const stateOfRow = g => { const res = Array(5).fill('no'), cnt = {}; [...target].forEach((c, i) => { if (g[i] !== c) cnt[c] = (cnt[c] || 0) + 1; }); [...g].forEach((c, i) => { if (c === target[i]) res[i] = 'ok'; }); [...g].forEach((c, i) => { if (res[i] !== 'ok' && cnt[c] > 0) { res[i] = 'mid'; cnt[c]--; } }); return res; };
  function fresh() { target = POOL[Math.random() * POOL.length | 0]; rows = []; cur = ''; done = false; render(); }
  function type(l) { if (!done && cur.length < 5) { cur += l; render(); } }
  function back() { cur = cur.slice(0, -1); render(); }
  function enter() {
    if (done || cur.length !== 5) return; rows.push({ g: cur, s: stateOfRow(cur) }); const win = cur === target; cur = '';
    if (win || rows.length >= 6) { done = true; render(); modal(win ? tr('Brawo!', 'Well done!') : tr('Koniec prób', 'Out of tries'), tr('Hasło: ', 'Word: ') + target, [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); } else render();
  }
  function render() {
    $('#info').textContent = tr('Próba ', 'Try ') + Math.min(rows.length + 1, 6) + '/6';
    const cell = Math.max(34, Math.min(110, Math.floor((main.clientHeight - (main.clientWidth >= 900 ? 350 : 230)) / 6) - 6, Math.floor((main.clientWidth - 40) / 5) - 6)), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const g = el('div'); g.style.cssText = `display:grid;grid-template-columns:repeat(5,${cell}px);gap:6px`; const col = { ok: '#3f9d56', mid: '#c08a1c', no: '#4a4a53' };
    for (let r = 0; r < 6; r++) for (let c = 0; c < 5; c++) {
      const row = rows[r], t = el('div'); let ch = '', bg = '#2c2c33', bd = '#555';
      if (row) { ch = row.g[c]; bg = col[row.s[c]]; bd = bg; } else if (r === rows.length && !done) { ch = cur[c] || ''; if (ch) bd = '#f08a24'; }
      t.textContent = ch; t.style.cssText = `width:${cell}px;height:${cell}px;display:flex;align-items:center;justify-content:center;font-size:${cell * .55}px;font-weight:800;background:${bg};border:2px solid ${bd};border-radius:8px;color:#f2f2f4`; g.append(t);
    }
    const st = {}; rows.forEach(r => [...r.g].forEach((c, i) => { const s = r.s[i]; if (st[c] !== 'ok') st[c] = (s === 'ok') ? 'ok' : (st[c] === 'mid' ? 'mid' : s); }));
    const kb = keyboard(type, l => st[l] || '', false);
    const act = el('div', 'cpad'); act.append(button('⌫', back), button(tr('Zatwierdź', 'Enter'), enter, 'primary'));
    w.append(g, kb, act);
  }
  keep = onKeys(e => { if (e.key === 'Enter') enter(); else if (e.key === 'Backspace') back(); else { const l = e.key.toUpperCase(); if (e.key.length === 1 && PLET.includes(l)) type(l); else return false; } });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal('Wordle', tr('Odgadnij polskie słowo z 5 liter w 6 próbach. Zielony – dobra litera na dobrym miejscu, żółty – litera jest w słowie, ale gdzie indziej, szary – nie ma jej w słowie. Możesz wpisać dowolne 5 liter.', 'Guess the 5-letter Polish word in 6 tries. Green – right letter, right place; yellow – in the word, wrong place; grey – not in the word. Any 5 letters are accepted.'), [['OK']])));
  fresh();
  return { resize: render, stop() { keep(); } };
}

// ───────── Krzyżówka ─────────
const CW = [['KOT', 'Domowy mruczek'], ['PIES', 'Najlepszy przyjaciel człowieka'], ['DOM', 'Tu mieszkasz'], ['LAS', 'Rosną w nim drzewa'], ['MORZE', 'Słona woda'], ['RZEKA', 'Płynie do morza'], ['GÓRA', 'Wysoka forma terenu'], ['SŁOŃCE', 'Świeci w dzień'], ['KSIĘŻYC', 'Świeci w nocy'], ['GWIAZDA', 'Błyszczy na niebie'], ['CHLEB', 'Pieczywo'], ['MASŁO', 'Smarujemy nim kanapkę'], ['SER', 'Z mleka'], ['MLEKO', 'Daje je krowa'], ['JABŁKO', 'Owoc z drzewa'], ['GRUSZKA', 'Owoc, który ma kształt łezki'], ['BANAN', 'Żółty owoc'], ['CYTRYNA', 'Kwaśny cytrus'], ['KSIĄŻKA', 'Czytamy ją'], ['ZESZYT', 'Piszemy w nim w szkole'], ['TABLICA', 'Wisi w klasie'], ['SZKOŁA', 'Tu się uczysz'], ['ROWER', 'Dwa koła i pedały'], ['SAMOLOT', 'Lata w chmurach'], ['POCIĄG', 'Jedzie po szynach'], ['AUTO', 'Czterokołowy pojazd'], ['STATEK', 'Pływa po morzu'], ['LATO', 'Najcieplejsza pora roku'], ['ZIMA', 'Pora roku ze śniegiem'], ['WIOSNA', 'Po zimie'], ['JESIEŃ', 'Liście spadają z drzew'], ['DESZCZ', 'Pada z chmur'], ['ŚNIEG', 'Biały puch'], ['WIATR', 'Porusza liśćmi'], ['TĘCZA', 'Siedem barw na niebie'], ['KWIAT', 'Pachnie na łące'], ['RÓŻA', 'Królowa kwiatów'], ['DRZEWO', 'Ma pień i liście'], ['LIŚĆ', 'Zielony na gałęzi'], ['ZEGAR', 'Pokazuje godzinę'], ['TELEFON', 'Służy do dzwonienia'], ['KOMPUTER', 'Pecet lub laptop'], ['MYSZ', 'Gryzoń lub urządzenie przy komputerze'], ['KLAWIATURA', 'Ma wiele klawiszy'], ['EKRAN', 'Wyświetla obraz'], ['DYSK', 'Przechowuje dane'], ['LAMPA', 'Daje światło'], ['STÓŁ', 'Jemy przy nim obiad'], ['KRZESŁO', 'Siadamy na nim'], ['OKNO', 'Wyglądamy przez nie'], ['DRZWI', 'Wchodzimy nimi'], ['KUCHNIA', 'Tu gotujemy'], ['ZUPA', 'Podaje się ją w talerzu'], ['TORT', 'Na urodziny'], ['LODY', 'Zimny deser'], ['HERBATA', 'Napar z liści'], ['KAWA', 'Pobudzający napój'], ['CUKIER', 'Słodzi'], ['SÓL', 'Solniczka'], ['RYBA', 'Pływa i ma płetwy'], ['PTAK', 'Ma skrzydła'], ['KONIK', 'Mały koń'], ['KRÓWKA', 'Biedronka, ale też cukierek'], ['WILK', 'Szary drapieżnik'], ['LIS', 'Rudy spryciarz'], ['MOST', 'Prowadzi nad rzeką'], ['DROGA', 'Jeździ po niej auto'], ['MIASTO', 'Duże skupisko domów'], ['WIEŚ', 'Pola i stodoły'], ['ZAMEK', 'Miał go król'], ['KRÓL', 'Rządzi w królestwie'], ['SMOK', 'Ziejący ogniem stwór'], ['SKARB', 'Zakopany przez piratów'], ['MAPA', 'Pokazuje drogę']];

function crossword() {
  let grid, entries, sel, dir, done, keep, size = 13;
  function gen() {
    for (let attempt = 0; attempt < 60; attempt++) {
      const pool = shuffle(CW.filter(([w]) => w.length <= size).slice()), g = Array.from({ length: size }, () => Array(size).fill('')), ent = [];
      const can = (w, r, c, d) => {
        const dr = d ? 1 : 0, dc = d ? 0 : 1; if (r < 0 || c < 0 || r + dr * (w.length - 1) >= size || c + dc * (w.length - 1) >= size) return -1;
        const pr = r - dr, pc = c - dc, nr = r + dr * w.length, nc = c + dc * w.length; if ((pr >= 0 && pc >= 0 && g[pr][pc]) || (nr < size && nc < size && g[nr][nc])) return -1;
        let cross = 0; for (let i = 0; i < w.length; i++) { const y = r + dr * i, x = c + dc * i, v = g[y][x];
          if (v) { if (v !== w[i]) return -1; cross++; } else { if (d) { if ((x > 0 && g[y][x - 1]) || (x < size - 1 && g[y][x + 1])) return -1; } else { if ((y > 0 && g[y - 1][x]) || (y < size - 1 && g[y + 1][x])) return -1; } } }
        return cross;
      };
      const put = (w, clue, r, c, d) => { for (let i = 0; i < w.length; i++) g[r + (d ? i : 0)][c + (d ? 0 : i)] = w[i]; ent.push({ w, clue, r, c, d }); };
      const [w0, c0] = pool.shift(); put(w0, c0, size >> 1, Math.max(0, (size - w0.length) >> 1), 0);
      for (const [w, clue] of pool) {
        let bestP = null;
        for (let d = 0; d < 2; d++) for (let r = 0; r < size; r++) for (let c = 0; c < size; c++) { const x = can(w, r, c, d); if (x === 1 || x === 2) { if (!bestP || x > bestP.x || (x === bestP.x && Math.random() < .3)) bestP = { r, c, d, x }; } }
        if (bestP) put(w, clue, bestP.r, bestP.c, bestP.d); if (ent.length >= 14) break;
      }
      if (ent.length >= 9) return [g, ent];
    }
    return [null, []];
  }
  function fresh() {
    [grid, entries] = gen(); entries.sort((a, b) => a.r - b.r || a.c - b.c); const nums = {}; let n = 0; entries.forEach(e => { const k = e.r + ',' + e.c; if (!nums[k]) nums[k] = ++n; e.n = nums[k]; });
    entries.forEach(e => e.d = e.d ? 'd' : 'p'); user = grid.map(r => r.map(() => '')); sel = null; dir = 'p'; done = false; render();
  }
  let user;
  const numAt = (r, c) => { const e = entries.find(e => e.r === r && e.c === c); return e ? e.n : 0; };
  function type(l) { if (done || !sel) return; user[sel[0]][sel[1]] = l; step(1); render(); win(); }
  function back() { if (!sel || done) return; if (user[sel[0]][sel[1]]) user[sel[0]][sel[1]] = ''; else step(-1), user[sel[0]][sel[1]] = ''; render(); }
  function step(k) { const r = sel[0] + (dir === 'd' ? k : 0), c = sel[1] + (dir === 'p' ? k : 0); if (r >= 0 && r < size && c >= 0 && c < size && grid[r][c]) sel = [r, c]; }
  function win() { if (grid.every((row, r) => row.every((v, c) => !v || user[r][c] === v))) { done = true; render(); modal(tr('Brawo!', 'Well done!'), tr('Krzyżówka rozwiązana.', 'Crossword solved.'), [[tr('Nowa krzyżówka', 'New crossword'), fresh], [tr('Zamknij', 'Close')]]); } }
  function render() {
    if (!grid) { main.textContent = tr('Nie udało się wygenerować krzyżówki.', 'Could not generate a crossword.'); return; }
    const wide = main.clientWidth > 820, cell = Math.max(24, Math.floor(Math.min(wide ? (main.clientWidth * .55) / size : (main.clientWidth - 16) / size, (main.clientHeight - (wide ? 110 : 330)) / size, 96)));
    const w = el('div', 'gwrap'); w.style.flexDirection = wide ? 'row' : 'column'; w.style.alignItems = wide ? 'flex-start' : 'center'; main.textContent = ''; main.append(w);
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${size},${cell}px);gap:2px;padding:6px;background:#222226;border-radius:12px;border:2px solid #f08a24`;
    const cur = sel && entries.find(e => e.d === dir && (dir === 'p' ? e.r === sel[0] && sel[1] >= e.c && sel[1] < e.c + e.w.length : e.c === sel[1] && sel[0] >= e.r && sel[0] < e.r + e.w.length));
    for (let r = 0; r < size; r++) for (let c = 0; c < size; c++) {
      const b = el('button'); b.style.cssText = `width:${cell}px;height:${cell}px;border:0;padding:0;position:relative;border-radius:3px;font-size:${cell * .55}px;font-weight:800;`;
      if (!grid[r][c]) { b.style.background = '#17171a'; b.disabled = true; } else {
        const on = sel && sel[0] === r && sel[1] === c, inCur = cur && (dir === 'p' ? r === cur.r && c >= cur.c && c < cur.c + cur.w.length : c === cur.c && r >= cur.r && r < cur.r + cur.w.length);
        b.style.background = on ? '#f08a24' : inCur ? '#ffe3c2' : '#f2f2f4'; b.style.color = done ? '#2e7d32' : '#17171a'; b.textContent = user[r][c];
        const n = numAt(r, c); if (n) { const s = el('span', null, n); s.style.cssText = `position:absolute;left:2px;top:0;font-size:${Math.max(8, cell * .28)}px;font-weight:700;color:#555`; b.append(s); }
        b.onclick = () => { if (sel && sel[0] === r && sel[1] === c) dir = dir === 'p' ? 'd' : 'p'; else { sel = [r, c]; const hasD = entries.some(e => e.d === 'd' && e.c === c && r >= e.r && r < e.r + e.w.length), hasP = entries.some(e => e.d === 'p' && e.r === r && c >= e.c && c < e.c + e.w.length); if (dir === 'd' && !hasD && hasP) dir = 'p'; else if (dir === 'p' && !hasP && hasD) dir = 'd'; } render(); };
      }
      bd.append(b);
    }
    const clues = el('div'); clues.style.cssText = `display:flex;gap:18px;font-size:${wide ? Math.max(15, Math.min(24, main.clientWidth / 85)) : 13}px;max-height:${wide ? main.clientHeight - 30 : 150}px;overflow:auto;max-width:${wide ? Math.max(420, main.clientWidth * .3) : 560}px;text-align:left`;
    [['p', tr('Poziomo', 'Across')], ['d', tr('Pionowo', 'Down')]].forEach(([k, t]) => { const col = el('div'); col.append(Object.assign(el('b', null, t), { style: 'color:#f08a24' })); entries.filter(e => e.d === k).forEach(e => { const li = el('div', null, e.n + '. ' + e.clue + ' (' + e.w.length + ')'); li.style.cssText = `padding:2px 0;cursor:pointer;${cur === e ? 'color:#ffd2a3;font-weight:700' : ''}`; li.onclick = () => { sel = [e.r, e.c]; dir = k; render(); }; col.append(li); }); clues.append(col); });
    const left = el('div', 'gwrap'); left.append(bd);
    const kb = keyboard(type, () => '', false); const act = el('div', 'cpad'); act.append(button('⌫', back), button(tr('Podpowiedź', 'Hint'), () => { if (sel && !done) { user[sel[0]][sel[1]] = grid[sel[0]][sel[1]]; render(); win(); } }));
    if (wide) { const right = el('div'); right.style.cssText = 'display:flex;flex-direction:column;gap:16px;align-items:center'; right.append(clues, kb, act); w.append(bd, right); } else { w.append(bd, clues, kb, act); }
  }
  keep = onKeys(e => { if (e.key === 'Backspace') back(); else if (e.key.startsWith('Arrow') && sel) { const m = { ArrowLeft: [0, -1], ArrowRight: [0, 1], ArrowUp: [-1, 0], ArrowDown: [1, 0] }[e.key], r = sel[0] + m[0], c = sel[1] + m[1]; if (r >= 0 && r < size && c >= 0 && c < size && grid[r][c]) { sel = [r, c]; render(); } } else if (e.key === ' ') { dir = dir === 'p' ? 'd' : 'p'; render(); } else { const l = e.key.toUpperCase(); if (e.key.length === 1 && PLET.includes(l)) type(l); else return false; } });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Krzyżówka', 'Crossword'), tr('Dotknij pola i wpisz litery. Ponowne dotknięcie zmienia kierunek (poziomo/pionowo). Hasła są po polsku.', 'Tap a cell and type letters. Tap again to switch direction. Clues and answers are in Polish.'), [['OK']])));
  fresh();
  return { resize: render, stop() { keep(); } };
}

// ───────── Wyszukiwanie słów ─────────
function wordsearch() {
  const N = 12, DIRS = [[0, 1], [1, 0], [1, 1], [-1, 1], [0, -1], [-1, 0], [-1, -1], [1, -1]];
  let g, words, found, sel, done, drag;
  function fresh() {
    const pool = shuffle(WORDS_H.filter(w => w.length >= 4 && w.length <= 9).slice());
    for (let at = 0; at < 50; at++) {
      g = Array.from({ length: N }, () => Array(N).fill('')); words = []; found = new Set();
      for (const w of pool) {
        if (words.length >= 9) break;
        for (let t = 0; t < 60; t++) { const [dr, dc] = DIRS[Math.random() * (at < 20 ? 8 : 3) | 0], r = Math.random() * N | 0, c = Math.random() * N | 0, er = r + dr * (w.length - 1), ec = c + dc * (w.length - 1); if (er < 0 || er >= N || ec < 0 || ec >= N) continue; let ok = true; for (let i = 0; i < w.length; i++) { const v = g[r + dr * i][c + dc * i]; if (v && v !== w[i]) { ok = false; break; } } if (!ok) continue; for (let i = 0; i < w.length; i++) g[r + dr * i][c + dc * i] = w[i]; words.push(w); break; }
      }
      if (words.length >= 8) break;
    }
    const fill = 'AEIOSNRZWYCDKLMPTUŁĄĘÓŻŚ'; for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) if (!g[r][c]) g[r][c] = fill[Math.random() * fill.length | 0];
    sel = []; done = false; drag = null; render();
  }
  function line(a, b) { const dr = b[0] - a[0], dc = b[1] - a[1], n = Math.max(Math.abs(dr), Math.abs(dc)); if (n && dr && dc && Math.abs(dr) !== Math.abs(dc)) return null; return Array.from({ length: n + 1 }, (_, i) => [a[0] + (n ? dr / n * i : 0), a[1] + (n ? dc / n * i : 0)]); }
  const foundCells = () => { const s = new Set(); words.forEach(w => { if (found.has(w)) findCells(w).forEach(([r, c]) => s.add(r + ',' + c)); }); return s; };
  const pos = {};
  function findCells(w) { if (pos[w]) return pos[w]; for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) for (const [dr, dc] of DIRS) { let ok = true; const cells = []; for (let i = 0; i < w.length; i++) { const y = r + dr * i, x = c + dc * i; if (y < 0 || y >= N || x < 0 || x >= N || g[y][x] !== w[i]) { ok = false; break; } cells.push([y, x]); } if (ok) return pos[w] = cells; } return []; }
  function finish() {
    const text = sel.map(([r, c]) => g[r][c]).join(''), rev = [...text].reverse().join(''), hit = words.find(w => !found.has(w) && (w === text || w === rev));
    if (hit) { found.add(hit); if (found.size === words.length) { done = true; setTimeout(() => modal(tr('Brawo!', 'Well done!'), tr('Znalazłeś wszystkie słowa.', 'You found all the words.'), [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]), 200); } }
    sel = []; render();
  }
  function render() {
    for (const k in pos) delete pos[k];
    $('#info').textContent = tr('Znalezione ', 'Found ') + found.size + '/' + words.length;
    const wide = main.clientWidth > 820, cell = Math.floor(Math.min(wide ? (main.clientWidth * .6) / N : (main.clientWidth - 24) / N, (main.clientHeight - (wide ? 100 : 200)) / N, 100)), w = el('div', 'gwrap'); w.style.flexDirection = wide ? 'row' : 'column'; main.textContent = ''; main.append(w);
    const fc = foundCells(), bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${N},${cell}px);gap:2px;padding:6px;background:#222226;border-radius:12px;border:2px solid #f08a24;touch-action:none;user-select:none`;
    const selSet = new Set(sel.map(([r, c]) => r + ',' + c));
    for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) { const d = el('div', null, g[r][c]); d.dataset.r = r; d.dataset.c = c; const k = r + ',' + c; d.style.cssText = `width:${cell}px;height:${cell}px;display:flex;align-items:center;justify-content:center;font-weight:800;font-size:${cell * .5}px;border-radius:6px;background:${selSet.has(k) ? '#f08a24' : fc.has(k) ? '#3f9d56' : '#2c2c33'};color:${selSet.has(k) ? '#17171a' : '#f2f2f4'}`; bd.append(d); }
    const cellOf = e => { const t = document.elementFromPoint(e.clientX, e.clientY)?.closest?.('[data-r]'); return t ? [+t.dataset.r, +t.dataset.c] : null; };
    bd.onpointerdown = e => { if (done) return; const p = cellOf(e); if (!p) return; e.preventDefault(); bd.setPointerCapture(e.pointerId); drag = p; sel = [p]; render2(); };
    bd.onpointermove = e => { if (!drag) return; const p = cellOf(e); if (!p) return; const l = line(drag, p); if (l) { sel = l; render2(); } };
    bd.onpointerup = bd.onpointercancel = () => { if (!drag) return; drag = null; finish(); };
    function render2() { const s = new Set(sel.map(([r, c]) => r + ',' + c)); [...bd.children].forEach(d => { const k = d.dataset.r + ',' + d.dataset.c; d.style.background = s.has(k) ? '#f08a24' : fc.has(k) ? '#3f9d56' : '#2c2c33'; d.style.color = s.has(k) ? '#17171a' : '#f2f2f4'; }); }
    const list = el('div'); list.style.cssText = 'display:flex;flex-wrap:wrap;gap:6px 14px;justify-content:center;font-size:' + (wide ? Math.max(16, Math.min(26, main.clientWidth / 75)) : 14) + 'px;max-width:' + (wide ? Math.max(280, main.clientWidth * .25) + 'px' : '560px') + ';font-weight:700'; words.slice().sort().forEach(wd => list.append(Object.assign(el('span', null, wd), { style: found.has(wd) ? 'text-decoration:line-through;color:#5fd07a' : 'color:#ffd2a3' })));
    w.append(bd, list);
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button(tr('Podpowiedź', 'Hint'), () => { const w = words.find(x => !found.has(x)); if (w && !done) { const [r, c] = findCells(w)[0]; sel = [[r, c]]; render(); setTimeout(() => { sel = []; render(); }, 1200); } }), button('?', () => modal(tr('Wyszukiwanie słów', 'Word search'), tr('Znajdź ukryte słowa z listy. Słowa biegną w ośmiu kierunkach – także od tyłu i po skosie. Przeciągnij palcem od pierwszej do ostatniej litery.', 'Find the hidden words from the list. They run in eight directions, backwards and diagonally too. Drag from the first to the last letter. Words are Polish.'), [['OK']])));
  fresh();
  return { resize: render, stop() { } };
}
