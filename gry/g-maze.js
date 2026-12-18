'use strict';
// ── Labirynt 3D ── strzelanka z widokiem z pierwszej osoby (raycasting jak w grach z lat 90.)
// Każdy poziom to losowy magazyn: pokoje połączone korytarzami, zbuntowane roboty,
// karta dostępu w najdalszym pokoju i drzwi wyjścia, które otwiera dopiero ta karta.
function maze3d() {
  const W = 640, H = 360, HALF = H / 2, TS = 64, N = 33, FOV = 0.66;
  const EXIT = 9;
  // ── sterowanie ──
  const held = new Set();
  let trigger = false;
  const mk = (label, k) => {
    const b = el('button', 'btn pad', label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } held.add(k); };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => held.delete(k);
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const fireBtn = el('button', 'btn pad primary', '✦');
  fireBtn.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } trigger = true; };
  fireBtn.onpointerup = fireBtn.onpointerleave = fireBtn.onpointercancel = () => trigger = false;
  fireBtn.oncontextmenu = e => e.preventDefault();
  const useBtn = el('button', 'btn pad', '✋︎');
  useBtn.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } use(); };
  useBtn.oncontextmenu = e => e.preventDefault();
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'f'), mk('▼', 'b'), mk('▶', 'r'), fireBtn, useBtn]);
  cb.c.style.imageRendering = 'pixelated';
  const ctx = cb.ctx, img = ctx.createImageData(W, H), buf = new Uint32Array(img.data.buffer), zbuf = new Float32Array(W);

  // ── tekstury (rysowane raz, 64×64) ──
  function tex(draw) { const c = document.createElement('canvas'); c.width = c.height = TS; const g = c.getContext('2d'); draw(g); return new Uint32Array(g.getImageData(0, 0, TS, TS).data.buffer); }
  function lin(g, a, b, x0 = 0, y0 = 0, x1 = 64, y1 = 64) { const q = g.createLinearGradient(x0, y0, x1, y1); q.addColorStop(0, a); q.addColorStop(1, b); return q; }
  function metal(g) {
    g.fillStyle = lin(g, '#41414c', '#24242b'); g.fillRect(0, 0, 64, 64);
    g.fillStyle = '#18181d'; g.fillRect(0, 0, 64, 2); g.fillRect(0, 0, 2, 64); g.fillRect(31, 0, 2, 64);
    g.fillStyle = '#ffffff14'; g.fillRect(2, 2, 29, 2); g.fillRect(33, 2, 29, 2);
    g.fillStyle = '#5c5c69'; for (const [x, y] of [[6, 7], [26, 7], [38, 7], [58, 7], [6, 57], [26, 57], [38, 57], [58, 57]]) { g.beginPath(); g.arc(x, y, 1.8, 0, 7); g.fill(); }
    g.fillStyle = '#f08a2440'; g.fillRect(0, 38, 64, 9); g.fillStyle = '#f08a24'; g.fillRect(0, 41, 64, 3); g.fillStyle = '#ffd2a3'; g.fillRect(0, 42, 64, 1);
  }
  function brick(g) {
    g.fillStyle = '#4a2208'; g.fillRect(0, 0, 64, 64);
    let s = 7; const r = () => (s = (s * 9301 + 49297) % 233280) / 233280;
    for (let row = 0; row < 4; row++) for (let bx = -32; bx < 64; bx += 32) {
      const x = bx + (row % 2 ? 16 : 0) + 1, y = row * 16 + 1, k = r() * .25;
      g.fillStyle = lin(g, k > .12 ? '#e89448' : '#e08a3c', k > .18 ? '#8f430c' : '#a24f10', x, y, x + 30, y + 14); g.fillRect(x, y, 30, 14);
      g.fillStyle = '#ffffff28'; g.fillRect(x, y, 30, 2); g.fillStyle = '#00000030'; g.fillRect(x, y + 12, 30, 2);
    }
  }
  function crate(g) {
    g.fillStyle = '#2a1d12'; g.fillRect(0, 0, 64, 64);
    for (const [x, y] of [[0, 0], [32, 0], [0, 32], [32, 32]]) {
      g.fillStyle = lin(g, '#c8823c', '#8a5222', x, y, x + 32, y + 32); g.fillRect(x + 1, y + 1, 30, 30);
      g.strokeStyle = '#5b3410'; g.lineWidth = 3; g.strokeRect(x + 2.5, y + 2.5, 27, 27);
      g.lineWidth = 3; g.beginPath(); g.moveTo(x + 4, y + 4); g.lineTo(x + 28, y + 28); g.stroke();
      g.fillStyle = '#ffffff1c'; g.fillRect(x + 1, y + 1, 30, 2);
    }
  }
  function hazard(g, y, h) { g.save(); g.beginPath(); g.rect(0, y, 64, h); g.clip(); g.fillStyle = '#16161a'; g.fillRect(0, y, 64, h); g.fillStyle = '#f0a024'; for (let x = -64; x < 64; x += 12) { g.beginPath(); g.moveTo(x, y + h); g.lineTo(x + 6, y + h); g.lineTo(x + 6 + h, y); g.lineTo(x + h, y); g.fill(); } g.restore(); }
  const WT = [];
  WT[1] = tex(metal); WT[2] = tex(brick); WT[3] = tex(crate);
  const poster = () => tex(g => {
    metal(g); g.fillStyle = '#121216'; rr(g, 12, 6, 40, 30, 4); g.fill(); g.strokeStyle = '#f08a24'; g.lineWidth = 1.5; g.stroke();
    const em = spr('emblem'); if (em) { const h = 26, w = h * em.width / em.height; g.drawImage(em, 32 - w / 2, 8, w, h); }
    else { g.strokeStyle = '#ffd2a3'; g.lineWidth = 2; g.beginPath(); g.arc(32, 21, 8, 0, 7); g.stroke(); }
  });
  WT[4] = poster();
  WT[5] = tex(g => {
    metal(g); g.fillStyle = '#0b2530'; g.fillRect(10, 8, 44, 26); g.strokeStyle = '#3ec3f2'; g.lineWidth = 1; g.strokeRect(10.5, 8.5, 43, 25);
    g.fillStyle = '#3ec3f2'; for (let i = 0; i < 5; i++) g.fillRect(14, 12 + i * 4, 8 + (i * 13 % 26), 2); g.fillStyle = '#e5484d'; g.fillRect(46, 12, 4, 4);
  });
  WT[6] = tex(g => { g.fillStyle = lin(g, '#5a606b', '#2c3038', 0, 0, 64, 0); g.fillRect(0, 0, 64, 64); g.fillStyle = '#ffffff22'; g.fillRect(14, 0, 4, 64); hazard(g, 0, 10); hazard(g, 52, 12); });
  function door(open) {
    return tex(g => {
      g.fillStyle = lin(g, '#4a4a55', '#24242b'); g.fillRect(0, 0, 64, 64);
      const col = open ? '#4ade80' : '#e5484d';
      g.fillStyle = open ? '#ffd2a3' : '#101014'; g.fillRect(8, 14, 48, 50);
      const gap = open ? 9 : 0;
      g.fillStyle = lin(g, '#3a3a44', '#1e1e24'); g.fillRect(8, 14, 24 - gap, 50); g.fillRect(32 + gap, 14, 24 - gap, 50);
      g.fillStyle = '#ffffff18'; g.fillRect(8, 14, 24 - gap, 2); g.fillRect(32 + gap, 14, 24 - gap, 2);
      g.fillStyle = col + '55'; g.fillRect(4, 2, 56, 10); g.fillStyle = col; g.fillRect(8, 5, 48, 4);
      g.fillStyle = col; g.beginPath(); g.moveTo(24, 38); g.lineTo(40, 38); g.lineTo(40, 33); g.lineTo(48, 41); g.lineTo(40, 49); g.lineTo(40, 44); g.lineTo(24, 44); g.fill();
      if (!open) { g.fillStyle = '#f08a24'; g.fillRect(14, 24, 8, 6); g.fillStyle = '#16161a'; g.fillRect(16, 26, 4, 2); }
    });
  }
  const DOOR_LOCK = door(false), DOOR_OPEN = door(true);
  const FLOOR = tex(g => {
    g.fillStyle = '#1e1e24'; g.fillRect(0, 0, 64, 64); g.fillStyle = '#26262e'; g.fillRect(2, 2, 28, 28); g.fillRect(34, 34, 28, 28);
    g.fillStyle = '#121216'; g.fillRect(0, 0, 64, 1); g.fillRect(0, 0, 1, 64); g.fillRect(0, 32, 64, 1); g.fillRect(32, 0, 1, 64);
    g.fillStyle = '#f08a2430'; g.fillRect(0, 63, 64, 1); g.fillRect(63, 0, 1, 64);
  });
  const CEIL = tex(g => { g.fillStyle = '#17171c'; g.fillRect(0, 0, 64, 64); g.fillStyle = '#202027'; g.fillRect(3, 3, 58, 58); g.fillStyle = '#0e0e11'; g.fillRect(0, 31, 64, 2); });
  const CEIL_L = tex(g => { g.fillStyle = '#17171c'; g.fillRect(0, 0, 64, 64); g.fillStyle = '#ffd2a355'; g.fillRect(10, 18, 44, 28); g.fillStyle = '#fff3e0'; g.fillRect(14, 22, 36, 20); g.fillStyle = '#ffd2a3'; g.fillRect(14, 31, 36, 2); });

  // ── duszki (przezroczyste tło) ──
  function bot(kind, frame) {
    return tex(g => {
      const step = frame === 1 ? 3 : 0, eye = '#ff4a5a';
      g.save();
      if (frame === 4) { // wrak
        g.fillStyle = '#2c2c34'; g.beginPath(); g.ellipse(32, 58, 22, 6, 0, 0, 7); g.fill();
        g.fillStyle = '#3e3e48'; g.fillRect(18, 48, 14, 10); g.fillRect(34, 50, 12, 8); g.fillStyle = '#5a1a1f'; g.fillRect(24, 52, 6, 3);
        g.fillStyle = '#ffcf8a'; g.fillRect(40, 47, 2, 2); g.fillRect(22, 45, 2, 2); g.restore(); return;
      }
      if (kind === 'drone') {
        g.fillStyle = '#00000055'; g.beginPath(); g.ellipse(32, 60, 10, 3, 0, 0, 7); g.fill();
        g.strokeStyle = '#9aa0ad'; g.lineWidth = 2; g.beginPath(); g.moveTo(32, 12); g.lineTo(32, 6); g.stroke();
        g.fillStyle = '#c8ccd6'; const rw = frame === 1 ? 8 : 18; g.fillRect(32 - rw, 4, rw * 2, 3);
        const q = g.createRadialGradient(27, 22, 3, 32, 28, 17); q.addColorStop(0, '#6a6e7c'); q.addColorStop(1, '#1d1e24');
        g.fillStyle = q; g.beginPath(); g.arc(32, 28, 16, 0, 7); g.fill(); g.strokeStyle = eye; g.lineWidth = 1.5; g.stroke();
        g.shadowColor = eye; g.shadowBlur = 8; g.fillStyle = eye; g.beginPath(); g.arc(32, 29, 6, 0, 7); g.fill(); g.shadowBlur = 0;
        g.fillStyle = '#fff'; g.beginPath(); g.arc(30, 27, 2, 0, 7); g.fill();
        g.fillStyle = '#5fd7ff'; g.fillRect(22, 44, 4, 4); g.fillRect(38, 44, 4, 4);
      } else if (kind === 'guard') {
        g.fillStyle = '#00000055'; g.beginPath(); g.ellipse(32, 62, 14, 3, 0, 0, 7); g.fill();
        g.fillStyle = '#2a2b33'; g.fillRect(23, 44 - step, 7, 19 + step); g.fillRect(34, 44 + step - 3, 7, 22 - step);
        g.fillStyle = lin(g, '#5a5e6b', '#2a2b33', 20, 22, 44, 46); rr(g, 19, 22, 26, 24, 5); g.fill(); g.strokeStyle = eye + 'aa'; g.lineWidth = 1; g.stroke();
        g.fillStyle = eye; g.fillRect(27, 30, 10, 3);
        g.fillStyle = '#41444f'; rr(g, 23, 6, 18, 15, 4); g.fill();
        g.shadowColor = eye; g.shadowBlur = 6; g.fillStyle = eye; g.fillRect(25, 11, 14, 4); g.shadowBlur = 0;
        g.fillStyle = '#2a2b33'; g.fillRect(12, 24, 7, 16); g.fillRect(45, 24, 7, 14);
        g.fillStyle = '#16161a'; g.fillRect(44, 34, 10, 6); g.fillRect(48, 30, 4, 12);
        if (frame === 2) { g.shadowColor = eye; g.shadowBlur = 10; g.fillStyle = '#ffcfd2'; g.beginPath(); g.arc(49, 44, 5, 0, 7); g.fill(); }
      } else { // heavy
        g.fillStyle = '#00000066'; g.beginPath(); g.ellipse(32, 62, 24, 3, 0, 0, 7); g.fill();
        g.fillStyle = '#18181d'; g.fillRect(10, 52, 44, 11); g.fillStyle = '#3a3a44'; for (let x = 12 + step; x < 54; x += 6) g.fillRect(x, 54, 3, 7);
        g.fillStyle = lin(g, '#6b5050', '#2a2228', 10, 16, 54, 52); rr(g, 12, 18, 40, 34, 6); g.fill(); g.strokeStyle = eye; g.lineWidth = 1.5; g.stroke();
        hazard(g, 44, 6);
        g.shadowColor = eye; g.shadowBlur = 8; g.fillStyle = eye; g.fillRect(20, 26, 24, 5); g.shadowBlur = 0;
        g.fillStyle = '#2a2b33'; g.fillRect(2, 22, 10, 22); g.fillRect(52, 22, 10, 22);
        g.fillStyle = '#16161a'; g.fillRect(4, 40, 6, 10); g.fillRect(54, 40, 6, 10);
        if (frame === 2) { g.shadowColor = eye; g.shadowBlur = 10; g.fillStyle = '#ffcfd2'; g.beginPath(); g.arc(7, 52, 5, 0, 7); g.arc(57, 52, 5, 0, 7); g.fill(); }
      }
      g.restore();
      if (frame === 3) { g.globalCompositeOperation = 'source-atop'; g.fillStyle = '#ffffffaa'; g.fillRect(0, 0, 64, 64); }
    });
  }
  const BOT = {};
  for (const k of ['drone', 'guard', 'heavy']) BOT[k] = [0, 1, 2, 3, 4].map(f => bot(k, f));
  const SPR = {
    hp: tex(g => { g.fillStyle = '#00000055'; g.beginPath(); g.ellipse(32, 61, 14, 3, 0, 0, 7); g.fill(); g.fillStyle = lin(g, '#f4f4f6', '#b8b8c0', 18, 38, 46, 60); rr(g, 18, 38, 28, 22, 4); g.fill(); g.fillStyle = '#e5484d'; g.fillRect(29, 41, 6, 16); g.fillRect(24, 46, 16, 6); }),
    ammo: tex(g => { g.fillStyle = '#00000055'; g.beginPath(); g.ellipse(32, 61, 13, 3, 0, 0, 7); g.fill(); g.fillStyle = '#16161a'; rr(g, 22, 34, 20, 27, 3); g.fill(); g.fillStyle = '#5fd7ff'; g.shadowColor = '#5fd7ff'; g.shadowBlur = 6; g.fillRect(25, 40, 14, 18); g.shadowBlur = 0; g.fillStyle = '#9aa0ad'; g.fillRect(27, 30, 10, 4); g.fillStyle = '#16161a'; g.fillRect(25, 46, 14, 2); g.fillRect(25, 52, 14, 2); }),
    key: tex(g => { g.shadowColor = '#f08a24'; g.shadowBlur = 12; g.fillStyle = '#f08a24'; rr(g, 16, 22, 32, 22, 4); g.fill(); g.shadowBlur = 0; g.fillStyle = '#ffd2a3'; g.fillRect(20, 27, 10, 8); g.fillStyle = '#16161a'; g.fillRect(34, 27, 10, 2); g.fillRect(34, 31, 8, 2); g.fillRect(20, 38, 24, 2); }),
    bolt: tex(g => { const q = g.createRadialGradient(32, 32, 1, 32, 32, 30); q.addColorStop(0, '#ffffff'); q.addColorStop(.25, '#ff8a92'); q.addColorStop(.6, '#e5484d88'); q.addColorStop(1, '#e5484d00'); g.fillStyle = q; g.fillRect(0, 0, 64, 64); }),
    spark: tex(g => { const q = g.createRadialGradient(32, 32, 1, 32, 32, 30); q.addColorStop(0, '#ffffff'); q.addColorStop(.3, '#ffcf8a'); q.addColorStop(.7, '#f08a2488'); q.addColorStop(1, '#f08a2400'); g.fillStyle = q; g.fillRect(0, 0, 64, 64); g.strokeStyle = '#fff'; g.lineWidth = 2; g.beginPath(); for (let i = 0; i < 6; i++) { const a = i * 1.047; g.moveTo(32, 32); g.lineTo(32 + Math.cos(a) * 26, 32 + Math.sin(a) * 26); } g.stroke(); })
  };
  const KIND = {
    drone: { hp: 2, sp: 1.9, r: .24, scale: .5, z: .28, melee: 7, score: 100 },
    guard: { hp: 3, sp: 1.15, r: .28, scale: .82, z: 0, shoot: 1.7, dmg: 9, score: 150 },
    heavy: { hp: 8, sp: .75, r: .34, scale: 1, z: 0, shoot: 2.3, dmg: 12, burst: 3, score: 400 }
  };

  // ── stan gry ──
  let map, seen, rooms, P, enemies, items, bolts, fx, level, score, lives, state, hasKey, runSeed, distF, distCell, msg, flash, fireAnim, walk, tNow = 0, noAmmoT = 0;
  const solid = (x, y) => { const i = Math.floor(x), j = Math.floor(y); return i < 0 || j < 0 || i >= N || j >= N || map[j * N + i] > 0; };
  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function bfs(sx, sy) {
    const d = new Int16Array(N * N).fill(-1), q = [sy * N + sx]; d[q[0]] = 0;
    for (let h = 0; h < q.length; h++) {
      const c = q[h], x = c % N, y = (c / N) | 0;
      for (const [ax, ay] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const nx = x + ax, ny = y + ay, n = ny * N + nx; if (nx >= 0 && ny >= 0 && nx < N && ny < N && map[n] === 0 && d[n] < 0) { d[n] = d[c] + 1; q.push(n); } }
    }
    return d;
  }
  function gen(lv) {
    const R = rng(runSeed + lv * 7919), theme = [1, 2, 3][lv % 3];
    map = new Uint8Array(N * N).fill(theme); seen = new Uint8Array(N * N); rooms = [];
    const want = Math.min(12, 6 + lv);
    for (let t = 0; t < 600 && rooms.length < want; t++) {
      const w = 3 + (R() * 5 | 0), h = 3 + (R() * 5 | 0), x = 1 + (R() * (N - w - 2) | 0), y = 1 + (R() * (N - h - 2) | 0);
      if (rooms.some(r => x < r.x + r.w + 1 && x + w + 1 > r.x && y < r.y + r.h + 1 && y + h + 1 > r.y)) continue;
      rooms.push({ x, y, w, h, cx: x + (w >> 1), cy: y + (h >> 1) });
    }
    for (const r of rooms) for (let j = 0; j < r.h; j++) for (let i = 0; i < r.w; i++) map[(r.y + j) * N + r.x + i] = 0;
    const dig = (x, y) => { if (x > 0 && y > 0 && x < N - 1 && y < N - 1) map[y * N + x] = 0; };
    const corr = (a, b) => {
      let x = a.cx, y = a.cy; const hFirst = R() < .5;
      const goX = () => { while (x !== b.cx) { dig(x, y); x += Math.sign(b.cx - x); } }, goY = () => { while (y !== b.cy) { dig(x, y); y += Math.sign(b.cy - y); } };
      if (hFirst) { goX(); goY(); } else { goY(); goX(); } dig(x, y);
    };
    for (let i = 1; i < rooms.length; i++) {
      let best = 0, bd = 1e9; for (let j = 0; j < i; j++) { const d = Math.abs(rooms[i].cx - rooms[j].cx) + Math.abs(rooms[i].cy - rooms[j].cy); if (d < bd) { bd = d; best = j; } }
      corr(rooms[i], rooms[best]);
    }
    for (let k = 0; k < 2 && rooms.length > 3; k++) corr(rooms[R() * rooms.length | 0], rooms[R() * rooms.length | 0]);
    // najdalszy pokój = karta, najdalszy od karty = wyjście
    const r0 = rooms[0], d0 = bfs(r0.cx, r0.cy);
    const far = (d, skip) => { let b = null, bv = -1; rooms.forEach((r, i) => { if (!skip.includes(i) && d[r.cy * N + r.cx] > bv) { bv = d[r.cy * N + r.cx]; b = i; } }); return b; };
    const ki = rooms.length > 1 ? far(d0, [0]) : 0, kr = rooms[ki];
    const ei = rooms.length > 2 ? far(bfs(kr.cx, kr.cy), [0, ki]) : ki, er = rooms[ei];
    // ozdoby na ścianach
    for (let j = 1; j < N - 1; j++) for (let i = 1; i < N - 1; i++) {
      if (!map[j * N + i] || !(map[j * N + i - 1] === 0 || map[j * N + i + 1] === 0 || map[(j - 1) * N + i] === 0 || map[(j + 1) * N + i] === 0)) continue;
      const r = R(); if (r < .06) map[j * N + i] = 4; else if (r < .1) map[j * N + i] = 5;
    }
    // drzwi wyjścia na ścianie pokoju wyjścia
    const cand = [];
    for (let i = er.x; i < er.x + er.w; i++) cand.push([i, er.y - 1], [i, er.y + er.h]);
    for (let j = er.y; j < er.y + er.h; j++) cand.push([er.x - 1, j], [er.x + er.w, j]);
    const ok = cand.filter(([x, y]) => map[y * N + x] > 0);
    const [ex, ey] = ok.length ? ok[R() * ok.length | 0] : cand[0];
    map[ey * N + ex] = EXIT;
    // kolumny w dużych pokojach (osłona)
    rooms.forEach((r, i) => { if (i !== 0 && i !== ki && r.w >= 5 && r.h >= 5 && R() < .6) map[r.cy * N + r.cx] = 6; });
    // gracz
    const nb = rooms[1] || r0;
    P.x = r0.cx + .5; P.y = r0.cy + .5; P.a = Math.atan2(nb.cy - r0.cy, nb.cx - r0.cx);
    // przedmioty i roboty
    items = []; enemies = [];
    const taken = new Set([r0.cy * N + r0.cx]);
    const spot = r => { for (let t = 0; t < 40; t++) { const x = r.x + (R() * r.w | 0), y = r.y + (R() * r.h | 0), c = y * N + x; if (map[c] === 0 && !taken.has(c)) { taken.add(c); return [x + .5, y + .5]; } } return null; };
    const kp = map[kr.cy * N + kr.cx] === 0 && !taken.has(kr.cy * N + kr.cx) ? [kr.cx + .5, kr.cy + .5] : spot(kr);
    if (kp) { taken.add(Math.floor(kp[1]) * N + Math.floor(kp[0])); items.push({ x: kp[0], y: kp[1], t: 'key' }); }
    const count = Math.min(4 + lv * 2, 24), hc = lv >= 2 ? Math.min(.25, .06 * lv) : 0;
    let need = 0;
    for (let n = 0; n < count && rooms.length > 1; n++) {
      const r = rooms[1 + (R() * (rooms.length - 1) | 0)], p = spot(r); if (!p) continue;
      const q = R(), k = q < hc ? 'heavy' : q < hc + .42 ? 'drone' : 'guard';
      enemies.push({ x: p[0], y: p[1], k, hp: KIND[k].hp, awake: false, cd: 1, anim: R() * 4, hurt: 0, shot: 0, dead: false, moving: false });
      need += KIND[k].hp;
    }
    rooms.forEach((r, i) => { if (i && R() < .35) { const p = spot(r); if (p) items.push({ x: p[0], y: p[1], t: 'hp' }); } });
    let have = P.ammo; for (let t = 0; t < 60 && have < need * 2 + 8; t++) { const p = spot(rooms[R() * rooms.length | 0]); if (p) { items.push({ x: p[0], y: p[1], t: 'ammo' }); have += 12; } }
    distCell = -1;
  }

  function info() { $('#info').textContent = tr('Poziom ', 'Level ') + (level + 1) + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('labirynt', score); }
  function say(t, d = 2.6) { msg = { t, d }; }
  function fresh() { runSeed = (Math.random() * 1e9) | 0; level = 0; score = 0; lives = 3; P = { x: 0, y: 0, a: 0, hp: 100, ammo: 24 }; start(); }
  function start() { hasKey = false; bolts = []; fx = []; msg = null; flash = 0; fireAnim = 0; walk = 0; held.clear(); trigger = false; gen(level); state = 'ready'; info(); }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'win') { level++; P.hp = Math.max(P.hp, 60); start(); state = 'run'; }
    else if (state === 'dead') { P.hp = 100; P.ammo = Math.max(P.ammo, 24); start(); state = 'run'; }
    else if (state === 'over') { fresh(); state = 'run'; }
    if (state === 'run' && level >= 0) say(tr('Znajdź kartę dostępu, potem drzwi wyjścia', 'Find the access card, then the exit door'), 3.2);
  }

  // ── ruch i walka ──
  function tryMove(o, mx, my, r) {
    let moved = false;
    if (mx && !solid(o.x + mx + Math.sign(mx) * r, o.y - r) && !solid(o.x + mx + Math.sign(mx) * r, o.y + r)) { o.x += mx; moved = true; }
    if (my && !solid(o.x - r, o.y + my + Math.sign(my) * r) && !solid(o.x + r, o.y + my + Math.sign(my) * r)) { o.y += my; moved = true; }
    return moved;
  }
  function clear(ax, ay, bx, by) {
    const d = Math.hypot(bx - ax, by - ay), n = Math.ceil(d / .1);
    for (let i = 1; i < n; i++) if (solid(ax + (bx - ax) * i / n, ay + (by - ay) * i / n)) return false;
    return true;
  }
  function hurtPlayer(n) {
    if (state !== 'run') return;
    P.hp -= n; flash = Math.min(.7, flash + .4);
    if (P.hp <= 0) { P.hp = 0; lives--; info(); state = lives > 0 ? 'dead' : 'over'; if (state === 'over') best('labirynt', score); document.pointerLockElement && document.exitPointerLock(); }
  }
  // rzut punktu świata na ekran (x ekranu i głębokość)
  function project(x, y) {
    const dx = Math.cos(P.a), dy = Math.sin(P.a), px = -dy * FOV, py = dx * FOV, rx = x - P.x, ry = y - P.y;
    const inv = 1 / (px * dy - dx * py), tx = inv * (dy * rx - dx * ry), ty = inv * (-py * rx + px * ry);
    return { sx: (W / 2) * (1 + tx / ty), ty };
  }
  function shoot() {
    if (P.ammo <= 0) { if (noAmmoT <= 0) { say(tr('Brak amunicji – szukaj niebieskich baterii', 'Out of ammo – look for blue cells'), 1.8); noAmmoT = 1.5; } P.cd = .3; return; }
    P.ammo--; P.cd = .26; fireAnim = 1;
    let hit = null, hd = zbuf[W / 2];
    for (const e of enemies) {
      if (e.dead) continue;
      const p = project(e.x, e.y); if (p.ty < .15 || p.ty >= hd) continue;
      const h = H / p.ty * KIND[e.k].scale, top = HALF + H / p.ty / 2 - KIND[e.k].z * H / p.ty - h;
      if (Math.abs(p.sx - W / 2) < Math.max(6, h * .3) && top < HALF + 20) { hit = e; hd = p.ty; }
    }
    for (const e of enemies) if (!e.dead && Math.hypot(e.x - P.x, e.y - P.y) < 7) e.awake = true;
    if (hit) {
      hit.hp--; hit.hurt = .12; hit.awake = true;
      fx.push({ x: hit.x - Math.cos(P.a) * .2, y: hit.y - Math.sin(P.a) * .2, z: KIND[hit.k].z + KIND[hit.k].scale * .45, t: 0, s: .35 });
      if (hit.hp <= 0) { hit.dead = true; score += KIND[hit.k].score; info(); fx.push({ x: hit.x, y: hit.y, z: .2, t: 0, s: .9 }); }
    } else {
      const d = Math.max(.2, zbuf[W / 2] - .08);
      fx.push({ x: P.x + Math.cos(P.a) * d, y: P.y + Math.sin(P.a) * d, z: .42, t: 0, s: .22 });
    }
  }
  function cellAhead(d) { return [Math.floor(P.x + Math.cos(P.a) * d), Math.floor(P.y + Math.sin(P.a) * d)]; }
  function atExit() { for (const d of [.6, 1, 1.4]) { const [i, j] = cellAhead(d); if (i >= 0 && j >= 0 && i < N && j < N) { if (map[j * N + i] === EXIT) return true; if (map[j * N + i]) return false; } } return false; }
  function use() {
    if (state !== 'run') return;
    if (atExit()) { if (hasKey) win(); else say(tr('Drzwi zamknięte – potrzebna karta dostępu', 'Locked – you need the access card')); }
    else say(tr('Tu nie ma czego użyć', 'Nothing to use here'), 1.2);
  }
  function win() {
    state = 'win'; const left = enemies.filter(e => !e.dead).length;
    score += 1000 + level * 250 + (left ? 0 : 500); best('labirynt', score); info();
    document.pointerLockElement && document.exitPointerLock();
  }
  function updateDist() {
    const c = Math.floor(P.y) * N + Math.floor(P.x); if (c === distCell) return;
    distCell = c; distF = bfs(Math.floor(P.x), Math.floor(P.y));
  }
  function think(e, dt) {
    const K = KIND[e.k], d = Math.hypot(P.x - e.x, P.y - e.y), los = d < 12 && clear(e.x, e.y, P.x, P.y);
    e.hurt = Math.max(0, e.hurt - dt); e.shot = Math.max(0, e.shot - dt);
    if (!e.awake) { if (los && d < 9) { e.awake = true; e.cd = .5 + Math.random() * .8; } else return; }
    const sp = K.sp * (1 + level * .04) * dt;
    let tx = null, ty = null;
    if (los && (K.melee ? d > .9 : d > 3.2)) { tx = P.x; ty = P.y; }
    else if (!los) {
      const ci = Math.floor(e.x), cj = Math.floor(e.y); let bv = distF[cj * N + ci];
      if (bv < 0) bv = 1e4;
      for (const [ax, ay] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const v = distF[(cj + ay) * N + ci + ax]; if (v >= 0 && v < bv) { bv = v; tx = ci + ax + .5; ty = cj + ay + .5; } }
      if (tx === null) { tx = ci + .5; ty = cj + .5; }
    }
    e.moving = false;
    if (tx !== null) {
      const vx = tx - e.x, vy = ty - e.y, l = Math.hypot(vx, vy);
      if (l > .02) e.moving = tryMove(e, vx / l * Math.min(sp, l), vy / l * Math.min(sp, l), K.r);
    }
    for (const o of enemies) if (o !== e && !o.dead) { const ox = e.x - o.x, oy = e.y - o.y, l = Math.hypot(ox, oy); if (l < .5 && l > .001) tryMove(e, ox / l * dt * .8, oy / l * dt * .8, K.r); }
    if (e.moving) e.anim += dt * 6;
    e.cd -= dt;
    if (K.melee) { if (d < 1.05 && e.cd <= 0) { hurtPlayer(K.melee + level); e.cd = .8; e.shot = .2; } }
    else if (los && d < 11 && e.cd <= 0) {
      const a = Math.atan2(P.y - e.y, P.x - e.x), n = K.burst || 1;
      for (let i = 0; i < n; i++) { const b = a + (i - (n - 1) / 2) * .13, sv = 5 + level * .15; bolts.push({ x: e.x + Math.cos(b) * .35, y: e.y + Math.sin(b) * .35, vx: Math.cos(b) * sv, vy: Math.sin(b) * sv, dmg: K.dmg + level, t: 0 }); }
      e.shot = .25; e.cd = K.shoot * (.7 + Math.random() * .6) / (1 + level * .05);
    }
  }
  function update(dt) {
    tNow += dt;
    fx.forEach(f => f.t += dt); fx = fx.filter(f => f.t < .25);
    flash = Math.max(0, flash - dt * 1.5); fireAnim = Math.max(0, fireAnim - dt * 6); noAmmoT -= dt;
    if (msg && (msg.d -= dt) <= 0) msg = null;
    if (state !== 'run') return;
    const TURN = 2.7, SPEED = 3.2;
    if (held.has('l')) P.a -= TURN * dt; if (held.has('r')) P.a += TURN * dt;
    const dx = Math.cos(P.a), dy = Math.sin(P.a);
    const f = (held.has('f') ? 1 : 0) - (held.has('b') ? 1 : 0), s = (held.has('sr') ? 1 : 0) - (held.has('sl') ? 1 : 0);
    let vx = dx * f - dy * s, vy = dy * f + dx * s; const l = Math.hypot(vx, vy);
    if (l) { vx /= l; vy /= l; if (tryMove(P, vx * SPEED * dt, vy * SPEED * dt, .22)) walk += dt * 9; if (hasKey && f > 0 && atExit()) { const [i, j] = cellAhead(.5); if (map[j * N + i] === EXIT) win(); } }
    P.cd = Math.max(0, (P.cd || 0) - dt);
    if (trigger && P.cd <= 0) shoot();
    for (const it of items) if (!it.got && Math.hypot(it.x - P.x, it.y - P.y) < .55) {
      if (it.t === 'hp') { if (P.hp >= 100) continue; P.hp = Math.min(100, P.hp + 25); say(tr('+25 zdrowia', '+25 health'), 1.2); }
      else if (it.t === 'ammo') { P.ammo += 12; say(tr('+12 amunicji', '+12 ammo'), 1.2); }
      else { hasKey = true; score += 200; info(); say(tr('Masz kartę! Teraz zielone drzwi wyjścia', 'Got the card! Now the green exit door'), 3.2); }
      it.got = true; flash = 0;
    }
    items = items.filter(i => !i.got);
    updateDist();
    enemies.forEach(e => e.dead || think(e, dt));
    for (const b of bolts) {
      b.t += dt; const st = 4;
      for (let k = 0; k < st && !b.dead; k++) {
        b.x += b.vx * dt / st; b.y += b.vy * dt / st;
        if (solid(b.x, b.y)) { b.dead = true; fx.push({ x: b.x - b.vx * .02, y: b.y - b.vy * .02, z: .4, t: 0, s: .2 }); }
        else if (Math.hypot(b.x - P.x, b.y - P.y) < .3) { b.dead = true; hurtPlayer(b.dmg); }
      }
      if (b.t > 4) b.dead = true;
    }
    bolts = bolts.filter(b => !b.dead);
  }

  // ── rysowanie ──
  function render() {
    const dx = Math.cos(P.a), dy = Math.sin(P.a), plx = -dy * FOV, ply = dx * FOV;
    const rx0 = dx - plx, ry0 = dy - ply, rx1 = dx + plx, ry1 = dy + ply;
    // podłoga i sufit
    for (let y = HALF + 1; y < H; y++) {
      const rd = HALF / (y - HALF), s = shadeOf(rd);
      const stx = rd * (rx1 - rx0) / W, sty = rd * (ry1 - ry0) / W;
      let fx = P.x + rd * rx0, fy = P.y + rd * ry0;
      const rowF = y * W, rowC = (H - 1 - y) * W;
      for (let x = 0; x < W; x++) {
        const cx = Math.floor(fx), cy = Math.floor(fy), t = (((fy - cy) * TS) & 63) * TS + (((fx - cx) * TS) & 63);
        buf[rowF + x] = sh(FLOOR[t], s);
        buf[rowC + x] = ((cx * 7 + cy * 13) % 5 === 0 && cx > 0 && cy > 0 && cx < N && cy < N && map[cy * N + cx] === 0) ? sh(CEIL_L[t], Math.min(256, s + 70)) : sh(CEIL[t], s);
        fx += stx; fy += sty;
      }
    }
    buf.fill(0xff121216, (HALF - 1) * W, (HALF + 1) * W);
    // ściany
    for (let x = 0; x < W; x++) {
      const cam = 2 * x / W - 1, rdx = dx + plx * cam, rdy = dy + ply * cam;
      let mx = Math.floor(P.x), my = Math.floor(P.y);
      const ddx = Math.abs(1 / rdx), ddy = Math.abs(1 / rdy);
      let stepX, stepY, sdx, sdy, side = 0;
      if (rdx < 0) { stepX = -1; sdx = (P.x - mx) * ddx; } else { stepX = 1; sdx = (mx + 1 - P.x) * ddx; }
      if (rdy < 0) { stepY = -1; sdy = (P.y - my) * ddy; } else { stepY = 1; sdy = (my + 1 - P.y) * ddy; }
      let cell = 0;
      for (let k = 0; k < 64; k++) {
        if (sdx < sdy) { sdx += ddx; mx += stepX; side = 0; } else { sdy += ddy; my += stepY; side = 1; }
        if (mx < 0 || my < 0 || mx >= N || my >= N) { cell = 1; break; }
        seen[my * N + mx] = 1;
        cell = map[my * N + mx]; if (cell) break;
      }
      const perp = Math.max(.05, side === 0 ? sdx - ddx : sdy - ddy);
      zbuf[x] = perp;
      const lh = H / perp, ds = HALF - lh / 2, y0 = Math.max(0, ds | 0), y1 = Math.min(H, (HALF + lh / 2) | 0);
      let wx = side === 0 ? P.y + perp * rdy : P.x + perp * rdx; wx -= Math.floor(wx);
      let tx = (wx * TS) | 0; if ((side === 0 && rdx > 0) || (side === 1 && rdy < 0)) tx = TS - 1 - tx;
      const T = cell === EXIT ? (hasKey ? DOOR_OPEN : DOOR_LOCK) : WT[cell] || WT[1];
      const s = (shadeOf(perp) * (side ? .78 : 1)) | 0, st = TS / lh;
      let tp = (y0 - ds) * st;
      for (let y = y0; y < y1; y++) { buf[y * W + x] = sh(T[((tp | 0) & 63) * TS + tx], s); tp += st; }
    }
    // duszki
    const list = [];
    for (const e of enemies) { const K = KIND[e.k]; list.push({ x: e.x, y: e.y, T: BOT[e.k][e.dead ? 4 : e.hurt > 0 ? 3 : e.shot > 0 ? 2 : (e.anim | 0) % 2], sc: e.dead ? .8 : K.scale, z: e.dead ? 0 : K.z + (e.k === 'drone' ? Math.sin(tNow * 3 + e.anim) * .04 : 0) }); }
    for (const it of items) list.push({ x: it.x, y: it.y, T: SPR[it.t], sc: it.t === 'key' ? .45 : .6, z: it.t === 'key' ? .25 + Math.sin(tNow * 3) * .05 : 0 });
    for (const b of bolts) list.push({ x: b.x, y: b.y, T: SPR.bolt, sc: .25, z: .38, glow: 1 });
    for (const f of fx) list.push({ x: f.x, y: f.y, T: SPR.spark, sc: f.s * (1 + f.t * 3), z: f.z - f.s * .5, glow: 1, near: .5 });
    list.forEach(o => o.d = (o.x - P.x) ** 2 + (o.y - P.y) ** 2); list.sort((a, b) => b.d - a.d);
    for (const o of list) {
      const p = project(o.x, o.y); if (p.ty < (o.near || .12)) continue;
      const lh = H / p.ty, h = lh * o.sc, bottom = HALF + lh / 2 - o.z * lh, top = bottom - h, x0 = p.sx - h / 2;
      const s = o.glow ? 256 : shadeOf(p.ty);
      const xa = Math.max(0, Math.ceil(x0)), xb = Math.min(W, Math.floor(x0 + h)), ya = Math.max(0, Math.ceil(top)), yb = Math.min(H, Math.floor(bottom));
      for (let x = xa; x < xb; x++) {
        if (p.ty >= zbuf[x]) continue;
        const tx = (((x - x0) * TS / h) | 0) & 63;
        for (let y = ya; y < yb; y++) {
          const c = o.T[((((y - top) * TS / h) | 0) & 63) * TS + tx];
          if ((c >>> 24) > 110) buf[y * W + x] = o.glow ? add(buf[y * W + x], c) : sh(c, s);
        }
      }
    }
    ctx.putImageData(img, 0, 0);
    drawGun(); hud();
    if (flash > 0) { ctx.fillStyle = `rgba(229,72,77,${flash * .5})`; ctx.fillRect(0, 0, W, H); }
    if (state === 'ready') overlay(ctx, W, H, tr('Labirynt 3D', 'Maze 3D') + ' · ' + tr('poziom ', 'level ') + (level + 1), TAP());
    if (state === 'win') overlay(ctx, W, H, tr('Poziom ukończony!', 'Level cleared!'), tr('Dalej: ', 'Next: ') + TAP());
    if (state === 'dead') overlay(ctx, W, H, tr('Zniszczony!', 'Destroyed!'), tr('Zostało żyć: ', 'Lives left: ') + lives + ' · ' + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  const shadeOf = d => Math.max(26, Math.min(256, (1.22 - d * .1) * 256)) | 0;
  function sh(c, s) { return (0xff000000 | ((((c >>> 16) & 255) * s >> 8) << 16) | ((((c >>> 8) & 255) * s >> 8) << 8) | ((c & 255) * s >> 8)) >>> 0; }
  function add(a, c) {
    const k = (c >>> 24) / 255;
    const r = Math.min(255, (a & 255) + (c & 255) * k), g = Math.min(255, ((a >>> 8) & 255) + ((c >>> 8) & 255) * k), b = Math.min(255, ((a >>> 16) & 255) + ((c >>> 16) & 255) * k);
    return (0xff000000 | (b << 16) | (g << 8) | r) >>> 0;
  }
  function drawGun() {
    if (state === 'over' || state === 'dead') return;
    const bx = Math.sin(walk) * 9, by = Math.abs(Math.cos(walk)) * 7 + fireAnim * 16, cx = W / 2 + 70 + bx, base = H + by;
    ctx.save();
    const mz = base - 168;
    if (fireAnim > .5) {
      const q = ctx.createRadialGradient(cx - 14, mz, 2, cx - 14, mz, 50); q.addColorStop(0, '#fff'); q.addColorStop(.3, '#ffcf8a'); q.addColorStop(1, '#f08a2400');
      ctx.fillStyle = q; ctx.beginPath(); ctx.arc(cx - 14, mz, 50, 0, 7); ctx.fill();
    }
    ctx.fillStyle = '#1b1b20'; ctx.beginPath(); ctx.moveTo(cx - 64, base); ctx.lineTo(cx - 40, base - 70); ctx.lineTo(cx + 14, base - 70); ctx.lineTo(cx + 46, base); ctx.fill();
    const g = ctx.createLinearGradient(cx - 50, 0, cx + 24, 0); g.addColorStop(0, '#62626e'); g.addColorStop(.5, '#3a3a44'); g.addColorStop(1, '#202026');
    ctx.fillStyle = g; rr(ctx, cx - 50, base - 126, 74, 66, 12); ctx.fill(); ctx.strokeStyle = '#0e0e11'; ctx.lineWidth = 2; ctx.stroke();
    const bg = ctx.createLinearGradient(cx - 30, 0, cx + 2, 0); bg.addColorStop(0, '#70707c'); bg.addColorStop(1, '#2a2a31');
    ctx.fillStyle = bg; rr(ctx, cx - 30, mz, 32, 50, 6); ctx.fill(); ctx.stroke();
    ctx.fillStyle = '#121216'; rr(ctx, cx - 24, mz - 4, 20, 10, 3); ctx.fill();
    ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 10; ctx.fillStyle = '#f08a24';
    ctx.fillRect(cx - 31, mz + 14, 34, 4); ctx.fillRect(cx - 31, mz + 30, 34, 4); ctx.fillRect(cx - 46, base - 100, 66, 4);
    ctx.fillStyle = `rgba(255,210,163,${.65 + Math.sin(tNow * 6) * .3})`; rr(ctx, cx - 36, base - 90, 44, 16, 6); ctx.fill();
    ctx.shadowBlur = 0; ctx.fillStyle = '#ffffff30'; ctx.fillRect(cx - 44, base - 122, 4, 54);
    ctx.restore();
  }
  function hud() {
    ctx.save(); ctx.font = '700 20px ' + FONT; ctx.textBaseline = 'middle';
    // celownik
    ctx.strokeStyle = '#ffd2a3cc'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(W / 2 - 9, HALF); ctx.lineTo(W / 2 - 3, HALF); ctx.moveTo(W / 2 + 3, HALF); ctx.lineTo(W / 2 + 9, HALF); ctx.moveTo(W / 2, HALF - 9); ctx.lineTo(W / 2, HALF - 3); ctx.moveTo(W / 2, HALF + 3); ctx.lineTo(W / 2, HALF + 9); ctx.stroke();
    // zdrowie
    ctx.fillStyle = '#0d0d10cc'; rr(ctx, 8, H - 40, 170, 32, 8); ctx.fill(); ctx.strokeStyle = '#f08a2488'; ctx.lineWidth = 1.5; ctx.stroke();
    ctx.fillStyle = '#e5484d'; ctx.fillRect(18, H - 29, 4, 12); ctx.fillRect(14, H - 25, 12, 4);
    ctx.fillStyle = '#2a2a31'; ctx.fillRect(34, H - 30, 90, 12); ctx.fillStyle = P.hp > 30 ? '#4ade80' : '#e5484d'; ctx.fillRect(34, H - 30, 90 * P.hp / 100, 12);
    ctx.fillStyle = '#f2f2f4'; ctx.fillText(Math.ceil(P.hp), 132, H - 23);
    // amunicja i karta
    ctx.fillStyle = '#0d0d10cc'; rr(ctx, W - 128, H - 40, 120, 32, 8); ctx.fill(); ctx.strokeStyle = '#f08a2488'; ctx.stroke();
    ctx.fillStyle = '#5fd7ff'; ctx.fillRect(W - 118, H - 32, 9, 17); ctx.fillStyle = '#9aa0ad'; ctx.fillRect(W - 116, H - 35, 5, 3);
    ctx.fillStyle = P.ammo ? '#f2f2f4' : '#e5484d'; ctx.fillText(P.ammo, W - 100, H - 23);
    if (hasKey) { ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 8; ctx.fillStyle = '#f08a24'; rr(ctx, W - 50, H - 33, 32, 19, 3); ctx.fill(); ctx.shadowBlur = 0; ctx.fillStyle = '#16161a'; ctx.fillRect(W - 44, H - 27, 12, 2); ctx.fillRect(W - 44, H - 22, 20, 2); }
    // mini mapa (tylko to, co już widziałeś)
    const S = 3, mx0 = W - N * S - 8, my0 = 8;
    ctx.fillStyle = '#0d0d10aa'; ctx.fillRect(mx0 - 3, my0 - 3, N * S + 6, N * S + 6);
    for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) {
      const c = j * N + i; if (!seen[c]) continue;
      ctx.fillStyle = map[c] === EXIT ? (hasKey ? '#4ade80' : '#e5484d') : map[c] ? '#f08a24aa' : '#ffffff22';
      ctx.fillRect(mx0 + i * S, my0 + j * S, S, S);
    }
    ctx.fillStyle = '#fff'; ctx.fillRect(mx0 + P.x * S - 1.5, my0 + P.y * S - 1.5, 3, 3);
    ctx.strokeStyle = '#fff'; ctx.lineWidth = 1; ctx.beginPath(); ctx.moveTo(mx0 + P.x * S, my0 + P.y * S); ctx.lineTo(mx0 + (P.x + Math.cos(P.a) * 2) * S, my0 + (P.y + Math.sin(P.a) * 2) * S); ctx.stroke();
    // komunikat
    if (msg && state === 'run') {
      ctx.font = '600 17px ' + FONT; ctx.textAlign = 'center'; const w = ctx.measureText(msg.t).width + 28;
      ctx.globalAlpha = Math.min(1, msg.d * 2); ctx.fillStyle = '#0d0d10cc'; rr(ctx, W / 2 - w / 2, 14, w, 30, 8); ctx.fill(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(msg.t, W / 2, 30);
    }
    ctx.restore();
  }

  // ── klawiatura, mysz, dotyk ──
  const KEYS = { arrowup: 'f', w: 'f', arrowdown: 'b', s: 'b', arrowleft: 'l', arrowright: 'r', q: 'l', a: 'sl', d: 'sr' };
  const off = onKeys(e => {
    const k = e.key.length === 1 ? e.key.toLowerCase() : e.key.toLowerCase();
    if (k in KEYS) { if (state !== 'run') go(); else held.add(KEYS[k]); }
    else if (k === ' ') { if (state !== 'run') go(); else trigger = true; }
    else if (k === 'e' || k === 'enter') { if (state !== 'run') go(); else use(); }
    else return false;
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) held.delete(KEYS[k]); if (k === ' ') trigger = false; };
  const blur = () => { held.clear(); trigger = false; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  const c = cb.c; let drag = null;
  c.onpointerdown = e => {
    if (state !== 'run') { go(); if (e.pointerType === 'mouse' && matchMedia('(pointer:fine)').matches) c.requestPointerLock?.(); return; }
    if (e.pointerType === 'mouse') { if (document.pointerLockElement !== c && matchMedia('(pointer:fine)').matches) c.requestPointerLock?.(); else trigger = true; }
    else { drag = { id: e.pointerId, x: e.clientX }; c.setPointerCapture(e.pointerId); }
  };
  c.onpointermove = e => { if (drag && e.pointerId === drag.id && state === 'run') { P.a += (e.clientX - drag.x) * .009; drag.x = e.clientX; } };
  c.onpointerup = c.onpointercancel = e => { if (e.pointerType === 'mouse') trigger = false; if (drag && e.pointerId === drag.id) drag = null; };
  const mm = e => { if (document.pointerLockElement === c && state === 'run') P.a += e.movementX * .0026; };
  const mu = () => { if (document.pointerLockElement === c) trigger = false; };
  document.addEventListener('mousemove', mm); document.addEventListener('mouseup', mu);
  const emb = spr('emblem'); if (!emb) { const i = new Image(); i.onload = () => { WT[4] = poster(); }; i.src = 'img/emblem.png'; }

  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Labirynt 3D', 'Maze 3D'),
    tr('Zbuntowane roboty opanowały magazyn. Znajdź pomarańczową kartę dostępu, a potem drzwi wyjścia – zrobią się zielone. Niebieskie baterie to amunicja, białe apteczki to zdrowie. Mapa w rogu pokazuje to, co już widziałeś. Sterowanie: ↑↓ lub W/S – ruch, ←→ – obrót, A/D – krok w bok, spacja – strzał, E – użyj drzwi. Myszą: kliknij planszę, by sterować widokiem (Esc zwalnia mysz). Na telefonie: krzyżak, ✦ – strzał, ✋ – użyj, przesuwanie palcem po planszy – obrót.',
      'Rogue robots took over the warehouse. Find the orange access card, then the exit door – it turns green. Blue cells are ammo, white kits are health. The corner map shows what you have seen. Controls: ↑↓ or W/S move, ←→ turn, A/D strafe, space fires, E uses the door. Mouse: click the view to look around (Esc releases it). On a phone: d-pad, ✦ fires, ✋ uses, swipe on the view to turn.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); render(); });
  return {
    resize: cb.fit,
    stop() { stopLoop(); off(); removeEventListener('keyup', up); removeEventListener('blur', blur); document.removeEventListener('mousemove', mm); document.removeEventListener('mouseup', mu); if (document.pointerLockElement) document.exitPointerLock(); }
  };
}
