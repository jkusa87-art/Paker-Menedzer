'use strict';
const RUN = {
  pasjans: () => solitaire('klondike'), pajak: () => solitaire('spider'), freecell: () => solitaire('freecell'),
  saper: () => minesweeper(), kierki: () => hearts(), piramida: () => peaks('piramida'), tripeaks: () => peaks('tripeaks'),
  sudoku: () => sudoku(), mahjong: () => mahjong(),
  oko: () => blackjack(), wojna: () => war(), kolko: () => tictactoe(), czworki: () => connect4(), statki: () => battleship(),
  warcaby: () => checkers(), szachy: () => chess(),
  '2048': () => g2048(), hanoi: () => hanoi(), lights: () => lightsout(), nonogram: () => nonogram(), kakuro: () => kakuro(),
  memory: () => memory(), flow: () => flow(), mastermind: () => mastermind(),
  wisielec: () => hangman(), wordle: () => wordle(), krzyzowka: () => crossword(), wyszukiwanie: () => wordsearch(),
  waz: () => snake(), tetris: () => tetris(), breakout: () => breakout(), pong: () => pong(), invaders: () => invaders(),
  flappy: () => flappy(), doodle: () => doodle(), tanki: () => tanks(), labirynt: () => maze3d(), przygoda: () => platformer(), galaktyka: () => galaxy(), wyscig: () => racer(), komando: () => commando(), lochy: () => dungeon(), bomby: () => bomby(), wieze: () => towers(), miotla: () => broom()
};
const GAMES = LIST.map(g => ({ id: g.id, cat: g.cat, anim: g.anim, name: tr(g.pl, g.en), sub: tr(g.spl, g.sen), run: RUN[g.id] }));
let current = null;

function route() {
  current?.stop?.(); current = null;
  $('#modal').hidden = true; $('#actions').textContent = ''; $('#info').textContent = ''; main.textContent = ''; main.scrollTo(0, 0);
  const game = GAMES.find(g => g.id === location.hash.slice(1));
  $('#back').hidden = !game; $('#back').textContent = tr('‹ Menu gier', '‹ Games menu');
  $('#title').textContent = game ? game.name : tr('Gry by Paker', 'Games by Paker');
  document.title = game ? game.name + ' – Gry by Paker' : 'Gry by Paker';
  main.style.backgroundImage = game ? `radial-gradient(ellipse at 50% 40%, #1d1d2300 0%, #121216e6 85%), linear-gradient(#17171a99, #17171a99), url(img/${game.id}.png)` : '';
  main.classList.toggle('themed', !!game);
  if (game) { current = game.run(); return; }
  const menu = el('div', 'menu');
  let curCat = null;
  for (const g of GAMES) {
    if (g.cat !== curCat) { curCat = g.cat; menu.append(el('h2', 'catt', tr(CATS[curCat].pl, CATS[curCat].en))); }
    const t = el('button', 'tile');
    const im = el('img', 'ic'); im.src = 'img/' + g.id + '.png'; im.alt = ''; im.width = im.height = 96; im.loading = 'lazy';
    if (g.anim) { im.onmouseenter = () => im.src = 'img/' + g.id + '-anim.webp?t=' + Date.now(); im.onmouseleave = () => im.src = 'img/' + g.id + '.png'; }
    t.title = g.sub; t.append(im, el('b', null, g.name), el('span', 'play', tr('Graj', 'Play')));
    t.onclick = () => location.hash = g.id;
    menu.append(t);
  }
  if (location.hostname.endsWith('github.io')) {
    const a = el('a', 'home', tr('‹ Wszystkie programy Paker', '‹ All Paker apps')); a.href = '../#rozrywka'; main.append(a);
  }
  main.append(menu, el('p', 'foot', tr('Darmowe, działają bez internetu. Na telefonie: menu przeglądarki → „Dodaj do ekranu głównego”.', 'Free, works offline. On a phone: browser menu → “Add to Home screen”.')));
}

$('#back').onclick = () => location.hash = '';
addEventListener('hashchange', route);
let rt; addEventListener('resize', () => { clearTimeout(rt); rt = setTimeout(() => current?.resize?.(), 120); });
route();
if ('serviceWorker' in navigator && location.protocol === 'https:') navigator.serviceWorker.register('sw.js').catch(() => { });

// Zabezpieczenie: plansza zawsze mieści się w oknie i jest wyśrodkowana (ramka nie wychodzi poza ekran, także na wąskim telefonie)
(function () {
  function fit() {
    const avail = main.clientWidth - 16;
    main.querySelectorAll('.gwrap > *').forEach(e => {
      e.style.zoom = '';
      const w = e.getBoundingClientRect().width;
      if (w > avail && avail > 100) e.style.zoom = String(avail / w);
    });
  }
  let raf = 0;
  new MutationObserver(() => { cancelAnimationFrame(raf); raf = requestAnimationFrame(fit); }).observe(main, { childList: true });
})();
