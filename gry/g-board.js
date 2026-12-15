'use strict';
// ── pomocnik: plansza z kwadratów ──
function boardSize(n, reserveH = 130, max = 1400) { return Math.max(180, Math.min(main.clientWidth - 20, main.clientHeight - reserveH, max)); }
function levelSelect(key, cur, fn) { return select([['e', tr('Łatwy', 'Easy')], ['m', tr('Średni', 'Medium')], ['h', tr('Trudny', 'Hard')]], cur, v => { store.set(key, v); fn(v); }); }

// ───────── Kółko i krzyżyk ─────────
function tictactoe() {
  let mode = store.get('ttt.mode', '3'), level = store.get('ttt.level', 'h'), n, k, b, turn, done, win, busy = false, timer;
  const LINES3 = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]];
  function fresh() { n = mode === '3' ? 3 : 13; k = mode === '3' ? 3 : 5; b = Array(n * n).fill(0); turn = 1; done = false; win = null; busy = false; clearTimeout(timer); info(tr('Twój ruch (X)', 'Your move (X)')); render(); }
  function info(t) { $('#info').textContent = t; }
  function winner(i) {
    const r = i / n | 0, c = i % n, me = b[i];
    for (const [dr, dc] of [[0, 1], [1, 0], [1, 1], [1, -1]]) {
      const cells = [i];
      for (const s of [1, -1]) { let y = r + dr * s, x = c + dc * s; while (y >= 0 && y < n && x >= 0 && x < n && b[y * n + x] === me) { cells.push(y * n + x); y += dr * s; x += dc * s; } }
      if (cells.length >= k) return cells;
    }
    return null;
  }
  function place(i) {
    b[i] = turn; const w = winner(i);
    if (w) { win = w; done = true; info(turn === 1 ? tr('Wygrałeś!', 'You win!') : tr('Komputer wygrywa', 'Computer wins')); }
    else if (b.every(v => v)) { done = true; info(tr('Remis', 'Draw')); }
    else { turn = -turn; info(turn === 1 ? tr('Twój ruch (X)', 'Your move (X)') : tr('Komputer myśli…', 'Computer is thinking…')); }
    render();
  }
  function click(i) { if (done || busy || turn !== 1 || b[i]) return; place(i); if (!done) { busy = true; timer = setTimeout(() => { busy = false; place(ai()); }, 350); } }
  function minimax(board, t, me) {
    for (const [a, c, d] of LINES3) if (board[a] && board[a] === board[c] && board[c] === board[d]) return board[a] === me ? 10 : -10;
    if (board.every(v => v)) return 0;
    let best = t === me ? -99 : 99;
    for (let i = 0; i < 9; i++) if (!board[i]) { board[i] = t; const s = minimax(board, -t, me); board[i] = 0; best = t === me ? Math.max(best, s - 0) : Math.min(best, s); }
    return best;
  }
  function ai() {
    const free = b.map((v, i) => v ? -1 : i).filter(i => i >= 0);
    if (n === 3) {
      if (level === 'e' || (level === 'm' && Math.random() < .45)) return free[Math.random() * free.length | 0];
      let bestS = -99, bestI = [];
      for (const i of free) { b[i] = -1; const s = minimax(b, 1, -1); b[i] = 0; if (s > bestS) { bestS = s; bestI = [i]; } else if (s === bestS) bestI.push(i); }
      return bestI[Math.random() * bestI.length | 0];
    }
    if (b.every(v => !v)) return free[free.length >> 1];
    const near = free.filter(i => { const r = i / n | 0, c = i % n; for (let y = Math.max(0, r - 2); y <= Math.min(n - 1, r + 2); y++) for (let x = Math.max(0, c - 2); x <= Math.min(n - 1, c + 2); x++) if (b[y * n + x]) return true; return false; });
    const cand = near.length ? near : free, TAB = [[0, 0, 0], [1, 1, 2], [2, 10, 100], [8, 100, 1000], [20, 4000, 100000]];
    function score(i, who) {
      const r = i / n | 0, c = i % n; let tot = 0;
      for (const [dr, dc] of [[0, 1], [1, 0], [1, 1], [1, -1]]) {
        let cnt = 1, open = 0;
        for (const s of [1, -1]) { let y = r + dr * s, x = c + dc * s; while (y >= 0 && y < n && x >= 0 && x < n && b[y * n + x] === who) { cnt++; y += dr * s; x += dc * s; } if (y >= 0 && y < n && x >= 0 && x < n && !b[y * n + x]) open++; }
        tot += cnt >= 5 ? 1e6 : TAB[Math.min(cnt, 4)][open];
      }
      return tot;
    }
    const noise = { e: 3000, m: 300, h: 0 }[level];
    let top = -1, pick = cand[0];
    for (const i of cand) { const s = score(i, -1) * 1.05 + score(i, 1) + Math.random() * (noise || .5) - (Math.abs((i / n | 0) - 6) + Math.abs(i % n - 6)) * .01; if (s > top) { top = s; pick = i; } }
    return pick;
  }
  function render() {
    const size = boardSize(n, 120, 1400), cell = Math.floor(size / n), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const g = el('div'); g.style.cssText = `display:grid;grid-template-columns:repeat(${n},${cell}px);gap:${n === 3 ? 6 : 2}px;padding:8px;background:#222226;border-radius:14px;border:2px solid #f08a24;box-shadow:0 0 18px var(--glow)`;
    b.forEach((v, i) => {
      const c = el('button', 'gsq' + (win && win.includes(i) ? ' lit' : ''), v === 1 ? 'X' : v === -1 ? 'O' : ''); if (v) c.style.color = v === 1 ? '#ffb25c' : '#5fd7ff';
      c.style.cssText = `width:${cell}px;height:${cell}px;font-size:${cell * (n === 3 ? .65 : .6)}px;${v === 1 ? 'color:#f39a3f;' : v === -1 ? 'color:#fff;' : ''}`; if (win && win.includes(i)) c.style.color = '#17171a';
      c.onclick = () => click(i); g.append(c);
    });
    w.append(g);
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    select([['3', '3×3'], ['5', tr('5 w rzędzie', 'Five in a row')]], mode, v => { mode = v; store.set('ttt.mode', v); fresh(); }), levelSelect('ttt.level', level, v => { level = v; fresh(); }),
    button('?', () => modal(tr('Kółko i krzyżyk', 'Tic-tac-toe'), tr('Grasz krzyżykami. W trybie 3×3 ułóż trzy w linii, w trybie dużej planszy – pięć w rzędzie (poziomo, pionowo lub po skosie). Na trudnym poziomie plansza 3×3 jest nie do wygrania, ale można zremisować.', 'You play X. On 3×3 make three in a line; on the big board make five in a row (any direction). On Hard the 3×3 game cannot be won, only drawn.'), [['OK']])));
  fresh();
  return { resize: render, stop() { clearTimeout(timer); } };
}

