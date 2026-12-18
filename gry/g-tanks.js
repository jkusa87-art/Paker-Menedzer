'use strict';
// ── Tanki (obrona bazy) ── plansza 26×26 pól po 16 px, czołg to 2×2 pola
const TK = { T: 16, N: 26 };
// 0 pusto, 1 cegła, 2 stal, 3 woda, 4 las; mapy 13×13 „dużych” pól (każde = 2×2 małe)
const TK_MAPS = [
  ['.............', '.B.B.B.B.B.B.', '.B.B.B.B.B.B.', '.B.B.B.B.B.B.', '.B.B.BSB.B.B.', '.B.B.B.B.B.B.', '.....B.B.....', 'SB.BB...BB.BS', '.....F.F.....', '.B.B.B.B.B.B.', '.B.B.B.B.B.B.', '.B.B.BBB.B.B.', '.....B.B.....'],
  ['.............', '.BB.......BB.', '.BB.SS.SS.BB.', '....SS.SS....', 'WW.B.....B.WW', 'WW.B.BBB.B.WW', '.....B.B.....', 'BB.F.....F.BB', 'BB.F.SSS.F.BB', '.....B.B.....', '.BBB.....BBB.', '.B.B.BBB.B.B.', '.....B.B.....'],
  ['.............', '.S.B.B.B.B.S.', '.S.B.B.B.B.S.', '.S.BBBBBBB.S.', '.............', 'WWWW.B.B.WWWW', '.....B.B.....', 'B.BBB...BBB.B', 'B.B.F.S.F.B.B', 'B...F...F...B', '.BB.BBBBB.BB.', '.BB.B...B.BB.', '.....B.B.....'],
  ['.....F.F.....', '.BBB.F.F.BBB.', '.....S.S.....', 'WW.BB...BB.WW', 'WW.BB.S.BB.WW', '...FF.S.FF...', 'BBB.........B', '.S.BB.BBB.BB.', '.S.BB.B.B.BB.', '.....FFF.....', '.BBB.BBB.BBB.', '.B.B.B.B.B.B.', '.....B.B.....'],
];
function tanks() {
  const T = TK.T, N = TK.N, W = T * N, H = T * N;
  const keys = new Set(); let order = [];
  const press = (d, on) => { order = order.filter(x => x !== d); if (on) { order.push(d); keys.add(d); } else keys.delete(d); };
  const mk = (label, d) => { const b = el('button', 'btn pad', label); b.onpointerdown = e => { e.preventDefault(); press(d, true); }; b.onpointerup = b.onpointerleave = b.onpointercancel = () => press(d, false); b.oncontextmenu = e => e.preventDefault(); return b; };
  const fireBtn = el('button', 'btn pad primary', '✦'); fireBtn.onpointerdown = e => { e.preventDefault(); fire(P); };
  fireBtn.oncontextmenu = e => e.preventDefault();
  const cb = canvasBox(W, H, [mk('◀', 3), mk('▲', 0), mk('▼', 2), mk('▶', 1), fireBtn]);
  const ctx = cb.ctx;
  let G, P, enemies, bullets, fx, level, score, lives, state, toSpawn, spawnT, tNow;
  const DX = [0, 1, 0, -1], DY = [-1, 0, 1, 0];
  const SX = [0, 12 * T, 24 * T];

  function build(lv) {
    G = Array.from({ length: N }, () => new Array(N).fill(0));
    const m = TK_MAPS[lv % TK_MAPS.length];
    m.forEach((row, j) => [...row].forEach((ch, i) => {
      const t = { B: 1, S: 2, W: 3, F: 4 }[ch] || 0; if (!t) return;
      for (let a = 0; a < 2; a++) for (let b = 0; b < 2; b++) G[j * 2 + a][i * 2 + b] = t;
    }));
    // baza i jej mur
    for (let j = 22; j < N; j++) for (let i = 10; i < 16; i++) G[j][i] = 0;
    for (let i = 11; i < 15; i++) G[23][i] = 1;
    for (let j = 24; j < N; j++) { G[j][11] = 1; G[j][14] = 1; }
    for (let j = 0; j < 4; j++) for (let i = 0; i < N; i++) if (i < 4 || (i >= 12 && i < 14) || i >= 22) G[j][i] = 0;
    for (let j = 22; j < N; j++) for (let i = 4; i < 10; i++) G[j][i] = 0;
  }
  function newTank(x, y, d, own, kind) { return { x, y, d, own, kind, hp: kind === 'armor' ? 3 : 1, cd: 0, t: 0, moving: false, shield: 0, ai: 0 }; }
  function respawn() { P = newTank(8 * T, 24 * T, 0, 'p', 'p'); P.shield = 2.5; press(0, false); }
  function fresh() {
    level = 0; score = 0; lives = 3; start();
  }
  function start() {
    build(level); bullets = []; fx = []; enemies = []; toSpawn = 20; spawnT = 0.5; respawn(); P.d = 0; state = 'ready'; baseAlive = true; info(); draw();
  }
  let baseAlive = true;
  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('wrogów ', 'enemies ') + (toSpawn + enemies.length) + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('tanki', score); }
  function tileBlocks(t) { return t === 1 || t === 2 || t === 3; }
  function free(x, y, self) {
    if (x < 0 || y < 0 || x + 2 * T > W || y + 2 * T > H) return false;
    const i0 = Math.floor(x / T), i1 = Math.floor((x + 2 * T - 1) / T), j0 = Math.floor(y / T), j1 = Math.floor((y + 2 * T - 1) / T);
    for (let j = j0; j <= j1; j++) for (let i = i0; i <= i1; i++) if (tileBlocks(G[j][i])) return false;
    if (x + 2 * T > 12 * T && x < 14 * T && y + 2 * T > 24 * T) return false; // baza
    for (const o of [P, ...enemies]) if (o && o !== self && o.hp > 0 && Math.abs(o.x - x) < 2 * T && Math.abs(o.y - y) < 2 * T) return false;
    return true;
  }
  function move(t, d, dt) {
    const sp = (t.kind === 'fast' ? 84 : t.own === 'p' ? 90 : 60) * dt;
    if (t.d !== d) { // zmiana kierunku – dosuń do siatki 8 px
      t.d = d; if (d % 2 === 0) t.x = Math.round(t.x / 8) * 8; else t.y = Math.round(t.y / 8) * 8;
      if (!free(t.x, t.y, t)) { t.x = Math.round(t.x / 16) * 16; t.y = Math.round(t.y / 16) * 16; }
    }
    const nx = t.x + DX[d] * sp, ny = t.y + DY[d] * sp;
    if (free(nx, ny, t)) { t.x = nx; t.y = ny; t.moving = true; return true; }
    // dojedź do przeszkody
    for (let k = 3; k >= 1; k--) { const px = t.x + DX[d] * sp * k / 4, py = t.y + DY[d] * sp * k / 4; if (free(px, py, t)) { t.x = px; t.y = py; break; } }
    return false;
  }
  function fire(t) {
    if (state !== 'run' || !t || t.hp <= 0 || t.cd > 0) return;
    if (t.own === 'p' && bullets.filter(b => b.own === 'p').length >= 2) return;
    t.cd = t.own === 'p' ? 0.28 : 0.9;
    bullets.push({ x: t.x + T + DX[t.d] * T - 3, y: t.y + T + DY[t.d] * T - 3, d: t.d, own: t.own, sp: t.kind === 'fast' ? 300 : 240 });
  }
  function boom(x, y, big) { fx.push({ x, y, t: 0, big }); }
  function hitTile(i, j, bd, own) {
    if (i < 0 || j < 0 || i >= N || j >= N) return true;
    const t = G[j][i];
    if (t === 1) {
      if (bd % 2 === 0) { const i0 = i & ~1; G[j][i0] = 0; G[j][i0 + 1] = 0; } else { const j0 = j & ~1; G[j0][i] = 0; G[j0 + 1][i] = 0; }
      boom(i * T + 8, j * T + 8, false); return true;
    }
    if (t === 2) { boom(i * T + 8, j * T + 8, false); return true; }
    return false;
  }
  function killEnemy(e) { e.hp = 0; score += e.kind === 'armor' ? 300 : e.kind === 'fast' ? 200 : 100; boom(e.x + T, e.y + T, true); info(); }
  function stepBullets(dt) {
    for (const b of bullets) {
      const steps = Math.ceil(b.sp * dt / 4);
      for (let s = 0; s < steps && !b.dead; s++) {
        b.x += DX[b.d] * b.sp * dt / steps; b.y += DY[b.d] * b.sp * dt / steps;
        const cx = b.x + 3, cy = b.y + 3;
        if (cx < 0 || cy < 0 || cx >= W || cy >= H) { b.dead = true; boom(Math.max(2, Math.min(W - 2, cx)), Math.max(2, Math.min(H - 2, cy)), false); break; }
        const c = [[cx, cy]]; if (b.d % 2 === 0) c.push([cx - 5, cy], [cx + 5, cy]); else c.push([cx, cy - 5], [cx, cy + 5]);
        for (const [x, y] of c) { const i = Math.floor(x / T), j = Math.floor(y / T); if (i >= 0 && j >= 0 && i < N && j < N && hitTile(i, j, b.d, b.own)) b.dead = true; }
        if (b.dead) break;
        if (baseAlive && cx > 12 * T && cx < 14 * T && cy > 24 * T) { b.dead = true; baseAlive = false; boom(13 * T, 25 * T, true); over(); break; }
        for (const o of b.own === 'p' ? enemies : [P]) {
          if (!o || o.hp <= 0 || cx < o.x || cx > o.x + 2 * T || cy < o.y || cy > o.y + 2 * T) continue;
          b.dead = true;
          if (o.own === 'p') { if (o.shield <= 0) { boom(o.x + T, o.y + T, true); lives--; info(); if (lives <= 0) { o.hp = 0; over(); } else respawn(); } }
          else { o.hp--; if (o.hp <= 0) killEnemy(o); else boom(cx, cy, false); }
          break;
        }
        if (b.dead) break;
        for (const o of bullets) if (o !== b && !o.dead && o.own !== b.own && Math.abs(o.x - b.x) < 6 && Math.abs(o.y - b.y) < 6) { o.dead = b.dead = true; boom(cx, cy, false); }
      }
    }
    bullets = bullets.filter(b => !b.dead);
  }
  function over() { state = 'over'; best('tanki', score); info(); }
  function spawnEnemy() {
    const n = 20 - toSpawn, kind = n % 5 === 4 ? 'armor' : n % 4 === 3 ? 'fast' : 'norm';
    for (let k = 0; k < 3; k++) {
      const sx = SX[(n + k) % 3]; if (!free(sx, 0, null)) continue;
      const e = newTank(sx, 0, 2, 'e', kind); e.ai = 0.3; enemies.push(e); toSpawn--; return true;
    }
    return false;
  }
  function think(e, dt) {
    e.ai -= dt;
    if (e.ai <= 0 || !e.moving) {
      const r = Math.random();
      const toBase = e.x + T < 13 * T - 4 ? 1 : e.x + T > 13 * T + 4 ? 3 : 2;
      e.d2 = r < .42 ? 2 : r < .62 ? toBase : r < .8 ? (Math.random() < .5 ? 1 : 3) : (Math.random() * 4 | 0);
      e.ai = 0.5 + Math.random() * 1.6;
    }
    e.moving = move(e, e.d2 ?? 2, dt);
    if (!e.moving) e.ai = 0;
    const al = Math.abs((e.x + T) - (P.x + T)) < T && DY[e.d] === (P.y > e.y ? 1 : -1) || Math.abs((e.x + T) - 13 * T) < T && e.d === 2;
    if (e.cd <= 0 && (al || Math.random() < dt * .8)) fire(e);
  }
  function update(dt) {
    tNow += dt;
    if (state !== 'run') return;
    for (const t of [P, ...enemies]) { t.cd = Math.max(0, t.cd - dt); t.shield = Math.max(0, t.shield - dt); }
    if (order.length) move(P, order[order.length - 1], dt); else P.moving = false;
    spawnT -= dt; if (toSpawn > 0 && enemies.filter(e => e.hp > 0).length < 4 && spawnT <= 0) { if (spawnEnemy()) { spawnT = 2.2; info(); } else spawnT = .4; }
    enemies.forEach(e => e.hp > 0 && think(e, dt));
    stepBullets(dt);
    enemies = enemies.filter(e => e.hp > 0);
    fx.forEach(f => f.t += dt); fx = fx.filter(f => f.t < (f.big ? .5 : .25));
    if (state === 'run' && toSpawn === 0 && enemies.length === 0) { state = 'win'; score += 500; best('tanki', score); info(); }
  }
  // ── rysowanie ──
  function tile(i, j, t) {
    const x = i * T, y = j * T;
    if (t === 1) {
      const g = ctx.createLinearGradient(x, y, x + T, y + T); g.addColorStop(0, '#ffb25c'); g.addColorStop(1, '#c4620f'); ctx.fillStyle = g; ctx.fillRect(x + .5, y + .5, T - 1, T - 1);
      ctx.fillStyle = '#ffffff30'; ctx.fillRect(x + 1, y + 1, T - 2, 3); ctx.strokeStyle = '#6a3205'; ctx.lineWidth = 1; ctx.strokeRect(x + .5, y + .5, T - 1, T - 1);
    } else if (t === 2) {
      const g = ctx.createLinearGradient(x, y, x + T, y + T); g.addColorStop(0, '#5a6a78'); g.addColorStop(1, '#2a323a'); ctx.fillStyle = g; ctx.fillRect(x + .5, y + .5, T - 1, T - 1);
      ctx.strokeStyle = '#8fdcff'; ctx.lineWidth = 1; ctx.strokeRect(x + 1.5, y + 1.5, T - 3, T - 3); ctx.fillStyle = '#ffffff35'; ctx.fillRect(x + 3, y + 3, T - 6, 2);
    } else if (t === 3) {
      ctx.fillStyle = '#0d2a3a'; ctx.fillRect(x, y, T, T); ctx.strokeStyle = '#3ec3f2'; ctx.lineWidth = 1.5; ctx.beginPath();
      const o = Math.sin(tNow * 2 + i) * 2; ctx.moveTo(x, y + 5 + o); ctx.quadraticCurveTo(x + 4, y + 1 + o, x + 8, y + 5 + o); ctx.quadraticCurveTo(x + 12, y + 9 + o, x + 16, y + 5 + o);
      ctx.moveTo(x, y + 12 - o); ctx.quadraticCurveTo(x + 4, y + 8 - o, x + 8, y + 12 - o); ctx.quadraticCurveTo(x + 12, y + 16 - o, x + 16, y + 12 - o); ctx.stroke();
    } else if (t === 4) {
      ctx.fillStyle = '#1c7a4acc'; ctx.fillRect(x, y, T, T); ctx.fillStyle = '#5fd07a99'; ctx.beginPath(); ctx.arc(x + 4, y + 4, 3, 0, 7); ctx.arc(x + 12, y + 8, 3.5, 0, 7); ctx.arc(x + 5, y + 12, 3, 0, 7); ctx.fill();
    }
  }
  function drawTank(t) {
    if (t.hp <= 0) return;
    const cx = t.x + T, cy = t.y + T, pl = t.own === 'p';
    const col = pl ? '#f08a24' : t.kind === 'armor' ? ['#ff5a4a', '#ff9a3c', '#ffd36b'][3 - t.hp] || '#ff5a4a' : t.kind === 'fast' ? '#bfeaff' : '#5fd7ff';
    ctx.save(); ctx.translate(cx, cy); ctx.rotate(t.d * Math.PI / 2);
    const ph = t.moving ? Math.floor(tNow * 14) % 2 : 0;
    ctx.fillStyle = '#17171b'; ctx.fillRect(-15, -15, 7, 30); ctx.fillRect(8, -15, 7, 30);
    ctx.fillStyle = '#4a4a55'; for (let k = -15 + ph * 3; k < 15; k += 6) { ctx.fillRect(-15, k, 7, 1.5); ctx.fillRect(8, k, 7, 1.5); }
    ctx.shadowColor = col; ctx.shadowBlur = 8;
    const g = ctx.createLinearGradient(-9, -12, 9, 12); g.addColorStop(0, '#4a4a55'); g.addColorStop(1, '#222228'); ctx.fillStyle = g; ctx.strokeStyle = col; ctx.lineWidth = 2;
    rr(ctx, -9, -12, 18, 24, 4); ctx.fill(); ctx.stroke();
    ctx.fillStyle = col; ctx.fillRect(-2.5, -18, 5, 14); ctx.beginPath(); ctx.arc(0, 0, 6.5, 0, 7); ctx.fill(); ctx.shadowBlur = 0;
    ctx.fillStyle = '#ffffff55'; ctx.beginPath(); ctx.arc(-1.5, -1.5, 2.2, 0, 7); ctx.fill();
    ctx.restore();
    if (pl) drawBust(ctx, cx - 11, cy - 15, 22);
    if (t.shield > 0) { ctx.strokeStyle = '#8fdcff'; ctx.shadowColor = '#8fdcff'; ctx.shadowBlur = 10; ctx.lineWidth = 2; ctx.setLineDash([5, 4]); ctx.beginPath(); ctx.arc(cx, cy, 21, tNow * 3, tNow * 3 + 7); ctx.stroke(); ctx.setLineDash([]); ctx.shadowBlur = 0; }
  }
  function draw() {
    arena(ctx, W, H);
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) { const t = G[j][i]; if (t && t !== 4) tile(i, j, t); }
    const em = spr('emblem');
    ctx.save(); ctx.shadowColor = '#f08a24'; ctx.shadowBlur = baseAlive ? 16 : 0; ctx.fillStyle = '#16161acc'; ctx.fillRect(12 * T, 24 * T, 2 * T, 2 * T); ctx.strokeStyle = baseAlive ? '#f08a24' : '#555'; ctx.lineWidth = 2; ctx.strokeRect(12 * T + 1, 24 * T + 1, 2 * T - 2, 2 * T - 2);
    if (em) { ctx.globalAlpha = baseAlive ? 1 : .3; const h = 26, w = h * em.width / em.height; ctx.drawImage(em, 13 * T - w / 2, 25 * T - h / 2, w, h); } ctx.restore();
    if (!baseAlive) { ctx.strokeStyle = '#e5484d'; ctx.lineWidth = 3; ctx.beginPath(); ctx.moveTo(12 * T + 6, 24 * T + 6); ctx.lineTo(14 * T - 6, 26 * T - 6); ctx.moveTo(14 * T - 6, 24 * T + 6); ctx.lineTo(12 * T + 6, 26 * T - 6); ctx.stroke(); }
    enemies.forEach(drawTank); if (state !== 'over' || lives > 0) drawTank(P);
    ctx.fillStyle = '#bfeaff'; ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 8;
    bullets.forEach(b => { ctx.fillStyle = b.own === 'p' ? '#ffcf8a' : '#bfeaff'; ctx.shadowColor = b.own === 'p' ? '#f08a24' : '#5fd7ff'; ctx.fillRect(b.x, b.y, 6, 6); }); ctx.shadowBlur = 0;
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) if (G[j][i] === 4) tile(i, j, 4);
    for (const f of fx) { const k = f.t / (f.big ? .5 : .25), r = (f.big ? 26 : 9) * (.4 + k); ctx.globalAlpha = 1 - k; ctx.fillStyle = '#ffcf8a'; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 14; ctx.beginPath(); ctx.arc(f.x, f.y, r, 0, 7); ctx.fill(); ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(f.x, f.y, r * .45, 0, 7); ctx.fill(); ctx.globalAlpha = 1; ctx.shadowBlur = 0; }
    if (state === 'ready') overlay(ctx, W, H, tr('Tanki', 'Tanks') + ' · ' + tr('poziom ', 'level ') + (level + 1), tr('Strzałki/WASD – jazda, spacja – ogień', 'Arrows/WASD move, space fires'));
    if (state === 'win') overlay(ctx, W, H, tr('Poziom ukończony!', 'Level cleared!'), tr('Dalej: ', 'Next: ') + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  function go() { if (state === 'ready') state = 'run'; else if (state === 'win') { level++; start(); state = 'run'; } else if (state === 'over') { fresh(); state = 'run'; } }
  tNow = 0;
  const stopLoop = loop(dt => { update(dt); draw(); });
  const MAP = { ArrowUp: 0, w: 0, ArrowRight: 1, d: 1, ArrowDown: 2, s: 2, ArrowLeft: 3, a: 3 };
  const off = onKeys(e => {
    if (e.key in MAP) { if (state !== 'run') go(); if (!e.repeat) press(MAP[e.key], true); }
    else if (e.key === ' ') { if (state === 'run') fire(P); else go(); } else return false;
  });
  const up = e => { if (e.key in MAP) press(MAP[e.key], false); };
  addEventListener('keyup', up);
  cb.c.onpointerdown = () => { if (state !== 'run') go(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Tanki', 'Tanks'), tr('Broń bazy z logo Paker i zniszcz 20 wrogich czołgów. Cegły można zburzyć, stal nie, przez wodę nie przejedziesz, a w lesie możesz się ukryć. Sterowanie: strzałki lub WASD, spacja – ogień; na telefonie przyciski pod planszą.', 'Defend the Paker base and destroy 20 enemy tanks. Bricks break, steel does not, water blocks you and forests hide you. Arrows or WASD to move, space to fire; on a phone use the buttons below.'), [['OK']])));
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); removeEventListener('keyup', up); } };
}
