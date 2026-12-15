'use strict';
const GAMES = [
  { id: 'pasjans', icon: '🂡', name: tr('Pasjans', 'Solitaire'), sub: tr('klasyczny Klondike', 'classic Klondike'), run: () => solitaire('klondike') },
  { id: 'pajak', icon: '🕷️', name: tr('Pająk', 'Spider'), sub: tr('1, 2 lub 4 kolory', '1, 2 or 4 suits'), run: () => solitaire('spider') },
  { id: 'freecell', icon: '🃏', name: 'FreeCell', sub: tr('wszystkie karty odkryte', 'all cards visible'), run: () => solitaire('freecell') },
  { id: 'saper', icon: '💣', name: tr('Saper', 'Minesweeper'), sub: tr('trzy poziomy', 'three levels'), run: minesweeper },
  { id: 'kierki', icon: '♥️', name: tr('Kierki', 'Hearts'), sub: tr('z trzema graczami komputerowymi', 'against three computer players'), run: hearts },
  { id: 'piramida', icon: '🔺', name: tr('Piramida', 'Pyramid'), sub: tr('zbieraj pary do 13', 'pair up to 13'), run: () => peaks('piramida') },
  { id: 'tripeaks', icon: '⛰️', name: 'TriPeaks', sub: tr('trzy szczyty, długie serie', 'three peaks, long streaks'), run: () => peaks('tripeaks') },
  { id: 'sudoku', icon: '🔢', name: 'Sudoku', sub: tr('trzy poziomy', 'three levels'), run: sudoku },
  { id: 'mahjong', icon: '🀄', name: 'Mahjong', sub: tr('parowanie kostek', 'match the tiles'), run: mahjong }
];
let current = null;

function route() {
  current?.stop?.(); current = null;
  $('#modal').hidden = true; $('#actions').textContent = ''; $('#info').textContent = ''; main.textContent = ''; main.scrollTo(0, 0);
  const game = GAMES.find(g => g.id === location.hash.slice(1));
  $('#back').hidden = !game;
  $('#title').textContent = game ? game.name : tr('Gry by Paker', 'Games by Paker');
  document.title = game ? game.name + ' – Gry by Paker' : 'Gry by Paker';
  if (game) { current = game.run(); return; }
  const menu = el('div', 'menu');
  for (const g of GAMES) {
    const t = el('button', 'tile');
    const im = el('img', 'ic'); im.src = 'img/' + g.id + '.png'; im.alt = ''; im.width = im.height = 96; im.onmouseenter = () => im.src = 'img/' + g.id + '-anim.webp?t=' + Date.now(); im.onmouseleave = () => im.src = 'img/' + g.id + '.png';
    t.append(im, el('b', null, g.name), el('small', null, g.sub));
    t.onclick = () => location.hash = g.id;
    menu.append(t);
  }
  if (location.hostname.endsWith('github.io')) {
    const a = el('a', 'home', tr('‹ Wszystkie programy Paker', '‹ All Paker apps')); a.href = '../#rozrywka'; main.append(a);
  }
  main.append(menu, el('p', 'foot', tr('Bez reklam i bez internetu. Na telefonie: menu przeglądarki → „Dodaj do ekranu głównego”.', 'No ads, works offline. On a phone: browser menu → “Add to Home screen”.')));
}

$('#back').onclick = () => location.hash = '';
addEventListener('hashchange', route);
let rt; addEventListener('resize', () => { clearTimeout(rt); rt = setTimeout(() => current?.resize?.(), 120); });
route();
if ('serviceWorker' in navigator && location.protocol === 'https:') navigator.serviceWorker.register('sw.js').catch(() => { });
