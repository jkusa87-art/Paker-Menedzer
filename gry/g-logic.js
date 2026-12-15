'use strict';
const PAL = ['#e5484d', '#f08a24', '#ffe066', '#5fd07a', '#5aa9ff', '#b18cff', '#4fd1d9', '#ff8fb8'];
const helpBtn = (title, text) => button('?', () => modal(title, text, [['OK']]));

// ───────── 2048 ─────────
function g2048() {
  let g, score, prev, won, over, keep;
  const TC = v => { const k = Math.log2(v); const cols = ['#3a3a42', '#4a4a53', '#6a5a50', '#8a5a2f', '#b8681f', '#e07a14', '#f08a24', '#ffa040', '#ffb865', '#ffd37a', '#ffe08a', '#fff1b3']; return cols[Math.min(k, 11)]; };
  function fresh() { g = Array.from({ length: 4 }, () => Array(4).fill(0)); score = 0; prev = null; won = false; over = false; spawn(); spawn(); render(); }
  function spawn() { const free = []; g.forEach((r, i) => r.forEach((v, j) => !v && free.push([i, j]))); if (!free.length) return; const [i, j] = free[Math.random() * free.length | 0]; g[i][j] = Math.random() < .9 ? 2 : 4; }
  function slide(row) { const a = row.filter(v => v); let s = 0; for (let i = 0; i < a.length - 1; i++) if (a[i] === a[i + 1]) { a[i] *= 2; s += a[i]; a.splice(i + 1, 1); } while (a.length < 4) a.push(0); return [a, s]; }
  function move(d) {
    if (over) return; const before = JSON.stringify(g), snapshot = [g.map(r => r.slice()), score]; let gained = 0;
    const get = (i, k) => d === 0 ? g[i][k] : d === 1 ? g[i][3 - k] : d === 2 ? g[k][i] : g[3 - k][i];
    const set = (i, k, v) => { if (d === 0) g[i][k] = v; else if (d === 1) g[i][3 - k] = v; else if (d === 2) g[k][i] = v; else g[3 - k][i] = v; };
    for (let i = 0; i < 4; i++) { const [r, s] = slide([0, 1, 2, 3].map(k => get(i, k))); gained += s; r.forEach((v, k) => set(i, k, v)); }
    if (JSON.stringify(g) === before) return; prev = snapshot; score += gained; spawn(); render();
    if (!won && g.some(r => r.includes(2048))) { won = true; modal('2048!', tr('Gratulacje, jest 2048! Możesz grać dalej.', 'Congratulations, you made 2048! You can keep playing.'), [[tr('Graj dalej', 'Keep going')]]); }
    if (!canMove()) { over = true; best('2048', score); render(); modal(tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score, [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]); }
  }
  function canMove() { for (let i = 0; i < 4; i++) for (let j = 0; j < 4; j++) { if (!g[i][j]) return true; if (i < 3 && g[i][j] === g[i + 1][j]) return true; if (j < 3 && g[i][j] === g[i][j + 1]) return true; } return false; }
  function render() {
    const size = boardSize(4, 150, 1100), cell = Math.floor((size - 30) / 4), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('rekord ', 'best ') + best('2048', score);
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(4,${cell}px);gap:8px;padding:8px;background:#222226;border-radius:14px;border:2px solid #f08a24;box-shadow:0 0 18px var(--glow);touch-action:none`;
    g.forEach(r => r.forEach(v => { const c = el('div', null, v || ''); c.style.cssText = `width:${cell}px;height:${cell}px;border-radius:10px;display:flex;align-items:center;justify-content:center;font-weight:800;font-size:${cell * (v > 999 ? .3 : v > 99 ? .38 : .46)}px;background:${v ? TC(v) : '#2c2c33'};color:${v > 4 ? '#17171a' : '#f2f2f4'}`; bd.append(c); }));
    let sx, sy; bd.onpointerdown = e => { sx = e.clientX; sy = e.clientY; }; bd.onpointerup = e => { if (sx == null) return; const dx = e.clientX - sx, dy = e.clientY - sy; sx = null; if (Math.hypot(dx, dy) < 24) return; Math.abs(dx) > Math.abs(dy) ? move(dx < 0 ? 0 : 1) : move(dy < 0 ? 2 : 3); };
    w.append(bd, el('div', 'gtext sm', tr('Przesuwaj palcem lub strzałkami', 'Swipe or use the arrow keys')));
  }
  keep = onKeys(e => { const d = { ArrowLeft: 0, a: 0, ArrowRight: 1, d: 1, ArrowUp: 2, w: 2, ArrowDown: 3, s: 3 }[e.key]; if (d == null) return false; move(d); });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button(tr('Cofnij', 'Undo'), () => { if (prev) { g = prev[0]; score = prev[1]; prev = null; over = false; render(); } }), helpBtn('2048', tr('Przesuwaj kafelki. Gdy dwa takie same się zetkną, łączą się w jeden. Zbuduj kafelek 2048.', 'Slide the tiles. When two equal tiles touch they merge. Build the 2048 tile.')));
  fresh();
  return { resize: render, stop() { keep(); } };
}

