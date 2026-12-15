'use strict';
function sudoku() {
  const LEVELS = { e: [40, tr('Łatwy', 'Easy')], m: [32, tr('Średni', 'Medium')], h: [26, tr('Trudny', 'Hard')] };
  let level = store.get('sudoku.level', 'e'), g, sel = null, noteMode = false, timer, undo = [], noteBtn;

  const peersOf = Array.from({ length: 81 }, (_, i) => {
    const r = i / 9 | 0, c = i % 9, out = [];
    for (let j = 0; j < 81; j++) { const R = j / 9 | 0, C = j % 9; if (j !== i && (R === r || C === c || (R / 3 | 0) === (r / 3 | 0) && (C / 3 | 0) === (c / 3 | 0))) out.push(j); }
    return out;
  });
  const options = (b, i) => { const used = new Set(peersOf[i].map(j => b[j])); return [1, 2, 3, 4, 5, 6, 7, 8, 9].filter(n => !used.has(n)); };
  // liczy rozwiązania (do „limit”), zaczynając od pola z najmniejszą liczbą możliwości; przy limit=1 wypełnia planszę
  function solve(b, limit, random) {
    let best = -1, opts = null;
    for (let i = 0; i < 81; i++) if (!b[i]) { const o = options(b, i); if (!opts || o.length < opts.length) { best = i; opts = o; if (o.length < 2) break; } }
    if (best < 0) return 1;
    let found = 0;
    for (const n of random ? shuffle(opts) : opts) {
      b[best] = n; found += solve(b, limit - found, random);
      if (found >= limit) { if (!random) b[best] = 0; return found; }
    }
    b[best] = 0; return found;
  }
  function generate(givens) {
    const full = Array(81).fill(0); solve(full, 1, true);
    const puzzle = full.slice(); let left = 81;
    for (const i of shuffle([...puzzle.keys()])) {
      if (left <= givens) break;
      const v = puzzle[i]; puzzle[i] = 0;
      if (solve(puzzle.slice(), 2, false) === 1) left--; else puzzle[i] = v; // tylko jedno rozwiązanie
    }
    return { puzzle, full };
  }

  const save = () => g.done ? store.del('sudoku.game') : store.set('sudoku.game', { g, level });
  const info = () => $('#info').textContent = fmtTime(g.secs);
  function fresh() {
    const { puzzle, full } = generate(LEVELS[level][0]);
    g = { puzzle, full, val: puzzle.slice(), notes: Array.from({ length: 81 }, () => []), secs: 0, done: false };
    sel = null; undo = []; save(); render();
  }
  function put(n) { // 0 = wymaż
    if (g.done || sel == null || g.puzzle[sel]) return;
    undo.push(JSON.stringify([g.val, g.notes]));
    if (noteMode && n) {
      if (g.val[sel]) return;
      const k = g.notes[sel].indexOf(n); k < 0 ? g.notes[sel].push(n) : g.notes[sel].splice(k, 1);
    } else {
      g.val[sel] = g.val[sel] === n ? 0 : n;
      g.notes[sel] = [];
      if (g.val[sel]) peersOf[sel].forEach(j => g.notes[j] = g.notes[j].filter(x => x !== g.val[j] && x !== n));
    }
    if (g.val.every((v, i) => v === g.full[i])) {
      g.done = true;
      const bk = 'sudoku.best.' + level, prev = store.get(bk, null), isBest = prev == null || g.secs < prev;
      if (isBest) store.set(bk, g.secs);
      modal(tr('Wygrana! 🎉', 'You win! 🎉'), `${tr('Czas', 'Time')}: ${fmtTime(g.secs)}\n${isBest ? tr('Nowy rekord!', 'New best time!') : tr('Rekord', 'Best') + ': ' + fmtTime(prev)}`,
        [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]);
    }
    save(); render();
  }
  function render() {
    const wrap = el('div', 'sud'), grid = el('div', 'sgrid'), pad = el('div', 'spad');
    const size = Math.max(270, Math.min(main.clientWidth - 16, main.clientHeight - 150, 1400));
    wrap.style.width = size + 'px'; wrap.style.setProperty('--s', size / 9 + 'px');
    const sv = sel != null ? g.val[sel] : 0;
    g.val.forEach((v, i) => {
      const b = el('button', 'sc');
      const r = i / 9 | 0, c = i % 9;
      if (c % 3 === 2 && c < 8) b.classList.add('br'); if (r % 3 === 2 && r < 8) b.classList.add('bb');
      if (g.puzzle[i]) b.classList.add('given');
      if (sel != null && peersOf[sel].includes(i)) b.classList.add('peer');
      if (sv && v === sv) b.classList.add('same');
      if (sel === i) b.classList.add('cur');
      if (v && peersOf[i].some(j => g.val[j] === v)) b.classList.add('bad');
      if (v) b.textContent = v;
      else if (g.notes[i].length) { const n = el('span', 'notes'); for (let k = 1; k <= 9; k++) n.append(el('i', null, g.notes[i].includes(k) ? k : '')); b.append(n); }
      b.onclick = () => { sel = i; render(); };
      grid.append(b);
    });
    for (let n = 1; n <= 9; n++) {
      const b = button(String(n), () => put(n)); if (g.val.filter(v => v === n).length >= 9) b.disabled = true; pad.append(b);
    }
    pad.append(button(tr('Wymaż', 'Erase'), () => put(0), 'wide'));
    wrap.append(grid, pad); main.textContent = ''; main.append(wrap); info();
  }
  const keys = e => {
    if (!$('#modal').hidden) return;
    if (/^[1-9]$/.test(e.key)) put(+e.key);
    else if (e.key === 'Backspace' || e.key === 'Delete' || e.key === '0') put(0);
    else if (e.key.startsWith('Arrow')) {
      const d = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -9, ArrowDown: 9 }[e.key];
      sel = sel == null ? 40 : (sel + d + 81) % 81; e.preventDefault(); render();
    }
  };
  addEventListener('keydown', keys);
  noteBtn = button('✎ ' + tr('Notatki', 'Notes'), () => { noteMode = !noteMode; noteBtn.classList.toggle('on', noteMode); });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (!g.done && undo.length) { [g.val, g.notes] = JSON.parse(undo.pop()); save(); render(); } }), noteBtn,
    select(Object.entries(LEVELS).map(([k, v]) => [k, v[1]]), level, v => { level = v; store.set('sudoku.level', v); fresh(); }),
    button('?', () => modal('Sudoku', tr('Wpisz cyfry 1–9 tak, żeby nie powtarzały się w wierszu, kolumnie ani w kwadracie 3×3. Konflikty świecą się na czerwono. „Notatki” pozwalają zapisać małe cyfry-kandydatów.',
      'Fill in 1–9 with no repeats in any row, column or 3×3 box. Conflicts turn red. “Notes” lets you pencil in candidates.'), [['OK']])));
  const saved = store.get('sudoku.game', null);
  if (saved && saved.level === level) { g = saved.g; render(); } else fresh();
  timer = setInterval(() => { if (!g.done && !document.hidden) { g.secs++; info(); if (g.secs % 5 === 0) save(); } }, 1000);
  return { resize: render, stop: () => { clearInterval(timer); removeEventListener('keydown', keys); save(); } };
}
