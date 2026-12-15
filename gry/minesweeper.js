'use strict';
function minesweeper() {
  const LEVELS = { e: [9, 9, 10, tr('Łatwy 9×9', 'Easy 9×9')], m: [16, 16, 40, tr('Średni 16×16', 'Medium 16×16')], h: [30, 16, 99, tr('Trudny 30×16', 'Hard 30×16')] };
  let level = store.get('saper.level', 'e'), W, H, M, cells, state, secs, timer = null, flagMode = false, left, alive = true;
  let flagBtn;

  const around = i => {
    const x = i % W, y = Math.floor(i / W), out = [];
    for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++)
      if ((dx || dy) && x + dx >= 0 && x + dx < W && y + dy >= 0 && y + dy < H) out.push((y + dy) * W + x + dx);
    return out;
  };
  const stop = () => { clearInterval(timer); timer = null; };
  const info = () => $('#info').textContent = `💣 ${M - cells.filter(c => c.flag).length} · ${fmtTime(secs)}`;

  function fresh() {
    stop();
    [W, H, M] = LEVELS[level];
    if (W > H && main.clientWidth < main.clientHeight) [W, H] = [H, W]; // telefon w pionie
    cells = Array.from({ length: W * H }, () => ({ mine: false, open: false, flag: false, n: 0 }));
    state = 'new'; secs = 0; left = W * H - M; build();
  }
  // miny losowane dopiero po pierwszym ruchu – pierwsze pole i sąsiedzi są zawsze bezpieczne
  function arm(first) {
    const safe = new Set([first, ...around(first)]);
    shuffle([...cells.keys()].filter(i => !safe.has(i))).slice(0, M).forEach(i => cells[i].mine = true);
    cells.forEach((c, i) => c.n = around(i).filter(j => cells[j].mine).length);
    state = 'play'; timer = setInterval(() => { if (!document.hidden) { secs++; info(); } }, 1000);
  }
  function build() {
    const grid = el('div', 'mines'), wrap = el('div', 'wrapc'); wrap.append(grid);
    main.textContent = ''; main.append(wrap);
    grid.style.gridTemplateColumns = `repeat(${W}, var(--cell))`;
    cells.forEach((c, i) => {
      const b = el('button', 'cell'); c.el = b;
      let timerLong = null, long = false, sx, sy;
      b.onpointerdown = e => { long = false; sx = e.clientX; sy = e.clientY; if (e.pointerType !== 'mouse') timerLong = setTimeout(() => { long = true; flag(i); navigator.vibrate?.(30); }, 380); };
      const cancel = () => clearTimeout(timerLong);
      b.onpointerup = b.onpointerleave = b.onpointercancel = cancel;
      b.onpointermove = e => { if (Math.hypot(e.clientX - sx, e.clientY - sy) > 10) cancel(); };
      b.onclick = () => { if (long) { long = false; return; } if (flagMode && !c.open) flag(i); else open(i); };
      b.oncontextmenu = e => { e.preventDefault(); if (e.pointerType === 'mouse' || e.pointerType === undefined) flag(i); };
      grid.append(b); paint(i);
    });
    resize(); info();
  }
  function resize() {
    const fit = Math.floor((main.clientWidth - 16) / W) - 2, fitH = Math.floor((main.clientHeight - 16) / H) - 2;
    document.documentElement.style.setProperty('--cell', Math.max(28, Math.min(110, fit, fitH)) + 'px');
  }
  function paint(i, boom) {
    const c = cells[i], b = c.el;
    b.className = 'cell' + (c.open ? ' open' : '') + (boom ? ' boom' : '') + (c.open && c.n && !c.mine ? ' n' + c.n : '');
    b.textContent = c.open ? (c.mine ? '💣' : c.n || '') : c.flag ? '🚩' : '';
  }
  function flag(i) {
    const c = cells[i]; if (state === 'over' || c.open) return;
    c.flag = !c.flag; paint(i); info();
  }
  function open(i) {
    if (state === 'over') return;
    const c = cells[i];
    if (c.flag) return;
    if (state === 'new') arm(i);
    if (c.open) { // kliknięcie liczby z kompletem flag odkrywa sąsiadów
      if (c.n && around(i).filter(j => cells[j].flag).length === c.n)
        around(i).filter(j => !cells[j].open && !cells[j].flag).forEach(reveal);
    } else reveal(i);
    if (state === 'play' && left === 0) win();
    info();
  }
  function reveal(start) {
    if (state === 'over') return;
    const stack = [start];
    while (stack.length) {
      const i = stack.pop(), c = cells[i];
      if (c.open || c.flag) continue;
      c.open = true;
      if (c.mine) return lose(i);
      left--; paint(i);
      if (!c.n) stack.push(...around(i));
    }
  }
  function lose(i) {
    state = 'over'; stop();
    cells.forEach((c, j) => { if (c.mine && !c.flag) { c.open = true; paint(j, j === i); } });
    setTimeout(() => alive && modal(tr('Bum! 💥', 'Boom! 💥'), tr('Trafiłeś na minę.', 'You hit a mine.'), [[tr('Nowa gra', 'New game'), fresh], [tr('Zobacz planszę', 'Show board')]]), 500);
  }
  function win() {
    state = 'over'; stop();
    cells.forEach((c, j) => { if (c.mine) { c.flag = true; paint(j); } });
    const bk = 'saper.best.' + level, prev = store.get(bk, null), isBest = prev == null || secs < prev;
    if (isBest) store.set(bk, secs);
    modal(tr('Wygrana! 🎉', 'You win! 🎉'), `${tr('Czas', 'Time')}: ${fmtTime(secs)}\n${isBest ? tr('Nowy rekord!', 'New best time!') : tr('Rekord', 'Best') + ': ' + fmtTime(prev)}`,
      [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]);
  }

  flagBtn = button('🚩 ' + tr('Flagi', 'Flags'), () => { flagMode = !flagMode; flagBtn.classList.toggle('on', flagMode); });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), flagBtn,
    select(Object.entries(LEVELS).map(([k, v]) => [k, v[3]]), level, v => { level = v; store.set('saper.level', v); fresh(); }),
    button('?', () => modal(tr('Saper', 'Minesweeper'), tr('Odkryj wszystkie pola bez min. Liczba mówi, ile min sąsiaduje z polem. Flaga: prawy przycisk myszy, przytrzymanie palcem albo tryb „Flagi”. Kliknięcie liczby z kompletem flag odkrywa resztę sąsiadów.',
      'Open every safe cell. A number shows how many mines touch the cell. Flag: right click, long press or the “Flags” mode. Click a satisfied number to open its other neighbours.'), [['OK']])));
  fresh();
  return { resize, stop: () => { alive = false; stop(); } };
}