// ───────── Wieże Hanoi ─────────
function hanoi() {
  let n = store.get('hanoi.n', 4), pegs, sel, moves, done;
  function fresh() { pegs = [Array.from({ length: n }, (_, i) => n - i), [], []]; sel = null; moves = 0; done = false; render(); }
  function click(p) {
    if (done) return;
    if (sel == null) { if (pegs[p].length) sel = p; } else {
      if (sel !== p) { const d = pegs[sel][pegs[sel].length - 1], top = pegs[p][pegs[p].length - 1]; if (!top || d < top) { pegs[p].push(pegs[sel].pop()); moves++; } }
      sel = null;
    }
    render();
    if (pegs[2].length === n || pegs[1].length === n) { done = true; modal(tr('Brawo!', 'Well done!'), tr('Ruchów: ', 'Moves: ') + moves + tr(' (minimum: ', ' (minimum: ') + (Math.pow(2, n) - 1) + ')', [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); }
  }
  function render() {
    $('#info').textContent = tr('Ruchy ', 'Moves ') + moves + ' · min ' + (Math.pow(2, n) - 1);
    const W = Math.min(main.clientWidth - 20, 1500), pw = Math.floor(W / 3) - 8, H = Math.min(main.clientHeight - 140, 820), dh = Math.max(16, Math.min(70, Math.floor((H - 30) / (n + 1))));
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const row = el('div'); row.style.cssText = 'display:flex;gap:10px';
    pegs.forEach((p, i) => {
      const peg = el('button'); peg.style.cssText = `width:${pw}px;height:${H}px;background:#222226;border:2px solid ${sel === i ? '#ffd2a3' : '#f08a24'};border-radius:14px;position:relative;cursor:pointer;padding:0;touch-action:manipulation`;
      const rod = el('div'); rod.style.cssText = `position:absolute;left:50%;bottom:10px;width:10px;height:${H - 30}px;margin-left:-5px;background:#6a6a74;border-radius:5px`; peg.append(rod);
      p.forEach((d, k) => { const b = el('div'); const bw = 28 + (pw - 40) * d / n; b.style.cssText = `position:absolute;bottom:${10 + k * (dh + 2)}px;left:50%;width:${bw}px;height:${dh}px;margin-left:${-bw / 2}px;background:${PAL[(d - 1) % PAL.length]};border-radius:8px;box-shadow:inset 0 3px 0 #ffffff44,0 2px 4px #0006;${sel === i && k === p.length - 1 ? 'transform:translateY(-14px)' : ''}`; peg.append(b); });
      peg.onclick = () => click(i); row.append(peg);
    });
    w.append(row, el('div', 'gtext sm', tr('Dotknij słupek, z którego zdejmujesz krążek, a potem słupek docelowy', 'Tap the peg to take a disc from, then the peg to put it on')));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([3, 4, 5, 6, 7, 8].map(k => [k, k + tr(' krążków', ' discs')]), n, v => { n = +v; store.set('hanoi.n', n); fresh(); }), helpBtn(tr('Wieże Hanoi', 'Tower of Hanoi'), tr('Przenieś wszystkie krążki na inny słupek. Wolno przenosić jeden krążek naraz i nigdy nie kłaść większego na mniejszym.', 'Move all discs to another peg. Move one disc at a time and never put a larger disc on a smaller one.')));
  fresh();
  return { resize: render, stop() { } };
}

// ───────── Lights Out ─────────
function lightsout() {
  let n = store.get('lights.n', 5), g, moves, done;
  function fresh() { do { g = Array(n * n).fill(0); for (let k = 0; k < n * n * 2; k++) toggle(Math.random() * n * n | 0); } while (g.every(v => !v)); moves = 0; done = false; render(); }
  function toggle(i) { const r = i / n | 0, c = i % n; [[0, 0], [1, 0], [-1, 0], [0, 1], [0, -1]].forEach(([dr, dc]) => { const y = r + dr, x = c + dc; if (y >= 0 && y < n && x >= 0 && x < n) g[y * n + x] ^= 1; }); }
  function click(i) { if (done) return; toggle(i); moves++; render(); if (g.every(v => !v)) { done = true; modal(tr('Brawo!', 'Well done!'), tr('Ruchów: ', 'Moves: ') + moves, [[tr('Nowa plansza', 'New board'), fresh], [tr('Zamknij', 'Close')]]); } }
  function render() {
    $('#info').textContent = tr('Ruchy ', 'Moves ') + moves + ' · ' + tr('zapalone: ', 'on: ') + g.filter(v => v).length;
    const cell = Math.floor(boardSize(n, 130, 1100) / n) - 6, w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${n},${cell}px);gap:6px;padding:10px;background:#222226;border-radius:14px;border:2px solid #f08a24`;
    g.forEach((v, i) => { const b = el('button', 'gsq' + (v ? ' lit' : '')); b.style.cssText = `width:${cell}px;height:${cell}px;border-radius:12px`; b.onclick = () => click(i); bd.append(b); });
    w.append(bd, el('div', 'gtext sm', tr('Dotknięcie przełącza pole i jego sąsiadów – zgaś wszystkie', 'A tap toggles a cell and its neighbours – turn them all off')));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([[4, '4×4'], [5, '5×5'], [6, '6×6'], [7, '7×7']], n, v => { n = +v; store.set('lights.n', n); fresh(); }), helpBtn('Lights Out', tr('Kliknięcie zmienia pole oraz jego cztery sąsiednie pola. Zgaś wszystkie świecące pola.', 'A click toggles the cell and its four neighbours. Turn off every lit cell.')));
  fresh();
  return { resize: render, stop() { } };
}