// ───────── Czwórki ─────────
function connect4() {
  const R = 6, C = 7;
  let level = store.get('c4.level', 'm'), g, turn, done, win, busy, timer, lastDrop;
  function fresh() { g = Array.from({ length: R }, () => Array(C).fill(0)); turn = 1; done = false; win = null; busy = false; lastDrop = null; clearTimeout(timer); info(tr('Twój ruch', 'Your move')); render(); }
  function info(t) { $('#info').textContent = t; }
  const drop = (board, c, who) => { for (let r = R - 1; r >= 0; r--) if (!board[r][c]) { board[r][c] = who; return r; } return -1; };
  function findWin(board, who) {
    for (let r = 0; r < R; r++) for (let c = 0; c < C; c++) for (const [dr, dc] of [[0, 1], [1, 0], [1, 1], [1, -1]]) {
      const cells = []; for (let i = 0; i < 4; i++) { const y = r + dr * i, x = c + dc * i; if (y < 0 || y >= R || x < 0 || x >= C || board[y][x] !== who) break; cells.push([y, x]); }
      if (cells.length === 4) return cells;
    }
    return null;
  }
  function evalB(board) {
    let s = 0; for (let r = 0; r < R; r++) if (board[r][3]) s += board[r][3] * 3;
    const win = (cells) => { let a = 0, h = 0, e = 0; cells.forEach(v => v === -1 ? a++ : v === 1 ? h++ : e++); if (a && h) return 0; if (a === 3) return 50; if (a === 2) return 8; if (h === 3) return -60; if (h === 2) return -8; return 0; };
    for (let r = 0; r < R; r++) for (let c = 0; c < C; c++) for (const [dr, dc] of [[0, 1], [1, 0], [1, 1], [1, -1]]) {
      const cells = []; for (let i = 0; i < 4; i++) { const y = r + dr * i, x = c + dc * i; if (y < 0 || y >= R || x < 0 || x >= C) break; cells.push(board[y][x]); }
      if (cells.length === 4) s += win(cells);
    }
    return s;
  }
  function search(board, depth, alpha, beta, who) {
    if (findWin(board, -1)) return 100000 + depth; if (findWin(board, 1)) return -100000 - depth;
    if (!depth || board[0].every(v => v)) return evalB(board);
    const order = [3, 2, 4, 1, 5, 0, 6]; let best = who === -1 ? -1e9 : 1e9;
    for (const c of order) {
      if (board[0][c]) continue; const r = drop(board, c, who), s = search(board, depth - 1, alpha, beta, -who); board[r][c] = 0;
      if (who === -1) { best = Math.max(best, s); alpha = Math.max(alpha, s); } else { best = Math.min(best, s); beta = Math.min(beta, s); }
      if (alpha >= beta) break;
    }
    return best;
  }
  function aiMove() {
    const cols = [0, 1, 2, 3, 4, 5, 6].filter(c => !g[0][c]);
    if (level === 'e' && Math.random() < .6) return cols[Math.random() * cols.length | 0];
    const depth = { e: 2, m: 4, h: 6 }[level]; let bestS = -1e9, bestC = [];
    for (const c of cols) { const r = drop(g, c, -1); const s = search(g, depth - 1, -1e9, 1e9, 1) + (Math.random() - .5) * (level === 'h' ? 0 : 6); g[r][c] = 0; if (s > bestS) { bestS = s; bestC = [c]; } else if (s === bestS) bestC.push(c); }
    return bestC[Math.random() * bestC.length | 0];
  }
  function play(c) {
    const r = drop(g, c, turn); if (r < 0) return false; lastDrop = [r, c];
    const w = findWin(g, turn); if (w) { win = w; done = true; info(turn === 1 ? tr('Wygrałeś!', 'You win!') : tr('Komputer wygrywa', 'Computer wins')); }
    else if (g[0].every(v => v)) { done = true; info(tr('Remis', 'Draw')); } else { turn = -turn; info(turn === 1 ? tr('Twój ruch', 'Your move') : tr('Komputer myśli…', 'Computer is thinking…')); }
    render(); return true;
  }
  function click(c) { if (done || busy || turn !== 1) return; if (!play(c)) return; if (!done) { busy = true; timer = setTimeout(() => { const m = aiMove(); busy = false; play(m); }, 300); } }
  function render() {
    const cell = Math.floor(Math.min((main.clientWidth - 70) / C - 6, (main.clientHeight - 130) / R - 6, 170)), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const board = el('div'); board.style.cssText = `display:grid;grid-template-columns:repeat(${C},${cell}px);gap:6px;padding:10px;background:#33333b;border-radius:16px;border:2px solid #f08a24;box-shadow:0 0 18px var(--glow)`;
    for (let r = 0; r < R; r++) for (let c = 0; c < C; c++) {
      const v = g[r][c], d = el('button'); d.style.cssText = `width:${cell}px;height:${cell}px;border:0;border-radius:50%;padding:0;cursor:pointer;background:${v === 1 ? 'radial-gradient(circle at 35% 30%,#ffb25c,#f08a24)' : v === -1 ? 'radial-gradient(circle at 35% 30%,#fff,#c9c9d0)' : '#17171a'};box-shadow:inset 0 3px 6px #0008`;
      if (win && win.some(([y, x]) => y === r && x === c)) d.style.outline = '4px solid #5fd07a';
      if (lastDrop && lastDrop[0] === r && lastDrop[1] === c) d.animate([{ transform: `translateY(${-(r + 1) * (cell + 6)}px)` }, { transform: 'none' }], { duration: 230, easing: 'ease-in' });
      d.onclick = () => click(c); board.append(d);
    }
    w.append(board);
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), levelSelect('c4.level', level, v => { level = v; fresh(); }),
    button('?', () => modal(tr('Czwórki', 'Connect 4'), tr('Klikaj kolumny, by wrzucić pomarańczowy krążek. Pierwszy, kto ułoży cztery w poziomie, pionie lub po skosie, wygrywa.', 'Click a column to drop an orange disc. The first to line up four horizontally, vertically or diagonally wins.'), [['OK']])));
  fresh();
  return { resize: render, stop() { clearTimeout(timer); } };
}

