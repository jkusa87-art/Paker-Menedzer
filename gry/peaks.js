'use strict';
/* Piramida i TriPeaks: karty leżą rzędami i przykrywają się; odkryta jest ta, na której nic już nie leży. */
const PEAKS = {
  piramida: {
    name: tr('Piramida', 'Pyramid'), cols: 7,
    // [rząd, pozycja w poziomie w szerokościach karty]
    spots: () => [0, 1, 2, 3, 4, 5, 6].flatMap(r => Array.from({ length: r + 1 }, (_, i) => [r, 3 - r / 2 + i])),
    passes: 3,
    help: tr('Zdejmuj po dwie odkryte karty, które razem dają 13 (W = 11, D = 12, król sam). Można użyć karty ze stosu. Talię da się przejść trzy razy. Wygrywasz, gdy zniknie cała piramida.',
      'Remove two uncovered cards adding up to 13 (J = 11, Q = 12, a king alone). The waste card counts too. You get three passes through the stock. Clear the pyramid to win.')
  },
  tripeaks: {
    name: 'TriPeaks', cols: 10,
    spots: () => [...[1.5, 4.5, 7.5].map(x => [0, x]), ...[1, 2, 4, 5, 7, 8].map(x => [1, x]),
      ...Array.from({ length: 9 }, (_, i) => [2, i + .5]), ...Array.from({ length: 10 }, (_, i) => [3, i])],
    passes: 1,
    help: tr('Klikaj odkryte karty o jeden wyższe lub o jeden niższe od karty na stosie (po królu może być as i odwrotnie). Gdy nie masz ruchu, dobierz z talii. Im dłuższa seria, tym więcej punktów.',
      'Tap uncovered cards one rank above or below the waste card (king and ace wrap around). Draw from the stock when stuck. Longer streaks score more.')
  }
};

function peaks(key) {
  const V = PEAKS[key], pyr = key === 'piramida', spots = V.spots();
  let g, undo, sel = null, alive = true;
  const save = () => g.over ? store.del(key + '.game') : store.set(key + '.game', { g, undo: undo.slice(-80) });
  const covered = i => spots.some(([r, x], j) => g.table[j] && r === spots[i][0] + 1 && Math.abs(x - spots[i][1]) < .75);

  function fresh() {
    const d = deck(1, [0, 1, 2, 3]);
    g = { table: d.splice(0, spots.length), stock: d, waste: [], pass: 1, score: 0, streak: 0, over: false };
    if (!pyr) g.waste.push(g.stock.pop());
    undo = []; sel = null; save(); render();
  }
  const step = fn => { undo.push(JSON.stringify(g)); if (undo.length > 200) undo.shift(); fn(); sel = null; check(); save(); render(); };

  function draw() {
    if (g.over) return;
    if (g.stock.length) return step(() => { g.waste.push(g.stock.pop()); g.streak = 0; });
    if (g.pass < V.passes && g.waste.length) step(() => { g.stock = g.waste.reverse(); g.waste = []; g.pass++; });
  }
  // w: indeks karty na planszy albo 'w' (wierzch stosu)
  const card = w => w === 'w' ? g.waste.at(-1) : g.table[w];
  const take = w => { if (w === 'w') g.waste.pop(); else g.table[w] = null; };

  function tap(w) {
    if (g.over || (w !== 'w' && covered(w))) return;
    const c = card(w);
    if (!pyr) {
      if (w === 'w') return;
      const top = g.waste.at(-1), diff = Math.abs(c.r - top.r);
      if (diff === 1 || diff === 12) step(() => { take(w); g.waste.push(c); g.streak++; g.score += g.streak * 10; });
      return;
    }
    if (c.r === 13) return step(() => { take(w); g.score += 5; });
    if (sel != null && sel !== w && card(sel) && card(sel).r + c.r === 13)
      return step(() => { const a = sel; take(a); take(w); g.score += 10; });
    sel = sel === w ? null : w; render();
  }

  function moves() {
    if (g.stock.length || (g.pass < V.passes && g.waste.length)) return true;
    const open = g.table.map((c, i) => c && !covered(i) ? c : null).filter(Boolean), top = g.waste.at(-1);
    if (!pyr) return !!top && open.some(c => [1, 12].includes(Math.abs(c.r - top.r)));
    const all = top ? [...open, top] : open;
    return all.some((a, i) => a.r === 13 || all.slice(i + 1).some(b => a.r + b.r === 13));
  }
  function check() {
    const won = g.table.every(c => !c);
    if (!won && moves()) return;
    g.over = true;
    if (won) store.set(key + '.wins', store.get(key + '.wins', 0) + 1);
    setTimeout(() => alive && modal(won ? tr('Wygrana! 🎉', 'You win! 🎉') : tr('Koniec ruchów', 'No more moves'), `${tr('Punkty', 'Score')}: ${g.score}`,
      [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]), 350);
  }

  function render() {
    $('#info').textContent = `${tr('Punkty', 'Score')}: ${g.score} · ${tr('talia', 'stock')}: ${g.stock.length}` + (pyr ? ` · ${tr('przejście', 'pass')} ${g.pass}/${V.passes}` : '');
    const board = el('div', 'board'); main.textContent = ''; main.append(board);
    const { cw, ch, gap } = cardSize(V.cols, pyr ? 5.6 : 4.2);
    const width = V.cols * (cw + gap) + gap, rowH = ch * .55, top = 10;
    board.style.width = width + 'px';
    const add = (c, x, y, z, opts = {}) => {
      const e = cardEl(c);
      if (opts.down) e.classList.add('down'); if (opts.dim) e.classList.add('dim'); if (opts.sel) e.classList.add('sel');
      e.style.zIndex = z; e.style.transition = 'none'; place(e, x, y);
      if (opts.tap) e.onpointerdown = ev => { ev.preventDefault(); opts.tap(); };
      board.append(e);
    };
    g.table.forEach((c, i) => {
      if (!c) return;
      const [r, x] = spots[i], hid = covered(i);
      add(c, gap + x * (cw + gap), top + r * rowH, r + 1, { down: !pyr && hid, dim: pyr && hid, sel: sel === i, tap: () => tap(i) });
    });
    const y = top + (pyr ? 6 : 3) * rowH + ch + 24;
    const sx = width / 2 - cw - 12, wx = width / 2 + 12;
    const slot = el('div', 'slot', g.stock.length || g.pass >= V.passes ? '' : '↻'); place(slot, sx, y); slot.onclick = draw; board.append(slot);
    if (g.stock.length) add(g.stock.at(-1), sx, y, 20, { down: true, tap: draw });
    if (g.waste.length) add(g.waste.at(-1), wx, y, 20, { sel: sel === 'w', tap: () => tap('w') });
    board.style.height = y + ch + 12 + 'px';
  }

  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (!g.over && undo.length) { g = JSON.parse(undo.pop()); sel = null; save(); render(); } }),
    button('?', () => modal(V.name, V.help, [['OK']])));
  const saved = store.get(key + '.game', null);
  if (saved) { g = saved.g; undo = saved.undo; render(); } else fresh();
  return { resize: render, stop: () => { alive = false; } };
}