// ───────── Nonogram ─────────
function nonogram() {
  let n = store.get('nono.n', 10), sol, g, rowC, colC, markMode = false, done, drag = null;
  const runs = a => { const r = []; let c = 0; a.forEach(v => { if (v === 1) c++; else if (c) { r.push(c); c = 0; } }); if (c) r.push(c); return r.length ? r : [0]; };
  function fresh() {
    do { sol = Array.from({ length: n }, () => Array.from({ length: n }, () => Math.random() < .55 ? 1 : 0)); } while (sol.some(r => !r.includes(1)) || sol[0].some((_, j) => !sol.some(r => r[j])));
    rowC = sol.map(runs); colC = sol[0].map((_, j) => runs(sol.map(r => r[j]))); g = Array.from({ length: n }, () => Array(n).fill(0)); done = false; render();
  }
  function solved() { return g.every((r, i) => runs(r.map(v => v === 1 ? 1 : 0)).join() === rowC[i].join()) && g[0].every((_, j) => runs(g.map(r => r[j] === 1 ? 1 : 0)).join() === colC[j].join()); }
  function apply(i, j, val) { if (g[i][j] !== val) { g[i][j] = val; paint(i, j); } }
  let cells;
  function paint(i, j) { const c = cells[i][j], v = g[i][j]; c.style.background = v === 1 ? 'linear-gradient(#ffb25c,#f08a24)' : '#2c2c33'; c.textContent = v === 2 ? '×' : ''; }
  function render() {
    const maxC = Math.max(...colC.map(c => c.length)), maxR = Math.max(...rowC.map(r => r.length));
    const avail = Math.min(main.clientWidth - 20, 1500), cell = Math.max(14, Math.min(90, Math.floor(Math.min(avail / (n + maxR * .55), (main.clientHeight - 150) / (n + maxC * .8)))));
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w); cells = Array.from({ length: n }, () => []);
    const t = el('div'); t.style.cssText = `display:grid;grid-template-columns:auto repeat(${n},${cell}px);gap:2px;padding:8px;background:#222226;border-radius:12px;border:2px solid #f08a24;touch-action:none;user-select:none`;
    t.append(el('div')); const fs = Math.max(10, cell * .42);
    colC.forEach(c => { const d = el('div'); d.style.cssText = `display:flex;flex-direction:column;justify-content:flex-end;align-items:center;font-size:${fs}px;font-weight:700;color:#ffd2a3;line-height:1.15`; c.forEach(x => d.append(el('span', null, x))); t.append(d); });
    for (let i = 0; i < n; i++) {
      const d = el('div'); d.style.cssText = `display:flex;gap:5px;justify-content:flex-end;align-items:center;padding-right:6px;font-size:${fs}px;font-weight:700;color:#ffd2a3`; rowC[i].forEach(x => d.append(el('span', null, x))); t.append(d);
      for (let j = 0; j < n; j++) { const c = el('div'); c.dataset.i = i; c.dataset.j = j; c.style.cssText = `height:${cell}px;border-radius:4px;display:flex;align-items:center;justify-content:center;color:#f2f2f4;font-weight:700;font-size:${cell * .7}px;cursor:pointer;${(j + 1) % 5 === 0 && j < n - 1 ? 'margin-right:3px;' : ''}${(i + 1) % 5 === 0 && i < n - 1 ? 'margin-bottom:3px;' : ''}`; cells[i][j] = c; t.append(c); paint(i, j); }
    }
    t.onpointerdown = e => {
      const c = e.target.closest('[data-i]'); if (!c || done) return; e.preventDefault();
      const i = +c.dataset.i, j = +c.dataset.j, want = (e.button === 2 || markMode) ? 2 : 1, cur = g[i][j];
      drag = { val: cur === want ? 0 : want, from: want }; apply(i, j, drag.val); t.setPointerCapture(e.pointerId);
    };
    t.onpointermove = e => { if (!drag) return; const c = document.elementFromPoint(e.clientX, e.clientY)?.closest?.('[data-i]'); if (c) { const i = +c.dataset.i, j = +c.dataset.j; if (drag.val === 0 || g[i][j] === 0 || g[i][j] === drag.val) apply(i, j, drag.val); } };
    t.onpointerup = t.onpointercancel = () => { if (!drag) return; drag = null; if (solved()) { done = true; modal(tr('Brawo!', 'Well done!'), tr('Obrazek rozwiązany.', 'Picture solved.'), [[tr('Nowy', 'New'), fresh], [tr('Zamknij', 'Close')]]); } };
    t.oncontextmenu = e => e.preventDefault();
    const modeBtn = button(markMode ? '× ' + tr('Znacznik', 'Mark') : '■ ' + tr('Zamaluj', 'Fill'), () => { markMode = !markMode; modeBtn.textContent = markMode ? '× ' + tr('Znacznik', 'Mark') : '■ ' + tr('Zamaluj', 'Fill'); }, 'primary');
    w.append(t, modeBtn, el('div', 'gtext sm', tr('Przeciągaj, by malować kilka pól. Prawy przycisk myszy lub tryb „Znacznik” stawia ×.', 'Drag to paint several cells. Right click or “Mark” mode places ×.')));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([[5, '5×5'], [10, '10×10'], [15, '15×15']], n, v => { n = +v; store.set('nono.n', n); fresh(); }), helpBtn('Nonogram', tr('Liczby przy wierszach i kolumnach mówią, ile kolejnych pól trzeba zamalować w danej grupie. Grupy są rozdzielone co najmniej jednym pustym polem. Odtwórz obrazek.', 'The numbers beside rows and columns give the lengths of consecutive filled groups, separated by at least one empty cell. Recreate the picture.')));
  fresh();
  return { resize: render, stop() { } };
}

