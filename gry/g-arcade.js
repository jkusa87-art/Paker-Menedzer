'use strict';
// ── gry zręcznościowe (canvas) ──
function overlay(ctx, W, H, a, b) {
  ctx.fillStyle = '#000b'; ctx.fillRect(0, 0, W, H);
  ctx.textAlign = 'center'; ctx.fillStyle = '#ffd2a3'; ctx.font = '700 34px "Segoe UI",system-ui,sans-serif'; ctx.fillText(a, W / 2, H / 2 - 8);
  if (b) { ctx.fillStyle = '#f2f2f4'; ctx.font = '600 18px "Segoe UI",system-ui,sans-serif'; ctx.fillText(b, W / 2, H / 2 + 28); }
}
const FONT = '"Segoe UI",system-ui,sans-serif';
const TAP = () => tr('Dotknij lub naciśnij spację', 'Tap or press space');
function arcadeActions(fresh, help) {
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(help[0], help[1], [['OK']])));
}

// ───────── Wąż ─────────
function snake() {
  const N = 20, S = 24, W = N * S, H = N * S;
  let body, dir, queue, food, score, state, acc, off;
  const cb = canvasBox(W, H, [holdButton('◀', () => turn(-1, 0), 0), holdButton('▲', () => turn(0, -1), 0), holdButton('▼', () => turn(0, 1), 0), holdButton('▶', () => turn(1, 0), 0)]);
  const ctx = cb.ctx;
  function fresh() {
    body = [{ x: 8, y: 10 }, { x: 7, y: 10 }, { x: 6, y: 10 }]; dir = { x: 1, y: 0 }; queue = []; score = 0; state = 'ready'; acc = 0; spawn(); info(); draw();
  }
  function spawn() { do { food = { x: Math.random() * N | 0, y: Math.random() * N | 0 }; } while (body.some(s => s.x === food.x && s.y === food.y)); }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('rekord ', 'best ') + best('snake', score); }
  function turn(x, y) {
    if (state === 'over') return; if (state === 'ready') state = 'run';
    const last = queue.length ? queue[queue.length - 1] : dir;
    if (x === -last.x && y === -last.y || x === last.x && y === last.y) return;
    if (queue.length < 3) queue.push({ x, y });
  }
  function step() {
    if (queue.length) dir = queue.shift();
    const h = { x: body[0].x + dir.x, y: body[0].y + dir.y };
    if (h.x < 0 || h.y < 0 || h.x >= N || h.y >= N || body.some((s, i) => i < body.length - 1 && s.x === h.x && s.y === h.y)) { state = 'over'; info(); return; }
    body.unshift(h);
    if (h.x === food.x && h.y === food.y) { score += 10; spawn(); info(); } else body.pop();
  }
  function draw() {
    ctx.fillStyle = '#17171a'; ctx.fillRect(0, 0, W, H);
    ctx.fillStyle = '#ffffff0a'; for (let i = 0; i < N; i++) for (let j = 0; j < N; j++) if ((i + j) % 2) ctx.fillRect(i * S, j * S, S, S);
    ctx.fillStyle = '#e5484d'; ctx.shadowColor = '#e5484d'; ctx.shadowBlur = 12; ctx.beginPath(); ctx.arc(food.x * S + S / 2, food.y * S + S / 2 + 1, S * .37, 0, 7); ctx.fill(); ctx.shadowBlur = 0;
    ctx.fillStyle = '#5fd07a'; ctx.fillRect(food.x * S + S / 2 - 1, food.y * S + 1, 3, 6);
    body.forEach((s, i) => { ctx.fillStyle = i ? (i % 2 ? '#f08a24' : '#e07a14') : '#ffb25c'; rr(ctx, s.x * S + 1, s.y * S + 1, S - 2, S - 2, i ? 6 : 9); ctx.fill(); });
    const h = body[0]; ctx.fillStyle = '#17171a'; ctx.beginPath(); ctx.arc(h.x * S + S / 2 + dir.y * 5 - dir.x * 1, h.y * S + S / 2 - dir.x * 5 - dir.y * 1, 2.6, 0, 7); ctx.arc(h.x * S + S / 2 - dir.y * 5 - dir.x * 1, h.y * S + S / 2 + dir.x * 5 - dir.y * 1, 2.6, 0, 7); ctx.fill();
    if (state === 'ready') overlay(ctx, W, H, tr('Wąż', 'Snake'), TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  const stopLoop = loop(dt => {
    if (state === 'run') { acc += dt; const iv = Math.max(.065, .14 - score * .0004); while (acc >= iv && state === 'run') { acc -= iv; step(); } }
    draw();
  });
  off = onKeys(e => {
    const k = { ArrowLeft: [-1, 0], a: [-1, 0], ArrowRight: [1, 0], d: [1, 0], ArrowUp: [0, -1], w: [0, -1], ArrowDown: [0, 1], s: [0, 1] }[e.key];
    if (k) turn(k[0], k[1]); else if (e.key === ' ') { if (state === 'over') fresh(); else if (state === 'ready') state = 'run'; } else return false;
  });
  let sx, sy;
  cb.c.onpointerdown = e => { const p = cb.pos(e); sx = p.x; sy = p.y; if (state === 'over') fresh(); else if (state === 'ready') state = 'run'; };
  cb.c.onpointermove = e => { if (sx == null) return; const p = cb.pos(e), dx = p.x - sx, dy = p.y - sy; if (Math.hypot(dx, dy) > 26) { Math.abs(dx) > Math.abs(dy) ? turn(Math.sign(dx), 0) : turn(0, Math.sign(dy)); sx = p.x; sy = p.y; } };
  cb.c.onpointerup = cb.c.onpointercancel = () => sx = null;
  arcadeActions(fresh, ['Wąż', tr('Steruj strzałkami, WASD, przyciskami albo przesuwając palcem po planszy. Zjadaj jabłka i nie uderz w ścianę ani w siebie.', 'Use the arrows, WASD, the buttons or swipe on the board. Eat apples and avoid walls and yourself.')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); } };
}

