'use strict';
/* Wspólny silnik pasjansów: Pasjans (Klondike), Pająk (Spider), FreeCell.
   Stan: { p: [stosy], moves, secs, score }. Karta: { id, s, r, up }. */

const altDown = (top, c) => isRed(top) !== isRed(c) && top.r === c.r + 1;
const isRun = (cards, ok) => cards.every((c, i) => c.up && (i === 0 || ok(cards[i - 1], c)));

const VARIANTS = {
  klondike: {
    name: tr('Pasjans', 'Solitaire'), cols: 7, rowsHigh: 4.6,
    options: () => [['1', tr('Dobieraj po 1', 'Draw 1')], ['3', tr('Dobieraj po 3', 'Draw 3')]], def: '1',
    help: tr('Ułóż wszystkie karty na czterech stosach u góry – od asa do króla w jednym kolorze. Na planszy układaj malejąco, na przemian czerwone i czarne. Na puste miejsce można przenieść tylko króla. Kliknij kartę, żeby sama poszła w dobre miejsce, albo przeciągnij ją.',
      'Build all four foundations from ace to king by suit. In the tableau stack downwards, alternating colors. Only a king may go to an empty column. Tap a card to move it automatically, or drag it.'),
    deal(opt) {
      const d = deck(1, [0, 1, 2, 3]);
      const p = [pile('stock'), pile('waste'), ...[0, 1, 2, 3].map(() => pile('found'))];
      for (let i = 0; i < 7; i++) { const t = pile('tab', d.splice(0, i + 1)); t.c[i].up = true; p.push(t); }
      p[0].c = d;
      return p;
    },
    layout: i => i === 0 ? [0, 0] : i === 1 ? [1, 0] : i < 6 ? [i + 1, 0] : [i - 6, 1],
    canPick(g, pi, ci) { const q = g.p[pi]; if (q.t === 'tab') return isRun(q.c.slice(ci), altDown); return q.t !== 'stock' && ci === q.c.length - 1; },
    canDrop(g, cards, to) {
      const q = g.p[to], top = q.c.at(-1), c = cards[0];
      if (q.t === 'found') return cards.length === 1 && (top ? top.s === c.s && top.r === c.r - 1 : c.r === 1);
      if (q.t === 'tab') return top ? top.up && altDown(top, c) : c.r === 13;
      return false;
    },
    stock(g, opt) {
      const [s, w] = g.p;
      if (s.c.length) { for (let i = 0; i < +opt && s.c.length; i++) { const c = s.c.pop(); c.up = true; w.c.push(c); } return true; }
      if (!w.c.length) return false;
      s.c = w.c.reverse(); s.c.forEach(c => c.up = false); w.c = []; return true;
    },
    won: g => g.p.filter(q => q.t === 'found').every(q => q.c.length === 13)
  },

  spider: {
    name: tr('Pająk', 'Spider'), cols: 10, rowsHigh: 5,
    options: () => [['1', tr('1 kolor (łatwy)', '1 suit (easy)')], ['2', tr('2 kolory', '2 suits')], ['4', tr('4 kolory (trudny)', '4 suits (hard)')]], def: '1',
    help: tr('Układaj karty malejąco. Ciąg w jednym kolorze można przenosić razem. Pełny ciąg od króla do asa w jednym kolorze znika – usuń osiem takich ciągów. Stos w rogu rozdaje po karcie na każdą kolumnę (żadna nie może być pusta).',
      'Stack cards downwards. A same-suit run moves together. A full king-to-ace run of one suit is removed – clear eight runs. The stock deals one card to every column (none may be empty).'),
    deal(opt) {
      const suits = opt === '1' ? [0] : opt === '2' ? [0, 1] : [0, 1, 2, 3];
      const d = deck(8 / suits.length, suits);
      const p = [pile('stock'), pile('done')];
      for (let i = 0; i < 10; i++) { const t = pile('tab', d.splice(0, i < 4 ? 6 : 5)); t.c.at(-1).up = true; p.push(t); }
      p[0].c = d;
      return p;
    },
    layout: i => i === 0 ? [9, 0] : i === 1 ? [0, 0] : [i - 2, 1],
    canPick(g, pi, ci) { const q = g.p[pi]; return q.t === 'tab' && isRun(q.c.slice(ci), (a, b) => a.s === b.s && a.r === b.r + 1); },
    canDrop(g, cards, to) { const q = g.p[to], top = q.c.at(-1); return q.t === 'tab' && (!top || top.r === cards[0].r + 1); },
    stock(g) {
      const s = g.p[0], tabs = g.p.slice(2);
      if (!s.c.length) return false;
      if (tabs.some(t => !t.c.length)) return tr('Najpierw zapełnij puste kolumny.', 'Fill the empty columns first.');
      for (const t of tabs) { const c = s.c.pop(); if (!c) break; c.up = true; t.c.push(c); }
      return true;
    },
    settle(g) {
      for (const t of g.p.slice(2)) {
        const run = t.c.slice(-13);
        if (run.length === 13 && run[0].r === 13 && isRun(run, (a, b) => a.s === b.s && a.r === b.r + 1)) {
          g.p[1].c.push(...t.c.splice(-13)); g.score += 100;
          if (t.c.length) t.c.at(-1).up = true;
        }
      }
    },
    won: g => g.p[1].c.length === 104
  },

  freecell: {
    name: 'FreeCell', cols: 8, rowsHigh: 4.8,
    help: tr('Wszystkie karty są odkryte. Ułóż cztery stosy od asa do króla. Cztery wolne pola u góry po lewej przechowują po jednej karcie. Na planszy układaj malejąco, na przemian czerwone i czarne.',
      'All cards are visible. Build four foundations from ace to king. The four free cells hold one card each. In the tableau stack downwards, alternating colors.'),
    deal() {
      const d = deck(1, [0, 1, 2, 3]); d.forEach(c => c.up = true);
      const p = [0, 1, 2, 3].map(() => pile('cell')).concat([0, 1, 2, 3].map(() => pile('found')));
      for (let i = 0; i < 8; i++) p.push(pile('tab', d.splice(0, i < 4 ? 7 : 6)));
      return p;
    },
    layout: i => i < 8 ? [i, 0] : [i - 8, 1],
    canPick(g, pi, ci) { const q = g.p[pi]; if (q.t === 'tab') return isRun(q.c.slice(ci), altDown); return ci === q.c.length - 1; },
    canDrop(g, cards, to) {
      const q = g.p[to], top = q.c.at(-1), c = cards[0];
      if (q.t === 'cell') return cards.length === 1 && !top;
      if (q.t === 'found') return cards.length === 1 && (top ? top.s === c.s && top.r === c.r - 1 : c.r === 1);
      if (top && !altDown(top, c)) return false;
      const cells = g.p.filter(x => x.t === 'cell' && !x.c.length).length;
      const cols = g.p.filter((x, i) => x.t === 'tab' && !x.c.length && i !== to).length;
      return cards.length <= (cells + 1) * 2 ** cols;
    },
    won: g => g.p.filter(q => q.t === 'found').every(q => q.c.length === 13)
  }
};