// ───────── Kakuro ─────────
function kakuro() {
  const N = 8; let level = store.get('kak.level', 'm'), cells, sel, done;
  function build() {
    for (let attempt = 0; attempt < 400; attempt++) {
      const p = { e: .12, m: .2, h: .26 }[level], cs = Array.from({ length: N }, (_, r) => Array.from({ length: N }, (_, c) => ({ t: (r === 0 || c === 0 || Math.random() < p) ? 'b' : 'w', a: 0, d: 0, v: 0, sol: 0 })));
      let changed = true;
      while (changed) {
        changed = false;
        for (let r = 1; r < N; r++) for (let c = 1; c < N; c++) if (cs[r][c].t === 'w') {
          const hl = (cs[r][c - 1].t === 'w' || (c + 1 < N && cs[r][c + 1].t === 'w')), vl = (cs[r - 1][c].t === 'w' || (r + 1 < N && cs[r + 1][c].t === 'w'));
          if (!hl || !vl) { cs[r][c].t = 'b'; changed = true; }
        }
      }
      const whites = []; for (let r = 1; r < N; r++) for (let c = 1; c < N; c++) if (cs[r][c].t === 'w') whites.push([r, c]);
      if (whites.length < 18) continue;
      const runsH = [], runsV = [];
      for (let r = 1; r < N; r++) { let c = 1; while (c < N) { if (cs[r][c].t === 'w') { const s = c; while (c < N && cs[r][c].t === 'w') c++; runsH.push([r, s, c - s]); } else c++; } }
      for (let c = 1; c < N; c++) { let r = 1; while (r < N) { if (cs[r][c].t === 'w') { const s = r; while (r < N && cs[r][c].t === 'w') r++; runsV.push([c, s, r - s]); } else r++; } }
      let steps = 0; const used = (r, c) => { const out = new Set(); for (let x = c - 1; x >= 1 && cs[r][x].t === 'w'; x--) out.add(cs[r][x].sol); for (let x = c + 1; x < N && cs[r][x].t === 'w'; x++) out.add(cs[r][x].sol); for (let y = r - 1; y >= 1 && cs[y][c].t === 'w'; y--) out.add(cs[y][c].sol); for (let y = r + 1; y < N && cs[y][c].t === 'w'; y++) out.add(cs[y][c].sol); return out; };
      const fill = k => { if (k === whites.length) return true; if (++steps > 20000) return false; const [r, c] = whites[k], u = used(r, c); for (const d of shuffle([1, 2, 3, 4, 5, 6, 7, 8, 9])) { if (u.has(d)) continue; cs[r][c].sol = d; if (fill(k + 1)) return true; } cs[r][c].sol = 0; return false; };
      if (!fill(0)) continue;
      runsH.forEach(([r, s, len]) => { let t = 0; for (let i = 0; i < len; i++) t += cs[r][s + i].sol; cs[r][s - 1].a = t; });
      runsV.forEach(([c, s, len]) => { let t = 0; for (let i = 0; i < len; i++) t += cs[s + i][c].sol; cs[s - 1][c].d = t; });
      return cs;
    }
    return null;
  }
  function fresh() { cells = build(); sel = null; done = false; render(); }
  function groups(r, c) {
    const hs = [], vs = []; let x = c; while (x - 1 >= 1 && cells[r][x - 1].t === 'w') x--; for (; x < N && cells[r][x].t === 'w'; x++) hs.push(cells[r][x]);
    let y = r; while (y - 1 >= 1 && cells[y - 1][c].t === 'w') y--; for (; y < N && cells[y][c].t === 'w'; y++) vs.push(cells[y][c]);
    const sh = cells[r][x - hs.length - 1].a, sv = cells[y - vs.length - 1][c].d; return [[hs, sh], [vs, sv]];
  }
  function check() {
    const bad = new Set(); let ok = true;
    for (let r = 1; r < N; r++) for (let c = 1; c < N; c++) { const k = cells[r][c]; if (k.t !== 'w') continue; if (!k.v) ok = false;
      for (const [grp, sum] of groups(r, c)) { const vals = grp.map(x => x.v).filter(v => v); if (new Set(vals).size !== vals.length) { bad.add(k); ok = false; } if (grp.every(x => x.v)) { if (vals.reduce((a, b) => a + b, 0) !== sum) { bad.add(k); ok = false; } } else if (vals.reduce((a, b) => a + b, 0) >= sum) { bad.add(k); ok = false; } } }
    return [ok, bad];
  }
  function setVal(v) { if (done || !sel) return; const k = cells[sel[0]][sel[1]]; k.v = v; render(); const [ok] = check(); if (ok) { done = true; modal(tr('Brawo!', 'Well done!'), tr('Kakuro rozwiązane.', 'Kakuro solved.'), [[tr('Nowa plansza', 'New board'), fresh], [tr('Zamknij', 'Close')]]); } }
  function render() {
    if (!cells) { main.textContent = ''; main.append(el('div', 'gtext', 'Nie udało się wygenerować planszy')); return; }
    const cell = Math.floor(Math.min((main.clientWidth - 24) / N, (main.clientHeight - 190) / N, 130)), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const [, bad] = check();
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${N},${cell}px);gap:2px;padding:6px;background:#222226;border-radius:12px;border:2px solid #f08a24`;
    for (let r = 0; r < N; r++) for (let c = 0; c < N; c++) {
      const k = cells[r][c], d = el('button'); d.style.cssText = `width:${cell}px;height:${cell}px;border:0;padding:0;position:relative;border-radius:4px;`;
      if (k.t === 'b') {
        d.style.background = '#3b3b44'; d.disabled = true;
        if (k.a || k.d) { d.style.background = 'linear-gradient(to top right,#3b3b44 49%,#f08a24 49%,#f08a24 51%,#3b3b44 51%)'; if (k.a) d.append(Object.assign(el('span', null, k.a), { style: `position:absolute;right:${cell * .1}px;top:${cell * .04}px;font-size:${cell * .3}px;font-weight:700;color:#ffd2a3` })); if (k.d) d.append(Object.assign(el('span', null, k.d), { style: `position:absolute;left:${cell * .1}px;bottom:${cell * .04}px;font-size:${cell * .3}px;font-weight:700;color:#ffd2a3` })); }
      } else {
        const on = sel && sel[0] === r && sel[1] === c; d.className = 'gsq'; d.style.background = on ? '#f08a24' : '#f2f2f4'; d.style.color = bad.has(k) ? '#d32f2f' : on ? '#17171a' : '#17171a'; d.style.fontSize = cell * .55 + 'px'; d.textContent = k.v || '';
        d.onclick = () => { sel = [r, c]; render(); };
      }
      bd.append(d);
    }
    const pad = el('div', 'spad'); pad.style.cssText = `display:grid;grid-template-columns:repeat(5,1fr);gap:6px;width:${Math.min(cell * N, 720)}px`;
    for (let v = 1; v <= 9; v++) pad.append(button(String(v), () => setVal(v)));
    pad.append(button('⌫', () => setVal(0)));
    w.append(bd, pad);
  }
  const keys = onKeys(e => { if (/^[1-9]$/.test(e.key)) setVal(+e.key); else if (e.key === 'Backspace' || e.key === 'Delete' || e.key === '0') setVal(0); else if (e.key.startsWith('Arrow') && sel) { const d = { ArrowLeft: [0, -1], ArrowRight: [0, 1], ArrowUp: [-1, 0], ArrowDown: [1, 0] }[e.key]; let [r, c] = sel; for (let i = 0; i < N; i++) { r += d[0]; c += d[1]; if (r < 1 || c < 1 || r >= N || c >= N) break; if (cells[r][c].t === 'w') { sel = [r, c]; render(); break; } } } else return false; });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button(tr('Podpowiedź', 'Hint'), () => { if (sel && !done) { setVal(cells[sel[0]][sel[1]].sol); } }),
    select([['e', tr('Łatwy', 'Easy')], ['m', tr('Średni', 'Medium')], ['h', tr('Trudny', 'Hard')]], level, v => { level = v; store.set('kak.level', v); fresh(); }),
    helpBtn('Kakuro', tr('Wpisz cyfry 1–9 w białe pola. Suma cyfr w grupie musi równać się liczbie w szarym polu (nad przekątną – poziomo w prawo, pod przekątną – pionowo w dół), a cyfry w grupie nie mogą się powtarzać. „Podpowiedź” uzupełnia zaznaczone pole.', 'Enter digits 1–9 in the white cells. Each group must add up to the number in the grey cell (above the diagonal – across, below – down), with no repeated digits in a group. “Hint” fills the selected cell.')));
  fresh();
  return { resize: render, stop() { keys(); } };
}

