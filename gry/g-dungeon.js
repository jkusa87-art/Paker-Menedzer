'use strict';
// ── Lochy ── przygoda z widokiem z góry: pokoje połączone drzwiami, miecz, klucze, skrzynie i boss na końcu poziomu
const DG_TPL = [
  ['..............', '..............', '..............', '..............', '..............', '..............', '..............', '..............', '..............'],
  ['..............', '..B........B..', '..............', '..............', '..............', '..............', '..............', '..B........B..', '..............'],
  ['..............', '..............', '..............', '.....BBBB.....', '.....BBBB.....', '.....BBBB.....', '..............', '..............', '..............'],
  ['..............', '..~~~~..~~~~..', '..~........~..', '..~........~..', '..............', '..~........~..', '..~........~..', '..~~~~..~~~~..', '..............'],
  ['..............', '.B....B.......', '..........B...', '...B..........', '..............', '.......B...B..', '..B...........', '.........B....', '..............'],
  ['..............', '..BBBB..BBBB..', '..............', '..............', '..............', '..............', '..............', '..BBBB..BBBB..', '..............'],
  ['..............', '..............', '....~~~~~~....', '....~~~~~~....', '..............', '....~~~~~~....', '....~~~~~~....', '..............', '..............']
];
function dungeon() {
  const T = 32, CW = 16, CH = 11, HUD = 32, W = CW * T, H = CH * T + HUD, GN = 5;
  const keys = { l: 0, r: 0, u: 0, d: 0 };
  const mk = (label, k) => {
    const b = el('button', 'btn pad', label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } keys[k] = 1; };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => keys[k] = 0;
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const act = (label, fn, cls) => { const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label); b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } fn(); }; b.oncontextmenu = e => e.preventDefault(); return b; };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'u'), mk('▼', 'd'), mk('▶', 'r'), act('⚔︎', () => attack(), 'primary'), act('»', () => dash())]);
  const ctx = cb.ctx;
  const DIRS = { n: [0, -1], s: [0, 1], w: [-1, 0], e: [1, 0] }, OPP = { n: 's', s: 'n', w: 'e', e: 'w' };
  let rooms, room, P, en, shots, parts, pops, level, score, state, trans, tNow = 0, msg, coins, hearts, maxH, keysN, winT = 0;

  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function genLevel() {
    const R = rng(Date.now() & 0xffffff);
    rooms = {}; const key = (x, y) => x + ',' + y;
    const mkRoom = (x, y) => ({ gx: x, gy: y, doors: {}, tiles: null, cleared: false, seen: false, tpl: 0, spec: [], chest: null });
    const start = mkRoom(2, GN - 1); rooms[key(2, GN - 1)] = start; start.cleared = true;
    const want = Math.min(16, 8 + level * 2), list = [start];
    for (let t = 0; t < 500 && list.length < want; t++) {
      const a = list[R() * list.length | 0], d = Object.keys(DIRS)[R() * 4 | 0], nx = a.gx + DIRS[d][0], ny = a.gy + DIRS[d][1];
      if (nx < 0 || ny < 0 || nx >= GN || ny >= GN) continue;
      let b = rooms[key(nx, ny)];
      if (!b) { b = mkRoom(nx, ny); rooms[key(nx, ny)] = b; list.push(b); }
      else if (R() > .25) continue;
      a.doors[d] = 1; b.doors[OPP[d]] = 1;
    }
    // najdalszy pokój = boss (zamknięte drzwi na klucz)
    const dist = new Map([[start, 0]]), q = [start];
    while (q.length) { const a = q.shift(); for (const d in a.doors) { const b = rooms[key(a.gx + DIRS[d][0], a.gy + DIRS[d][1])]; if (b && !dist.has(b)) { dist.set(b, dist.get(a) + 1); q.push(b); } } }
    let boss = start; for (const [r, d] of dist) if (d > dist.get(boss) || (d === dist.get(boss) && Object.keys(r.doors).length < Object.keys(boss.doors).length)) boss = r;
    boss.boss = true;
    // pokój bossa ma jedne drzwi – reszta połączeń zostaje odcięta
    for (const d of Object.keys(boss.doors)) { const b = rooms[key(boss.gx + DIRS[d][0], boss.gy + DIRS[d][1])]; if (dist.get(b) < dist.get(boss)) { boss.entry = d; break; } }
    for (const d of Object.keys(boss.doors)) if (d !== boss.entry) { delete boss.doors[d]; const b = rooms[key(boss.gx + DIRS[d][0], boss.gy + DIRS[d][1])]; delete b.doors[OPP[d]]; }
    // pokoje odcięte po zamknięciu bocznych drzwi bossa usuwamy
    const reach = new Set([start]), q2 = [start];
    while (q2.length) { const a = q2.shift(); for (const d in a.doors) { const b = rooms[key(a.gx + DIRS[d][0], a.gy + DIRS[d][1])]; if (b && !b.boss && !reach.has(b)) { reach.add(b); q2.push(b); } } }
    for (const k of Object.keys(rooms)) { const r = rooms[k]; if (!r.boss && !reach.has(r)) delete rooms[k]; }
    for (const k in rooms) { const r = rooms[k]; for (const d of Object.keys(r.doors)) if (!rooms[key(r.gx + DIRS[d][0], r.gy + DIRS[d][1])]) delete r.doors[d]; }
    for (let i = list.length - 1; i >= 0; i--) if (!rooms[key(list[i].gx, list[i].gy)]) list.splice(i, 1);
    const pre = rooms[key(boss.gx + DIRS[boss.entry][0], boss.gy + DIRS[boss.entry][1])];
    pre.doors[OPP[boss.entry]] = 2; boss.doors[boss.entry] = 2;
    const others = list.filter(r => r !== start && !r.boss);
    for (const r of list) {
      r.tpl = r === start || r.boss ? 0 : 1 + (R() * (DG_TPL.length - 1) | 0);
      if (r !== start && !r.boss) {
        const n = 2 + (R() * (2 + level) | 0), pool = level === 0 ? ['slime', 'slime', 'bat', 'knight'] : ['slime', 'bat', 'knight', 'archer', 'archer'];
        for (let i = 0; i < Math.min(7, n); i++) r.spec.push(pool[R() * pool.length | 0]);
      }
    }
    const shuffle = others.slice().sort(() => R() - .5);
    if (shuffle[0]) shuffle[0].chest = { t: 'key' }; else boss.doors[boss.entry] = 1;
    if (shuffle[1]) shuffle[1].chest = { t: 'heart' };
    if (shuffle[2]) shuffle[2].chest = { t: 'coins' };
    for (const r of list) buildTiles(r);
    return start;
  }
  function buildTiles(r) {
    const t = Array.from({ length: CH }, (_, y) => Array.from({ length: CW }, (_, x) => (x === 0 || y === 0 || x === CW - 1 || y === CH - 1) ? '#' : '.'));
    DG_TPL[r.tpl].forEach((row, y) => [...row].forEach((ch, x) => t[y + 1][x + 1] = ch));
    r.tiles = t;
  }
  // drzwi: n = kolumny 7–8 w górnym wierszu, s = w dolnym, w/e = wiersz 5
  const doorCells = d => d === 'n' ? [[7, 0], [8, 0]] : d === 's' ? [[7, CH - 1], [8, CH - 1]] : d === 'w' ? [[0, 5]] : [[CW - 1, 5]];
  function shut() { return en.some(e => !e.dead) && !room.cleared; }
  function tileAt(cx, cy) {
    if (cx < 0 || cy < 0 || cx >= CW || cy >= CH) return '.';
    for (const d in room.doors) for (const [x, y] of doorCells(d)) if (x === cx && y === cy) return room.doors[d] === 2 ? 'L' : shut() ? 'S' : '.';
    return room.tiles[cy][cx];
  }
  const blocks = (t, fly) => t === '#' || t === 'B' || t === 'L' || t === 'S' || (t === '~' && !fly);
  function free(x, y, w, h, fly) {
    const c0 = Math.floor(x / T), c1 = Math.floor((x + w - 1) / T), r0 = Math.floor(y / T), r1 = Math.floor((y + h - 1) / T);
    for (let r = r0; r <= r1; r++) for (let c = c0; c <= c1; c++) if (blocks(tileAt(c, r), fly)) return false;
    return true;
  }
  function move(o, dx, dy, fly) {
    let hit = false;
    if (dx) { if (free(o.x + dx, o.y, o.w, o.h, fly)) o.x += dx; else hit = true; }
    if (dy) { if (free(o.x, o.y + dy, o.w, o.h, fly)) o.y += dy; else hit = true; }
    return hit;
  }

  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('lochy', score); }
  function fresh() { level = 0; score = 0; coins = 0; maxH = 6; hearts = 6; startLevel(); }
  function startLevel() {
    room = genLevel(); keysN = 0; en = []; shots = []; parts = []; pops = []; trans = null; msg = null;
    P = { x: 7.5 * T + 2, y: 7 * T, w: 20, h: 20, face: 's', swing: 0, cd: 0, inv: 0, kb: [0, 0], dash: 0, dcd: 0, anim: 0 };
    enter(room); state = 'ready'; info();
  }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'win' && winT > .8) { level++; startLevel(); state = 'run'; }
    else if (state === 'over') { fresh(); state = 'run'; }
  }
  function say(t, d = 2.4) { msg = { t, d }; }
  function enter(r) {
    room = r; r.seen = true; en = []; shots = [];
    if (r.boss && !r.cleared) { en.push({ k: 'boss', x: 7 * T, y: 3 * T, w: 56, h: 56, hp: 24 + level * 10, max: 24 + level * 10, vx: 0, vy: 0, t: 0, cd: 2, inv: 0, fly: false }); say(tr('Strażnik lochów!', 'Dungeon guardian!')); }
    else if (!r.cleared) {
      const R = Math.random;
      for (const k of r.spec) {
        for (let t = 0; t < 30; t++) {
          const cx = 2 + (R() * (CW - 4) | 0), cy = 2 + (R() * (CH - 4) | 0);
          if (r.tiles[cy][cx] !== '.' || Math.hypot(cx * T - P.x, cy * T - P.y) < 110) continue;
          const sz = k === 'bat' ? 18 : k === 'knight' ? 24 : 22;
          en.push({ k, x: cx * T + (T - sz) / 2, y: cy * T + (T - sz) / 2, w: sz, h: sz, hp: { slime: 2, bat: 1, knight: 4, archer: 2 }[k] + (level >= 3 ? 1 : 0), vx: 0, vy: 0, t: R() * 2, cd: 1 + R() * 2, inv: 0, fly: k === 'bat' });
          break;
        }
      }
    }
  }
  function hurtP(n, sx, sy) {
    if (P.inv > 0 || P.dash > 0 || state !== 'run') return;
    hearts -= n; P.inv = 1; const dx = P.x + P.w / 2 - sx, dy = P.y + P.h / 2 - sy, l = Math.hypot(dx, dy) || 1; P.kb = [dx / l * 260, dy / l * 260];
    burst(P.x + 10, P.y + 10, '#e5484d', 8);
    if (hearts <= 0) { hearts = 0; state = 'over'; best('lochy', score); }
  }
  function burst(x, y, col, n = 10, sp = 140) { for (let i = 0; i < n; i++) { const a = Math.random() * 7, v = sp * (.3 + Math.random()); parts.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, t: 0, life: .3 + Math.random() * .4, col }); } }
  function attack() { if (state !== 'run' || P.cd > 0 || trans) return; P.swing = .2; P.cd = .32; P.hitSet = new Set(); }
  function dash() { if (state !== 'run' || P.dcd > 0 || trans) return; P.dash = .18; P.dcd = .7; }
  function swordBox() {
    const [dx, dy] = DIRS[P.face], cx = P.x + P.w / 2 + dx * 22, cy = P.y + P.h / 2 + dy * 22, w = dx ? 30 : 40, h = dx ? 40 : 30;
    return [cx - w / 2, cy - h / 2, w, h];
  }
  const ov = (a, b) => a.x < b.x + b.w && a.x + a.w > b.x && a.y < b.y + b.h && a.y + a.h > b.y;
  function killE(e) {
    e.dead = true; burst(e.x + e.w / 2, e.y + e.h / 2, e.k === 'boss' ? '#f08a24' : '#ffcf8a', e.k === 'boss' ? 40 : 14, e.k === 'boss' ? 240 : 150);
    score += { slime: 50, bat: 60, knight: 120, archer: 100, boss: 2000 }[e.k]; info();
    if (e.k !== 'boss' && Math.random() < .3) shots.push({ pick: Math.random() < .5 ? 'heart' : 'coin', x: e.x + e.w / 2 - 8, y: e.y + e.h / 2 - 8, w: 16, h: 16, t: 0 });
  }
  function roomCleared() {
    room.cleared = true;
    if (room.chest && !room.chest.open) { say(tr('Pojawiła się skrzynia!', 'A chest appeared!')); }
    if (room.boss) { room.stairs = true; say(tr('Strażnik pokonany! Zejdź schodami w dół', 'Guardian defeated! Take the stairs down'), 3); }
  }
  function update(dt) {
    tNow += dt;
    parts.forEach(p => { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= .92; p.vy *= .92; }); parts = parts.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 30 * dt; }); pops = pops.filter(p => p.t < .9);
    if (msg && (msg.d -= dt) <= 0) msg = null;
    if (state === 'win') { winT += dt; return; }
    if (state !== 'run') return;
    if (trans) { trans.t += dt / .4; if (trans.t >= 1) trans = null; return; }
    // gracz
    P.cd -= dt; P.dcd -= dt; P.swing = Math.max(0, P.swing - dt); P.inv = Math.max(0, P.inv - dt); P.dash = Math.max(0, P.dash - dt);
    let mx = keys.r - keys.l, my = keys.d - keys.u;
    if (mx || my) { if (P.swing <= 0) P.face = Math.abs(mx) >= Math.abs(my) && mx ? (mx > 0 ? 'e' : 'w') : (my > 0 ? 's' : 'n'); const l = Math.hypot(mx, my); mx /= l; my /= l; P.anim += dt * 10; }
    const sp = P.dash > 0 ? 420 : P.swing > 0 ? 70 : 150;
    if (P.dash > 0 && !mx && !my) [mx, my] = DIRS[P.face];
    const hitW = move(P, (mx * sp + P.kb[0]) * dt, (my * sp + P.kb[1]) * dt, false);
    // pomoc przy drzwiach: gdy idziesz w ścianę obok wejścia, robot sam wsuwa się w przejście
    if (hitW && (mx || my)) {
      const pcx = P.x + P.w / 2, pcy = P.y + P.h / 2;
      if (mx && !my && Math.abs(pcy - 5.5 * T) < 26) move(P, 0, Math.sign(5.5 * T - pcy) * Math.min(Math.abs(5.5 * T - pcy), 150 * dt), false);
      if (my && !mx && Math.abs(pcx - 8 * T) < 30) move(P, Math.sign(8 * T - pcx) * Math.min(Math.abs(8 * T - pcx), 150 * dt), 0, false);
    }
    P.kb = P.kb.map(v => v * Math.pow(.002, dt));
    // przejście do sąsiedniego pokoju
    const cx = P.x + P.w / 2, cy = P.y + P.h / 2;
    const out = cx < 2 ? 'w' : cx > W - 2 ? 'e' : cy < 2 ? 'n' : cy > CH * T - 2 ? 's' : null;
    if (out && room.doors[out] === 1) {
      const nr = rooms[(room.gx + DIRS[out][0]) + ',' + (room.gy + DIRS[out][1])];
      trans = { from: room, dir: out, t: 0 };
      if (out === 'w') P.x = W - T - P.w - 6; if (out === 'e') P.x = T + 6; if (out === 'n') P.y = CH * T - T - P.h - 6; if (out === 's') P.y = T + 6;
      enter(nr); return;
    }
    // otwieranie drzwi na klucz
    for (const d in room.doors) if (room.doors[d] === 2) {
      const [[x, y]] = doorCells(d), near = Math.abs(cx - (x + (d === 'n' || d === 's' ? 1 : .5)) * T) < 40 && Math.abs(cy - (y + .5) * T) < 40;
      if (near) {
        if (keysN > 0) { keysN--; room.doors[d] = 1; const o = rooms[(room.gx + DIRS[d][0]) + ',' + (room.gy + DIRS[d][1])]; o.doors[OPP[d]] = 1; burst((x + 1) * T, (y + .5) * T, '#f08a24', 16); say(tr('Drzwi otwarte', 'Door unlocked'), 1.4); }
        else if (!msg) say(tr('Zamknięte – potrzebny klucz', 'Locked – you need a key'), 1.6);
      }
    }
    // miecz
    if (P.swing > 0) {
      const [sx, sy, sw, sh] = swordBox(), box = { x: sx, y: sy, w: sw, h: sh };
      for (const e of en) if (!e.dead && e.inv <= 0 && !P.hitSet.has(e) && ov(box, e)) {
        P.hitSet.add(e); e.hp--; e.inv = .3; const [dx, dy] = DIRS[P.face];
        if (e.k !== 'boss') { e.kx = dx * 300; e.ky = dy * 300; }
        burst(e.x + e.w / 2, e.y + e.h / 2, '#fff', 6);
        if (e.hp <= 0) killE(e);
      }
      for (const s of shots) if (s.arrow && ov(box, s)) { s.dead = true; burst(s.x, s.y, '#ffd2a3', 4); }
    }
    // przeciwnicy
    for (const e of en) {
      if (e.dead) continue;
      e.inv = Math.max(0, e.inv - dt); e.t -= dt; e.cd -= dt;
      const ex = e.x + e.w / 2, ey = e.y + e.h / 2, dxp = cx - ex, dyp = cy - ey, dp = Math.hypot(dxp, dyp) || 1;
      if (e.kx || e.ky) { move(e, e.kx * dt, e.ky * dt, e.fly); e.kx *= Math.pow(.003, dt); e.ky *= Math.pow(.003, dt); if (Math.abs(e.kx) + Math.abs(e.ky) < 10) e.kx = e.ky = 0; }
      if (e.k === 'slime') {
        if (e.t <= 0) { const a = Math.random() < .4 ? Math.atan2(dyp, dxp) : Math.random() * 7; e.vx = Math.cos(a) * 45; e.vy = Math.sin(a) * 45; e.t = .8 + Math.random() * 1.2; }
        if (move(e, e.vx * dt, e.vy * dt)) e.t = 0;
      } else if (e.k === 'bat') {
        if (e.t <= 0) { const a = Math.atan2(dyp, dxp) + (Math.random() - .5) * 2.2, s = Math.random() < .25 ? 0 : 120; e.vx = Math.cos(a) * s; e.vy = Math.sin(a) * s; e.t = .4 + Math.random() * .6; }
        if (move(e, e.vx * dt, e.vy * dt, true)) e.t = 0;
      } else if (e.k === 'knight') {
        const s = 60 + level * 5; if (move(e, dxp / dp * s * dt, dyp / dp * s * dt)) { move(e, (Math.random() - .5) * 80 * dt, (Math.random() - .5) * 80 * dt); }
      } else if (e.k === 'archer') {
        if (e.t <= 0) { const a = dp < 120 ? Math.atan2(-dyp, -dxp) : Math.random() * 7; e.vx = Math.cos(a) * 60; e.vy = Math.sin(a) * 60; e.t = .7 + Math.random(); }
        if (move(e, e.vx * dt, e.vy * dt)) e.t = 0;
        if (e.cd <= 0 && (Math.abs(dxp) < 14 || Math.abs(dyp) < 14)) { const hx = Math.abs(dxp) > Math.abs(dyp); shots.push({ arrow: true, x: ex - 4, y: ey - 4, w: 8, h: 8, vx: hx ? Math.sign(dxp) * 230 : 0, vy: hx ? 0 : Math.sign(dyp) * 230, dmg: 1 }); e.cd = 1.6 + Math.random(); }
      } else if (e.k === 'boss') {
        const s = 55 + level * 8;
        if (e.t <= 0) { e.mode = Math.random() < .35 ? 'charge' : 'walk'; e.t = e.mode === 'charge' ? .9 : 1.8; const a = Math.atan2(dyp, dxp); e.vx = Math.cos(a) * (e.mode === 'charge' ? 260 : s); e.vy = Math.sin(a) * (e.mode === 'charge' ? 260 : s); }
        if (move(e, e.vx * dt, e.vy * dt)) { e.vx = -e.vx; e.vy = -e.vy; }
        if (e.cd <= 0) { const n = 8 + (level >= 2 ? 4 : 0), o = Math.random(); for (let i = 0; i < n; i++) { const a = o + i * Math.PI * 2 / n; shots.push({ orb: true, x: ex - 5, y: ey - 5, w: 10, h: 10, vx: Math.cos(a) * 150, vy: Math.sin(a) * 150, dmg: 1 }); } e.cd = Math.max(1.4, 3 - level * .2); }
      }
      if (ov(P, e)) hurtP(e.k === 'knight' || e.k === 'boss' ? 2 : 1, ex, ey);
    }
    if (!room.cleared && en.length && en.every(e => e.dead)) roomCleared();
    // pociski i znajdźki
    for (const s of shots) {
      if (s.pick) { s.t += dt; if (s.t > 8) s.dead = true; if (ov(P, s)) { s.dead = true; if (s.pick === 'heart') hearts = Math.min(maxH, hearts + 2); else { coins++; score += 10; info(); } burst(s.x + 8, s.y + 8, s.pick === 'heart' ? '#e5484d' : '#ffd36b', 6, 80); } continue; }
      s.x += s.vx * dt; s.y += s.vy * dt;
      if (!free(s.x, s.y, s.w, s.h, true) || s.x < 0 || s.y < 0 || s.x > W || s.y > CH * T) s.dead = true;
      else if (ov(P, s)) { s.dead = true; hurtP(s.dmg, s.x, s.y); }
    }
    shots = shots.filter(s => !s.dead);
    // skrzynia i schody
    if (room.cleared && room.chest && !room.chest.open) {
      const ch = { x: 7.5 * T - 12, y: 5 * T - 4, w: 28, h: 24 };
      if (ov(P, ch)) {
        room.chest.open = true; const t = room.chest.t;
        if (t === 'key') { keysN++; say(tr('Klucz! Otwiera drzwi do strażnika', 'A key! It opens the guardian’s door')); }
        else if (t === 'heart') { maxH = Math.min(16, maxH + 2); hearts = maxH; say(tr('Nowe serce!', 'Heart container!')); }
        else { coins += 10; score += 200; info(); say(tr('Skarb: +10 monet', 'Treasure: +10 coins')); }
        burst(ch.x + 14, ch.y + 10, '#ffd36b', 18);
      }
    }
    if (room.stairs && Math.abs(cx - 8 * T) < 18 && Math.abs(cy - 5.5 * T) < 18) { state = 'win'; winT = 0; score += 1000; best('lochy', score); info(); }
  }

  // ── rysowanie ──
  function drawRoom(r, ox, oy) {
    const save = room; room = r;
    for (let y = 0; y < CH; y++) for (let x = 0; x < CW; x++) {
      const t = r === save ? tileAt(x, y) : (() => { for (const d in r.doors) for (const [a, b] of doorCells(d)) if (a === x && b === y) return r.doors[d] === 2 ? 'L' : '.'; return r.tiles[y][x]; })();
      const px = ox + x * T, py = oy + y * T;
      if (t === '#') {
        const g = ctx.createLinearGradient(px, py, px, py + T); g.addColorStop(0, '#3a3a44'); g.addColorStop(1, '#24242b'); ctx.fillStyle = g; ctx.fillRect(px, py, T, T);
        ctx.fillStyle = '#ffffff10'; ctx.fillRect(px + 2, py + 2, T - 4, 3); ctx.fillStyle = '#16161a'; ctx.fillRect(px, py + T - 2, T, 2);
        if (y === CH - 1 || y === 0 || x === 0 || x === CW - 1) { ctx.fillStyle = '#f08a2455'; if (y === 0) ctx.fillRect(px, py + T - 3, T, 2); if (y === CH - 1) ctx.fillRect(px, py + 1, T, 2); if (x === 0) ctx.fillRect(px + T - 3, py, 2, T); if (x === CW - 1) ctx.fillRect(px + 1, py, 2, T); }
        continue;
      }
      ctx.fillStyle = (x + y) % 2 ? '#1e1e24' : '#202027'; ctx.fillRect(px, py, T, T); ctx.fillStyle = '#ffffff06'; ctx.fillRect(px + 1, py + 1, T - 2, 1);
      if (t === 'B') { const g = ctx.createLinearGradient(px, py, px + T, py + T); g.addColorStop(0, '#5a5e6b'); g.addColorStop(1, '#2a2b33'); ctx.fillStyle = g; rr(ctx, px + 2, py + 2, T - 4, T - 4, 5); ctx.fill(); ctx.strokeStyle = '#f08a2466'; ctx.lineWidth = 1.5; ctx.stroke(); ctx.fillStyle = '#ffffff20'; ctx.fillRect(px + 6, py + 5, T - 12, 3); }
      else if (t === '~') { ctx.fillStyle = '#0d2a3a'; ctx.fillRect(px, py, T, T); ctx.strokeStyle = '#3ec3f2aa'; ctx.lineWidth = 1.5; ctx.beginPath(); const o = Math.sin(tNow * 2 + x + y) * 3; ctx.moveTo(px + 4, py + 12 + o); ctx.quadraticCurveTo(px + 16, py + 6 + o, px + 28, py + 12 + o); ctx.moveTo(px + 4, py + 24 - o); ctx.quadraticCurveTo(px + 16, py + 18 - o, px + 28, py + 24 - o); ctx.stroke(); }
      else if (t === 'S') { ctx.fillStyle = '#2a2a31'; ctx.fillRect(px, py, T, T); ctx.fillStyle = '#e5484d'; for (let i = 4; i < T; i += 8) (y === 0 || y === CH - 1) ? ctx.fillRect(px + i, py + 2, 3, T - 4) : ctx.fillRect(px + 2, py + i, T - 4, 3); }
      else if (t === 'L') { ctx.fillStyle = '#3a2a1a'; ctx.fillRect(px, py, T, T); ctx.fillStyle = '#f08a24'; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 8; rr(ctx, px + 9, py + 13, 14, 12, 3); ctx.fill(); ctx.shadowBlur = 0; ctx.strokeStyle = '#f08a24'; ctx.lineWidth = 2.5; ctx.beginPath(); ctx.arc(px + 16, py + 13, 5, Math.PI, 0); ctx.stroke(); }
    }
    if (r.cleared && r.chest) {
      const x = ox + 7.5 * T - 12, y = oy + 5 * T - 4;
      ctx.save(); ctx.shadowColor = '#ffd36b'; ctx.shadowBlur = r.chest.open ? 0 : 12 + Math.sin(tNow * 4) * 4;
      ctx.fillStyle = r.chest.open ? '#5a3a1a' : '#a8641e'; rr(ctx, x, y + 6, 28, 18, 3); ctx.fill(); ctx.fillStyle = r.chest.open ? '#3a2410' : '#c8823c'; rr(ctx, x, y + (r.chest.open ? -2 : 0), 28, 9, 3); ctx.fill();
      ctx.fillStyle = '#ffd36b'; ctx.fillRect(x + 12, y + 6, 4, 6); ctx.restore();
    }
    if (r.stairs) { const x = ox + 7.5 * T, y = oy + 5 * T; ctx.fillStyle = '#0d0d10'; ctx.fillRect(x, y, T, T); for (let i = 0; i < 4; i++) { ctx.fillStyle = `rgba(240,138,36,${.25 + i * .15})`; ctx.fillRect(x + 2, y + 4 + i * 7, T - 4, 3); } }
    room = save;
  }
  function drawEnemy(e) {
    if (e.dead || (e.inv > 0 && Math.floor(tNow * 20) % 2)) return;
    const x = e.x, y = e.y, cx = x + e.w / 2, cy = y + e.h / 2, A = '#ff4a5a';
    ctx.save();
    ctx.fillStyle = '#00000055'; ctx.beginPath(); ctx.ellipse(cx, y + e.h + (e.fly ? 8 : 1), e.w / 2, 4, 0, 0, 7); ctx.fill();
    if (e.k === 'slime') {
      const sq = 1 + Math.sin(tNow * 8 + x) * .1; ctx.translate(cx, y + e.h); ctx.scale(1 / sq, sq);
      const g = ctx.createRadialGradient(-4, -e.h * .7, 2, 0, -e.h / 2, e.w * .7); g.addColorStop(0, '#9af0b0'); g.addColorStop(1, '#2a9a52'); ctx.fillStyle = g;
      ctx.beginPath(); ctx.ellipse(0, -e.h / 2, e.w / 2 + 2, e.h / 2, 0, 0, 7); ctx.fill(); ctx.fillStyle = '#0d2a1a'; ctx.fillRect(-5, -e.h * .6, 3, 4); ctx.fillRect(3, -e.h * .6, 3, 4);
    } else if (e.k === 'bat') {
      const f = Math.sin(tNow * 25) * 8; ctx.fillStyle = '#3a2a4a'; ctx.beginPath(); ctx.moveTo(cx, cy); ctx.lineTo(cx - 14, cy - 4 + f); ctx.lineTo(cx - 6, cy + 4); ctx.moveTo(cx, cy); ctx.lineTo(cx + 14, cy - 4 + f); ctx.lineTo(cx + 6, cy + 4); ctx.fill();
      ctx.fillStyle = '#5a4a6a'; ctx.beginPath(); ctx.arc(cx, cy, 6, 0, 7); ctx.fill(); ctx.fillStyle = A; ctx.fillRect(cx - 3, cy - 2, 2, 2); ctx.fillRect(cx + 1, cy - 2, 2, 2);
    } else if (e.k === 'knight' || e.k === 'archer') {
      const col = e.k === 'knight' ? '#6b6f7c' : '#5a6a50', step = Math.sin(tNow * 10 + x) * 2;
      ctx.fillStyle = '#22232a'; ctx.fillRect(cx - 7, y + e.h - 6 + step, 5, 6); ctx.fillRect(cx + 2, y + e.h - 6 - step, 5, 6);
      const g = ctx.createLinearGradient(0, y, 0, y + e.h); g.addColorStop(0, col); g.addColorStop(1, '#2a2b33'); ctx.fillStyle = g; rr(ctx, x, y + 2, e.w, e.h - 6, 5); ctx.fill(); ctx.strokeStyle = A + 'aa'; ctx.lineWidth = 1; ctx.stroke();
      ctx.shadowColor = A; ctx.shadowBlur = 6; ctx.fillStyle = A; ctx.fillRect(cx - 6, y + 7, 12, 3); ctx.shadowBlur = 0;
      if (e.k === 'knight') { ctx.fillStyle = '#c8ccd6'; ctx.fillRect(x + e.w - 2, y + 4, 3, 16); } else { ctx.strokeStyle = '#a8641e'; ctx.lineWidth = 2; ctx.beginPath(); ctx.arc(x + e.w, cy, 9, -1.2, 1.2); ctx.stroke(); }
    } else {
      const g = ctx.createLinearGradient(0, y, 0, y + e.h); g.addColorStop(0, '#6b5050'); g.addColorStop(1, '#2a2228'); ctx.fillStyle = g; rr(ctx, x, y + 4, e.w, e.h - 4, 10); ctx.fill(); ctx.strokeStyle = A; ctx.lineWidth = 2; ctx.stroke();
      ctx.fillStyle = '#2a2b33'; ctx.fillRect(x - 8, y + 18, 10, 24); ctx.fillRect(x + e.w - 2, y + 18, 10, 24);
      ctx.shadowColor = A; ctx.shadowBlur = 12; ctx.fillStyle = e.mode === 'charge' ? '#fff' : A; ctx.fillRect(x + 10, y + 16, e.w - 20, 6); ctx.shadowBlur = 0;
      ctx.save(); ctx.beginPath(); ctx.rect(x + 4, y + e.h - 14, e.w - 8, 8); ctx.clip(); ctx.fillStyle = '#16161a'; ctx.fillRect(x, y + e.h - 14, e.w, 8); ctx.fillStyle = '#f0a024'; for (let i = x - 8; i < x + e.w; i += 10) { ctx.beginPath(); ctx.moveTo(i, y + e.h - 6); ctx.lineTo(i + 5, y + e.h - 6); ctx.lineTo(i + 13, y + e.h - 14); ctx.lineTo(i + 8, y + e.h - 14); ctx.fill(); } ctx.restore();
    }
    ctx.restore();
  }
  function drawPlayer() {
    if (P.inv > 0 && Math.floor(tNow * 16) % 2) return;
    const im = spr('sp-robot'), cx = P.x + P.w / 2, by = P.y + P.h, bob = (keys.l || keys.r || keys.u || keys.d) ? Math.abs(Math.sin(P.anim)) * 2 : 0;
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(cx, by, 12, 4, 0, 0, 7); ctx.fill();
    if (P.dash > 0) { ctx.globalAlpha = .35; drawWitch(ctx, cx - DIRS[P.face][0] * 14, by - DIRS[P.face][1] * 14, 40, false); ctx.globalAlpha = 1; }
    const drawSword = () => {
      if (P.swing <= 0) return;
      const base = { e: 0, s: Math.PI / 2, w: Math.PI, n: -Math.PI / 2 }[P.face], k = 1 - P.swing / .2, a = base - 1.1 + k * 2.2;
      ctx.save(); ctx.translate(cx, by - 12); ctx.rotate(a); ctx.shadowColor = '#ffb25f'; ctx.shadowBlur = 12; ctx.fillStyle = '#a8641e'; ctx.fillRect(4, -2, 26, 4); ctx.fillStyle = '#e0b050'; ctx.beginPath(); ctx.moveTo(28, -2); ctx.lineTo(46, -10); ctx.lineTo(46, 10); ctx.lineTo(28, 2); ctx.closePath(); ctx.fill(); ctx.fillStyle = '#7a4a14'; ctx.fillRect(28, -3, 3, 6); ctx.restore();
      ctx.save(); ctx.strokeStyle = '#ffd9a066'; ctx.lineWidth = 8; ctx.beginPath(); ctx.arc(cx, by - 12, 30, base - 1.1, a); ctx.stroke(); ctx.restore();
    };
    if (P.face === 'n') drawSword();
    if (!drawWitch(ctx, cx, by - bob, 40, P.face === 'w', bob ? 'run' : 'idle')) { ctx.fillStyle = '#f08a24'; ctx.fillRect(cx - 10, by - bob - 24, 20, 24); }
    if (P.face !== 'n') drawSword();
  }
  function hud() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, HUD); ctx.fillStyle = '#f08a2455'; ctx.fillRect(0, HUD - 2, W, 2);
    for (let i = 0; i < maxH / 2; i++) {
      const x = 12 + i * 20, y = 9, v = Math.max(0, Math.min(2, hearts - i * 2));
      ctx.fillStyle = '#3a2a2e'; heart(x, y); if (v) { ctx.save(); ctx.beginPath(); ctx.rect(x - 1, y - 1, v === 2 ? 20 : 9, 20); ctx.clip(); ctx.fillStyle = '#e5484d'; heart(x, y); ctx.restore(); }
    }
    ctx.textBaseline = 'middle'; ctx.font = '700 14px ' + FONT; ctx.textAlign = 'left';
    const kx = 20 + maxH / 2 * 20; ctx.fillStyle = '#f08a24'; ctx.beginPath(); ctx.arc(kx, 16, 5, 0, 7); ctx.fill(); ctx.fillRect(kx + 4, 14, 10, 3); ctx.fillStyle = '#f2f2f4'; ctx.fillText('× ' + keysN, kx + 18, 17);
    ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.arc(kx + 64, 16, 6, 0, 7); ctx.fill(); ctx.fillStyle = '#f2f2f4'; ctx.fillText('× ' + coins, kx + 74, 17);
    ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Poziom ', 'Level ') + (level + 1), kx + 124, 17);
    // mapa
    const s = 7, mx = W - GN * (s + 2) - 8;
    for (const k in rooms) { const r = rooms[k]; if (!r.seen && !(r.boss && keysN)) continue; ctx.fillStyle = r === room ? '#f08a24' : r.boss ? '#e5484d' : r.cleared ? '#5a5a66' : '#3a3a44'; ctx.fillRect(mx + r.gx * (s + 2), 3 + r.gy * (s - 1 + 0), s, s - 2); }
  }
  function heart(x, y) { ctx.beginPath(); ctx.moveTo(x + 9, y + 16); ctx.bezierCurveTo(x - 4, y + 7, x + 1, y - 2, x + 9, y + 4); ctx.bezierCurveTo(x + 17, y - 2, x + 22, y + 7, x + 9, y + 16); ctx.fill(); }
  function draw() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, H);
    ctx.save(); ctx.translate(0, HUD); ctx.beginPath(); ctx.rect(0, 0, W, CH * T); ctx.clip();
    if (trans) {
      const [dx, dy] = DIRS[trans.dir], k = 1 - Math.pow(1 - trans.t, 2), ox = -dx * W * k, oy = -dy * CH * T * k;
      drawRoom(trans.from, ox, oy); drawRoom(room, ox + dx * W, oy + dy * CH * T);
      ctx.save(); ctx.translate(ox + dx * W, oy + dy * CH * T); drawPlayer(); ctx.restore();
    } else {
      drawRoom(room, 0, 0);
      for (const s of shots) {
        if (s.pick === 'heart') { ctx.fillStyle = '#e5484d'; ctx.save(); ctx.translate(s.x - 1, s.y - 1 + Math.sin(tNow * 5) * 2); ctx.scale(.9, .9); heart(0, 0); ctx.restore(); }
        else if (s.pick === 'coin') { ctx.fillStyle = '#ffcf4a'; ctx.beginPath(); ctx.ellipse(s.x + 8, s.y + 8, 6 * Math.abs(Math.cos(tNow * 4)) + 1, 7, 0, 0, 7); ctx.fill(); }
        else if (s.arrow) { ctx.save(); ctx.translate(s.x + 4, s.y + 4); ctx.rotate(Math.atan2(s.vy, s.vx)); ctx.fillStyle = '#d8c8a8'; ctx.fillRect(-9, -1, 16, 2); ctx.fillStyle = '#c8ccd6'; ctx.beginPath(); ctx.moveTo(10, 0); ctx.lineTo(5, -4); ctx.lineTo(5, 4); ctx.fill(); ctx.restore(); }
        else { ctx.save(); ctx.shadowColor = '#ff4a5a'; ctx.shadowBlur = 10; ctx.fillStyle = '#ffb0b8'; ctx.beginPath(); ctx.arc(s.x + 5, s.y + 5, 5, 0, 7); ctx.fill(); ctx.restore(); }
      }
      const all = en.filter(e => !e.dead).map(e => [e.y + e.h, () => drawEnemy(e)]); all.push([P.y + P.h, drawPlayer]); all.sort((a, b) => a[0] - b[0]).forEach(a => a[1]());
      for (const p of parts) { ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; ctx.fillRect(p.x, p.y, 3, 3); } ctx.globalAlpha = 1;
      const b = en.find(e => e.k === 'boss' && !e.dead);
      if (b) { ctx.fillStyle = '#0d0d10cc'; ctx.fillRect(W / 2 - 100, 8, 200, 8); ctx.fillStyle = '#e5484d'; ctx.fillRect(W / 2 - 100, 8, 200 * b.hp / b.max, 8); }
      if (msg && state === 'run') { ctx.font = '600 16px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; const w = ctx.measureText(msg.t).width + 28; ctx.globalAlpha = Math.min(1, msg.d * 2); ctx.fillStyle = '#0d0d10dd'; rr(ctx, W / 2 - w / 2, CH * T - 48, w, 30, 8); ctx.fill(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(msg.t, W / 2, CH * T - 33); ctx.globalAlpha = 1; }
    }
    ctx.restore();
    hud();
    if (state === 'ready') overlay(ctx, W, H, tr('Lochy', 'Dungeon') + ' · ' + tr('poziom ', 'level ') + (level + 1), TAP());
    if (state === 'win' && winT > .8) overlay(ctx, W, H, tr('Poziom ukończony!', 'Level cleared!'), tr('Głębiej: ', 'Deeper: ') + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── klawiatura ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', arrowup: 'u', w: 'u', arrowdown: 'd', s: 'd' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase();
    if (!(k in KEYS) && ![' ', 'x', 'j', 'z', 'k', 'shift', 'c', 'l'].includes(k)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    if (k in KEYS) keys[KEYS[k]] = 1;
    else if (k === ' ' || k === 'x' || k === 'j') { if (!e.repeat) attack(); }
    else if (!e.repeat) dash();
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) keys[KEYS[k]] = 0; };
  const blur = () => { for (const k in keys) keys[k] = 0; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = () => { if (state !== 'run') go(); else attack(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Lochy', 'Dungeon'),
    tr('Czarownica Paker schodzi do lochów. Gdy wejdziesz do pokoju z potworami, drzwi się zamykają – pokonaj wszystkich, by je otworzyć. W oczyszczonych pokojach pojawiają się skrzynie: klucz otwiera drzwi do strażnika (czerwony pokój na mapie), serce dodaje życie, skarb daje monety. Po pokonaniu strażnika zejdź schodami na kolejny poziom. Sterowanie: strzałki/WASD – ruch, spacja lub X – machnięcie miotłą, Shift lub C – zryw (chwilowo omija ciosy). Na telefonie: krzyżak, ⚔ – miotła, » – zryw.',
      'The Paker witch descends into the dungeon. Enter a room with monsters and the doors lock – defeat them all to open them. Cleared rooms reveal chests: the key opens the guardian’s door (red room on the map), the heart adds health, treasure gives coins. Beat the guardian and take the stairs down. Controls: arrows/WASD move, space or X swings the broom, Shift or C dashes (briefly dodges hits). On a phone: d-pad, ⚔ broom, » dash.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