// ───────── Tetris ─────────
function tetris() {
  const CW = 26, BX = 20, BY = 20, W = 420, H = 560;
  const COLORS = ['', '#f08a24', '#5aa9ff', '#5fd07a', '#e5484d', '#b18cff', '#4fd1d9', '#ffe066'];
  const SHAPES = [[[1, 1, 1, 1]], [[1, 0, 0], [1, 1, 1]], [[0, 0, 1], [1, 1, 1]], [[1, 1], [1, 1]], [[0, 1, 1], [1, 1, 0]], [[0, 1, 0], [1, 1, 1]], [[1, 1, 0], [0, 1, 1]]];
  let grid, cur, next, bag, score, lines, level, state, acc, off;
  const cb = canvasBox(W, H, [holdButton('◀', () => move(-1)), holdButton('⟳', rot, 0), holdButton('▶', () => move(1)), holdButton('▼', () => soft(), 60), holdButton('⤓', drop, 0)]);
  const ctx = cb.ctx;
  const rotM = m => m[0].map((_, i) => m.map(r => r[i]).reverse());
  function take() { if (!bag.length) bag = shuffle([0, 1, 2, 3, 4, 5, 6]); const k = bag.pop(); return { m: SHAPES[k], k: k + 1 }; }
  function spawn() { cur = next || take(); next = take(); cur = { m: cur.m, k: cur.k, x: (10 - cur.m[0].length) / 2 | 0, y: 0 }; if (hit(cur.m, cur.x, cur.y)) { state = 'over'; info(); } }
  function hit(m, x, y) { return m.some((r, j) => r.some((v, i) => v && (x + i < 0 || x + i >= 10 || y + j >= 20 || (y + j >= 0 && grid[y + j][x + i])))); }
  function fresh() { grid = Array.from({ length: 20 }, () => Array(10).fill(0)); bag = []; next = null; score = 0; lines = 0; level = 1; state = 'ready'; acc = 0; spawn(); info(); }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('rekord ', 'best ') + best('tetris', score); }
  function can() { if (state === 'ready') state = 'run'; return state === 'run'; }
  function move(d) { if (can() && !hit(cur.m, cur.x + d, cur.y)) cur.x += d; }
  function rot() { if (!can()) return; const m = rotM(cur.m); for (const k of [0, -1, 1, -2, 2]) if (!hit(m, cur.x + k, cur.y)) { cur.m = m; cur.x += k; return; } }
  function soft() { if (!can()) return; if (!hit(cur.m, cur.x, cur.y + 1)) { cur.y++; score++; info(); } else lock(); }
  function drop() { if (!can()) return; let n = 0; while (!hit(cur.m, cur.x, cur.y + 1)) { cur.y++; n++; } score += n * 2; lock(); }
  function lock() {
    cur.m.forEach((r, j) => r.forEach((v, i) => { if (v && cur.y + j >= 0) grid[cur.y + j][cur.x + i] = cur.k; }));
    let n = 0; grid = grid.filter(r => { if (r.every(v => v)) { n++; return false; } return true; });
    while (grid.length < 20) grid.unshift(Array(10).fill(0));
    if (n) { score += [0, 100, 300, 500, 800][n] * level; lines += n; level = 1 + (lines / 10 | 0); }
    info(); spawn();
  }
  function block(x, y, c, a = 1) { ctx.globalAlpha = a; ctx.fillStyle = COLORS[c]; rr(ctx, x + 1, y + 1, CW - 2, CW - 2, 5); ctx.fill(); ctx.fillStyle = '#ffffff30'; ctx.fillRect(x + 4, y + 3, CW - 8, 4); ctx.globalAlpha = 1; }
  function draw() {
    ctx.fillStyle = '#17171a'; ctx.fillRect(0, 0, W, H);
    ctx.fillStyle = '#222226'; ctx.fillRect(BX, BY, 10 * CW, 20 * CW); ctx.strokeStyle = '#ffffff10'; ctx.lineWidth = 1;
    for (let i = 1; i < 10; i++) { ctx.beginPath(); ctx.moveTo(BX + i * CW, BY); ctx.lineTo(BX + i * CW, BY + 20 * CW); ctx.stroke(); }
    for (let j = 1; j < 20; j++) { ctx.beginPath(); ctx.moveTo(BX, BY + j * CW); ctx.lineTo(BX + 10 * CW, BY + j * CW); ctx.stroke(); }
    grid.forEach((r, j) => r.forEach((v, i) => v && block(BX + i * CW, BY + j * CW, v)));
    if (state !== 'over') {
      let gy = cur.y; while (!hit(cur.m, cur.x, gy + 1)) gy++;
      cur.m.forEach((r, j) => r.forEach((v, i) => v && block(BX + (cur.x + i) * CW, BY + (gy + j) * CW, cur.k, .22)));
      cur.m.forEach((r, j) => r.forEach((v, i) => v && block(BX + (cur.x + i) * CW, BY + (cur.y + j) * CW, cur.k)));
    }
    ctx.fillStyle = '#f2f2f4'; ctx.textAlign = 'left'; ctx.font = `700 16px ${FONT}`; ctx.fillText(tr('Następny', 'Next'), 300, 40);
    next.m.forEach((r, j) => r.forEach((v, i) => v && block(305 + i * 22 - 0, 54 + j * 22, next.k)));
    ctx.fillStyle = '#ffd2a3'; ctx.font = `700 15px ${FONT}`; ctx.fillText(tr('Wynik', 'Score'), 300, 170); ctx.fillText(tr('Linie', 'Lines'), 300, 236); ctx.fillText(tr('Poziom', 'Level'), 300, 302);
    ctx.fillStyle = '#fff'; ctx.font = `700 26px ${FONT}`; ctx.fillText(score, 300, 200); ctx.fillText(lines, 300, 266); ctx.fillText(level, 300, 332);
    if (state === 'ready') overlay(ctx, W, H, 'Tetris', TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  const stopLoop = loop(dt => { if (state === 'run') { acc += dt; const iv = Math.max(.07, .8 * Math.pow(.85, level - 1)); if (acc >= iv) { acc = 0; if (!hit(cur.m, cur.x, cur.y + 1)) cur.y++; else lock(); } } draw(); });
  off = onKeys(e => {
    if (state === 'over' && (e.key === ' ' || e.key === 'Enter')) return fresh();
    ({ ArrowLeft: () => move(-1), ArrowRight: () => move(1), ArrowUp: rot, ArrowDown: soft, ' ': drop, a: () => move(-1), d: () => move(1), w: rot, s: soft }[e.key] || (() => false))();
  });
  cb.c.onpointerdown = () => { if (state === 'over') fresh(); else if (state === 'ready') state = 'run'; };
  arcadeActions(fresh, ['Tetris', tr('Strzałki: ruch, obrót (↑), przyspieszenie (↓), spacja – upuszczenie klocka. Na telefonie użyj przycisków pod planszą. Układaj pełne linie.', 'Arrows move, ↑ rotates, ↓ speeds up, space drops. On a phone use the buttons below. Complete lines to score.')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); } };
}

