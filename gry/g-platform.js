'use strict';
// ── Przygoda robota ── platformówka 2D: biegnij, skacz po blokach, zbieraj monety i dojdź do portalu.
// Poziom składa się z gotowych fragmentów (11 wierszy × 16 kolumn) wybieranych losowo, ale zawsze tak samo dla danego poziomu.
// Znaki: # ziemia, B cegła, ? blok z monetą, M blok z ulepszeniem, H stal, = kładka, ^ kolce, o moneta,
//        w robot, s kolczasty robot, f dron, C punkt kontrolny, F portal na końcu
const PG_CHUNKS = [
  ['................', '................', '................', '................', '................', '................', '................', '................', '................', '################', '################'],
  ['................', '................', '................', '................', '................', '....?.BMB?B.....', '................', '................', '..........w.....', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '.....ooo........', '................', '................', '####...####..###', '####...####..###'],
  ['................', '................', '................', '................', '............H...', '...........HH...', '..........HHH...', '.........HHHH...', '....w...HHHHH...', '################', '################'],
  ['................', '................', '..........ooo...', '................', '.........====...', '.....ooo........', '....====........', '................', '................', '###..........###', '###..........###'],
  ['................', '................', '................', '................', '................', '................', '...HH......HH...', '...HH..o...HH...', '...HH..w...HH...', '################', '################'],
  ['................', '................', '................', '................', '................', '.....oooo.......', '....BBBBBB......', '................', '...........s....', '#####^^^^#######', '################'],
  ['................', '................', '................', '.......f........', '................', '...o.o.o.o.o....', '................', '................', '................', '################', '################'],
  ['................', '................', '................', '................', '..o..o..o..o....', '.?............M.', '....=======.....', '................', '.........w..w...', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '.......o....o...', '......HH...HH...', '................', '###..........###', '###..........###'],
  ['................', '................', '................', '................', '................', '........M.......', '................', '................', '....s......s....', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '................', '................', '........C.......', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '.........H......', '........HH......', '.......HHH...F..', '################', '################'],
  ['................', '................', '...f.......f....', '................', '................', '..?B?...........', '.........====...', '........o....o..', '.....w..........', '######....######', '######....######'],
  ['................', '................', '................', '................', '.......ooo......', '................', '......BBBBB.....', '.....B.....B....', '..w..........s..', '####^^####^^####', '################']
];
function platformer() {
  const T = 32, W = 640, H = 352, ROWS = 11;
  const keys = { l: 0, r: 0, jump: 0, run: 0 };
  let jumpBuf = 0, firePress = false;
  const press = (k, on) => {
    if (k === 'jump' && on && !keys.jump) jumpBuf = .14;
    if (k === 'run' && on && !keys.run) firePress = true;
    keys[k] = on ? 1 : 0;
  };
  const mk = (label, k, cls) => {
    const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } press(k, true); };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => press(k, false);
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▶', 'r'), mk('⇧', 'jump', 'primary'), mk('✦', 'run')]);
  const ctx = cb.ctx;
  const SOLID = new Set(['#', 'B', '?', 'M', 'U', 'H', '^']);
  const THEMES = [
    { name: 'dzień', sky: ['#2c2236', '#3d2a2c'], far: '#2a2330', near: '#201b24', acc: '#f08a24', glow: '#ffd2a3', ground: ['#3a3038', '#221d24'] },
    { name: 'noc', sky: ['#0d1524', '#1a2236'], far: '#16203a', near: '#111829', acc: '#5fd7ff', glow: '#bfeaff', ground: ['#28303e', '#161b24'] },
    { name: 'fabryka', sky: ['#2a1214', '#3a1d14'], far: '#2e1a18', near: '#22120f', acc: '#ff6a3c', glow: '#ffcf8a', ground: ['#3d2a24', '#221612'] }
  ];
  let grid, LW, enemies, items, shots, parts, pops, bumps, cps, finish, P, cam, level, score, coins, lives, state, theme, tiles, bgFar, bgNear, cpX, deathT, tNow = 0, winT = 0;

  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function off(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d')); return c; }
  function makeArt() {
    const th = theme, A = th.acc;
    const grad = (g, a, b, y0, y1) => { const q = g.createLinearGradient(0, y0, 0, y1); q.addColorStop(0, a); q.addColorStop(1, b); return q; };
    tiles = {
      top: off(T, T, g => { g.fillStyle = grad(g, th.ground[0], th.ground[1], 0, T); g.fillRect(0, 0, T, T); g.fillStyle = A; g.fillRect(0, 0, T, 4); g.fillStyle = th.glow; g.fillRect(0, 1, T, 1); g.fillStyle = '#00000030'; g.fillRect(0, 4, T, 3); g.fillStyle = '#ffffff10'; g.fillRect(6, 14, 6, 3); g.fillRect(20, 22, 5, 3); }),
      fill: off(T, T, g => { g.fillStyle = grad(g, th.ground[1], th.ground[1], 0, T); g.fillRect(0, 0, T, T); g.fillStyle = '#ffffff0c'; g.fillRect(4, 6, 6, 3); g.fillRect(18, 18, 7, 3); g.fillStyle = '#0000002a'; g.fillRect(0, T - 2, T, 2); }),
      B: off(T, T, g => { g.fillStyle = '#4a2208'; g.fillRect(0, 0, T, T); for (let r = 0; r < 2; r++) for (let bx = -16; bx < T; bx += 16) { const x = bx + (r ? 8 : 0) + 1, y = r * 16 + 1; g.fillStyle = grad(g, '#e89448', '#a24f10', y, y + 14); g.fillRect(x, y, 14, 14); g.fillStyle = '#ffffff30'; g.fillRect(x, y, 14, 2); } }),
      Q: off(T, T, g => { g.fillStyle = grad(g, '#ffb25c', '#c4620f', 0, T); rr(g, 1, 1, T - 2, T - 2, 5); g.fill(); g.strokeStyle = '#6a3205'; g.lineWidth = 2; g.stroke(); g.fillStyle = '#6a3205'; for (const [x, y] of [[5, 5], [27, 5], [5, 27], [27, 27]]) g.fillRect(x - 1, y - 1, 2, 2); g.fillStyle = '#fff4e4'; g.font = '900 22px ' + FONT; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText('?', T / 2, T / 2 + 1); }),
      U: off(T, T, g => { g.fillStyle = grad(g, '#5a5a66', '#33333b', 0, T); rr(g, 1, 1, T - 2, T - 2, 5); g.fill(); g.strokeStyle = '#1b1b20'; g.lineWidth = 2; g.stroke(); g.fillStyle = '#1b1b20'; for (const [x, y] of [[5, 5], [27, 5], [5, 27], [27, 27]]) g.fillRect(x - 1, y - 1, 2, 2); }),
      H: off(T, T, g => { g.fillStyle = grad(g, '#5a6a78', '#2a323a', 0, T); g.fillRect(0, 0, T, T); g.strokeStyle = A; g.lineWidth = 1; g.strokeRect(1.5, 1.5, T - 3, T - 3); g.fillStyle = '#ffffff30'; g.fillRect(3, 3, T - 6, 2); g.fillStyle = '#9aa6b2'; for (const [x, y] of [[6, 7], [26, 7], [6, 26], [26, 26]]) { g.beginPath(); g.arc(x, y, 1.6, 0, 7); g.fill(); } }),
      '=': off(T, 12, g => { g.fillStyle = '#3a3a44'; g.fillRect(0, 0, T, 10); g.save(); g.beginPath(); g.rect(0, 0, T, 5); g.clip(); g.fillStyle = '#16161a'; g.fillRect(0, 0, T, 5); g.fillStyle = A; for (let x = -10; x < T; x += 8) { g.beginPath(); g.moveTo(x, 5); g.lineTo(x + 4, 5); g.lineTo(x + 9, 0); g.lineTo(x + 5, 0); g.fill(); } g.restore(); g.fillStyle = '#00000055'; g.fillRect(0, 10, T, 2); }),
      '^': off(T, T, g => { g.fillStyle = th.ground[1]; g.fillRect(0, 22, T, 10); for (let i = 0; i < 4; i++) { const x = i * 8; const q = g.createLinearGradient(x, 0, x + 8, 0); q.addColorStop(0, '#e8e8ee'); q.addColorStop(1, '#7a7a86'); g.fillStyle = q; g.beginPath(); g.moveTo(x, 24); g.lineTo(x + 4, 6); g.lineTo(x + 8, 24); g.fill(); } g.fillStyle = '#e5484d'; for (let i = 0; i < 4; i++) g.fillRect(i * 8 + 3, 6, 2, 3); })
    };
    // tło: daleka linia miasta i bliższe hale (powtarzalne co 1280 px)
    const R = rng(77 + level);
    bgFar = off(1280, H, g => {
      g.fillStyle = th.far; let x = 0;
      while (x < 1280) { const w = 40 + R() * 70, h = 90 + R() * 150; g.fillRect(x, H - 64 - h, w, h + 64); g.fillStyle = th.acc + '44'; for (let wy = H - 64 - h + 10; wy < H - 70; wy += 16) for (let wx = x + 6; wx < x + w - 8; wx += 12) if (R() < .35) g.fillRect(wx, wy, 5, 7); g.fillStyle = th.far; x += w + 4 + R() * 20; }
    });
    bgNear = off(1280, H, g => {
      g.fillStyle = th.near; let x = 0;
      while (x < 1280) { const w = 120 + R() * 140, h = 60 + R() * 70; g.beginPath(); g.moveTo(x, H); g.lineTo(x, H - 64 - h); g.lineTo(x + w / 2, H - 64 - h - 30); g.lineTo(x + w, H - 64 - h); g.lineTo(x + w, H); g.fill(); g.fillStyle = th.acc + '66'; g.fillRect(x + w / 2 - 14, H - 64 - h + 8, 28, 4); g.fillStyle = th.near; x += w + 30 + R() * 80; }
    });
  }
  function build() {
    const R = rng(level * 977 + 13);
    theme = THEMES[level % THEMES.length];
    const pool = level === 0 ? [1, 2, 3, 5, 7, 8, 9] : [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 13, 14];
    const n = Math.min(14, 7 + level * 2), seq = [0];
    for (let i = 0; i < n; i++) { if (i === n >> 1) seq.push(11); seq.push(pool[R() * pool.length | 0]); }
    seq.push(12);
    grid = Array.from({ length: ROWS }, () => []);
    for (const k of seq) PG_CHUNKS[k].forEach((row, r) => grid[r].push(...row));
    LW = grid[0].length; enemies = []; cps = []; finish = null;
    const spd = 1 + level * .08;
    for (let r = 0; r < ROWS; r++) for (let c = 0; c < LW; c++) {
      const ch = grid[r][c];
      if (ch === 'w' || ch === 's') { enemies.push({ type: ch === 'w' ? 'walk' : 'spike', x: c * T + 4, y: r * T + 6, w: 24, h: 26, vx: -55 * spd, vy: 0, on: false, dead: 0, fly: 0 }); grid[r][c] = '.'; }
      else if (ch === 'f') { enemies.push({ type: 'fly', x: c * T + 2, y: r * T + 4, by: r * T + 4, w: 28, h: 22, vx: -60 * spd, vy: 0, ph: R() * 6, dead: 0, fly: 0 }); grid[r][c] = '.'; }
      else if (ch === 'C') { cps.push({ x: c * T + 12, y: r * T, got: false }); grid[r][c] = '.'; }
      else if (ch === 'F') { finish = { x: c * T, y: (r - 1) * T, w: T, h: 2 * T }; grid[r][c] = '.'; }
    }
    items = []; shots = []; parts = []; pops = []; bumps = [];
    if (cpX > 0) cps.forEach(c => { if (c.x <= cpX) c.got = true; });
    makeArt();
  }
  const tileAt = (c, r) => (c < 0 || c >= LW) ? '#' : (r < 0 || r >= ROWS) ? '.' : grid[r][c];
  const solidAt = (c, r) => SOLID.has(tileAt(c, r));
  function sizeP() { const h = P.power ? 44 : 28; P.y += P.h - h; P.h = h; }
  function respawn() {
    build();
    P = Object.assign(P || {}, { x: cpX > 0 ? cpX : 2 * T, y: 8 * T - 30, w: 22, h: 28, vx: 0, vy: 0, on: false, face: 1, power: 0, inv: 0, coy: 0, jumping: false, anim: 0 });
    P.h = 28; P.y = 9 * T - P.h; cam = Math.max(0, P.x - W * .4); state = 'ready'; info();
  }
  function fresh() { level = 0; score = 0; coins = 0; lives = 3; cpX = 0; P = null; respawn(); }
  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('monety ', 'coins ') + coins + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('przygoda', score); }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'win') { level++; cpX = 0; const pw = P.power; respawn(); P.power = pw; sizeP(); state = 'run'; }
    else if (state === 'over') { fresh(); state = 'run'; }
  }
  function pop(x, y, text) { pops.push({ x, y, text, t: 0 }); }
  function burst(x, y, col, n, sp = 220) { for (let i = 0; i < n; i++) { const a = Math.random() * 7; parts.push({ x, y, vx: Math.cos(a) * sp * Math.random(), vy: Math.sin(a) * sp * Math.random() - 120, t: 0, life: .5 + Math.random() * .4, col, s: 2 + Math.random() * 3 }); } }
  function addScore(n, x, y) { score += n; if (x != null) pop(x, y, '+' + n); info(); }
  function addCoin(x, y) { coins++; score += 10; if (coins >= 100) { coins -= 100; lives++; pop(x, y - 16, tr('+1 życie', '+1 life')); } burst(x, y, '#ffd36b', 6, 120); info(); }

  // ruch ciała po kafelkach (najpierw w poziomie, potem w pionie)
  function moveBody(b, dt, isPlayer) {
    let hitWall = false, head = null, land = null;
    b.x += b.vx * dt;
    if (b.x < 0) { b.x = 0; b.vx = 0; hitWall = true; }
    const r0 = Math.floor(b.y / T), r1 = Math.floor((b.y + b.h - 1) / T);
    if (b.vx > 0) { const c = Math.floor((b.x + b.w) / T); for (let r = r0; r <= r1; r++) if (solidAt(c, r)) { b.x = c * T - b.w; b.vx = 0; hitWall = true; break; } }
    else if (b.vx < 0) { const c = Math.floor(b.x / T); for (let r = r0; r <= r1; r++) if (solidAt(c, r)) { b.x = (c + 1) * T; b.vx = 0; hitWall = true; break; } }
    const prevBottom = b.y + b.h; b.y += b.vy * dt; b.on = false;
    const c0 = Math.floor((b.x + 1) / T), c1 = Math.floor((b.x + b.w - 1) / T);
    if (b.vy >= 0) {
      const r = Math.floor((b.y + b.h) / T);
      for (let c = c0; c <= c1; c++) { const t = tileAt(c, r); if (SOLID.has(t) || (t === '=' && prevBottom <= r * T + 1)) { b.y = r * T - b.h; b.vy = 0; b.on = true; land = land === '^' ? '^' : t; } }
    } else if (b.vy < 0) {
      const r = Math.floor(b.y / T);
      let best = null, bd = 1e9;
      for (let c = c0; c <= c1; c++) if (solidAt(c, r)) { const d = Math.abs(c * T + T / 2 - (b.x + b.w / 2)); if (d < bd) { bd = d; best = c; } }
      if (best !== null) { b.y = (r + 1) * T; b.vy = 0; head = [best, r]; }
    }
    return { hitWall, head, land };
  }
  function hitBlock(c, r) {
    const t = grid[r]?.[c]; if (!t) return;
    if (t === '?' || t === 'M' || t === 'B') bumps.push({ c, r, t: 0 });
    if (t === '?') { grid[r][c] = 'U'; addCoin(c * T + T / 2, r * T - 8); parts.push({ x: c * T + T / 2, y: r * T, vx: 0, vy: -420, t: 0, life: .45, coin: 1 }); }
    else if (t === 'M') { grid[r][c] = 'U'; items.push({ type: P.power ? 'bat' : 'gear', x: c * T + 4, y: r * T, w: 24, h: 24, vx: 80, vy: 0, rise: T, on: false }); }
    else if (t === 'B' && P.power) { grid[r][c] = '.'; burst(c * T + 16, r * T + 16, '#e08a3c', 12, 260); addScore(50); }
    for (const e of enemies) if (!e.dead && e.type !== 'fly' && Math.abs(e.y + e.h - r * T) < 4 && e.x + e.w > c * T && e.x < c * T + T) kill(e, true);
  }
  function kill(e, flip) { e.dead = flip ? 2 : 1; e.dt = 0; if (flip) { e.vy = -380; e.vx = (Math.random() < .5 ? -1 : 1) * 80; } addScore(e.type === 'spike' ? 200 : 100, e.x + e.w / 2, e.y); }
  function hurt() {
    if (P.inv > 0 || state !== 'run') return;
    if (P.power) { P.power--; sizeP(); P.inv = 1.6; burst(P.x + P.w / 2, P.y + P.h / 2, theme.acc, 10); }
    else die();
  }
  function die() { state = 'dying'; deathT = 0; P.vy = -560; P.vx = 0; }
  function update(dt) {
    tNow += dt;
    parts.forEach(p => { p.t += dt; p.vy += 1200 * dt; p.x += p.vx * dt; p.y += p.vy * dt; }); parts = parts.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 40 * dt; }); pops = pops.filter(p => p.t < .8);
    bumps.forEach(b => b.t += dt); bumps = bumps.filter(b => b.t < .18);
    if (state === 'dying') {
      deathT += dt; P.vy += 1600 * dt; P.y += P.vy * dt;
      if (deathT > 1.6) { lives--; if (lives <= 0) { state = 'over'; best('przygoda', score); info(); } else respawn(); }
      return;
    }
    if (state === 'win') { winT += dt; return; }
    if (state !== 'run') return;
    // gracz
    const dir = keys.r - keys.l, max = keys.run ? 265 : 165, acc = P.on ? 1400 : 1000;
    if (dir) { const k = Math.sign(P.vx) === -dir ? 2.2 : 1; if (Math.sign(P.vx) === dir && Math.abs(P.vx) > max) P.vx = dir * Math.max(max, Math.abs(P.vx) - 500 * dt); else { P.vx += dir * acc * k * dt; if (Math.abs(P.vx) > max) P.vx = Math.sign(P.vx) * max; } P.face = dir; }
    else { const f = (P.on ? 1500 : 350) * dt; P.vx = Math.abs(P.vx) <= f ? 0 : P.vx - Math.sign(P.vx) * f; }
    P.coy = P.on ? .1 : P.coy - dt; jumpBuf -= dt;
    if (jumpBuf > 0 && P.coy > 0) { P.vy = -(620 + Math.abs(P.vx) * .14); jumpBuf = 0; P.coy = 0; P.jumping = true; }
    if (!keys.jump && P.jumping && P.vy < -220) P.vy = -220;
    if (P.vy >= 0) P.jumping = false;
    P.vy = Math.min(900, P.vy + (P.vy < 0 && keys.jump ? 1365 : 2100) * dt);
    for (let s = 0; s < 2; s++) {
      const m = moveBody(P, dt / 2, true);
      if (m.head) hitBlock(m.head[0], m.head[1]);
      if (m.land === '^') { hurt(); if (state === 'run') P.vy = -520; }
    }
    if (Math.abs(P.vx) > 10 && P.on) P.anim += dt * Math.abs(P.vx) / 28;
    if (P.x > LW * T - P.w) P.x = LW * T - P.w;
    P.inv = Math.max(0, P.inv - dt);
    if (P.y > H + 40) { die(); return; }
    // monety
    for (let r = Math.floor(P.y / T); r <= Math.floor((P.y + P.h - 1) / T); r++) for (let c = Math.floor(P.x / T); c <= Math.floor((P.x + P.w - 1) / T); c++) if (tileAt(c, r) === 'o') { grid[r][c] = '.'; addCoin(c * T + 16, r * T + 16); }
    // strzał (z baterią)
    if (firePress) { firePress = false; if (P.power === 2 && shots.length < 2) shots.push({ x: P.x + P.w / 2 + P.face * 10 - 6, y: P.y + 14, w: 12, h: 12, vx: P.face * 380, vy: 60, t: 0 }); }
    for (const s of shots) {
      s.t += dt; s.vy = Math.min(700, s.vy + 1800 * dt);
      const m = moveBody(s, dt, false);
      if (s.on) s.vy = -320; if (m.hitWall || s.t > 2.5 || s.y > H) s.dead = true;
      for (const e of enemies) if (!e.dead && !s.dead && s.x < e.x + e.w && s.x + s.w > e.x && s.y < e.y + e.h && s.y + s.h > e.y) { s.dead = true; kill(e, true); burst(s.x, s.y, theme.glow, 8); }
      if (s.dead) burst(s.x + 6, s.y + 6, '#5fd7ff', 5, 120);
    }
    shots = shots.filter(s => !s.dead);
    // ulepszenia
    for (const it of items) {
      if (it.rise > 0) { const d = Math.min(it.rise, 48 * dt); it.y -= d; it.rise -= d; }
      else { it.vy = Math.min(800, it.vy + 1800 * dt); const m = moveBody(it, dt, false); if (m.hitWall) it.vx = -it.vx || 80; if (it.y > H) it.dead = true; }
      if (it.x < P.x + P.w && it.x + it.w > P.x && it.y < P.y + P.h && it.y + it.h > P.y) {
        it.dead = true; addScore(1000, it.x + 12, it.y);
        if (it.type === 'gear') { if (!P.power) { P.power = 1; sizeP(); } } else { if (!P.power) { P.power = 1; sizeP(); } P.power = 2; }
        burst(P.x + P.w / 2, P.y + P.h / 2, it.type === 'bat' ? '#5fd7ff' : theme.acc, 14);
      }
    }
    items = items.filter(i => !i.dead);
    // przeciwnicy
    for (const e of enemies) {
      if (e.dead) { e.dt += dt; if (e.dead === 2) { e.vy += 1600 * dt; e.y += e.vy * dt; e.x += e.vx * dt; } continue; }
      if (Math.abs(e.x - cam - W / 2) > W) continue;
      if (e.type === 'fly') { e.ph += dt * 2.4; e.x += e.vx * dt; e.y = e.by + Math.sin(e.ph) * 36; if (e.x < cam - 80) e.gone = true; }
      else {
        e.vy = Math.min(800, e.vy + 1800 * dt);
        const m = moveBody(e, dt, false);
        if (m.hitWall) e.vx = -(e.vx || 55);
        if (e.on) { const fc = Math.floor((e.vx > 0 ? e.x + e.w + 2 : e.x - 2) / T), fr = Math.floor((e.y + e.h + 4) / T); if (!solidAt(fc, fr) && tileAt(fc, fr) !== '=') e.vx = -e.vx; }
        if (e.vx === 0) e.vx = -55;
        if (e.y > H) e.gone = true;
      }
      if (P.x < e.x + e.w - 3 && P.x + P.w > e.x + 3 && P.y < e.y + e.h - 2 && P.y + P.h > e.y + 2) {
        if (e.type !== 'spike' && P.vy > 0 && P.y + P.h - e.y < 18) { kill(e, false); P.vy = keys.jump ? -580 : -400; P.jumping = keys.jump; }
        else hurt();
      }
    }
    enemies = enemies.filter(e => !e.gone && !(e.dead && e.dt > 1.2));
    // punkty kontrolne i meta
    for (const c of cps) if (!c.got && P.x > c.x - 8) { c.got = true; cpX = c.x; addScore(100, c.x, c.y - 10); pop(c.x, c.y - 30, tr('Punkt kontrolny', 'Checkpoint')); }
    if (finish && P.x + P.w > finish.x + 8 && P.x < finish.x + finish.w - 8 && P.y + P.h > finish.y) {
      state = 'win'; winT = 0; addScore(1000 + level * 300, finish.x + 16, finish.y); best('przygoda', score); info();
    }
    const target = Math.max(0, Math.min(LW * T - W, P.x + P.w / 2 - W * .42 + P.face * 30));
    cam += (target - cam) * Math.min(1, dt * 6);
  }

  // ── rysowanie ──
  function drawBot(e) {
    const x = e.x, y = e.y, A = '#ff4a5a';
    ctx.save();
    if (e.dead === 1) { ctx.translate(x + e.w / 2, y + e.h); ctx.scale(1.2, .35); ctx.translate(-(x + e.w / 2), -(y + e.h)); }
    if (e.dead === 2) { ctx.translate(x + e.w / 2, y + e.h / 2); ctx.rotate(Math.PI); ctx.translate(-(x + e.w / 2), -(y + e.h / 2)); }
    if (e.type === 'fly') {
      ctx.fillStyle = '#c8ccd6'; const rw = 6 + Math.abs(Math.sin(tNow * 40)) * 12; ctx.fillRect(x + e.w / 2 - rw, y - 4, rw * 2, 2); ctx.fillRect(x + e.w / 2 - 1, y - 3, 2, 5);
      const q = ctx.createRadialGradient(x + 10, y + 7, 2, x + 14, y + 11, 14); q.addColorStop(0, '#6a6e7c'); q.addColorStop(1, '#1d1e24');
      ctx.fillStyle = q; ctx.beginPath(); ctx.ellipse(x + 14, y + 12, 14, 10, 0, 0, 7); ctx.fill(); ctx.strokeStyle = A; ctx.lineWidth = 1.5; ctx.stroke();
      ctx.shadowColor = A; ctx.shadowBlur = 8; ctx.fillStyle = A; ctx.beginPath(); ctx.arc(x + 14 + Math.sign(e.vx) * 4, y + 12, 4, 0, 7); ctx.fill();
    } else if (e.type === 'walk') {
      const wob = Math.sin(tNow * 10 + e.x) * 1.5;
      ctx.fillStyle = '#16161a'; ctx.beginPath(); ctx.arc(x + 6, y + e.h - 4, 4, 0, 7); ctx.arc(x + e.w - 6, y + e.h - 4, 4, 0, 7); ctx.fill();
      const g = ctx.createLinearGradient(x, y, x, y + e.h); g.addColorStop(0, '#6b6f7c'); g.addColorStop(1, '#2a2b33'); ctx.fillStyle = g; rr(ctx, x + 1, y + 2 + wob, e.w - 2, e.h - 8, 6); ctx.fill(); ctx.strokeStyle = A + 'aa'; ctx.lineWidth = 1; ctx.stroke();
      ctx.shadowColor = A; ctx.shadowBlur = 6; ctx.fillStyle = A; const ex = e.vx > 0 ? 4 : -4; ctx.fillRect(x + 6 + ex, y + 8 + wob, 5, 4); ctx.fillRect(x + 13 + ex, y + 8 + wob, 5, 4);
    } else {
      ctx.fillStyle = '#16161a'; ctx.fillRect(x + 2, y + e.h - 6, e.w - 4, 6);
      ctx.fillStyle = '#d8dbe2'; for (let i = 0; i < 5; i++) { const sx = x + 2 + i * 5; ctx.beginPath(); ctx.moveTo(sx, y + 10); ctx.lineTo(sx + 2.5, y - 2); ctx.lineTo(sx + 5, y + 10); ctx.fill(); }
      const g = ctx.createLinearGradient(x, y, x, y + e.h); g.addColorStop(0, '#8a3a3f'); g.addColorStop(1, '#3a1a1d'); ctx.fillStyle = g; ctx.beginPath(); ctx.ellipse(x + e.w / 2, y + 14, e.w / 2, 12, 0, Math.PI, 0); ctx.lineTo(x + e.w, y + e.h - 6); ctx.lineTo(x, y + e.h - 6); ctx.fill();
      ctx.shadowColor = '#ffd36b'; ctx.shadowBlur = 6; ctx.fillStyle = '#ffd36b'; ctx.fillRect(x + (e.vx > 0 ? 14 : 5), y + 12, 5, 4);
    }
    ctx.restore();
  }
  function drawPlayer() {
    if (P.inv > 0 && Math.floor(tNow * 14) % 2 && state === 'run') return;
    const im = av(P.on ? (Math.abs(P.vx) > 10 ? 'run' : 'idle') : 'jump'), h = P.h + 16, w = im ? h * im.width / im.height : P.w;
    const bob = P.on && Math.abs(P.vx) > 10 ? Math.abs(Math.sin(P.anim)) * 2 : 0, tilt = P.on ? Math.sin(P.anim) * .05 : (P.vy < 0 ? -.08 : .06);
    ctx.save(); ctx.translate(P.x + P.w / 2, P.y + P.h - bob); ctx.scale(P.face, 1); ctx.rotate(tilt * P.face);
    if (!P.on && state !== 'dying') ctx.scale(.94, 1.07);
    if (state === 'dying') ctx.rotate(deathT * 6);
    if (P.power === 2) { ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 14 + Math.sin(tNow * 8) * 5; }
    if (im) ctx.drawImage(im, -w / 2, -h * WY, w, h);
    else { ctx.fillStyle = theme.acc; rr(ctx, -P.w / 2, -P.h, P.w, P.h, 6); ctx.fill(); }
    ctx.restore();
  }
  function drawItem(it) {
    const x = it.x, y = it.y;
    ctx.save();
    if (it.type === 'gear') {
      ctx.translate(x + 12, y + 12); ctx.rotate(tNow * 3); ctx.shadowColor = theme.acc; ctx.shadowBlur = 10; ctx.fillStyle = '#f08a24';
      ctx.beginPath(); for (let i = 0; i < 16; i++) { const a = i * Math.PI / 8, r = i % 2 ? 9 : 12; ctx.lineTo(Math.cos(a) * r, Math.sin(a) * r); } ctx.fill();
      ctx.fillStyle = '#1b1b20'; ctx.beginPath(); ctx.arc(0, 0, 4, 0, 7); ctx.fill();
    } else {
      ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 12; ctx.fillStyle = '#16161a'; rr(ctx, x + 5, y + 2, 14, 22, 3); ctx.fill();
      ctx.fillStyle = '#5fd7ff'; ctx.fillRect(x + 7, y + 6 + (1 - (Math.sin(tNow * 5) * .5 + .5)) * 6, 10, 16 - (1 - (Math.sin(tNow * 5) * .5 + .5)) * 6); ctx.fillStyle = '#9aa0ad'; ctx.fillRect(x + 9, y - 1, 6, 3);
    }
    ctx.restore();
  }
  function draw() {
    const th = theme;
    const sky = ctx.createLinearGradient(0, 0, 0, H); sky.addColorStop(0, th.sky[0]); sky.addColorStop(1, th.sky[1]); ctx.fillStyle = sky; ctx.fillRect(0, 0, W, H);
    ctx.fillStyle = '#ffffff55'; for (let i = 0; i < 40; i++) { const sx = ((i * 157 - cam * .05) % W + W) % W, sy = (i * 61) % 150; ctx.fillRect(sx, sy, 1.5, 1.5); }
    ctx.globalAlpha = .9; for (const [img, k] of [[bgFar, .2], [bgNear, .45]]) { const ox = -((cam * k) % 1280); ctx.drawImage(img, ox, 0); ctx.drawImage(img, ox + 1280, 0); } ctx.globalAlpha = 1;
    ctx.save(); ctx.translate(-Math.round(cam), 0);
    const c0 = Math.max(0, Math.floor(cam / T)), c1 = Math.min(LW - 1, Math.ceil((cam + W) / T));
    for (let r = 0; r < ROWS; r++) for (let c = c0; c <= c1; c++) {
      const t = grid[r][c]; if (t === '.') continue;
      const b = bumps.find(b => b.c === c && b.r === r), oy = b ? -Math.sin(b.t / .18 * Math.PI) * 8 : 0, x = c * T, y = r * T + oy;
      if (t === '#') ctx.drawImage(r > 0 && grid[r - 1][c] === '#' ? tiles.fill : tiles.top, x, y);
      else if (t === '?' || t === 'M') { ctx.save(); ctx.shadowColor = th.acc; ctx.shadowBlur = 8 + Math.sin(tNow * 4) * 4; ctx.drawImage(tiles.Q, x, y); ctx.restore(); }
      else if (t === 'o') { const s = Math.abs(Math.cos(tNow * 3 + c * .7)); ctx.save(); ctx.shadowColor = '#ffd36b'; ctx.shadowBlur = 8; ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.ellipse(x + 16, y + 16, 8 * s + 1, 10, 0, 0, 7); ctx.fill(); ctx.fillStyle = '#fff2b0'; ctx.fillRect(x + 16 - 2 * s, y + 10, 4 * s, 12); ctx.restore(); }
      else if (tiles[t]) ctx.drawImage(tiles[t], x, y);
    }
    // punkty kontrolne
    for (const c of cps) {
      ctx.fillStyle = '#9aa0ad'; ctx.fillRect(c.x, c.y - 34, 4, 66);
      ctx.save(); ctx.shadowColor = c.got ? th.acc : '#000'; ctx.shadowBlur = c.got ? 12 : 0; ctx.fillStyle = c.got ? th.acc : '#55555f';
      const wv = Math.sin(tNow * 6) * 3; ctx.beginPath(); ctx.moveTo(c.x + 4, c.y - 34); ctx.lineTo(c.x + 30, c.y - 26 + wv); ctx.lineTo(c.x + 4, c.y - 16); ctx.fill(); ctx.restore();
    }
    // portal
    if (finish) {
      const fx = finish.x + T / 2, fy = finish.y + T;
      ctx.save(); ctx.shadowColor = th.acc; ctx.shadowBlur = 20; ctx.strokeStyle = th.acc; ctx.lineWidth = 5; ctx.beginPath(); ctx.ellipse(fx, fy, 20, 30, 0, 0, 7); ctx.stroke();
      const q = ctx.createRadialGradient(fx, fy, 2, fx, fy, 28); q.addColorStop(0, '#fff'); q.addColorStop(.4, th.glow); q.addColorStop(1, th.acc + '00'); ctx.fillStyle = q; ctx.beginPath(); ctx.ellipse(fx, fy, 17, 27, 0, 0, 7); ctx.fill();
      ctx.lineWidth = 2; ctx.strokeStyle = '#fff'; ctx.beginPath(); ctx.ellipse(fx, fy, 10, 18, tNow * 2, 0, 4); ctx.stroke();
      const em = spr('emblem'); if (em) { const h = 22, w = h * em.width / em.height; ctx.drawImage(em, fx - w / 2, finish.y - 30, w, h); }
      ctx.restore();
    }
    items.forEach(drawItem);
    enemies.forEach(drawBot);
    if (state !== 'over') drawPlayer();
    for (const s of shots) { ctx.save(); ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 12; ctx.fillStyle = '#bfeaff'; ctx.beginPath(); ctx.arc(s.x + 6, s.y + 6, 6, 0, 7); ctx.fill(); ctx.restore(); }
    for (const p of parts) {
      if (p.coin) { ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.ellipse(p.x, p.y, 4 + 4 * Math.abs(Math.cos(p.t * 20)), 9, 0, 0, 7); ctx.fill(); continue; }
      ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; ctx.fillRect(p.x, p.y, p.s, p.s); ctx.globalAlpha = 1;
    }
    ctx.font = '700 14px ' + FONT; ctx.textAlign = 'center';
    for (const p of pops) { ctx.globalAlpha = 1 - p.t / .8; ctx.fillStyle = '#000a'; ctx.fillText(p.text, p.x + 1, p.y + 1); ctx.fillStyle = '#fff4e4'; ctx.fillText(p.text, p.x, p.y); } ctx.globalAlpha = 1;
    ctx.restore();
    // pasek u góry
    ctx.save(); ctx.fillStyle = '#0d0d10b0'; rr(ctx, 8, 8, 300, 30, 8); ctx.fill(); ctx.strokeStyle = th.acc + '88'; ctx.lineWidth = 1.5; ctx.stroke();
    ctx.font = '700 16px ' + FONT; ctx.textBaseline = 'middle'; ctx.textAlign = 'left';
    ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.ellipse(24, 23, 6, 8, 0, 0, 7); ctx.fill(); ctx.fillStyle = '#f2f2f4'; ctx.fillText('× ' + coins, 34, 24);
    drawBust(ctx, 88, 12, 24); ctx.fillText('× ' + lives, 117, 24);
    ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Poziom ', 'Level ') + (level + 1), 170, 24);
    ctx.textAlign = 'right'; ctx.fillStyle = '#0d0d10b0'; rr(ctx, W - 128, 8, 120, 30, 8); ctx.fill(); ctx.stroke(); ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(score).padStart(6, '0'), W - 18, 24);
    ctx.restore();
    if (state === 'ready') overlay(ctx, W, H, tr('Przygoda czarownicy', 'Witch Adventure') + ' · ' + tr('poziom ', 'level ') + (level + 1), TAP());
    if (state === 'win' && winT > .6) overlay(ctx, W, H, tr('Poziom ukończony!', 'Level cleared!'), tr('Dalej: ', 'Next: ') + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── klawiatura ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', ' ': 'jump', arrowup: 'jump', w: 'jump', z: 'jump', k: 'jump', x: 'run', shift: 'run', j: 'run' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase(); if (!(k in KEYS)) return false;
    if (state !== 'run') { if (state !== 'dying' && !(state === 'win' && winT < .6) && !e.repeat) go(); return; }
    if (!e.repeat) press(KEYS[k], true);
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) press(KEYS[k], false); };
  const blur = () => { for (const k in keys) keys[k] = 0; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = () => { if (state === 'ready' || state === 'over' || (state === 'win' && winT > .6)) go(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Przygoda czarownicy', 'Witch Adventure'),
    tr('Przeprowadź czarownicę Paker do świecącego portalu na końcu poziomu. Skacz na roboty, żeby je wyłączyć – ale kolczastych nie ruszaj. Uderz głową w bloki z „?”: wypadają monety, zębatka (robot rośnie i wytrzyma jedno trafienie) i bateria (strzelasz energią). Duży robot rozbija cegły. 100 monet = dodatkowe życie, flaga to punkt kontrolny. Sterowanie: ←→ lub A/D – ruch, spacja/↑/W – skok (dłużej trzymasz, wyżej skaczesz), X lub Shift – bieg i strzał. Na telefonie: ◀▶, ⇧ – skok, ✦ – bieg i strzał.',
      'Guide the Paker witch to the glowing portal at the end of each level. Jump on robots to switch them off – but not on the spiky ones. Hit “?” blocks from below for coins, a gear (grow and survive one hit) and a battery (shoot energy). Big robots break bricks. 100 coins = extra life, flags are checkpoints. Controls: ←→ or A/D move, space/↑/W jump (hold to jump higher), X or Shift run and shoot. On a phone: ◀▶, ⇧ jump, ✦ run and shoot.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
