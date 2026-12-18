'use strict';
// ── Komando ── strzelanka w biegu (run-and-gun): ognia w 8 kierunkach, bronie z kapsuł, boss na końcu poziomu.
// Fragmenty 11×16: # ziemia, H stal, = kładka (można zeskoczyć: ↓ + skok), g strzelec, t działko, c kapsuła, X boss
const CM_CHUNKS = [
  ['................', '................', '................', '................', '................', '................', '................', '................', '................', '################', '################'],
  ['................', '................', '................', '................', '.........g......', '......======....', '................', '................', '................', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '.....===...===..', '................', '................', '####........####', '####........####'],
  ['................', '................', '................', '................', '................', '................', '...........t....', '..........HHH...', '..........HHH...', '################', '################'],
  ['................', '................', '................', '...g.......g....', '..=====...====..', '................', '......====......', '................', '................', '################', '################'],
  ['................', '................', '.......c........', '................', '................', '................', '................', '................', '................', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '................', '.....========...', '................', '###..........###', '###..........###'],
  ['................', '................', '................', '................', '........t.......', '.......HHH......', '.......HHH...g..', '.......HHH......', '................', '################', '################'],
  ['................', '................', '................', '................', '................', '................', '..t.........t...', '.HHH.......HHH..', '.HHH...g...HHH..', '################', '################'],
  ['................', '................', '................', '................', '................', '..====....c.....', '................', '.......====..g..', '................', '#####...########', '#####...########'],
  ['................', '................', '................', '................', '................', '................', '................', '................', '..........X.....', '################', '################']
];
function commando() {
  const T = 32, W = 640, H = 352, ROWS = 11;
  const keys = { l: 0, r: 0, u: 0, d: 0, jump: 0, fire: 0 };
  let jumpPress = false;
  const press = (k, on) => { if (k === 'jump' && on && !keys.jump) jumpPress = true; keys[k] = on ? 1 : 0; };
  const mk = (label, k, cls) => {
    const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run' && state !== 'dead') { go(); return; } press(k, true); };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => press(k, false);
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'u'), mk('▼', 'd'), mk('▶', 'r'), mk('⇧', 'jump', 'primary'), mk('✦', 'fire')]);
  const ctx = cb.ctx;
  const SOLID = new Set(['#', 'H']);
  const THEMES = [
    { sky: ['#10201a', '#2a3a24'], far: '#18281e', near: '#122016', acc: '#f08a24', ground: ['#3a3226', '#221d16'], leaf: '#1f4a28' },
    { sky: ['#0a0f1c', '#1c2236'], far: '#141c30', near: '#0f1524', acc: '#5fd7ff', ground: ['#2a303c', '#161a22'], leaf: '#1a2a40' },
    { sky: ['#1c0c0c', '#3a1a12'], far: '#2a1614', near: '#1e100e', acc: '#ff6a3c', ground: ['#3a2a22', '#201410'], leaf: '#3a1a14' }
  ];
  const WEAP = {
    N: { rate: .2, max: 4, name: '' },
    M: { rate: .085, max: 12, name: 'M' },
    S: { rate: .32, max: 15, name: 'S' },
    L: { rate: .38, max: 3, name: 'L' }
  };
  let grid, LW, enemies, pb, eb, parts, pops, caps, drops, P, cam, level, score, lives, state, theme, art, boss, spawnT, deadT, tNow = 0, winT = 0;
  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function off(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d')); return c; }
  function makeArt() {
    const th = theme, A = th.acc, R = rng(91 + level);
    const lg = (g, a, b, y0, y1) => { const q = g.createLinearGradient(0, y0, 0, y1); q.addColorStop(0, a); q.addColorStop(1, b); return q; };
    art = {
      top: off(T, T, g => { g.fillStyle = lg(g, th.ground[0], th.ground[1], 0, T); g.fillRect(0, 0, T, T); g.fillStyle = th.leaf; g.fillRect(0, 0, T, 6); for (let x = 0; x < T; x += 4) g.fillRect(x, 4, 3, 3 + (x * 7 % 5)); g.fillStyle = A + 'aa'; g.fillRect(0, 0, T, 2); }),
      fill: off(T, T, g => { g.fillStyle = th.ground[1]; g.fillRect(0, 0, T, T); g.fillStyle = '#ffffff0c'; g.fillRect(5, 8, 7, 3); g.fillRect(20, 20, 6, 3); }),
      H: off(T, T, g => { g.fillStyle = lg(g, '#5a6070', '#2a2e38', 0, T); g.fillRect(0, 0, T, T); g.strokeStyle = '#14161c'; g.lineWidth = 2; g.strokeRect(1, 1, T - 2, T - 2); g.fillStyle = '#ffffff26'; g.fillRect(3, 3, T - 6, 2); g.fillStyle = '#8a92a2'; for (const [x, y] of [[6, 6], [26, 6], [6, 26], [26, 26]]) g.fillRect(x - 1, y - 1, 3, 3); }),
      '=': off(T, 14, g => { g.fillStyle = '#4a4a55'; g.fillRect(0, 0, T, 6); g.fillStyle = A; g.fillRect(0, 0, T, 2); g.fillStyle = '#2a2a31'; g.fillRect(4, 6, 3, 8); g.fillRect(25, 6, 3, 8); g.fillRect(0, 10, T, 2); })
    };
    art.far = off(1280, H, g => { g.fillStyle = th.far; for (let x = 0; x < 1280; x += 30 + R() * 40) { const h = 80 + R() * 140; g.beginPath(); g.moveTo(x - 30, H); g.lineTo(x + 20, H - 64 - h); g.lineTo(x + 70, H); g.fill(); } });
    art.near = off(1280, H, g => { g.fillStyle = th.near; for (let x = 0; x < 1280; x += 60 + R() * 80) { const h = 60 + R() * 90; g.fillRect(x + 18, H - 64 - h, 6, h + 64); g.beginPath(); g.arc(x + 21, H - 64 - h, 26 + R() * 14, 0, 7); g.fill(); g.beginPath(); g.arc(x + 4, H - 54 - h, 18, 0, 7); g.arc(x + 40, H - 50 - h, 20, 0, 7); g.fill(); } });
  }
  function build() {
    const R = rng(level * 613 + 7);
    theme = THEMES[level % THEMES.length];
    const pool = [1, 2, 3, 4, 6, 7, 8, 9], n = Math.min(16, 8 + level * 2), seq = [0, 0];
    for (let i = 0; i < n; i++) seq.push(i === 1 || i === (n >> 1) + 1 ? 5 : pool[R() * pool.length | 0]);
    seq.push(0, 10);
    grid = Array.from({ length: ROWS }, () => []);
    for (const k of seq) CM_CHUNKS[k].forEach((row, r) => grid[r].push(...row));
    LW = grid[0].length; enemies = []; caps = []; boss = null;
    for (let r = 0; r < ROWS; r++) for (let c = 0; c < LW; c++) {
      const ch = grid[r][c], bx = c * T, by = (r + 1) * T;
      if (ch === 'g') enemies.push({ type: 'gun', x: bx + 6, y: by - 38, w: 20, h: 38, vx: 0, vy: 0, hp: 1 + (level >= 2 ? 1 : 0), cd: 1 + R(), face: -1 });
      else if (ch === 't') enemies.push({ type: 'tur', x: bx + 2, y: by - 26, w: 28, h: 26, hp: 6 + level * 2, cd: 1.2 + R(), ang: Math.PI, fixed: true });
      else if (ch === 'c') caps.push({ x: bx, y: r * T, trig: bx - W + 60, on: false });
      else if (ch === 'X') boss = { x: (c - 1) * T, y: 2 * T, w: 6 * T, h: 7 * T, parts: [{ k: 'can', ox: 14, oy: 56, hp: 14 + level * 4, cd: 1.5 }, { k: 'can', ox: 14, oy: 186, hp: 14 + level * 4, cd: 2.2 }, { k: 'core', ox: 54, oy: 92, hp: 36 + level * 10, cd: 2.8 }], active: false, dead: 0 };
      if ('gtcX'.includes(ch)) grid[r][c] = '.';
    }
    pb = []; eb = []; parts = []; pops = []; drops = []; spawnT = 2.5;
    makeArt();
  }
  const tileAt = (c, r) => (c < 0 || c >= LW) ? '#' : (r < 0 || r >= ROWS) ? '.' : grid[r][c];
  const solidAt = (c, r) => SOLID.has(tileAt(c, r));
  function moveBody(b, dt, dropThru) {
    let hitWall = false;
    b.x += b.vx * dt;
    const r0 = Math.floor(b.y / T), r1 = Math.floor((b.y + b.h - 1) / T);
    if (b.vx > 0) { const c = Math.floor((b.x + b.w) / T); for (let r = r0; r <= r1; r++) if (solidAt(c, r)) { b.x = c * T - b.w; hitWall = true; break; } }
    else if (b.vx < 0) { const c = Math.floor(b.x / T); for (let r = r0; r <= r1; r++) if (solidAt(c, r)) { b.x = (c + 1) * T; hitWall = true; break; } }
    const pbot = b.y + b.h; b.y += b.vy * dt; b.on = false;
    const c0 = Math.floor((b.x + 1) / T), c1 = Math.floor((b.x + b.w - 1) / T);
    if (b.vy >= 0) { const r = Math.floor((b.y + b.h) / T); for (let c = c0; c <= c1; c++) { const t = tileAt(c, r); if (SOLID.has(t) || (t === '=' && !dropThru && pbot <= r * T + 1)) { b.y = r * T - b.h; b.vy = 0; b.on = true; b.onT = t; } } }
    else { const r = Math.floor(b.y / T); for (let c = c0; c <= c1; c++) if (solidAt(c, r)) { b.y = (r + 1) * T; b.vy = 0; break; } }
    return hitWall;
  }
  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('komando', score); }
  function newPlayer(x, y) { return { x, y, w: 18, h: 40, vx: 0, vy: 0, on: false, face: 1, inv: 2.2, cd: 0, weap: 'N', prone: false, spin: 0, anim: 0, drop: 0 }; }
  function fresh() { level = 0; score = 0; lives = 4; startLevel(); }
  function startLevel() { build(); P = newPlayer(2 * T, 9 * T - 40); P.inv = 0; cam = 0; state = 'ready'; winT = 0; info(); }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'win' && winT > 1.2) { level++; const w = P.weap; startLevel(); P.weap = w; state = 'run'; }
    else if (state === 'over') { fresh(); state = 'run'; }
  }
  function boom(x, y, n = 16, col = '#ffcf8a', sp = 180) { for (let i = 0; i < n; i++) { const a = Math.random() * 7, v = sp * (.3 + Math.random()); parts.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v - 40, t: 0, life: .35 + Math.random() * .45, col, s: 2 + Math.random() * 3 }); } }
  function addScore(n, x, y) { score += n; if (x != null) pops.push({ x, y, text: String(n), t: 0 }); info(); }
  function aimAngle() {
    const h = keys.r - keys.l || 0;
    if (keys.u) return h ? Math.atan2(-1, h) : -Math.PI / 2;
    if (keys.d && !P.on) return h ? Math.atan2(1, h) : Math.PI / 2;
    return P.face > 0 ? 0 : Math.PI;
  }
  function muzzle(a) {
    const cx = P.x + P.w / 2, cy = P.prone ? P.y + P.h - 8 : P.y + 16;
    return [cx + Math.cos(a) * (P.prone ? 26 : 18), cy + Math.sin(a) * 18];
  }
  function fire() {
    const w = WEAP[P.weap]; if (P.cd > 0 || pb.length >= w.max) return;
    P.cd = w.rate; const a = aimAngle(), [mx, my] = muzzle(a);
    if (P.weap === 'S') for (let i = -2; i <= 2; i++) pb.push({ x: mx, y: my, vx: Math.cos(a + i * .14) * 420, vy: Math.sin(a + i * .14) * 420, t: 0, dmg: 1, r: 4 });
    else if (P.weap === 'L') pb.push({ x: mx, y: my, vx: Math.cos(a) * 640, vy: Math.sin(a) * 640, t: 0, dmg: 3, r: 5, laser: a, pierce: true, hit: new Set() });
    else pb.push({ x: mx, y: my, vx: Math.cos(a) * 480, vy: Math.sin(a) * 480, t: 0, dmg: 1, r: 3 });
    parts.push({ x: mx, y: my, vx: 0, vy: 0, t: 0, life: .06, col: '#fff', s: 7, flash: 1 });
  }
  function killP() {
    if (P.inv > 0 || state !== 'run') return;
    state = 'dead'; deadT = 0; boom(P.x + P.w / 2, P.y + P.h / 2, 30, theme.acc, 220); P.vy = -380; P.vx = -P.face * 80;
    lives--; info();
  }
  function hurtE(e, dmg, x, y) {
    e.hp -= dmg; e.flash = .08;
    if (e.hp <= 0 && !e.dead) { e.dead = true; boom(e.x + e.w / 2, e.y + e.h / 2, e.type === 'tur' ? 26 : 16); addScore(e.type === 'tur' ? 500 : e.type === 'gun' ? 200 : 100, e.x + e.w / 2, e.y); }
    else boom(x, y, 4, '#fff', 90);
  }
  function eshoot(x, y, tx, ty, sp = 190) { const a = Math.atan2(ty - y, tx - x); eb.push({ x, y, vx: Math.cos(a) * sp, vy: Math.sin(a) * sp, t: 0 }); }
  function groundRowAt(c) { for (let r = 0; r < ROWS; r++) if (solidAt(c, r) || tileAt(c, r) === '=') return r; return -1; }
  function update(dt) {
    tNow += dt;
    parts.forEach(p => { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vy += 300 * dt; }); parts = parts.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 30 * dt; }); pops = pops.filter(p => p.t < .8);
    if (state === 'win') { winT += dt; if (Math.random() < dt * 14 && winT < 1.5 && boss) boom(boss.x + Math.random() * boss.w, boss.y + Math.random() * boss.h, 20); return; }
    if (state === 'dead') {
      deadT += dt; P.vy += 1500 * dt; P.x += P.vx * dt; P.y += P.vy * dt; P.spin += dt * 10;
      if (deadT > 1.3) { if (lives <= 0) { state = 'over'; best('komando', score); } else { let c = Math.floor((cam + 80) / T); while (c < LW - 1 && groundRowAt(c) < 0) c++; P = newPlayer(c * T + 6, -40); state = 'run'; } }
      return;
    }
    if (state !== 'run') return;
    // gracz
    const h = keys.r - keys.l;
    P.prone = keys.d && P.on && !h;
    const ph = P.prone ? 18 : 40; if (ph !== P.h) { P.y += P.h - ph; P.h = ph; }
    P.vx = P.prone ? 0 : h * 150; if (h) P.face = h;
    if (jumpPress) {
      jumpPress = false;
      if (P.on && keys.d && P.onT === '=') { P.drop = .25; P.y += 2; P.prone = false; }
      else if (P.on) { if (P.h !== 40) { P.y -= 40 - P.h; P.h = 40; } P.vy = -560; P.spin = .001; }
    }
    P.drop = Math.max(0, P.drop - dt);
    P.vy = Math.min(900, P.vy + 1500 * dt);
    moveBody(P, dt / 2, P.drop > 0); moveBody(P, dt / 2, P.drop > 0);
    if (P.on) P.spin = 0; else if (P.spin) P.spin += dt * 14;
    if (P.on && h) P.anim += dt * 10;
    if (P.x < cam + 2) P.x = cam + 2;
    if (boss && !boss.dead && P.x + P.w > boss.x + 8) P.x = boss.x + 8 - P.w;
    if (P.x > LW * T - P.w) P.x = LW * T - P.w;
    P.cd -= dt; P.inv = Math.max(0, P.inv - dt);
    if (keys.fire) fire();
    if (P.y > H + 20) { P.inv = 0; killP(); return; }
    cam = Math.min(LW * T - W, Math.max(cam, P.x + P.w / 2 - W * .42));
    // biegacze wbiegają z prawej (i czasem z lewej)
    if (!boss || !boss.active) {
      spawnT -= dt;
      if (spawnT <= 0) {
        const fromLeft = Math.random() < .2 && cam > 0, sx = fromLeft ? cam - 20 : cam + W + 10, c = Math.floor((sx + 10) / T), r = groundRowAt(c);
        if (r > 0) enemies.push({ type: 'run', x: sx, y: r * T - 36, w: 18, h: 36, vx: fromLeft ? 130 : -130, vy: 0, hp: 1, anim: 0 });
        spawnT = Math.max(.7, 2.4 - level * .25) * (.6 + Math.random() * .8);
      }
    }
    // przeciwnicy
    const pcx = P.x + P.w / 2, pcy = P.y + P.h / 2;
    for (const e of enemies) {
      if (e.dead) continue;
      e.flash = Math.max(0, (e.flash || 0) - dt);
      const onScr = e.x + e.w > cam - 40 && e.x < cam + W + 40; if (!onScr) { if (e.type === 'run' && (e.x < cam - 60 || e.x > cam + W + 80)) e.gone = true; continue; }
      if (e.type === 'run') {
        e.vy = Math.min(900, e.vy + 1500 * dt); if (moveBody(e, dt, false)) { if (e.on) e.vy = -460; }
        e.anim += dt * 12; if (e.y > H) e.gone = true;
      } else if (e.type === 'gun') {
        e.vy = Math.min(900, e.vy + 1500 * dt); e.vx = 0; moveBody(e, dt, false);
        e.face = pcx < e.x + e.w / 2 ? -1 : 1; e.cd -= dt;
        if (e.cd <= 0 && Math.abs(pcx - e.x) < 420) { eshoot(e.x + e.w / 2 + e.face * 14, e.y + 14, pcx, pcy, 180 + level * 15); e.cd = Math.max(.9, 2 - level * .15) * (.7 + Math.random() * .6); e.shot = .15; }
        e.shot = Math.max(0, (e.shot || 0) - dt);
      } else if (e.type === 'tur') {
        const want = Math.atan2(pcy - (e.y + 10), pcx - (e.x + e.w / 2)), step = Math.PI / 6, q = Math.round(want / step) * step;
        let d = q - e.ang; d = Math.atan2(Math.sin(d), Math.cos(d)); e.ang += Math.sign(d) * Math.min(Math.abs(d), dt * 2.2);
        e.cd -= dt; if (e.cd <= 0) { eb.push({ x: e.x + e.w / 2 + Math.cos(e.ang) * 18, y: e.y + 10 + Math.sin(e.ang) * 18, vx: Math.cos(e.ang) * 170, vy: Math.sin(e.ang) * 170, t: 0 }); e.cd = Math.max(1, 1.8 - level * .1); }
      }
      if (P.inv <= 0 && e.type !== 'tur' && P.x < e.x + e.w - 2 && P.x + P.w > e.x + 2 && P.y < e.y + e.h - 2 && P.y + P.h > e.y + 4) killP();
    }
    enemies = enemies.filter(e => !e.gone && !e.dead);
    // kapsuły z bronią
    for (const c of caps) {
      if (!c.on && cam >= c.trig) { c.on = true; c.x = cam - 30; c.by = c.y; c.t = 0; }
      if (c.on && !c.dead) { c.t += dt; c.x += 120 * dt; c.y = c.by + Math.sin(c.t * 3) * 30; if (c.x > cam + W + 40) c.dead = true; }
    }
    for (const d of drops) { d.vy = Math.min(600, d.vy + 900 * dt); moveBody(d, dt, false); if (d.on) d.vx = 0; if (P.x < d.x + d.w && P.x + P.w > d.x && P.y < d.y + d.h && P.y + P.h > d.y) { d.got = true; P.weap = d.k; addScore(1000, d.x, d.y); boom(d.x + 10, d.y + 8, 12, '#5fd7ff', 100); } if (d.y > H) d.got = true; }
    drops = drops.filter(d => !d.got);
    // boss
    if (boss && !boss.dead) {
      if (!boss.active && cam >= LW * T - W - 2) { boss.active = true; pops.push({ x: cam + W / 2, y: 80, text: tr('UWAGA – BOSS!', 'WARNING – BOSS!'), t: -1.2 }); }
      if (boss.active) for (const p of boss.parts) {
        if (p.hp <= 0) continue; p.flash = Math.max(0, (p.flash || 0) - dt); p.cd -= dt;
        const px = boss.x + p.ox, py = boss.y + p.oy;
        if (p.cd <= 0) {
          if (p.k === 'can') { eshoot(px - 6, py + 8, pcx, pcy, 200 + level * 15); p.cd = 1.4 - Math.min(.6, level * .1) + Math.random() * .6; }
          else { for (let i = -2; i <= 2; i++) eb.push({ x: px, y: py + 24, vx: -170 * Math.cos(i * .25), vy: 170 * Math.sin(i * .25), t: 0 }); p.cd = 2.6; }
        }
      }
    }
    // pociski gracza
    for (const b of pb) {
      b.t += dt; b.x += b.vx * dt; b.y += b.vy * dt;
      if (b.x < cam - 20 || b.x > cam + W + 20 || b.y < -20 || b.y > H + 20) b.dead = true;
      for (const e of enemies) {
        if (b.dead || e.dead || (b.hit && b.hit.has(e))) continue;
        if (b.x > e.x - b.r && b.x < e.x + e.w + b.r && b.y > e.y - b.r && b.y < e.y + e.h + b.r) { hurtE(e, b.dmg, b.x, b.y); if (b.pierce) b.hit.add(e); else b.dead = true; }
      }
      for (const c of caps) if (c.on && !c.dead && !b.dead && Math.abs(b.x - c.x - 14) < 18 && Math.abs(b.y - c.y - 9) < 14) {
        c.dead = true; if (!b.pierce) b.dead = true; boom(c.x + 14, c.y + 9, 14, '#5fd7ff');
        const ks = ['S', 'M', 'L'].filter(k => k !== P.weap); drops.push({ k: ks[Math.random() * ks.length | 0], x: c.x + 4, y: c.y, w: 22, h: 16, vx: 40, vy: -300 });
      }
      if (boss && boss.active && !b.dead) for (const p of boss.parts) {
        if (p.hp <= 0 || (b.hit && b.hit.has(p))) continue;
        const pw = p.k === 'core' ? 44 : 34, phh = p.k === 'core' ? 56 : 24, bx = boss.x + p.ox, by = boss.y + p.oy;
        if (b.x > bx - 4 && b.x < bx + pw && b.y > by - 4 && b.y < by + phh) {
          p.hp -= b.dmg; p.flash = .06; if (b.pierce) b.hit.add(p); else b.dead = true; boom(b.x, b.y, 3, '#fff', 80);
          if (p.hp <= 0) { boom(bx + pw / 2, by + phh / 2, 30); addScore(p.k === 'core' ? 5000 : 1000, bx, by);
            if (p.k === 'core') { boss.dead = 1; state = 'win'; winT = 0; addScore(2000 + level * 1000); best('komando', score); } }
          break;
        }
      }
    }
    pb = pb.filter(b => !b.dead);
    // pociski wroga
    for (const b of eb) {
      b.t += dt; b.x += b.vx * dt; b.y += b.vy * dt; if (b.t > 5 || b.y > H + 10 || b.x < cam - 30) b.dead = true;
      const hy = P.prone ? 3 : 6;
      if (P.inv <= 0 && b.x > P.x - 2 && b.x < P.x + P.w + 2 && b.y > P.y + hy && b.y < P.y + P.h) { b.dead = true; killP(); }
    }
    eb = eb.filter(b => !b.dead);
  }

  // ── rysowanie ──
  function drawSoldier(x, y, w, h, face, anim, col, gunAng, flash) {
    ctx.save(); ctx.translate(x + w / 2, y + h); ctx.scale(face, 1);
    const l = Math.sin(anim) * 5;
    ctx.fillStyle = '#22232a'; ctx.fillRect(-7 + l * .5, -14, 5, 14); ctx.fillRect(2 - l * .5, -14, 5, 14);
    const g = ctx.createLinearGradient(0, -h, 0, -12); g.addColorStop(0, '#5a5e6b'); g.addColorStop(1, '#2a2b33'); ctx.fillStyle = g; rr(ctx, -9, -h + 12, 18, h - 24, 4); ctx.fill(); ctx.strokeStyle = col + 'aa'; ctx.lineWidth = 1; ctx.stroke();
    ctx.fillStyle = '#41444f'; rr(ctx, -7, -h, 14, 12, 3); ctx.fill();
    ctx.shadowColor = col; ctx.shadowBlur = 6; ctx.fillStyle = col; ctx.fillRect(-2, -h + 4, 9, 3); ctx.shadowBlur = 0;
    if (gunAng != null) { ctx.fillStyle = '#16161a'; ctx.fillRect(4, -h + 16, 14, 4); }
    if (flash) { ctx.globalCompositeOperation = 'source-atop'; ctx.fillStyle = '#ffffffaa'; ctx.fillRect(-12, -h - 2, 30, h + 4); }
    ctx.restore();
  }
  function drawPlayer() {
    if (state === 'run' && P.inv > 0 && Math.floor(tNow * 14) % 2) return;
    const im = av(P.prone ? 'slide' : keys.fire ? 'shoot' : !P.on ? 'jump' : (P.vx ? 'run' : 'idle')), cx = P.x + P.w / 2, a = aimAngle();
    ctx.save();
    if (P.prone) {
      ctx.translate(cx, P.y + P.h); ctx.scale(P.face, 1); ctx.rotate(-Math.PI / 2 * .95);
      if (im) { const hh = 42, ww = hh * im.width / im.height; ctx.drawImage(im, -ww / 2, -hh * WY, ww, hh); }
      ctx.restore(); ctx.save(); const [mx, my] = muzzle(a); ctx.strokeStyle = '#7a4a14'; ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(cx, my); ctx.lineTo(mx, my); ctx.stroke(); ctx.strokeStyle = theme.acc; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(mx - P.face * 6, my); ctx.lineTo(mx, my); ctx.stroke(); ctx.restore(); return;
    }
    if (P.spin && state === 'run') { ctx.translate(cx, P.y + P.h / 2); ctx.rotate(P.spin * P.face); if (im) { const hh = 38, ww = hh * im.width / im.height; ctx.drawImage(im, -ww / 2, -hh / 2, ww, hh); } ctx.restore(); return; }
    if (state === 'dead') { ctx.translate(cx, P.y + P.h / 2); ctx.rotate(P.spin); ctx.globalAlpha = .8; }
    else ctx.translate(cx, P.y + P.h - (P.on && P.vx ? Math.abs(Math.sin(P.anim)) * 2 : 0));
    ctx.save(); ctx.scale(P.face, 1);
    if (im) { const hh = 50, ww = hh * im.width / im.height; ctx.drawImage(im, -ww / 2, state === 'dead' ? -hh / 2 : -hh * WY, ww, hh); }
    ctx.restore();
    if (state === 'run') { const my = -P.h + 16, ex = Math.cos(a) * 22, ey = Math.sin(a) * 22; ctx.strokeStyle = '#7a4a14'; ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(0, my); ctx.lineTo(ex, my + ey); ctx.stroke(); ctx.strokeStyle = P.weap === 'N' ? theme.acc : '#5fd7ff'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(ex * .7, my + ey * .7); ctx.lineTo(ex, my + ey); ctx.stroke(); }
    ctx.restore();
  }
  function drawBoss() {
    const b = boss, x = b.x, y = b.y;
    ctx.save();
    const g = ctx.createLinearGradient(x, 0, x + b.w, 0); g.addColorStop(0, '#4a4f5c'); g.addColorStop(1, '#22252e'); ctx.fillStyle = g; ctx.fillRect(x + 30, y, b.w - 30, b.h);
    ctx.fillStyle = '#16161a'; ctx.fillRect(x + 30, y, 6, b.h);
    ctx.save(); ctx.beginPath(); ctx.rect(x + 36, y + b.h - 18, b.w - 36, 18); ctx.clip(); ctx.fillStyle = '#16161a'; ctx.fillRect(x, y + b.h - 18, b.w, 18); ctx.fillStyle = '#f0a024'; for (let i = x; i < x + b.w + 20; i += 18) { ctx.beginPath(); ctx.moveTo(i, y + b.h); ctx.lineTo(i + 9, y + b.h); ctx.lineTo(i + 27, y + b.h - 18); ctx.lineTo(i + 18, y + b.h - 18); ctx.fill(); } ctx.restore();
    for (let i = 0; i < 4; i++) { ctx.fillStyle = '#ffffff10'; ctx.fillRect(x + 60 + i * 34, y + 8, 22, b.h - 40); }
    for (const p of b.parts) {
      const px = x + p.ox, py = y + p.oy, alive = p.hp > 0;
      if (p.k === 'can') {
        ctx.fillStyle = alive ? '#2a2b33' : '#16161a'; rr(ctx, px, py, 34, 24, 5); ctx.fill(); ctx.strokeStyle = alive ? '#e5484d' : '#333'; ctx.lineWidth = 2; ctx.stroke();
        if (alive) { ctx.fillStyle = '#16161a'; ctx.fillRect(px - 16, py + 8, 18, 8); ctx.shadowColor = '#e5484d'; ctx.shadowBlur = 8; ctx.fillStyle = p.flash ? '#fff' : '#e5484d'; ctx.fillRect(px + 20, py + 8, 8, 8); ctx.shadowBlur = 0; }
      } else {
        ctx.fillStyle = '#16161a'; rr(ctx, px - 6, py - 6, 56, 68, 8); ctx.fill();
        if (alive) { const k = .6 + Math.sin(tNow * 5) * .3, q = ctx.createRadialGradient(px + 22, py + 28, 2, px + 22, py + 28, 30); q.addColorStop(0, p.flash ? '#fff' : '#ffe0b8'); q.addColorStop(.5, theme.acc); q.addColorStop(1, theme.acc + '00'); ctx.globalAlpha = k; ctx.fillStyle = q; ctx.fillRect(px - 8, py - 4, 60, 64); ctx.globalAlpha = 1; ctx.strokeStyle = theme.acc; ctx.lineWidth = 2; rr(ctx, px, py, 44, 56, 6); ctx.stroke(); }
      }
    }
    // pasek życia rdzenia
    if (b.active && !b.dead) { const core = b.parts[2], max = 36 + level * 10; ctx.fillStyle = '#0d0d10cc'; ctx.fillRect(cam + W / 2 - 100, 44, 200, 8); ctx.fillStyle = '#e5484d'; ctx.fillRect(cam + W / 2 - 100, 44, 200 * Math.max(0, core.hp) / max, 8); }
    ctx.restore();
  }
  function draw() {
    const th = theme;
    const sk = ctx.createLinearGradient(0, 0, 0, H); sk.addColorStop(0, th.sky[0]); sk.addColorStop(1, th.sky[1]); ctx.fillStyle = sk; ctx.fillRect(0, 0, W, H);
    for (const [img, k] of [[art.far, .2], [art.near, .5]]) { const ox = -((cam * k) % 1280); ctx.drawImage(img, ox, 0); ctx.drawImage(img, ox + 1280, 0); }
    ctx.save(); ctx.translate(-Math.round(cam), 0);
    const c0 = Math.max(0, Math.floor(cam / T)), c1 = Math.min(LW - 1, Math.ceil((cam + W) / T));
    for (let r = 0; r < ROWS; r++) for (let c = c0; c <= c1; c++) {
      const t = grid[r][c]; if (t === '.') continue;
      if (t === '#') ctx.drawImage(r > 0 && grid[r - 1][c] === '#' ? art.fill : art.top, c * T, r * T);
      else if (art[t]) ctx.drawImage(art[t], c * T, r * T);
    }
    if (boss) drawBoss();
    for (const e of enemies) {
      if (e.type === 'tur') {
        const cx = e.x + e.w / 2, cy = e.y + 12;
        ctx.save(); ctx.fillStyle = '#16161a'; ctx.save(); ctx.translate(cx, cy); ctx.rotate(e.ang); ctx.fillRect(0, -4, 22, 8); ctx.restore();
        const g = ctx.createLinearGradient(0, e.y, 0, e.y + e.h); g.addColorStop(0, e.flash ? '#fff' : '#6b6f7c'); g.addColorStop(1, '#2a2b33'); ctx.fillStyle = g;
        ctx.beginPath(); ctx.arc(cx, cy + 4, 14, Math.PI, 0); ctx.lineTo(cx + 14, e.y + e.h); ctx.lineTo(cx - 14, e.y + e.h); ctx.fill(); ctx.strokeStyle = '#e5484d'; ctx.lineWidth = 1.5; ctx.stroke();
        ctx.shadowColor = '#e5484d'; ctx.shadowBlur = 8; ctx.fillStyle = '#e5484d'; ctx.beginPath(); ctx.arc(cx, cy + 2, 4, 0, 7); ctx.fill(); ctx.restore();
      } else drawSoldier(e.x, e.y, e.w, e.h, e.type === 'run' ? Math.sign(e.vx) || -1 : e.face, e.type === 'run' ? e.anim : 0, e.type === 'run' ? '#ff4a5a' : '#ffd36b', e.type === 'gun' ? 0 : null, e.flash > 0);
      if (e.shot) { ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(e.x + e.w / 2 + e.face * 20, e.y + 18, 5, 0, 7); ctx.fill(); }
    }
    for (const c of caps) if (c.on && !c.dead) {
      ctx.save(); ctx.translate(c.x + 14, c.y + 9); ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 12; ctx.fillStyle = '#2a2b33'; ctx.beginPath(); ctx.ellipse(0, 0, 16, 9, 0, 0, 7); ctx.fill(); ctx.strokeStyle = '#5fd7ff'; ctx.lineWidth = 2; ctx.stroke();
      ctx.fillStyle = '#c8ccd6'; ctx.beginPath(); ctx.moveTo(-6, -8); ctx.lineTo(-14, -16 + Math.sin(tNow * 30) * 3); ctx.lineTo(-2, -8); ctx.moveTo(6, -8); ctx.lineTo(14, -16 - Math.sin(tNow * 30) * 3); ctx.lineTo(2, -8); ctx.fill(); ctx.restore();
    }
    for (const d of drops) {
      ctx.save(); ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 10; ctx.fillStyle = '#0b2530'; rr(ctx, d.x, d.y, d.w, d.h, 4); ctx.fill(); ctx.strokeStyle = '#5fd7ff'; ctx.lineWidth = 1.5; ctx.stroke();
      ctx.fillStyle = '#bfeaff'; ctx.font = '800 13px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(d.k, d.x + d.w / 2, d.y + d.h / 2 + 1); ctx.restore();
    }
    if (state !== 'over') drawPlayer();
    ctx.save(); ctx.shadowBlur = 8;
    for (const b of pb) {
      if (b.laser != null) { ctx.strokeStyle = '#bfeaff'; ctx.shadowColor = '#5fd7ff'; ctx.lineWidth = 4; ctx.beginPath(); ctx.moveTo(b.x - Math.cos(b.laser) * 26, b.y - Math.sin(b.laser) * 26); ctx.lineTo(b.x, b.y); ctx.stroke(); }
      else { ctx.fillStyle = P.weap === 'N' ? '#ffe0b8' : '#fff'; ctx.shadowColor = P.weap === 'S' ? '#e5484d' : theme.acc; ctx.beginPath(); ctx.arc(b.x, b.y, b.r, 0, 7); ctx.fill(); }
    }
    ctx.shadowColor = '#e5484d'; ctx.fillStyle = '#ffb0b8'; for (const b of eb) { ctx.beginPath(); ctx.arc(b.x, b.y, 4, 0, 7); ctx.fill(); }
    ctx.restore();
    for (const p of parts) { ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; if (p.flash) { ctx.beginPath(); ctx.arc(p.x, p.y, p.s, 0, 7); ctx.fill(); } else ctx.fillRect(p.x, p.y, p.s, p.s); } ctx.globalAlpha = 1;
    ctx.font = '700 14px ' + FONT; ctx.textAlign = 'center';
    for (const p of pops) { if (p.t < 0) continue; ctx.globalAlpha = 1 - p.t / .8; ctx.fillStyle = '#ffd2a3'; ctx.fillText(p.text, p.x, p.y); } ctx.globalAlpha = 1;
    ctx.restore();
    // pasek
    ctx.save(); ctx.fillStyle = '#0d0d10b0'; rr(ctx, 8, 8, 230, 30, 8); ctx.fill(); ctx.strokeStyle = th.acc + '88'; ctx.lineWidth = 1.5; ctx.stroke();
    ctx.textBaseline = 'middle'; ctx.font = '700 15px ' + FONT; ctx.textAlign = 'left';
    for (let i = 0; i < Math.min(5, lives); i++) drawBust(ctx, 14 + i * 22, 12, 20);
    ctx.fillStyle = '#5fd7ff'; ctx.fillText(P.weap === 'N' ? '' : P.weap, 112, 24); ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Poziom ', 'Level ') + (level + 1), 136, 24);
    ctx.textAlign = 'right'; ctx.fillStyle = '#0d0d10b0'; rr(ctx, W - 128, 8, 120, 30, 8); ctx.fill(); ctx.stroke(); ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(score).padStart(7, '0'), W - 18, 24);
    ctx.restore();
    if (state === 'ready') overlay(ctx, W, H, tr('Komando', 'Commando') + ' · ' + tr('poziom ', 'level ') + (level + 1), TAP());
    if (state === 'win' && winT > 1.2) overlay(ctx, W, H, tr('Baza zniszczona!', 'Base destroyed!'), tr('Dalej: ', 'Next: ') + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── klawiatura ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', arrowup: 'u', w: 'u', arrowdown: 'd', s: 'd', ' ': 'jump', z: 'jump', k: 'jump', x: 'fire', j: 'fire', shift: 'fire' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase(); if (!(k in KEYS)) return false;
    if (state !== 'run' && state !== 'dead') { if (!e.repeat) go(); return; }
    if (!e.repeat) press(KEYS[k], true);
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) press(KEYS[k], false); };
  const blur = () => { for (const k in keys) keys[k] = 0; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = () => { if (state === 'ready' || state === 'over' || (state === 'win' && winT > 1.2)) go(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Komando', 'Commando'),
    tr('Przebij się przez bazę zbuntowanych robotów i zniszcz świecący rdzeń bossa na końcu poziomu. Strzelasz w 8 kierunkach: kierunek + ↑ to strzał w górę lub po skosie, ↓ na ziemi – padnij, ↓ w skoku – strzał w dół. Zestrzel latającą kapsułę, a wypadnie broń: S – rozrzut, M – seria, L – laser przebijający wrogów. Jedno trafienie zabiera życie i broń. Sterowanie: strzałki/WASD, spacja – skok (↓ + spacja – zeskok z kładki), X lub Shift – ogień (trzymaj). Na telefonie: krzyżak, ⇧ – skok, ✦ – ogień.',
      'Fight through the rogue robot base and destroy the boss’s glowing core at the end of each level. You fire in 8 directions: direction + ↑ aims up or diagonally, ↓ on the ground goes prone, ↓ in the air fires down. Shoot the flying capsule to get a weapon: S spread, M machine gun, L piercing laser. One hit costs a life and your weapon. Controls: arrows/WASD, space jumps (↓ + space drops from a bridge), X or Shift fires (hold). On a phone: d-pad, ⇧ jumps, ✦ fires.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