// ───────── Statki ─────────
function battleship() {
  const N = 10, SHIPS = [5, 4, 3, 3, 2];
  let mine, theirs, phase, turn, msg, timer, targets;
  function emptyB() { return { ship: Array(100).fill(0), shot: Array(100).fill(0), hp: {} }; }
  function randomFleet() {
    const bd = emptyB();
    SHIPS.forEach((len, id) => {
      for (; ;) {
        const h = Math.random() < .5, r = Math.random() * (h ? N : N - len + 1) | 0, c = Math.random() * (h ? N - len + 1 : N) | 0, cells = [];
        for (let i = 0; i < len; i++) cells.push(h ? r * N + c + i : (r + i) * N + c);
        if (cells.every(x => !bd.ship[x])) { cells.forEach(x => bd.ship[x] = id + 1); bd.hp[id + 1] = len; break; }
      }
    });
    return bd;
  }
  function fresh() { mine = randomFleet(); theirs = randomFleet(); phase = 'place'; turn = 1; msg = tr('Rozmieść flotę (możesz ją przetasować) i zacznij grę.', 'Arrange your fleet (you can reshuffle) and start.'); targets = []; clearTimeout(timer); render(); }
  function sunkAll(bd) { return Object.values(bd.hp).every(v => v === 0); }
  function fire(bd, i) {
    bd.shot[i] = 1; const s = bd.ship[i]; if (!s) return { res: 'miss' };
    bd.hp[s]--; return { res: bd.hp[s] === 0 ? 'sunk' : 'hit', id: s };
  }
  function playerFire(i) {
    if (phase !== 'play' || turn !== 1 || theirs.shot[i]) return;
    const r = fire(theirs, i); msg = r.res === 'miss' ? tr('Pudło.', 'Miss.') : r.res === 'sunk' ? tr('Trafiony, zatopiony!', 'Hit and sunk!') : tr('Trafiony!', 'Hit!');
    if (sunkAll(theirs)) { phase = 'over'; msg = tr('Wygrałeś! Zatopiłeś całą flotę.', 'You win! The whole fleet is sunk.'); render(); return; }
    turn = 2; render(); timer = setTimeout(aiTurn, 550);
  }
  function aiTurn() {
    let i;
    const free = c => c >= 0 && c < 100 && !mine.shot[c];
    targets = targets.filter(free);
    if (targets.length) i = targets.shift();
    else { const cand = [...Array(100).keys()].filter(c => free(c) && ((c / N | 0) + c % N) % 2 === 0); const pool = cand.length ? cand : [...Array(100).keys()].filter(free); i = pool[Math.random() * pool.length | 0]; }
    const r = fire(mine, i);
    if (r.res === 'hit') { const row = i / N | 0, col = i % N, nb = []; if (col > 0) nb.push(i - 1); if (col < N - 1) nb.push(i + 1); if (row > 0) nb.push(i - N); if (row < N - 1) nb.push(i + N); targets.unshift(...nb.filter(free)); }
    if (r.res === 'sunk') { const hitsLeft = []; mine.ship.forEach((s, c) => { if (s && mine.shot[c] && mine.hp[s] > 0) hitsLeft.push(c); }); targets = []; hitsLeft.forEach(c => { const row = c / N | 0, col = c % N; [col > 0 && c - 1, col < N - 1 && c + 1, row > 0 && c - N, row < N - 1 && c + N].forEach(x => x !== false && free(x) && targets.push(x)); }); }
    msg = (r.res === 'miss' ? tr('Komputer pudłuje. ', 'The computer misses. ') : r.res === 'sunk' ? tr('Komputer zatopił Twój statek! ', 'The computer sunk your ship! ') : tr('Komputer trafia! ', 'The computer hits! ')) + tr('Twoja kolej.', 'Your turn.');
    if (sunkAll(mine)) { phase = 'over'; msg = tr('Komputer zatopił Twoją flotę. Przegrana.', 'The computer sank your fleet. You lose.'); }
    turn = 1; render();
  }
  function grid(bd, own, click, cell) {
    const g = el('div'); g.style.cssText = `display:grid;grid-template-columns:repeat(${N},${cell}px);gap:2px;padding:6px;background:#222226;border-radius:12px;border:2px solid ${own ? '#555' : '#f08a24'}`;
    for (let i = 0; i < 100; i++) {
      const s = bd.ship[i], shot = bd.shot[i], b = el('button', 'gsq'); b.style.cssText = `width:${cell}px;height:${cell}px;font-size:${cell * .6}px;`;
      let t = '', bg = '';
      if (shot) { if (s) { t = '✹'; bg = bd.hp[s] === 0 ? '#8d2a2a' : '#c2332f'; } else { t = '•'; b.style.color = '#8ab4ff'; } }
      else if (own && s) bg = '#8a8a94';
      if (bg) b.style.background = bg;
      if (!own && s && bd.hp[s] === 0 && shot) b.style.background = '#8d2a2a';
      b.textContent = t; if (click) b.onclick = () => click(i); g.append(b);
    }
    return g;
  }
  function render() {
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const avail = Math.min(main.clientWidth - 20, 1100), cellBig = Math.floor(Math.min((avail - 24) / N - 2, (main.clientHeight - 270) / N - 2, 90));
    const cellSm = Math.max(14, Math.floor(Math.min(cellBig * .6, 46)));
    const left = Object.values(theirs.hp).filter(v => v > 0).length;
    $('#info').textContent = tr('Wrogie statki: ', 'Enemy ships: ') + left + ' · ' + tr('Twoje: ', 'Yours: ') + Object.values(mine.hp).filter(v => v > 0).length;
    w.append(el('div', 'gtext', msg));
    if (phase === 'place') {
      w.append(grid(mine, true, null, Math.max(18, cellBig)));
      const r = el('div', 'cpad'); r.append(button(tr('Przetasuj', 'Shuffle'), () => { mine = randomFleet(); render(); }), button(tr('Start', 'Start'), () => { phase = 'play'; msg = tr('Strzelaj w pole planszy wroga.', 'Fire at the enemy grid.'); render(); }, 'primary')); w.append(r); return;
    }
    w.append(el('div', 'gtext sm', tr('Plansza wroga – dotknij pole, by strzelić', 'Enemy waters – tap a cell to fire')), grid(theirs, false, playerFire, cellBig), el('div', 'gtext sm', tr('Twoja flota', 'Your fleet')), grid(mine, true, null, cellSm));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Statki', 'Battleship'), tr('Rozmieść flotę (5 statków) i strzelaj w ukryte statki komputera. Kto pierwszy zatopi wszystkie, wygrywa. ✹ to trafienie, • to pudło.', 'Arrange your fleet (5 ships) and fire at the hidden enemy ships. First to sink them all wins. ✹ is a hit, • a miss.'), [['OK']])));
  fresh();
  return { resize: render, stop() { clearTimeout(timer); } };
}

// ───────── Warcaby ─────────
function checkers() {
  let level = store.get('chk.level', 'm'), b, turn, sel, hist, done, busy, timer, msg, lastMove;
  const idx = (r, c) => r * 8 + c;
  function init() { b = Array(64).fill(0); for (let r = 0; r < 8; r++) for (let c = 0; c < 8; c++) if ((r + c) % 2) { if (r < 3) b[idx(r, c)] = -1; else if (r > 4) b[idx(r, c)] = 1; } }
  function jumps(bd, r, c, p, caps, path, out) {
    const dirs = Math.abs(p) === 2 ? [[-1, -1], [-1, 1], [1, -1], [1, 1]] : (p > 0 ? [[-1, -1], [-1, 1]] : [[1, -1], [1, 1]]);
    let any = false;
    for (const [dr, dc] of dirs) {
      const r1 = r + dr, c1 = c + dc, r2 = r + 2 * dr, c2 = c + 2 * dc;
      if (r2 < 0 || r2 > 7 || c2 < 0 || c2 > 7) continue;
      const mid = bd[idx(r1, c1)];
      if (mid && Math.sign(mid) === -Math.sign(p) && !bd[idx(r2, c2)] && !caps.includes(idx(r1, c1))) {
        any = true; const np = (Math.abs(p) === 1 && (r2 === 0 || r2 === 7)) ? 2 * Math.sign(p) : p;
        const ncaps = [...caps, idx(r1, c1)], npath = [...path, idx(r2, c2)];
        if (np !== p) out.push({ path: npath, caps: ncaps, king: true }); else jumps(bd, r2, c2, p, ncaps, npath, out);
      }
    }
    if (!any && caps.length) out.push({ path, caps });
  }
  function moves(bd, side) {
    const caps = [], plain = [];
    for (let i = 0; i < 64; i++) {
      const p = bd[i]; if (!p || Math.sign(p) !== side) continue; const r = i / 8 | 0, c = i % 8;
      const out = []; jumps(bd, r, c, p, [], [i], out); out.forEach(o => caps.push({ from: i, ...o }));
      if (!caps.length) {
        const dirs = Math.abs(p) === 2 ? [[-1, -1], [-1, 1], [1, -1], [1, 1]] : (p > 0 ? [[-1, -1], [-1, 1]] : [[1, -1], [1, 1]]);
        for (const [dr, dc] of dirs) { const r1 = r + dr, c1 = c + dc; if (r1 >= 0 && r1 < 8 && c1 >= 0 && c1 < 8 && !bd[idx(r1, c1)]) plain.push({ from: i, path: [i, idx(r1, c1)], caps: [] }); }
      }
    }
    return caps.length ? caps : plain;
  }
  function apply(bd, m) {
    const nb = bd.slice(), to = m.path[m.path.length - 1]; let p = nb[m.from]; nb[m.from] = 0; m.caps.forEach(c => nb[c] = 0);
    if (Math.abs(p) === 1 && ((p > 0 && to < 8) || (p < 0 && to >= 56))) p *= 2; nb[to] = p; return nb;
  }
  function evalB(bd) { let s = 0; for (let i = 0; i < 64; i++) { const p = bd[i]; if (!p) continue; const r = i / 8 | 0, v = Math.abs(p) === 2 ? 170 : 100 + (p > 0 ? 7 - r : r) * 4; s += Math.sign(p) * v; if (Math.abs(p) === 1 && ((p > 0 && r === 7) || (p < 0 && r === 0))) s += Math.sign(p) * 6; } return -s; }
  function search(bd, depth, alpha, beta, side) {
    const ms = moves(bd, side); if (!ms.length) return side === 1 ? 10000 + depth : -10000 - depth; if (!depth) return evalB(bd);
    let best = side === -1 ? -1e9 : 1e9;
    for (const m of ms) { const s = search(apply(bd, m), depth - 1, alpha, beta, -side); if (side === -1) { best = Math.max(best, s); alpha = Math.max(alpha, s); } else { best = Math.min(best, s); beta = Math.min(beta, s); } if (alpha >= beta) break; }
    return best;
  }
  function aiMove() {
    const ms = moves(b, -1), depth = { e: 1, m: 4, h: 7 }[level]; let bestS = -1e9, pick = [];
    for (const m of ms) { const s = search(apply(b, m), depth - 1, -1e9, 1e9, 1) + (level === 'e' ? Math.random() * 60 : Math.random() * 2); if (s > bestS) { bestS = s; pick = [m]; } else if (s === bestS) pick.push(m); }
    return pick[Math.random() * pick.length | 0];
  }
  function fresh() { init(); turn = 1; sel = null; hist = []; done = false; busy = false; msg = ''; lastMove = null; clearTimeout(timer); status(); render(); }
  function status() {
    const ms = moves(b, turn);
    if (!ms.length) { done = true; msg = turn === 1 ? tr('Brak ruchów – przegrałeś.', 'No moves – you lose.') : tr('Wygrałeś! Komputer nie ma ruchów.', 'You win! The computer has no moves.'); }
    else msg = turn === 1 ? (ms[0].caps.length ? tr('Twój ruch – bicie jest obowiązkowe', 'Your move – you must capture') : tr('Twój ruch', 'Your move')) : tr('Komputer myśli…', 'Computer is thinking…');
    $('#info').textContent = msg;
  }
  function click(i) {
    if (done || busy || turn !== 1) return;
    const ms = moves(b, 1);
    if (sel != null) { const m = ms.find(m => m.from === sel && m.path[m.path.length - 1] === i); if (m) { hist.push(b.slice()); b = apply(b, m); lastMove = [m.from, i]; sel = null; turn = -1; status(); render(); if (!done) { busy = true; timer = setTimeout(() => { const am = aiMove(); b = apply(b, am); lastMove = [am.from, am.path[am.path.length - 1]]; turn = 1; busy = false; status(); render(); }, 350); } return; } }
    sel = ms.some(m => m.from === i) ? i : null; render();
  }
  function render() {
    const size = boardSize(8, 100, 1400), cell = Math.floor(size / 8), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const ms = turn === 1 && !done ? moves(b, 1) : [], dest = sel != null ? ms.filter(m => m.from === sel).map(m => m.path[m.path.length - 1]) : [], movable = new Set(ms.map(m => m.from));
    const g = el('div'); g.style.cssText = `display:grid;grid-template-columns:repeat(8,${cell}px);border:3px solid #f08a24;border-radius:8px;overflow:hidden;box-shadow:0 0 18px var(--glow)`;
    for (let r = 0; r < 8; r++) for (let c = 0; c < 8; c++) {
      const i = idx(r, c), dark = (r + c) % 2, sq = el('button'); sq.style.cssText = `width:${cell}px;height:${cell}px;border:0;padding:0;position:relative;background:${dark ? '#5a5a64' : '#d5d5dc'};cursor:pointer`;
      if (lastMove && lastMove.includes(i)) sq.style.background = '#a8743a';
      if (sel === i) sq.style.background = '#f08a24';
      if (dest.includes(i)) sq.innerHTML = `<span style="position:absolute;inset:34%;border-radius:50%;background:#f08a24aa"></span>`;
      const p = b[i];
      if (p) { const d = el('div'); d.style.cssText = `position:absolute;inset:10%;border-radius:50%;background:${p > 0 ? 'radial-gradient(circle at 35% 30%,#ffb25c,#d9761a)' : 'radial-gradient(circle at 35% 30%,#555,#111)'};box-shadow:0 3px 5px #0009,inset 0 0 0 3px ${p > 0 ? '#ffd2a3' : '#f08a24'};display:flex;align-items:center;justify-content:center;color:${p > 0 ? '#fff' : '#f39a3f'};font-size:${cell * .42}px`; if (Math.abs(p) === 2) d.textContent = '♛︎'; if (movable.has(i) && sel !== i) d.style.outline = '3px solid #ffffff88'; sq.append(d); }
      sq.onclick = () => click(i); g.append(sq);
    }
    w.append(g, el('div', 'gtext', msg));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (hist.length && !busy) { b = hist.pop(); turn = 1; sel = null; done = false; lastMove = null; status(); render(); } }),
    levelSelect('chk.level', level, v => { level = v; fresh(); }),
    button('?', () => modal(tr('Warcaby', 'Checkers'), tr('Grasz pomarańczowymi i ruszasz w górę. Pionki chodzą na skos do przodu, damki w każdą stronę. Bicie jest obowiązkowe, także wielokrotne. Wygrywa ten, kto zbije wszystkie pionki lub zablokuje przeciwnika. Dotknij pionka, potem pole docelowe.', 'You play orange and move up. Men move diagonally forward, kings any way. Captures are mandatory, including multi-jumps. Win by capturing all pieces or blocking the opponent. Tap a piece, then its destination.'), [['OK']])));
  if (window.__DBG) window.__DBG.chk = { moves, apply, init, aiMove, get b() { return b; }, set b(v) { b = v; } };
  fresh();
  return { resize: render, stop() { clearTimeout(timer); } };
}