// ───────── Memory ─────────
function memory() {
  const IDS = LIST.map(g => g.id); let size = store.get('mem.size', '4x4'), cards, open, moves, found, locked, t0, timer, done;
  function fresh() {
    const [c, r] = size.split('x').map(Number), pairs = c * r / 2; const ids = shuffle(IDS.slice()).slice(0, pairs);
    cards = shuffle(ids.concat(ids)).map((id, i) => ({ id, i, up: false, ok: false })); open = []; moves = 0; found = 0; locked = false; done = false; t0 = null; clearInterval(timer); render(); info();
  }
  function info() { const s = t0 ? Math.floor((Date.now() - t0) / 1000) : 0; $('#info').textContent = tr('Ruchy ', 'Moves ') + moves + ' · ' + fmtTime(s); }
  function click(i) {
    const k = cards[i]; if (locked || k.up || k.ok || done) return; if (!t0) { t0 = Date.now(); timer = setInterval(info, 1000); }
    k.up = true; open.push(k); render();
    if (open.length === 2) {
      moves++; locked = true;
      if (open[0].id === open[1].id) { open.forEach(x => x.ok = true); found++; open = []; locked = false; render(); if (found === cards.length / 2) { done = true; clearInterval(timer); const s = Math.floor((Date.now() - t0) / 1000); modal(tr('Brawo!', 'Well done!'), tr('Ruchy: ', 'Moves: ') + moves + tr(', czas: ', ', time: ') + fmtTime(s), [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); } }
      else setTimeout(() => { open.forEach(x => x.up = false); open = []; locked = false; render(); }, 800);
    }
    info();
  }
  function render() {
    const [c, r] = size.split('x').map(Number), cell = Math.floor(Math.min((main.clientWidth - 24) / c - 8, (main.clientHeight - 60) / r - 8, 260)), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${c},${cell}px);gap:8px`;
    cards.forEach((k, i) => {
      const b = el('button'); b.style.cssText = `width:${cell}px;height:${cell}px;border-radius:12px;padding:0;cursor:pointer;border:2px solid ${k.ok ? '#5fd07a' : '#f08a24'};background:${k.up || k.ok ? '#2c2c33' : 'repeating-linear-gradient(45deg,#3a3a42 0 6px,#2c2c32 6px 12px)'};display:flex;align-items:center;justify-content:center;touch-action:manipulation;${k.ok ? 'opacity:.75' : ''}`;
      const im = el('img'); im.src = 'img/' + (k.up || k.ok ? k.id : 'paker') + '.png'; im.style.cssText = `width:${cell * .8}px;height:${cell * .8}px;object-fit:contain;pointer-events:none`; im.draggable = false; b.append(im);
      b.onclick = () => click(i); bd.append(b);
    });
    w.append(bd);
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([['4x4', '4×4'], ['5x4', '5×4'], ['6x6', '6×6']], size, v => { size = v; store.set('mem.size', v); fresh(); }), helpBtn('Memory', tr('Odkrywaj po dwie karty i szukaj takich samych obrazków. Znalezione pary zostają odkryte.', 'Flip two cards at a time and look for matching pictures. Found pairs stay face up.')));
  fresh();
  return { resize: render, stop() { clearInterval(timer); } };
}

// ───────── Pętla (Flow) ─────────
function flow() {
  let n = store.get('flow.n', 6), ends, sol, paths, drag, done, cellEls = [];
  function gen() {
    for (let at = 0; at < 800; at++) {
      const own = Array(n * n).fill(-1), P = []; let ok = true;
      const nb = i => { const r = i / n | 0, c = i % n, o = []; if (r > 0) o.push(i - n); if (r < n - 1) o.push(i + n); if (c > 0) o.push(i - 1); if (c < n - 1) o.push(i + 1); return o; };
      const freeN = i => nb(i).filter(x => own[x] < 0);
      while (own.some(v => v < 0)) {
        const free = [...own.keys()].filter(i => own[i] < 0); free.sort((a, b) => freeN(a).length - freeN(b).length + (Math.random() - .5)); let cur = free[0]; const path = [cur]; own[cur] = P.length;
        const L = 3 + Math.random() * (n * 1.4) | 0;
        while (path.length < L) { const o = freeN(cur); if (!o.length) break; o.sort((a, b) => freeN(a).length - freeN(b).length + (Math.random() - .5) * 1.5); cur = o[0]; own[cur] = P.length; path.push(cur); }
        if (path.length < 2) { ok = false; break; } P.push(path);
      }
      if (ok && P.length >= n - 1 && P.length <= n + 2) return P;
    }
    return null;
  }
  function fresh() { sol = gen(); if (!sol) { sol = [[0, 1]]; } ends = sol.map(p => [p[0], p[p.length - 1]]); paths = sol.map(() => []); drag = null; done = false; render(); }
  const colorAt = i => { for (let c = 0; c < paths.length; c++) if (paths[c].includes(i)) return c; return -1; };
  const endColor = i => ends.findIndex(e => e.includes(i));
  const complete = c => paths[c].length > 1 && ends[c].includes(paths[c][0]) && ends[c].includes(paths[c][paths[c].length - 1]) && paths[c][0] !== paths[c][paths[c].length - 1];
  function adj(a, b) { const d = Math.abs(a - b); return d === n || (d === 1 && (a / n | 0) === (b / n | 0)); }
  function down(i) {
    if (done) return; const ec = endColor(i);
    if (ec >= 0) { paths[ec] = [i]; drag = ec; }
    else { const c = colorAt(i); if (c < 0) return; const k = paths[c].indexOf(i); paths[c] = paths[c].slice(0, k + 1); drag = c; }
    render();
  }
  function over(i) {
    if (drag == null || done) return; const p = paths[drag], head = p[p.length - 1]; if (i === head || !adj(head, i)) return;
    if (p.length > 1 && p[p.length - 2] === i) { p.pop(); render(); return; }
    const ec = endColor(i);
    if (ec >= 0 && ec !== drag) return;
    if (ec === drag) { if (i === p[0]) return; p.push(i); drag = null; }
    else { const c = colorAt(i); if (c === drag) { paths[drag] = p.slice(0, p.indexOf(i) + 1); } else { if (c >= 0) paths[c] = paths[c].slice(0, paths[c].indexOf(i)); p.push(i); } }
    render(); check();
  }
  function check() { if (!done && paths.every((_, c) => complete(c))) { done = true; const filled = paths.reduce((a, p) => a + p.length, 0) === n * n; modal(tr('Brawo!', 'Well done!'), filled ? tr('Połączone wszystkie pary i wypełniona cała plansza!', 'All pairs connected and the whole board filled!') : tr('Połączone wszystkie pary. Spróbuj też wypełnić całą planszę!', 'All pairs connected. Try filling the whole board too!'), [[tr('Nowa plansza', 'New board'), fresh], [tr('Zamknij', 'Close')]]); } }
  function render() {
    const cell = Math.floor(boardSize(n, 120, 1100) / n) - 2, w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    $('#info').textContent = tr('Połączone: ', 'Connected: ') + paths.filter((_, c) => complete(c)).length + '/' + paths.length;
    const bd = el('div'); bd.style.cssText = `display:grid;grid-template-columns:repeat(${n},${cell}px);gap:2px;padding:6px;background:#222226;border-radius:12px;border:2px solid #f08a24;touch-action:none`;
    for (let i = 0; i < n * n; i++) {
      const d = el('div'); d.dataset.i = i; const c = colorAt(i), ec = endColor(i); d.style.cssText = `width:${cell}px;height:${cell}px;border-radius:6px;background:${c >= 0 ? PAL[c % 8] + '88' : '#2c2c33'};display:flex;align-items:center;justify-content:center`;
      if (ec >= 0) { const dot = el('div'); dot.style.cssText = `width:70%;height:70%;border-radius:50%;background:${PAL[ec % 8]};box-shadow:0 0 8px ${PAL[ec % 8]}`; d.append(dot); }
      else if (c >= 0) { const dot = el('div'); dot.style.cssText = `width:36%;height:36%;border-radius:50%;background:${PAL[c % 8]}`; d.append(dot); }
      bd.append(d);
    }
    bd.onpointerdown = e => { const t = e.target.closest('[data-i]'); if (t) { e.preventDefault(); bd.setPointerCapture(e.pointerId); down(+t.dataset.i); } };
    bd.onpointermove = e => { if (drag == null) return; const t = document.elementFromPoint(e.clientX, e.clientY)?.closest?.('[data-i]'); if (t) over(+t.dataset.i); };
    bd.onpointerup = bd.onpointercancel = () => { drag = null; };
    w.append(bd, el('div', 'gtext sm', tr('Pociągnij od kropki do kropki w tym samym kolorze. Ścieżki nie mogą się krzyżować.', 'Drag from a dot to the dot of the same colour. Paths cannot cross.')));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([[5, '5×5'], [6, '6×6'], [7, '7×7'], [8, '8×8']], n, v => { n = +v; store.set('flow.n', n); fresh(); }), helpBtn(tr('Pętla', 'Flow'), tr('Połącz pary kropek w tym samym kolorze ścieżkami. Ścieżki nie mogą się przecinać ani nakładać. Dla pełnego sukcesu wypełnij też całą planszę.', 'Connect each pair of same-coloured dots with a path. Paths cannot cross or overlap. For a perfect score fill the whole board.')));
  fresh();
  return { resize: render, stop() { } };
}

