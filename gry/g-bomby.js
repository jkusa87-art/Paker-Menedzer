'use strict';
// ── Bomby ── siatka z murami i skrzyniami: podkładaj bomby, wysadzaj skrzynie, pokonaj wrogów i wejdź do wyjścia
function bomby() {
  const T = 32, CW = 15, CH = 13, HUD = 32, W = CW * T, H = CH * T + HUD, HB = 10;
  const keys = { l: 0, r: 0, u: 0, d: 0 };
  let lastAxis = 'x';
  const mk = (label, k) => {
    const b = el('button', 'btn pad', label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } keys[k] = 1; lastAxis = k === 'l' || k === 'r' ? 'x' : 'y'; };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => keys[k] = 0;
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const act = (label, fn, cls) => { const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label); b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } fn(); }; b.oncontextmenu = e => e.preventDefault(); return b; };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'u'), mk('▼', 'd'), mk('▶', 'r'), act('💣', () => drop(), 'primary')]);
  const ctx = cb.ctx;
  const D4 = [[1, 0], [-1, 0], [0, 1], [0, -1]];
  let g, items, exit, exitShown, pu, bombs, flames, en, parts, pops, P, level, score, lives, maxB, range, spd, state, timeLeft, winT = 0, tNow = 0, shake = 0, msg, hint = 0;

  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function genLevel() {
    const R = rng(Date.now() & 0xffffff);
    g = Array.from({ length: CH }, (_, y) => Array.from({ length: CW }, (_, x) => (x === 0 || y === 0 || x === CW - 1 || y === CH - 1 || (x % 2 === 0 && y % 2 === 0)) ? 1 : 0));
    const crates = [];
    for (let y = 1; y < CH - 1; y++) for (let x = 1; x < CW - 1; x++) if (!g[y][x] && x + y > 3 && R() < .62) { g[y][x] = 2; crates.push([x, y]); }
    const far = crates.filter(c => c[0] + c[1] > 12), pick = far.length ? far : crates;
    exit = pick[R() * pick.length | 0]; exitShown = false; items = {};
    for (const [x, y] of crates) if ((x !== exit[0] || y !== exit[1]) && R() < .24) { const r = R(); items[x + ',' + y] = r < .4 ? 'b' : r < .8 ? 'r' : 's'; }
    en = [];
    const free = []; for (let y = 1; y < CH - 1; y++) for (let x = 1; x < CW - 1; x++) if (!g[y][x] && x + y > 9) free.push([x, y]);
    const n = Math.min(10, 3 + level), nc = Math.min(n - 1, level ? Math.ceil(level / 2) : 0);
    for (let i = 0; i < n && free.length; i++) {
      const [x, y] = free.splice(R() * free.length | 0, 1)[0], chase = i < nc;
      en.push({ k: chase ? 'chase' : 'blob', x: (x + .5) * T, y: (y + .5) * T, tx: x, ty: y, fx: x, fy: y, dir: [0, 0], sp: Math.min(88, 44 + level * 4) + (chase ? 10 : 0), ph: R() * 6 });
    }
  }
  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('bomby', score); }
  function fresh() { level = 0; score = 0; lives = 3; maxB = 1; range = 2; spd = 0; startLevel(); }
  function startLevel() {
    genLevel(); bombs = []; flames = []; pu = []; parts = []; pops = []; msg = null; timeLeft = 200; shake = 0;
    P = { x: 1.5 * T, y: 1.5 * T, face: 's', anim: 0, inv: 0 };
    state = 'ready'; info();
  }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'win' && winT > .8) { level++; startLevel(); state = 'run'; }
    else if (state === 'over') { fresh(); state = 'run'; }
  }
  function say(t, d = 2) { msg = { t, d }; }
  const bombAt = (x, y) => bombs.find(b => b.x === x && b.y === y);
  const solidT = (x, y, pl) => { if (x < 0 || y < 0 || x >= CW || y >= CH || g[y][x]) return true; const b = bombAt(x, y); return !!b && !(pl && b.pass); };
  const hitBox = (px, py, pl) => { const h = HB - .01; for (const [a, b] of [[-h, -h], [h, -h], [-h, h], [h, h]]) if (solidT(Math.floor((px + a) / T), Math.floor((py + b) / T), pl)) return true; return false; };
  function movePlayer(dx, dy, sp) {
    if (dx) {
      const s = Math.sign(dx);
      if (!hitBox(P.x + dx, P.y, 1)) P.x += dx;
      else {
        const ax = Math.floor((P.x + s * (HB + 1)) / T), r1 = Math.floor(P.y / T), r2 = r1 + (P.y - (r1 + .5) * T > 0 ? 1 : -1);
        for (const r of [r1, r2]) if (!solidT(ax, r, 1)) { const cy = (r + .5) * T, m = Math.min(Math.abs(cy - P.y), sp) * Math.sign(cy - P.y); if (!hitBox(P.x, P.y + m, 1)) P.y += m; break; }
      }
    } else if (dy) {
      const s = Math.sign(dy);
      if (!hitBox(P.x, P.y + dy, 1)) P.y += dy;
      else {
        const ay = Math.floor((P.y + s * (HB + 1)) / T), c1 = Math.floor(P.x / T), c2 = c1 + (P.x - (c1 + .5) * T > 0 ? 1 : -1);
        for (const c of [c1, c2]) if (!solidT(c, ay, 1)) { const cx = (c + .5) * T, m = Math.min(Math.abs(cx - P.x), sp) * Math.sign(cx - P.x); if (!hitBox(P.x + m, P.y, 1)) P.x += m; break; }
      }
    }
  }
  function drop() {
    if (state !== 'run') return;
    const x = Math.floor(P.x / T), y = Math.floor(P.y / T);
    if (bombs.length >= maxB || bombAt(x, y)) return;
    bombs.push({ x, y, t: 2.2, r: range, pass: true });
  }
  function burst(x, y, cols, n = 8, sp = 90) { for (let i = 0; i < n; i++) { const a = Math.random() * 6.3, v = sp * (.3 + Math.random()); parts.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, t: 0, life: .4 + Math.random() * .4, col: cols[i % cols.length] }); } }
  function pop(x, y, txt) { pops.push({ x, y, t: 0, txt }); }
  function breakCrate(x, y) {
    g[y][x] = 0; score += 10; burst((x + .5) * T, (y + .5) * T, ['#a8641e', '#c98233', '#6b3f10'], 8, 110);
    if (x === exit[0] && y === exit[1]) { exitShown = true; say(tr('Wyjście! Pokonaj wszystkich wrogów.', 'Exit! Defeat every enemy.')); }
    const it = items[x + ',' + y]; if (it) { pu.push({ x, y, k: it }); delete items[x + ',' + y]; }
  }
  function explode(b) {
    const i = bombs.indexOf(b); if (i < 0) return; bombs.splice(i, 1);
    shake = .22; flames.push({ x: b.x, y: b.y, t: 0 }); burst((b.x + .5) * T, (b.y + .5) * T, ['#ffd23f', '#ff7a1a', '#fff2b0'], 10, 120);
    for (const [dx, dy] of D4) for (let k = 1; k <= b.r; k++) {
      const x = b.x + dx * k, y = b.y + dy * k;
      if (g[y][x] === 1) break;
      if (g[y][x] === 2) { breakCrate(x, y); flames.push({ x, y, t: 0 }); break; }
      flames.push({ x, y, t: 0 });
      const ob = bombAt(x, y); if (ob) { explode(ob); break; }
      const pi = pu.findIndex(p => p.x === x && p.y === y); if (pi >= 0) { burst((x + .5) * T, (y + .5) * T, ['#ffd23f', '#ff7a1a'], 6); pu.splice(pi, 1); }
    }
  }
  function hurt(force) {
    if (state !== 'run' || (!force && P.inv > 0)) return;
    lives--; shake = .35; burst(P.x, P.y, ['#f08a24', '#ffd2a3', '#ffffff'], 14, 140);
    if (lives <= 0) { state = 'over'; best('bomby', score); info(); return; }
    P.x = 1.5 * T; P.y = 1.5 * T; P.inv = 2.5; info();
  }
  // ── wrogowie ──
  function bfsStep(e) {
    const gx = Math.floor(P.x / T), gy = Math.floor(P.y / T), seen = new Map([[e.tx + ',' + e.ty, null]]); let q = [[e.tx, e.ty, 0]];
    for (let i = 0; i < q.length; i++) {
      const [x, y, d] = q[i]; if (x === gx && y === gy) { if (!i) return null; let c = q[i]; while (c[3] && c[3][3]) c = c[3]; return [c[0], c[1]]; }
      if (d >= 14) continue;
      for (const [dx, dy] of D4) { const nx = x + dx, ny = y + dy, k = nx + ',' + ny; if (seen.has(k) || solidT(nx, ny)) continue; seen.set(k, 1); q.push([nx, ny, d + 1, q[i]]); }
    }
    return null;
  }
  function choose(e) {
    const opts = D4.map(([dx, dy]) => [e.tx + dx, e.ty + dy, dx, dy]).filter(o => !solidT(o[0], o[1]));
    if (!opts.length) return null;
    if (e.k === 'chase' && Math.random() < .85) { const s = bfsStep(e); if (s) return s; }
    const fwd = opts.find(o => o[2] === e.dir[0] && o[3] === e.dir[1]);
    if (fwd && Math.random() < .72) return [fwd[0], fwd[1]];
    const nb = opts.filter(o => !(o[2] === -e.dir[0] && o[3] === -e.dir[1]));
    const o = (nb.length ? nb : opts)[Math.random() * (nb.length ? nb.length : opts.length) | 0];
    return [o[0], o[1]];
  }
  function stepEnemy(e, dt) {
    if ((e.tx !== e.fx || e.ty !== e.fy) && solidT(e.tx, e.ty)) { e.tx = e.fx; e.ty = e.fy; }
    let rem = e.sp * dt;
    for (let n = 0; n < 4 && rem > 0; n++) {
      const cx = (e.tx + .5) * T, cy = (e.ty + .5) * T, d = Math.hypot(cx - e.x, cy - e.y);
      if (d > .01) { const m = Math.min(d, rem); e.x += (cx - e.x) / d * m; e.y += (cy - e.y) / d * m; rem -= m; if (m < d) break; }
      const nx = choose(e); if (!nx) break;
      e.fx = e.tx; e.fy = e.ty; e.dir = [nx[0] - e.tx, nx[1] - e.ty]; e.tx = nx[0]; e.ty = nx[1];
    }
  }
  function update(dt) {
    tNow += dt; hint += dt;
    parts.forEach(p => { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= .93; p.vy *= .93; }); parts = parts.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 28 * dt; }); pops = pops.filter(p => p.t < .9);
    if (shake > 0) shake -= dt;
    if (msg && (msg.d -= dt) <= 0) msg = null;
    if (state === 'win') { winT += dt; return; }
    if (state !== 'run') return;
    timeLeft -= dt; if (timeLeft <= 0) { timeLeft = 60; say(tr('Czas minął!', 'Time is up!')); hurt(true); if (state !== 'run') return; }
    if (P.inv > 0) P.inv -= dt;
    let dx = keys.r - keys.l, dy = keys.d - keys.u;
    if (dx && dy) { if (lastAxis === 'x') dy = 0; else dx = 0; }
    const sp = (96 + spd * 16) * dt, ox = P.x, oy = P.y;
    if (dx) P.face = dx > 0 ? 'e' : 'w'; else if (dy) P.face = dy > 0 ? 's' : 'n';
    movePlayer(dx * sp, dy * sp, sp);
    if (P.x !== ox || P.y !== oy) P.anim += dt * 12;
    for (const b of bombs) {
      if (b.pass && !(Math.abs(P.x - (b.x + .5) * T) < HB + T / 2 && Math.abs(P.y - (b.y + .5) * T) < HB + T / 2)) b.pass = false;
      b.t -= dt;
    }
    for (const b of bombs.slice()) if (b.t <= 0) explode(b);
    flames.forEach(f => f.t += dt); flames = flames.filter(f => f.t < .5);
    const tx = Math.floor(P.x / T), ty = Math.floor(P.y / T);
    if (flames.some(f => f.x === tx && f.y === ty)) hurt();
    for (const e of en.slice()) {
      stepEnemy(e, dt);
      const ex = Math.floor(e.x / T), ey = Math.floor(e.y / T);
      if (flames.some(f => f.x === ex && f.y === ey)) { en.splice(en.indexOf(e), 1); const pts = e.k === 'chase' ? 200 : 100; score += pts; pop(e.x, e.y, '+' + pts); burst(e.x, e.y, e.k === 'chase' ? ['#b07cff', '#e6d4ff'] : ['#5fd68a', '#d6ffe4'], 12, 120); info(); continue; }
      if (Math.hypot(e.x - P.x, e.y - P.y) < 20) hurt();
    }
    if (state !== 'run') return;
    for (let i = pu.length - 1; i >= 0; i--) if (pu[i].x === tx && pu[i].y === ty) {
      const k = pu[i].k; pu.splice(i, 1); score += 50;
      if (k === 'b') { maxB = Math.min(6, maxB + 1); pop(P.x, P.y - 10, tr('+bomba', '+bomb')); } else if (k === 'r') { range = Math.min(8, range + 1); pop(P.x, P.y - 10, tr('+zasięg', '+range')); } else { spd = Math.min(4, spd + 1); pop(P.x, P.y - 10, tr('+szybkość', '+speed')); }
      info();
    }
    if (exitShown && tx === exit[0] && ty === exit[1]) {
      if (!en.length) { state = 'win'; winT = 0; score += 500 + Math.floor(timeLeft) * 3; best('bomby', score); info(); }
      else if (!msg) say(tr('Najpierw pokonaj wszystkich wrogów!', 'Defeat every enemy first!'), 1.4);
    }
  }
  // ── rysowanie ──
  function drawTile(x, y) {
    const px = x * T, py = y * T, v = g[y][x];
    ctx.fillStyle = (x + y) % 2 ? '#1d1d24' : '#212129'; ctx.fillRect(px, py, T, T);
    if (v === 1) {
      ctx.fillStyle = '#4a4e5a'; ctx.fillRect(px, py, T, T); ctx.fillStyle = '#6a6f7e'; ctx.fillRect(px, py, T, 5); ctx.fillRect(px, py, 4, T);
      ctx.fillStyle = '#34363f'; ctx.fillRect(px, py + T - 5, T, 5); ctx.fillRect(px + T - 4, py, 4, T);
      ctx.fillStyle = '#f08a2488'; ctx.fillRect(px + 13, py + 13, 6, 6);
    } else if (v === 2) {
      ctx.fillStyle = '#a8641e'; ctx.fillRect(px + 1, py + 1, T - 2, T - 2); ctx.fillStyle = '#c98233'; ctx.fillRect(px + 1, py + 1, T - 2, 4);
      ctx.strokeStyle = '#6b3f10'; ctx.lineWidth = 2; ctx.strokeRect(px + 3, py + 3, T - 6, T - 6);
      ctx.beginPath(); ctx.moveTo(px + 4, py + 4); ctx.lineTo(px + T - 4, py + T - 4); ctx.moveTo(px + T - 4, py + 4); ctx.lineTo(px + 4, py + T - 4); ctx.stroke();
    }
  }
  function drawExit() {
    if (!exitShown || g[exit[1]][exit[0]]) return;
    const cx = (exit[0] + .5) * T, cy = (exit[1] + .5) * T, open = !en.length;
    ctx.save(); ctx.shadowColor = open ? '#4ade80' : '#e5484d'; ctx.shadowBlur = open ? 14 + Math.sin(tNow * 6) * 5 : 4;
    ctx.fillStyle = '#0d0d10'; rr(ctx, cx - 13, cy - 14, 26, 28, 6); ctx.fill();
    ctx.strokeStyle = open ? '#4ade80' : '#7a3036'; ctx.lineWidth = 3; rr(ctx, cx - 13, cy - 14, 26, 28, 6); ctx.stroke();
    ctx.fillStyle = open ? '#4ade80' : '#7a3036'; ctx.beginPath(); ctx.moveTo(cx - 5, cy - 7); ctx.lineTo(cx + 6, cy); ctx.lineTo(cx - 5, cy + 7); ctx.fill(); ctx.restore();
  }
  function drawPU(p) {
    const cx = (p.x + .5) * T, cy = (p.y + .5) * T + Math.sin(tNow * 5 + p.x) * 2, col = p.k === 'b' ? '#5fd7ff' : p.k === 'r' ? '#ff7a1a' : '#ffd23f';
    ctx.save(); ctx.shadowColor = col; ctx.shadowBlur = 10; ctx.fillStyle = '#0d0d10'; ctx.beginPath(); ctx.arc(cx, cy, 12, 0, 7); ctx.fill(); ctx.strokeStyle = col; ctx.lineWidth = 2.5; ctx.stroke(); ctx.restore();
    ctx.fillStyle = col; ctx.font = '800 14px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(p.k === 'b' ? '+' : p.k === 'r' ? '≋' : '»', cx, cy + 1);
  }
  function drawBomb(b) {
    const cx = (b.x + .5) * T, cy = (b.y + .5) * T + 1, k = 1 - b.t / 2.2, s = 1 + Math.sin(tNow * (8 + k * 22)) * (.04 + k * .06);
    ctx.save(); ctx.translate(cx, cy); ctx.scale(s, s);
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(0, 11, 11, 4, 0, 0, 7); ctx.fill();
    ctx.fillStyle = b.t < .5 && Math.floor(tNow * 18) % 2 ? '#e5484d' : '#15151a'; ctx.beginPath(); ctx.arc(0, 0, 12, 0, 7); ctx.fill();
    ctx.strokeStyle = '#4a4e5a'; ctx.lineWidth = 2; ctx.stroke(); ctx.fillStyle = '#ffffff55'; ctx.beginPath(); ctx.arc(-4, -4, 3.5, 0, 7); ctx.fill();
    ctx.strokeStyle = '#c8b48a'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(3, -11); ctx.quadraticCurveTo(7, -17, 11, -15); ctx.stroke();
    ctx.fillStyle = Math.floor(tNow * 20) % 2 ? '#ffd23f' : '#ff7a1a'; ctx.beginPath(); ctx.arc(11, -15, 3 + Math.random() * 1.5, 0, 7); ctx.fill(); ctx.restore();
  }
  function drawFlame(f) {
    const a = 1 - f.t / .5, px = f.x * T, py = f.y * T, i = (1 - a) * 5;
    ctx.save(); ctx.globalAlpha = Math.min(1, a * 1.6); ctx.shadowColor = '#ff7a1a'; ctx.shadowBlur = 14;
    ctx.fillStyle = '#ff6a1a'; rr(ctx, px + 1 + i, py + 1 + i, T - 2 - i * 2, T - 2 - i * 2, 8); ctx.fill();
    ctx.fillStyle = '#ffd23f'; rr(ctx, px + 6 + i, py + 6 + i, T - 12 - i * 2, T - 12 - i * 2, 6); ctx.fill();
    ctx.fillStyle = '#fff6c8'; rr(ctx, px + 11 + i, py + 11 + i, T - 22 - i * 2, T - 22 - i * 2, 4); ctx.fill(); ctx.restore();
  }
  function drawEnemy(e) {
    const bob = Math.sin(tNow * 8 + e.ph) * 1.5, x = e.x, y = e.y + bob;
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(e.x, e.y + 12, 11, 4, 0, 0, 7); ctx.fill();
    if (e.k === 'blob') {
      ctx.fillStyle = '#3aa86a'; ctx.beginPath(); ctx.moveTo(x - 12, y + 10); ctx.bezierCurveTo(x - 15, y - 14, x + 15, y - 14, x + 12, y + 10); ctx.closePath(); ctx.fill();
      ctx.fillStyle = '#5fd68a'; ctx.beginPath(); ctx.ellipse(x - 3, y - 6, 6, 3.5, -.4, 0, 7); ctx.fill();
      ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(x - 4.5, y, 3.5, 0, 7); ctx.arc(x + 4.5, y, 3.5, 0, 7); ctx.fill();
      ctx.fillStyle = '#0d2a1a'; const ox = e.dir[0] * 1.5, oy = e.dir[1] * 1.5; ctx.beginPath(); ctx.arc(x - 4.5 + ox, y + oy, 1.8, 0, 7); ctx.arc(x + 4.5 + ox, y + oy, 1.8, 0, 7); ctx.fill();
    } else {
      ctx.save(); ctx.shadowColor = '#b07cff'; ctx.shadowBlur = 10; ctx.fillStyle = '#7a4ad8';
      ctx.beginPath(); ctx.arc(x, y - 1, 12, Math.PI, 0); ctx.lineTo(x + 12, y + 11); for (let i = 0; i < 4; i++) ctx.lineTo(x + 12 - 6 * (i + 1) + (i % 2 ? 0 : 0), y + (i % 2 ? 11 : 6)); ctx.lineTo(x - 12, y + 11); ctx.closePath(); ctx.fill(); ctx.restore();
      ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(x - 4.5, y - 2, 3.4, 0, 7); ctx.arc(x + 4.5, y - 2, 3.4, 0, 7); ctx.fill();
      ctx.fillStyle = '#e5484d'; ctx.beginPath(); ctx.arc(x - 4.5 + e.dir[0] * 1.5, y - 2 + e.dir[1] * 1.5, 1.9, 0, 7); ctx.arc(x + 4.5 + e.dir[0] * 1.5, y - 2 + e.dir[1] * 1.5, 1.9, 0, 7); ctx.fill();
      ctx.strokeStyle = '#2a1260'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x - 9, y - 8); ctx.lineTo(x - 2, y - 5); ctx.moveTo(x + 9, y - 8); ctx.lineTo(x + 2, y - 5); ctx.stroke();
    }
  }
  function drawPlayer() {
    if (P.inv > 0 && Math.floor(tNow * 16) % 2) return;
    const im = spr('sp-robot'), by = P.y + 12, bob = (keys.l || keys.r || keys.u || keys.d) ? Math.abs(Math.sin(P.anim)) * 2 : 0;
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(P.x, by, 11, 4, 0, 0, 7); ctx.fill();
    if (!drawWitch(ctx, P.x, by - bob, 38, P.face === 'w', bob ? 'run' : 'idle')) { ctx.fillStyle = '#f08a24'; ctx.fillRect(P.x - 9, by - bob - 22, 18, 22); }
  }
  function hud() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, HUD); ctx.fillStyle = '#f08a2455'; ctx.fillRect(0, HUD - 2, W, 2);
    for (let i = 0; i < Math.min(5, lives); i++) drawBust(ctx, 8 + i * 23, 6, 21);
    ctx.textBaseline = 'middle'; ctx.font = '700 14px ' + FONT; ctx.textAlign = 'left';
    ctx.fillStyle = '#5fd7ff'; ctx.fillText('+ ×' + maxB, 124, 17); ctx.fillStyle = '#ff9a4a'; ctx.fillText('≋ ×' + range, 180, 17); ctx.fillStyle = '#ffd23f'; ctx.fillText('» ×' + spd, 236, 17);
    ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Poziom ', 'Level ') + (level + 1), 300, 17);
    const t = Math.max(0, Math.ceil(timeLeft)); ctx.textAlign = 'right'; ctx.fillStyle = t < 30 ? '#e5484d' : '#f2f2f4'; ctx.fillText((t / 60 | 0) + ':' + String(t % 60).padStart(2, '0'), W - 10, 17);
    ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(score), W - 62, 17);
  }
  function draw() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, H);
    ctx.save(); ctx.translate(0, HUD);
    if (shake > 0) ctx.translate((Math.random() - .5) * shake * 18, (Math.random() - .5) * shake * 18);
    for (let y = 0; y < CH; y++) for (let x = 0; x < CW; x++) drawTile(x, y);
    drawExit(); pu.forEach(drawPU); bombs.forEach(drawBomb); flames.forEach(drawFlame);
    en.forEach(drawEnemy); drawPlayer();
    for (const p of parts) { ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; ctx.fillRect(p.x - 2, p.y - 2, 4, 4); } ctx.globalAlpha = 1;
    ctx.font = '700 13px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    for (const p of pops) { ctx.globalAlpha = 1 - p.t / .9; ctx.fillStyle = '#ffd2a3'; ctx.fillText(p.txt, p.x, p.y); } ctx.globalAlpha = 1;
    if (msg && state === 'run') { ctx.font = '600 15px ' + FONT; const w = ctx.measureText(msg.t).width + 28; ctx.globalAlpha = Math.min(1, msg.d * 2); ctx.fillStyle = '#0d0d10dd'; rr(ctx, W / 2 - w / 2, CH * T - 40, w, 28, 8); ctx.fill(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(msg.t, W / 2, CH * T - 26); ctx.globalAlpha = 1; }
    ctx.restore();
    hud();
    if (state === 'ready') overlay(ctx, W, H, 'Bomby · ' + tr('poziom ', 'level ') + (level + 1), TAP());
    if (state === 'win' && winT > .8) overlay(ctx, W, H, tr('Poziom ukończony!', 'Level cleared!'), tr('Dalej: ', 'Next: ') + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── klawiatura ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', arrowup: 'u', w: 'u', arrowdown: 'd', s: 'd' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase();
    if (!(k in KEYS) && ![' ', 'x', 'j', 'z', 'k'].includes(k)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    if (k in KEYS) { keys[KEYS[k]] = 1; lastAxis = k === 'arrowleft' || k === 'a' || k === 'arrowright' || k === 'd' ? 'x' : 'y'; }
    else if (!e.repeat) drop();
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) keys[KEYS[k]] = 0; };
  const blur = () => { for (const k in keys) keys[k] = 0; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = () => { if (state !== 'run') go(); else drop(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal('Bomby',
    tr('Czarownica Paker rozsadza skrzynie. Podkładaj bomby – po chwili wybuchają krzyżem płomieni, który niszczy skrzynie i wrogów, ale też rani ciebie. Wybuch jednej bomby zapala kolejne. W jednej ze skrzyń ukryte jest wyjście; gdy je odkryjesz i pokonasz wszystkich wrogów, wejdź w nie, by przejść dalej. Z niektórych skrzyń wypadają ulepszenia: + dodatkowa bomba, ≋ większy zasięg, » szybszy ruch. Sterowanie: strzałki/WASD – ruch, spacja lub X – bomba. Na telefonie: krzyżak i przycisk bomby.',
      'The Paker witch blows up crates. Drop bombs – after a moment they explode in a cross of flames that destroys crates and enemies, but hurts you too. One blast sets off the next bomb. An exit is hidden in one of the crates; uncover it, defeat every enemy and step in to move on. Some crates drop upgrades: + extra bomb, ≋ bigger blast, » faster movement. Controls: arrows/WASD move, space or X drops a bomb. On a phone: d-pad and the bomb button.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