// ───────── Szachy ─────────
function chess() {
  const KN = [[-2, -1], [-2, 1], [-1, -2], [-1, 2], [1, -2], [1, 2], [2, -1], [2, 1]], KG = [[-1, -1], [-1, 0], [-1, 1], [0, -1], [0, 1], [1, -1], [1, 0], [1, 1]], BD = [[-1, -1], [-1, 1], [1, -1], [1, 1]], RD = [[-1, 0], [1, 0], [0, -1], [0, 1]];
  const VAL = [0, 100, 320, 330, 500, 900, 0], GLYPH = ['', '♟', '♞', '♝', '♜', '♛', '♚'];
  let level = store.get('chess.level', 'm'), st, sel, hist, over, busy, timer, msg, last;
  const sgn = Math.sign;
  function start() {
    const b = new Int8Array(64), back = [4, 2, 3, 5, 6, 3, 2, 4];
    for (let c = 0; c < 8; c++) { b[c] = -back[c]; b[8 + c] = -1; b[48 + c] = 1; b[56 + c] = back[c]; }
    return { b, turn: 1, ep: -1, cast: { wk: 1, wq: 1, bk: 1, bq: 1 }, half: 0 };
  }
  function attacked(b, sq, by) {
    const r = sq >> 3, c = sq & 7, pr = r + by;
    for (const dc of [-1, 1]) { const x = c + dc; if (pr >= 0 && pr < 8 && x >= 0 && x < 8 && b[pr * 8 + x] === by) return true; }
    for (const [dr, dc] of KN) { const y = r + dr, x = c + dc; if (y >= 0 && y < 8 && x >= 0 && x < 8 && b[y * 8 + x] === 2 * by) return true; }
    for (const [dr, dc] of KG) { const y = r + dr, x = c + dc; if (y >= 0 && y < 8 && x >= 0 && x < 8 && b[y * 8 + x] === 6 * by) return true; }
    for (const [dirs, t1] of [[BD, 3], [RD, 4]]) for (const [dr, dc] of dirs) {
      let y = r + dr, x = c + dc; while (y >= 0 && y < 8 && x >= 0 && x < 8) { const p = b[y * 8 + x]; if (p) { if (p === t1 * by || p === 5 * by) return true; break; } y += dr; x += dc; }
    }
    return false;
  }
  function gen(s, color) {
    const b = s.b, ms = [];
    const add = (f, t, x) => ms.push(Object.assign({ f, t }, x));
    for (let i = 0; i < 64; i++) {
      const p = b[i]; if (!p || sgn(p) !== color) continue; const t = Math.abs(p), r = i >> 3, c = i & 7;
      if (t === 1) {
        const r1 = r - color; if (r1 < 0 || r1 > 7) continue; const promo = r1 === 0 || r1 === 7 ? 5 : 0;
        if (!b[r1 * 8 + c]) { add(i, r1 * 8 + c, { promo }); const start = color === 1 ? 6 : 1; if (r === start && !b[(r - 2 * color) * 8 + c]) add(i, (r - 2 * color) * 8 + c, { dbl: 1 }); }
        for (const dc of [-1, 1]) { const x = c + dc; if (x < 0 || x > 7) continue; const tg = b[r1 * 8 + x]; if (tg && sgn(tg) === -color) add(i, r1 * 8 + x, { promo }); else if (s.ep === r1 * 8 + x) add(i, r1 * 8 + x, { ep: 1 }); }
      } else if (t === 2 || t === 6) {
        for (const [dr, dc] of t === 2 ? KN : KG) { const y = r + dr, x = c + dc; if (y < 0 || y > 7 || x < 0 || x > 7) continue; const tg = b[y * 8 + x]; if (!tg || sgn(tg) === -color) add(i, y * 8 + x); }
        if (t === 6) {
          const home = color === 1 ? 60 : 4, ck = color === 1 ? s.cast.wk : s.cast.bk, cq = color === 1 ? s.cast.wq : s.cast.bq;
          if (i === home) { if (ck && !b[home + 1] && !b[home + 2] && b[home + 3] === 4 * color) add(i, home + 2, { castle: 1 }); if (cq && !b[home - 1] && !b[home - 2] && !b[home - 3] && b[home - 4] === 4 * color) add(i, home - 2, { castle: -1 }); }
        }
      } else {
        for (const [dr, dc] of t === 3 ? BD : t === 4 ? RD : KG) { let y = r + dr, x = c + dc; while (y >= 0 && y < 8 && x >= 0 && x < 8) { const tg = b[y * 8 + x]; if (!tg) add(i, y * 8 + x); else { if (sgn(tg) === -color) add(i, y * 8 + x); break; } y += dr; x += dc; } }
      }
    }
    return ms;
  }
  function make(s, m) {
    const b = s.b.slice(), p = b[m.f], color = sgn(p), cast = Object.assign({}, s.cast); let ep = -1, half = s.half + 1;
    if (b[m.t] || Math.abs(p) === 1) half = 0;
    b[m.t] = m.promo ? m.promo * color : p; b[m.f] = 0;
    if (m.ep) b[m.t + (color === 1 ? 8 : -8)] = 0;
    if (m.dbl) ep = (m.f + m.t) / 2;
    if (m.castle) { const home = color === 1 ? 56 : 0; if (m.castle === 1) { b[home + 7] = 0; b[home + 5] = 4 * color; } else { b[home] = 0; b[home + 3] = 4 * color; } }
    if (Math.abs(p) === 6) { if (color === 1) cast.wk = cast.wq = 0; else cast.bk = cast.bq = 0; }
    for (const q of [m.f, m.t]) { if (q === 63) cast.wk = 0; if (q === 56) cast.wq = 0; if (q === 7) cast.bk = 0; if (q === 0) cast.bq = 0; }
    return { b, turn: -s.turn, ep, cast, half };
  }
  const kingSq = (b, color) => b.indexOf(6 * color);
  function legal(s) {
    const color = s.turn, out = [];
    for (const m of gen(s, color)) {
      if (m.castle) { const home = color === 1 ? 60 : 4, sq = m.castle === 1 ? [home, home + 1, home + 2] : [home, home - 1, home - 2]; if (sq.some(q => attacked(s.b, q, -color))) continue; }
      const n = make(s, m); if (!attacked(n.b, kingSq(n.b, color), -color)) out.push(m);
    }
    return out;
  }
  function ev(b) {
    let s = 0;
    for (let i = 0; i < 64; i++) {
      const p = b[i]; if (!p) continue; const t = Math.abs(p), c = sgn(p), r = i >> 3, x = i & 7, cen = 3.5 - Math.max(Math.abs(r - 3.5), Math.abs(x - 3.5));
      let v = VAL[t]; if (t === 1) v += (c === 1 ? 6 - r : r - 1) * 7 + cen * 3; else if (t === 2 || t === 3) v += cen * 9; else if (t === 5) v += cen * 2; else if (t === 6) v += ((c === 1 ? r : 7 - r) >= 6 ? 14 : 0) * (x < 3 || x > 5 ? 1 : .4);
      s += c * v;
    }
    return s;
  }
  function neg(s, depth, alpha, beta) {
    const ms = gen(s, s.turn); if (!ms.length) return 0;
    ms.forEach(m => { const tg = s.b[m.t]; m.o = (tg ? Math.abs(tg) * 10 - Math.abs(s.b[m.f]) : 0) + (m.promo ? 50 : 0); }); ms.sort((a, c) => c.o - a.o);
    if (!depth) { let stand = ev(s.b) * s.turn; if (stand >= beta) return stand; alpha = Math.max(alpha, stand); for (const m of ms) { if (!s.b[m.t]) continue; if (Math.abs(s.b[m.t]) === 6) return 100000; const v = -qs(make(s, m), -beta, -alpha, 3); if (v >= beta) return v; if (v > alpha) alpha = v; } return alpha; }
    let best = -1e9;
    for (const m of ms) {
      if (Math.abs(s.b[m.t]) === 6) return 100000 + depth;
      const v = -neg(make(s, m), depth - 1, -beta, -alpha); if (v > best) best = v; if (v > alpha) alpha = v; if (alpha >= beta) break;
    }
    return best;
  }
  function qs(s, alpha, beta, d) {
    let stand = ev(s.b) * s.turn; if (d <= 0 || stand >= beta) return stand; alpha = Math.max(alpha, stand);
    const ms = gen(s, s.turn).filter(m => s.b[m.t]); ms.sort((a, c) => Math.abs(s.b[c.t]) - Math.abs(s.b[a.t]));
    for (const m of ms) { if (Math.abs(s.b[m.t]) === 6) return 100000; const v = -qs(make(s, m), -beta, -alpha, d - 1); if (v >= beta) return v; if (v > alpha) alpha = v; }
    return alpha;
  }
  function aiMove() {
    const ms = legal(st), depth = { e: 1, m: 2, h: 3 }[level]; let scored = [];
    ms.forEach(m => { const n = make(st, m); scored.push([-neg(n, depth - 1, -1e9, 1e9) + (level === 'e' ? Math.random() * 90 : Math.random() * 3), m]); });
    scored.sort((a, c) => c[0] - a[0]); return scored[0][1];
  }
  function fresh() { st = start(); sel = null; hist = []; over = false; busy = false; last = null; clearTimeout(timer); status(); render(); }
  function status() {
    const ms = legal(st), inCheck = attacked(st.b, kingSq(st.b, st.turn), -st.turn);
    if (!ms.length) { over = true; msg = inCheck ? (st.turn === 1 ? tr('Mat – przegrałeś.', 'Checkmate – you lose.') : tr('Szach-mat! Wygrałeś!', 'Checkmate! You win!')) : tr('Pat – remis.', 'Stalemate – draw.'); }
    else if (st.half >= 100) { over = true; msg = tr('Remis (zasada 50 posunięć).', 'Draw (50-move rule).'); }
    else if (st.b.every(p => !p || Math.abs(p) === 6)) { over = true; msg = tr('Remis – za mało figur.', 'Draw – insufficient material.'); }
    else msg = (st.turn === 1 ? tr('Twój ruch', 'Your move') : tr('Komputer myśli…', 'Computer is thinking…')) + (inCheck ? tr(' – szach!', ' – check!') : '');
    $('#info').textContent = msg;
  }
  function click(i) {
    if (over || busy || st.turn !== 1) return;
    const ms = legal(st);
    if (sel != null) { const m = ms.find(m => m.f === sel && m.t === i); if (m) { hist.push(st); st = make(st, m); last = [m.f, m.t]; sel = null; status(); render(); if (!over) { busy = true; timer = setTimeout(() => { const am = aiMove(); st = make(st, am); last = [am.f, am.t]; busy = false; status(); render(); }, 60); } return; } }
    sel = st.b[i] > 0 && ms.some(m => m.f === i) ? i : null; render();
  }
  function render() {
    const size = boardSize(8, 100, 1400), cell = Math.floor(size / 8), w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const ms = st.turn === 1 && !over ? legal(st) : [], dest = sel != null ? ms.filter(m => m.f === sel).map(m => m.t) : [], inCheck = attacked(st.b, kingSq(st.b, st.turn), -st.turn), ks = kingSq(st.b, st.turn);
    const g = el('div'); g.style.cssText = `display:grid;grid-template-columns:repeat(8,${cell}px);border:3px solid #f08a24;border-radius:8px;overflow:hidden;box-shadow:0 0 18px var(--glow)`;
    for (let r = 0; r < 8; r++) for (let c = 0; c < 8; c++) {
      const i = r * 8 + c, sq = el('button'); let bg = (r + c) % 2 ? '#6a6a74' : '#d9d9e0';
      if (last && last.includes(i)) bg = (r + c) % 2 ? '#b07f3f' : '#e8c27a'; if (sel === i) bg = '#f08a24'; if (inCheck && i === ks) bg = '#d9534f';
      sq.style.cssText = `width:${cell}px;height:${cell}px;border:0;padding:0;position:relative;background:${bg};cursor:pointer;font-size:${cell * .78}px;line-height:1;font-family:"Segoe UI Symbol","DejaVu Sans",sans-serif`;
      const p = st.b[i];
      if (p) { const sp = el('span', null, GLYPH[Math.abs(p)] + '︎'); sp.style.cssText = p > 0 ? 'color:#fff;text-shadow:0 0 2px #000,0 0 2px #000,0 0 3px #000,1px 1px 0 #000' : 'color:#17171a;text-shadow:0 0 2px #fff6'; sq.append(sp); }
      if (dest.includes(i)) { const d = el('span'); d.style.cssText = p ? 'position:absolute;inset:6%;border-radius:50%;border:4px solid #f08a24aa' : 'position:absolute;inset:36%;border-radius:50%;background:#f08a24bb'; sq.append(d); }
      sq.onclick = () => click(i); g.append(sq);
    }
    w.append(g, el('div', 'gtext', msg));
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (hist.length && !busy) { st = hist.pop(); sel = null; over = false; last = null; status(); render(); } }),
    levelSelect('chess.level', level, v => { level = v; fresh(); }),
    button('?', () => modal(tr('Szachy', 'Chess'), tr('Grasz białymi (na dole). Dotknij figury, a potem pola docelowego. Dostępne są wszystkie zasady: roszada, bicie w przelocie, promocja (zawsze na hetmana), szach, mat i pat.', 'You play White (bottom). Tap a piece, then its destination. All rules are supported: castling, en passant, promotion (always to a queen), check, mate and stalemate.'), [['OK']])));
  if (window.__DBG) window.__DBG.chess = { legal, make, start, attacked, aiMove, get st() { return st; }, set st(v) { st = v; } };
  fresh();
  return { resize: render, stop() { clearTimeout(timer); } };
}