function deck(copies, suits) {
  const d = []; let id = 0;
  for (let k = 0; k < copies; k++) for (const s of suits) for (let r = 1; r <= 13; r++) d.push({ id: id++, s, r, up: false });
  return shuffle(d);
}
function pile(t, c = []) { return { t, c }; }

function solitaire(key) {
  const V = VARIANTS[key];
  let opt = store.get(key + '.opt', V.def || '');
  let g, undo, timer, stopped = false, board, sel = null, els = new Map(), pos = [], size, done = false;

  function fresh() {
    g = { p: V.deal(opt), moves: 0, secs: 0, score: key === 'spider' ? 500 : 0 };
    undo = []; done = false; sel = null; build(); save();
  }
  function save() { if (done) store.del(key + '.game'); else store.set(key + '.game', { g, opt, undo: undo.slice(-60) }); }
  function info() { $('#info').textContent = `${tr('Ruchy', 'Moves')}: ${g.moves} · ${fmtTime(g.secs)}`; }

  function build() {
    board = el('div', 'board'); main.textContent = ''; main.append(board); els = new Map();
    for (const q of g.p) for (const c of q.c) els.set(c.id, cardEl(c));
    render(false);
  }

  function render(animate = true) {
    info(); // przed pomiarem – nagłówek może się zawinąć
    size = cardSize(V.cols, V.rowsHigh);
    const { cw, ch, gap } = size;
    const width = V.cols * (cw + gap) + gap;
    board.style.width = width + 'px';
    board.querySelectorAll('.slot').forEach(s => s.remove());
    let height = main.clientHeight, z = 1;
    pos = g.p.map((q, pi) => {
      const [col, row] = V.layout(pi);
      const x = gap + col * (cw + gap), y = gap + 6 + row * (ch + gap + 6);
      const slot = el('div', 'slot', q.t === 'found' ? 'A' : q.t === 'stock' && key === 'klondike' ? '↻' : '');
      place(slot, x, y); board.prepend(slot);
      if (q.t === 'stock') slot.onclick = () => deal();
      // w kolumnach karty zachodzą na siebie; długie kolumny są ściskane, żeby zmieściły się na ekranie
      let stepDown = ch * .14, stepUp = ch * (main.clientWidth < 600 ? .42 : .3);
      if (q.t === 'tab') {
        const down = q.c.filter(c => !c.up).length, up = q.c.length - down;
        const need = down * stepDown + Math.max(0, up - 1) * stepUp, room = main.clientHeight - y - ch - 8;
        if (need > room && need > 0) { const k = Math.max(.45, room / need); stepDown *= k; stepUp *= k; }
      }
      let cy = y; const pts = [];
      q.c.forEach((c, ci) => {
        let cx = x;
        if (q.t === 'waste' && opt === '3') cx += Math.max(0, ci - Math.max(0, q.c.length - 3)) * cw * .28;
        if (q.t === 'stock' && key === 'spider') cx -= Math.floor(ci / 10) * cw * .18;
        if (q.t === 'done') cx += Math.floor(ci / 13) * cw * .22;
        const e = els.get(c.id);
        e.classList.toggle('down', !c.up);
        e.classList.toggle('sel', !!sel && sel.pi === pi && ci >= sel.ci);
        e.style.zIndex = z++;
        e.style.transition = animate ? '' : 'none';
        place(e, cx, q.t === 'tab' ? cy : y);
        e.onpointerdown = ev => down(ev, pi, ci);
        if (e.parentNode !== board) board.append(e);
        pts.push([cx, q.t === 'tab' ? cy : y]);
        if (q.t === 'tab') cy += c.up ? stepUp : stepDown;
        height = Math.max(height, (q.t === 'tab' ? cy : y) + ch + 10);
      });
      return { x, y, pts };
    });
    board.style.height = height + 'px';
  }

  const snapshot = () => JSON.stringify({ p: g.p, score: g.score });
  function commit(before) {
    undo.push(before); if (undo.length > 300) undo.shift();
    g.moves++; sel = null;
    for (const q of g.p) if (q.t === 'tab' && q.c.length) q.c.at(-1).up = true;
    V.settle?.(g);
    render(); check(); save();
  }
  function move(from, ci, to) {
    const before = snapshot();
    g.p[to].c.push(...g.p[from].c.splice(ci));
    commit(before);
  }
  function deal() {
    if (done) return;
    const before = snapshot(), r = V.stock(g, opt);
    if (r === true) commit(before); else if (typeof r === 'string') modal(V.name, r, [['OK']]);
  }

  // kliknięcie karty: fundament, potem sensowna kolumna, potem pusta kolumna / wolne pole
  function best(pi, ci) {
    const cards = g.p[pi].c.slice(ci), ok = g.p.map((q, i) => i).filter(i => i !== pi && V.canDrop(g, cards, i));
    const t = i => g.p[i];
    return ok.find(i => t(i).t === 'found')
      ?? ok.find(i => t(i).t === 'tab' && t(i).c.length && t(i).c.at(-1).s === cards[0].s)
      ?? ok.find(i => t(i).t === 'tab' && t(i).c.length)
      ?? ok.find(i => t(i).t === 'tab' && !(ci === 0 && g.p[pi].t === 'tab'))
      ?? ok.find(i => t(i).t === 'cell' && g.p[pi].t !== 'cell');
  }

  function down(ev, pi, ci) {
    if (done || ev.button > 0) return;
    ev.preventDefault();
    const q = g.p[pi];
    if (q.t === 'stock') { deal(); return; }
    if (!q.c[ci]?.up || !V.canPick(g, pi, ci)) return;
    const moving = q.c.slice(ci).map(c => els.get(c.id)), start = pos[pi].pts.slice(ci);
    const x0 = ev.clientX, y0 = ev.clientY; let dragged = false;
    const onMove = e => {
      const dx = e.clientX - x0, dy = e.clientY - y0;
      if (!dragged && Math.hypot(dx, dy) < 7) return;
      dragged = true;
      moving.forEach((m, i) => { m.classList.add('drag'); m.style.transition = 'none'; m.style.zIndex = 1000 + i; place(m, start[i][0] + dx, start[i][1] + dy); });
    };
    const onUp = e => {
      removeEventListener('pointermove', onMove); removeEventListener('pointerup', onUp); removeEventListener('pointercancel', onUp);
      moving.forEach(m => m.classList.remove('drag'));
      if (e.type === 'pointercancel') { render(); return; }
      if (!dragged) {
        const to = best(pi, ci);
        if (to != null) move(pi, ci, to); else render();
        return;
      }
      // upuszczenie: wybierz pasujący stos najbliżej przeciągniętej karty
      const { cw, ch } = size, cx = start[0][0] + e.clientX - x0, cy = start[0][1] + e.clientY - y0, cards = q.c.slice(ci);
      let target = null, dist = Infinity;
      g.p.forEach((t, i) => {
        if (i === pi || !V.canDrop(g, cards, i)) return;
        const [tx, ty] = pos[i].pts.at(-1) || [pos[i].x, pos[i].y];
        const d = Math.hypot(tx - cx, ty - cy);
        if (Math.abs(tx - cx) < cw && Math.abs(ty - cy) < ch * 1.2 && d < dist) { dist = d; target = i; }
      });
      if (target != null) move(pi, ci, target); else render();
    };
    addEventListener('pointermove', onMove); addEventListener('pointerup', onUp); addEventListener('pointercancel', onUp);
  }

  function check() {
    if (!V.won(g)) return;
    done = true;
    const bk = `${key}.best.${opt}`, prev = store.get(bk, null), isBest = prev == null || g.secs < prev;
    if (isBest) store.set(bk, g.secs);
    store.set(key + '.wins', store.get(key + '.wins', 0) + 1);
    modal(tr('Wygrana! 🎉', 'You win! 🎉'), `${tr('Czas', 'Time')}: ${fmtTime(g.secs)}\n${tr('Ruchy', 'Moves')}: ${g.moves}\n${isBest ? tr('Nowy rekord!', 'New best time!') : tr('Rekord', 'Best') + ': ' + fmtTime(prev)}`,
      [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]);
  }

  // automatyczne odkładanie na fundamenty (gdy wszystko jest odkryte)
  function autoFinish() {
    if (done || stopped || key === 'spider') return;
    for (let pi = 0; pi < g.p.length; pi++) {
      const q = g.p[pi]; if (q.t === 'found' || q.t === 'stock' || !q.c.length) continue;
      const to = g.p.findIndex((t, i) => t.t === 'found' && V.canDrop(g, [q.c.at(-1)], i));
      if (to >= 0) { move(pi, q.c.length - 1, to); setTimeout(autoFinish, 90); return; }
    }
  }

  const acts = $('#actions');
  acts.append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (done || !undo.length) return; const u = JSON.parse(undo.pop()); g.p = u.p; g.score = u.score; g.moves++; sel = null; render(); save(); }));
  if (key !== 'spider') acts.append(button(tr('Odłóż', 'Auto'), autoFinish));
  if (V.options) acts.append(select(V.options(), opt || V.def, v => { opt = v; store.set(key + '.opt', v); fresh(); }));
  acts.append(button('?', () => modal(V.name, V.help, [['OK']])));

  const saved = store.get(key + '.game', null);
  if (saved && saved.opt === opt) { g = saved.g; undo = saved.undo || []; build(); } else fresh();
  timer = setInterval(() => { if (!done && g.moves && !document.hidden) { g.secs++; info(); if (g.secs % 5 === 0) save(); } }, 1000);
  return { resize: () => render(false), stop: () => { stopped = true; clearInterval(timer); save(); } };
}