// ───────── Arkanoid ─────────
function breakout() {
  const W = 480, H = 640, PY = 600, COLS = 10, BW = 44, RC = ['#e5484d', '#f08a24', '#ffe066', '#5fd07a', '#5aa9ff', '#b18cff'];
  let px, pw, ball, bricks, score, lives, level, state, off;
  let move = 0;
  const cb = canvasBox(W, H, [holdButton('◀', () => px = Math.max(pw / 2, px - 28), 30), holdButton('●', launch, 0), holdButton('▶', () => px = Math.min(W - pw / 2, px + 28), 30)]);
  const ctx = cb.ctx;
  function layout() { bricks = []; for (let j = 0; j < 6; j++) for (let i = 0; i < COLS; i++) bricks.push({ x: 5 + i * (BW + 3), y: 80 + j * 24, w: BW, h: 20, c: RC[j] }); }
  function fresh() { score = 0; lives = 3; level = 1; layout(); reset(); info(); }
  function reset() { pw = 96; px = W / 2; ball = { x: px, y: PY - 10, vx: 0, vy: 0, stuck: true }; state = 'ready'; }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('poziom ', 'level ') + level; }
  function launch() { if (state === 'over') return fresh(); if (ball.stuck) { const sp = 380 + level * 25, a = -Math.PI / 2 + (Math.random() - .5) * .6; ball.vx = Math.cos(a) * sp; ball.vy = Math.sin(a) * sp; ball.stuck = false; state = 'run'; } }
  function update(dt) {
    px = Math.max(pw / 2, Math.min(W - pw / 2, px + move * 420 * dt));
    if (ball.stuck) { ball.x = px; ball.y = PY - 10; return; }
    ball.x += ball.vx * dt; ball.y += ball.vy * dt;
    if (ball.x < 8) { ball.x = 8; ball.vx = Math.abs(ball.vx); } if (ball.x > W - 8) { ball.x = W - 8; ball.vx = -Math.abs(ball.vx); } if (ball.y < 8) { ball.y = 8; ball.vy = Math.abs(ball.vy); }
    if (ball.vy > 0 && ball.y + 8 >= PY && ball.y - 8 <= PY + 14 && ball.x > px - pw / 2 - 6 && ball.x < px + pw / 2 + 6) {
      const sp = Math.hypot(ball.vx, ball.vy) * 1.01, a = (ball.x - px) / (pw / 2) * 1.1; ball.vx = Math.sin(a) * sp; ball.vy = -Math.cos(a) * sp; ball.y = PY - 8;
    }
    for (const b of bricks) {
      if (b.dead) continue;
      const cx = Math.max(b.x, Math.min(ball.x, b.x + b.w)), cy = Math.max(b.y, Math.min(ball.y, b.y + b.h)), dx = ball.x - cx, dy = ball.y - cy;
      if (dx * dx + dy * dy < 64) {
        b.dead = true; score += 10; info();
        if (Math.abs(dx) > Math.abs(dy)) ball.vx = dx > 0 ? Math.abs(ball.vx) : -Math.abs(ball.vx); else ball.vy = dy > 0 ? Math.abs(ball.vy) : -Math.abs(ball.vy);
        break;
      }
    }
    if (bricks.every(b => b.dead)) { level++; layout(); reset(); info(); return; }
    if (ball.y > H + 10) { lives--; info(); if (lives <= 0) { state = 'over'; best('breakout', score); } else reset(); }
  }
  function draw() {
    ctx.fillStyle = '#17171a'; ctx.fillRect(0, 0, W, H);
    for (const b of bricks) if (!b.dead) { ctx.fillStyle = b.c; rr(ctx, b.x, b.y, b.w, b.h, 4); ctx.fill(); ctx.fillStyle = '#ffffff30'; ctx.fillRect(b.x + 3, b.y + 3, b.w - 6, 4); }
    ctx.fillStyle = '#f08a24'; rr(ctx, px - pw / 2, PY, pw, 14, 7); ctx.fill();
    ctx.fillStyle = '#fff'; ctx.shadowColor = '#fff'; ctx.shadowBlur = 10; ctx.beginPath(); ctx.arc(ball.x, ball.y, 8, 0, 7); ctx.fill(); ctx.shadowBlur = 0;
    if (state === 'ready' && level === 1 && score === 0) overlay(ctx, W, H, tr('Arkanoid', 'Breakout'), tr('Dotknij, by wystrzelić piłkę', 'Tap to launch the ball'));
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + tr('Dotknij, by zacząć od nowa', 'Tap to restart'));
  }
  const stopLoop = loop(dt => { if (state === 'run' || state === 'ready') update(dt); draw(); });
  off = onKeys(e => {
    if (e.key === 'ArrowLeft' || e.key === 'a') move = -1; else if (e.key === 'ArrowRight' || e.key === 'd') move = 1; else if (e.key === ' ') launch(); else return false;
  });
  const up = e => { if (e.key === 'ArrowLeft' || e.key === 'ArrowRight' || e.key === 'a' || e.key === 'd') move = 0; };
  addEventListener('keyup', up);
  const setX = e => { px = Math.max(pw / 2, Math.min(W - pw / 2, cb.pos(e).x)); };
  cb.c.onpointermove = setX; cb.c.onpointerdown = e => { setX(e); launch(); };
  arcadeActions(fresh, [tr('Arkanoid', 'Breakout'), tr('Przesuwaj paletkę myszą, palcem lub strzałkami i odbijaj piłkę. Dotknięcie lub spacja wystrzeliwuje piłkę.', 'Move the paddle with the mouse, finger or arrows and bounce the ball. Tap or press space to launch.')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); removeEventListener('keyup', up); } };
}