// ───────── Mastermind ─────────
function mastermind() {
  let level = store.get('mm.level', 'm'), code, rows, cur, done;
  const CFG = { e: { len: 4, col: 5, rows: 10 }, m: { len: 4, col: 6, rows: 10 }, h: { len: 5, col: 8, rows: 12 } };
  function fresh() { const c = CFG[level]; code = Array.from({ length: c.len }, () => Math.random() * c.col | 0); rows = []; cur = Array(c.len).fill(-1); done = false; render(); }
  function score(g) { let b = 0, w = 0; const cc = {}, gc = {}; g.forEach((v, i) => { if (v === code[i]) b++; else { cc[code[i]] = (cc[code[i]] || 0) + 1; gc[v] = (gc[v] || 0) + 1; } }); for (const k in gc) w += Math.min(gc[k], cc[k] || 0); return [b, w]; }
  function pick(col) { if (done) return; const i = cur.indexOf(-1); if (i >= 0) { cur[i] = col; render(); } }
  function submit() {
    if (done || cur.includes(-1)) return; const [b, w] = score(cur); rows.push({ g: cur.slice(), b, w }); cur = cur.map(() => -1);
    if (b === code.length) { done = true; render(); modal(tr('Brawo!', 'Well done!'), tr('Kod odgadnięty w ', 'Code cracked in ') + rows.length + tr(' próbach.', ' tries.'), [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); }
    else if (rows.length >= CFG[level].rows) { done = true; render(); modal(tr('Koniec prób', 'Out of tries'), tr('Kod to: ', 'The code was: ') + code.map(c => ['🔴', '🟠', '🟡', '🟢', '🔵', '🟣', '🩵', '🩷'][c]).join(' '), [[tr('Jeszcze raz', 'Again'), fresh], [tr('Zamknij', 'Close')]]); }
    else render();
  }
  function render() {
    const c = CFG[level], peg = Math.max(26, Math.min(86, Math.floor(Math.min((main.clientWidth - 40) / (c.len + 3), (main.clientHeight - 200) / (c.rows + 1) - 6)))), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    $('#info').textContent = tr('Próba ', 'Try ') + Math.min(rows.length + 1, c.rows) + '/' + c.rows;
    const mk = (v, s) => { const d = el('div'); d.style.cssText = `width:${s}px;height:${s}px;border-radius:50%;background:${v >= 0 ? PAL[v] : '#17171a'};box-shadow:inset 0 2px 4px #0008${v >= 0 ? ',0 0 6px ' + PAL[v] + '66' : ''}`; return d; };
    const board = el('div'); board.style.cssText = 'display:flex;flex-direction:column;gap:6px;padding:10px;background:#222226;border-radius:14px;border:2px solid #f08a24';
    const line = (g, b, wh, active) => {
      const r = el('div'); r.style.cssText = 'display:flex;gap:6px;align-items:center'; g.forEach((v, i) => { const p = mk(v, peg); if (active) { p.style.cursor = 'pointer'; p.onclick = () => { cur[i] = -1; render(); }; } r.append(p); });
      const fb = el('div'); fb.style.cssText = `display:grid;grid-template-columns:repeat(${Math.ceil(c.len / 2)},${peg * .36}px);gap:3px;margin-left:8px;min-width:${Math.ceil(c.len / 2) * peg * .36 + 6}px`;
      for (let i = 0; i < c.len; i++) { const f = el('div'); f.style.cssText = `width:${peg * .36}px;height:${peg * .36}px;border-radius:50%;background:${b == null ? 'transparent' : i < b ? '#f2f2f4' : i < b + wh ? '#f08a24' : '#3a3a42'}`; fb.append(f); } r.append(fb); return r;
    };
    rows.forEach(r => board.append(line(r.g, r.b, r.w, false)));
    if (!done) board.append(line(cur, null, 0, true));
    for (let i = rows.length + (done ? 0 : 1); i < c.rows; i++) board.append(line(Array(c.len).fill(-1), null, 0, false));
    const pal = el('div', 'cpad'); for (let i = 0; i < c.col; i++) { const b = el('button'); b.style.cssText = `width:${Math.max(40, peg)}px;height:${Math.max(40, peg)}px;border-radius:50%;border:2px solid #fff4;background:${PAL[i]};cursor:pointer;touch-action:manipulation`; b.onclick = () => pick(i); pal.append(b); }
    const ok = button(tr('Sprawdź', 'Check'), submit, 'primary'); ok.disabled = cur.includes(-1) || done;
    w.append(board, pal, ok);
  }
  const keys = onKeys(e => { if (e.key === 'Enter') submit(); else if (e.key === 'Backspace') { const i = cur.lastIndexOf(cur.filter(v => v >= 0).length ? cur[cur.filter(v => v >= 0).length - 1] : -1); const n = cur.filter(v => v >= 0).length; if (n) { cur[n - 1] = -1; render(); } } else if (/^[1-8]$/.test(e.key) && +e.key <= CFG[level].col) pick(+e.key - 1); else return false; });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), select([['e', tr('Łatwy', 'Easy')], ['m', tr('Średni', 'Medium')], ['h', tr('Trudny', 'Hard')]], level, v => { level = v; store.set('mm.level', v); fresh(); }), helpBtn('Mastermind', tr('Odgadnij ukryty kod z kolorów. Biała kropka oznacza dobry kolor na dobrym miejscu, pomarańczowa – dobry kolor na złym miejscu. Kolory mogą się powtarzać.', 'Crack the hidden colour code. A white peg means the right colour in the right place, an orange peg the right colour in the wrong place. Colours may repeat.')));
  fresh();
  return { resize: render, stop() { keys(); } };
}