// ───────── Pong ─────────
function pong() {
  const W = 400, H = 600, PW = 84;
  let level = store.get('pong.level', 'm'), me, ai, ball, sp, state, wait, off, move = 0;
  const SPEED = { e: 190, m: 260, h: 340 };
  const cb = canvasBox(W, H, [holdButton('◀', () => me.x = Math.max(PW / 2, me.x - 26), 30), holdButton('▶', () => me.x = Math.min(W - PW / 2, me.x + 26), 30)]);
  const ctx = cb.ctx;
  function fresh() { me = { x: W / 2, s: 0 }; ai = { x: W / 2, s: 0 }; serve(1); state = 'ready'; info(); }
  function serve(dir) { sp = 330; const a = (Math.random() - .5) * .9; ball = { x: W / 2, y: H / 2, vx: Math.sin(a) * sp, vy: Math.cos(a) * sp * dir }; wait = .9; }
  function info() { $('#info').textContent = tr('Ty ', 'You ') + me.s + ' : ' + ai.s + tr(' komputer', ' computer'); }
  function point(win) { win ? me.s++ : ai.s++; info(); if (me.s >= 7 || ai.s >= 7) { state = 'over'; return; } serve(win ? -1 : 1); }
  function update(dt) {
    me.x = Math.max(PW / 2, Math.min(W - PW / 2, me.x + move * 440 * dt));
    const d = ball.x - ai.x, m = SPEED[level] * dt; ai.x += Math.max(-m, Math.min(m, ball.vy < 0 || level === 'h' ? d : 0)); ai.x = Math.max(PW / 2, Math.min(W - PW / 2, ai.x));
    if (wait > 0) { wait -= dt; return; }
    ball.x += ball.vx * dt; ball.y += ball.vy * dt;
    if (ball.x < 8 || ball.x > W - 8) { ball.vx *= -1; ball.x = Math.max(8, Math.min(W - 8, ball.x)); }
    for (const [p, y, dirY] of [[me, H - 38, -1], [ai, 38, 1]]) {
      if (ball.vy * dirY < 0 && Math.abs(ball.y - y) < 14 && Math.abs(ball.x - p.x) < PW / 2 + 8) {
        sp = Math.min(640, sp * 1.05); const a = (ball.x - p.x) / (PW / 2) * 1.0; ball.vx = Math.sin(a) * sp; ball.vy = Math.cos(a) * sp * dirY; ball.y = y + dirY * 14;
      }
    }
    if (ball.y < -10) point(true); else if (ball.y > H + 10) point(false);
  }
  function draw() {
    ctx.fillStyle = '#17171a'; ctx.fillRect(0, 0, W, H); ctx.fillStyle = '#ffffff22'; for (let x = 10; x < W; x += 30) ctx.fillRect(x, H / 2 - 2, 16, 4);
    ctx.fillStyle = '#ffffff30'; ctx.font = `700 80px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText(ai.s, W / 2, 200); ctx.fillText(me.s, W / 2, 440);
    ctx.fillStyle = '#f08a24'; rr(ctx, me.x - PW / 2, H - 44, PW, 12, 6); ctx.fill(); ctx.fillStyle = '#f2f2f4'; rr(ctx, ai.x - PW / 2, 32, PW, 12, 6); ctx.fill();
    ctx.fillStyle = '#fff'; ctx.shadowColor = '#fff'; ctx.shadowBlur = 10; ctx.beginPath(); ctx.arc(ball.x, ball.y, 8, 0, 7); ctx.fill(); ctx.shadowBlur = 0;
    if (state === 'ready') overlay(ctx, W, H, 'Pong', tr('Do siedmiu punktów · ', 'First to seven · ') + TAP());
    if (state === 'over') overlay(ctx, W, H, me.s > ai.s ? tr('Wygrałeś!', 'You win!') : tr('Przegrana', 'You lose'), me.s + ' : ' + ai.s + ' · ' + TAP());
  }
  const stopLoop = loop(dt => { if (state === 'run') update(dt); draw(); });
  const start = () => { if (state === 'over') fresh(); else if (state === 'ready') state = 'run'; };
  off = onKeys(e => { if (e.key === 'ArrowLeft' || e.key === 'a') { move = -1; start(); } else if (e.key === 'ArrowRight' || e.key === 'd') { move = 1; start(); } else if (e.key === ' ') start(); else return false; });
  const up = e => { if (['ArrowLeft', 'ArrowRight', 'a', 'd'].includes(e.key)) move = 0; }; addEventListener('keyup', up);
  const setX = e => { me.x = Math.max(PW / 2, Math.min(W - PW / 2, cb.pos(e).x)); };
  cb.c.onpointermove = setX; cb.c.onpointerdown = e => { setX(e); start(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    select([['e', tr('Łatwy', 'Easy')], ['m', tr('Średni', 'Medium')], ['h', tr('Trudny', 'Hard')]], level, v => { level = v; store.set('pong.level', v); fresh(); }),
    button('?', () => modal('Pong', tr('Odbijaj piłkę dolną paletką (mysz, palec lub strzałki). Kto pierwszy zdobędzie 7 punktów, wygrywa.', 'Bounce the ball with the bottom paddle (mouse, finger or arrows). First to 7 points wins.'), [['OK']])));
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); removeEventListener('keyup', up); } };
}

// ───────── Kosmiczni najeźdźcy ─────────
function invaders() {
  const W = 480, H = 640, SPR = [['00100000100', '00010001000', '00111111100', '01101110110', '11111111111', '10111111101', '10100000101', '00011011000'], ['00100000100', '10010001001', '10111111101', '11101110111', '11111111111', '01111111110', '00100000100', '01000000010']];
  let px, aliens, dirx, speedK, bullets, shots, score, lives, wave, state, tAlien, tShot, phase, off, move = 0, touch = false, fireT = 0, cool = 0;
  const cb = canvasBox(W, H, [holdButton('◀', () => px = Math.max(24, px - 24), 30), holdButton('🔥', fire, 220), holdButton('▶', () => px = Math.min(W - 24, px + 24), 30)]);
  const ctx = cb.ctx;
  function wave_() { aliens = []; for (let j = 0; j < 5; j++) for (let i = 0; i < 8; i++) aliens.push({ x: 50 + i * 48, y: 70 + j * 40, row: j, dead: false }); dirx = 1; bullets = []; shots = []; phase = 0; tAlien = 0; }
  function fresh() { score = 0; lives = 3; wave = 1; px = W / 2; wave_(); state = 'ready'; cool = 0; info(); }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('fala ', 'wave ') + wave; }
  function fire() { if (state === 'over') return fresh(); if (state === 'ready') state = 'run'; if (cool <= 0 && bullets.length < 3) { bullets.push({ x: px, y: 575 }); cool = .28; } }
  function update(dt) {
    cool -= dt; px = Math.max(24, Math.min(W - 24, px + move * 330 * dt)); if (touch) fire();
    const alive = aliens.filter(a => !a.dead), speed = (28 + wave * 8) * (1 + (40 - alive.length) / 14);
    let hitEdge = false; for (const a of alive) { a.x += dirx * speed * dt; if (a.x < 16 || a.x > W - 16) hitEdge = true; }
    if (hitEdge) { dirx *= -1; for (const a of alive) { a.y += 18; a.x += dirx * 4; } }
    tAlien += dt; if (tAlien > .5) { tAlien = 0; phase ^= 1; }
    tShot -= dt; if (tShot <= 0 && alive.length) { const sh = alive[Math.random() * alive.length | 0]; shots.push({ x: sh.x, y: sh.y + 12 }); tShot = Math.max(.35, 1.1 - wave * .08 - Math.random() * .3); }
    bullets.forEach(b => b.y -= 520 * dt); bullets = bullets.filter(b => b.y > -10);
    shots.forEach(s => s.y += (200 + wave * 15) * dt); shots = shots.filter(s => s.y < H + 10);
    for (const b of bullets) for (const a of alive) if (!a.dead && Math.abs(b.x - a.x) < 18 && Math.abs(b.y - a.y) < 12) { a.dead = true; b.y = -99; score += 10 + (4 - a.row) * 5; info(); break; }
    for (const s of shots) if (s.y > 580 && s.y < 612 && Math.abs(s.x - px) < 22) { s.y = 999; lives--; info(); if (lives <= 0) { state = 'over'; best('invaders', score); } }
    if (alive.some(a => a.y > 560)) { lives = 0; state = 'over'; best('invaders', score); info(); }
    if (!aliens.some(a => !a.dead)) { wave++; wave_(); info(); }
  }
  function draw() {
    ctx.fillStyle = '#17171a'; ctx.fillRect(0, 0, W, H);
    for (const a of aliens) if (!a.dead) { ctx.fillStyle = ['#e5484d', '#f08a24', '#ffe066', '#5fd07a', '#5aa9ff'][a.row]; SPR[phase].forEach((r, j) => [...r].forEach((v, i) => v === '1' && ctx.fillRect(a.x - 16.5 + i * 3, a.y - 12 + j * 3, 3, 3))); }
    ctx.fillStyle = '#f08a24'; ctx.fillRect(px - 20, 596, 40, 12); ctx.fillRect(px - 5, 584, 10, 14); ctx.fillRect(px - 26, 604, 52, 6);
    ctx.fillStyle = '#fff'; bullets.forEach(b => ctx.fillRect(b.x - 1.5, b.y - 8, 3, 12)); ctx.fillStyle = '#ff6b6b'; shots.forEach(s => ctx.fillRect(s.x - 2, s.y - 6, 4, 12));
    if (state === 'ready') overlay(ctx, W, H, tr('Najeźdźcy', 'Invaders'), tr('Dotknij i przesuwaj palcem · spacja strzela', 'Touch and drag · space fires'));
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  const stopLoop = loop(dt => { if (state === 'run') update(dt); draw(); });
  off = onKeys(e => { if (e.key === 'ArrowLeft' || e.key === 'a') move = -1; else if (e.key === 'ArrowRight' || e.key === 'd') move = 1; else if (e.key === ' ') fire(); else return false; });
  const up = e => { if (['ArrowLeft', 'ArrowRight', 'a', 'd'].includes(e.key)) move = 0; }; addEventListener('keyup', up);
  const setX = e => { px = Math.max(24, Math.min(W - 24, cb.pos(e).x)); };
  cb.c.onpointerdown = e => { setX(e); touch = e.pointerType !== 'mouse'; if (state !== 'run') fire(); else if (!touch) fire(); };
  cb.c.onpointermove = e => { if (e.pointerType !== 'mouse' || e.buttons) setX(e); }; cb.c.onpointerup = cb.c.onpointercancel = () => touch = false;
  arcadeActions(fresh, [tr('Najeźdźcy', 'Space Invaders'), tr('Przesuwaj statek palcem, myszą lub strzałkami. Spacja albo dotyk strzela (na telefonie strzela automatycznie, gdy trzymasz palec). Zestrzel wszystkich, zanim dotrą na dół.', 'Move the ship with a finger, mouse or arrows. Space or touch fires (on a phone it auto-fires while you hold). Shoot them all before they reach the bottom.')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); removeEventListener('keyup', up); } };
}

// ───────── Latający ptak ─────────
function flappy() {
  const W = 360, H = 600, GROUND = 540, GAP = 150;
  let bird, pipes, score, state, t, off;
  const cb = canvasBox(W, H);
  const ctx = cb.ctx;
  function fresh() { bird = { y: 280, v: 0 }; pipes = []; score = 0; state = 'ready'; t = 0; info(); }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('rekord ', 'best ') + best('flappy', score); }
  function flap() { if (state === 'over') { if (t > .5) fresh(); return; } if (state === 'ready') state = 'run'; bird.v = -310; }
  function update(dt) {
    bird.v += 950 * dt; bird.y += bird.v * dt; t += dt;
    if (!pipes.length || pipes[pipes.length - 1].x < W - 210) pipes.push({ x: W + 30, gap: 130 + Math.random() * (GROUND - 130 - GAP - 60), pass: false });
    pipes.forEach(p => p.x -= 150 * dt); pipes = pipes.filter(p => p.x > -70);
    for (const p of pipes) {
      if (!p.pass && p.x + 26 < 90) { p.pass = true; score++; info(); }
      if (90 + 14 > p.x - 26 && 90 - 14 < p.x + 26 && (bird.y - 14 < p.gap || bird.y + 14 > p.gap + GAP)) die();
    }
    if (bird.y + 14 > GROUND || bird.y < -40) die();
  }
  function die() { if (state !== 'run') return; state = 'over'; t = 0; best('flappy', score); info(); }
  function draw() {
    ctx.fillStyle = '#2a3b4d'; ctx.fillRect(0, 0, W, H); ctx.fillStyle = '#34495e'; for (let i = 0; i < 4; i++) { ctx.beginPath(); ctx.arc(40 + i * 110, GROUND, 70, Math.PI, 0); ctx.fill(); }
    for (const p of pipes) { ctx.fillStyle = '#5fd07a'; ctx.fillRect(p.x - 26, 0, 52, p.gap); ctx.fillRect(p.x - 26, p.gap + GAP, 52, GROUND); ctx.fillStyle = '#4ab568'; ctx.fillRect(p.x - 32, p.gap - 22, 64, 22); ctx.fillRect(p.x - 32, p.gap + GAP, 64, 22); }
    ctx.fillStyle = '#6b4d2f'; ctx.fillRect(0, GROUND, W, H - GROUND); ctx.fillStyle = '#f08a24'; ctx.fillRect(0, GROUND, W, 6);
    ctx.save(); ctx.translate(90, bird.y); ctx.rotate(Math.max(-.5, Math.min(1.1, bird.v / 500))); ctx.fillStyle = '#f08a24'; ctx.beginPath(); ctx.arc(0, 0, 15, 0, 7); ctx.fill(); ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(6, -5, 5, 0, 7); ctx.fill(); ctx.fillStyle = '#17171a'; ctx.beginPath(); ctx.arc(8, -5, 2.4, 0, 7); ctx.fill(); ctx.fillStyle = '#ffe066'; ctx.beginPath(); ctx.moveTo(12, 0); ctx.lineTo(24, 4); ctx.lineTo(12, 8); ctx.fill(); ctx.restore();
    ctx.fillStyle = '#fff'; ctx.font = `700 46px ${FONT}`; ctx.textAlign = 'center'; ctx.fillText(score, W / 2, 80);
    if (state === 'ready') overlay(ctx, W, H, tr('Latający ptak', 'Flappy bird'), TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }
  const stopLoop = loop(dt => { if (state === 'run') update(dt); else if (state === 'ready') { t += dt; bird.y = 280 + Math.sin(t * 5) * 8; } else t += dt; draw(); });
  off = onKeys(e => { if (e.key === ' ' || e.key === 'ArrowUp' || e.key === 'w') flap(); else return false; });
  cb.c.onpointerdown = flap;
  arcadeActions(fresh, [tr('Latający ptak', 'Flappy bird'), tr('Dotykaj planszy, klikaj lub naciskaj spację, by ptak machnął skrzydłami. Przelatuj między rurami.', 'Tap the board, click or press space to flap. Fly between the pipes.')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); } };
}

// ───────── Skoczek (Doodle jump) ─────────
function doodle() {
  const W = 360, H = 600, PWID = 64;
  let p, plats, score, state, targetX = null, move = 0, off;
  const cb = canvasBox(W, H, [holdButton('◀', () => p.x -= 22, 30), holdButton('▶', () => p.x += 22, 30)]);
  const ctx = cb.ctx;
  function fresh() {
    p = { x: W / 2, y: H - 90, vy: -700 }; plats = [{ x: W / 2 - PWID / 2, y: H - 40, mv: 0 }];
    let y = H - 40; while (y > -60) { y -= 55 + Math.random() * 35; plats.push(mk(y)); }
    score = 0; state = 'ready'; targetX = null; info();
  }
  function mk(y) { const mv = score > 300 && Math.random() < .25 ? (Math.random() < .5 ? 1 : -1) * (50 + Math.random() * 40) : 0; return { x: Math.random() * (W - PWID), y, mv }; }
  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + (score | 0) + ' · ' + tr('rekord ', 'best ') + best('doodle', score | 0); }
  function update(dt) {
    p.x += move * 320 * dt; if (targetX != null) p.x += (targetX - p.x) * Math.min(1, dt * 14);
    if (p.x < -16) p.x += W + 32; if (p.x > W + 16) p.x -= W + 32;
    p.vy += 1500 * dt; const oy = p.y; p.y += p.vy * dt;
    if (p.vy > 0) for (const q of plats) if (p.x + 14 > q.x && p.x - 14 < q.x + PWID && oy + 22 <= q.y + 2 && p.y + 22 >= q.y) { p.vy = -720; p.y = q.y - 22; break; }
    for (const q of plats) if (q.mv) { q.x += q.mv * dt; if (q.x < 0 || q.x > W - PWID) q.mv *= -1; }
    if (p.y < H * .42) { const d = H * .42 - p.y; p.y += d; plats.forEach(q => q.y += d); score += d / 5; info(); }
    plats = plats.filter(q => q.y < H + 20); let top = Math.min(...plats.map(q => q.y)); while (top > -60) { top -= 55 + Math.min(40, score / 40) + Math.random() * 35; plats.push(mk(top)); }
    if (p.y > H + 40) { state = 'over'; best('doodle', score | 0); info(); }
  }
  function draw() {
    ctx.fillStyle = '#1c2630'; ctx.fillRect(0, 0, W, H); ctx.fillStyle = '#ffffff0c'; for (let i = 0; i < 18; i++) ctx.fillRect(0, i * 36, W, 1);
    for (const q of plats) { ctx.fillStyle = q.mv ? '#5aa9ff' : '#5fd07a'; rr(ctx, q.x, q.y, PWID, 12, 6); ctx.fill(); }
    ctx.fillStyle = '#f08a24'; rr(ctx, p.x - 15, p.y - 24, 30, 40, 14); ctx.fill(); ctx.fillStyle = '#fff'; ctx.beginPath(); ctx.arc(p.x - 5, p.y - 10, 5, 0, 7); ctx.arc(p.x + 6, p.y - 10, 5, 0, 7); ctx.fill(); ctx.fillStyle = '#17171a'; ctx.beginPath(); ctx.arc(p.x - 4, p.y - 10, 2, 0, 7); ctx.arc(p.x + 7, p.y - 10, 2, 0, 7); ctx.fill(); ctx.fillRect(p.x - 10, p.y + 16, 4, 7); ctx.fillRect(p.x + 6, p.y + 16, 4, 7);
    ctx.fillStyle = '#fff'; ctx.font = `700 28px ${FONT}`; ctx.textAlign = 'left'; ctx.fillText(score | 0, 12, 34);
    if (state === 'ready') overlay(ctx, W, H, tr('Skoczek', 'Doodle jump'), tr('Przesuwaj palcem lub strzałkami', 'Drag or use the arrows'));
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + (score | 0) + ' · ' + TAP());
  }
  const stopLoop = loop(dt => { if (state === 'run') update(dt); draw(); });
  const start = () => { if (state === 'over') fresh(); else if (state === 'ready') state = 'run'; };
  off = onKeys(e => { if (e.key === 'ArrowLeft' || e.key === 'a') { move = -1; start(); } else if (e.key === 'ArrowRight' || e.key === 'd') { move = 1; start(); } else if (e.key === ' ') start(); else return false; });
  const up = e => { if (['ArrowLeft', 'ArrowRight', 'a', 'd'].includes(e.key)) move = 0; }; addEventListener('keyup', up);
  cb.c.onpointerdown = e => { targetX = cb.pos(e).x; start(); };
  cb.c.onpointermove = e => { if (targetX != null) targetX = cb.pos(e).x; }; cb.c.onpointerup = cb.c.onpointercancel = () => targetX = null;
  arcadeActions(fresh, [tr('Skoczek', 'Doodle jump'), tr('Skaczesz automatycznie. Steruj w lewo i w prawo palcem, strzałkami lub przyciskami, lądując na platformach. Niebieskie platformy się ruszają. Nie spadnij!', 'You jump automatically. Steer left and right with a finger, arrows or buttons and land on platforms. Blue platforms move. Do not fall!')]);
  fresh();
  return { resize: cb.fit, stop() { stopLoop(); off(); removeEventListener('keyup', up); } };
}
