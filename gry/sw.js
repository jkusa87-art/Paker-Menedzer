// gra bez internetu: najpierw sieć (świeża wersja), a gdy jej brak – kopia
const CACHE = 'gry-24';
const FILES = ['./', 'index.html', 'style.css', 'common.js', 'cards.js', 'minesweeper.js', 'hearts.js', 'peaks.js', 'sudoku.js', 'mahjong.js', 'list.js', 'g-cards.js', 'g-board.js', 'g-logic.js', 'g-word.js', 'g-arcade.js', 'g-tanks.js', 'g-maze.js', 'g-platform.js', 'g-galaxy.js', 'g-racer.js', 'g-commando.js', 'g-dungeon.js', 'g-bomby.js', 'g-towers.js', 'g-broom.js', 'app.js', 'paker-ads.js', 'manifest.webmanifest', 'icon.svg', 'icon-192.png'];
self.addEventListener('install', e => e.waitUntil(caches.open(CACHE).then(c => c.addAll(FILES)).then(() => self.skipWaiting())));
self.addEventListener('activate', e => e.waitUntil(self.clients.claim()));
self.addEventListener('fetch', e => {
  if (e.request.method !== 'GET') return;
  e.respondWith(fetch(e.request).then(r => { const copy = r.clone(); caches.open(CACHE).then(c => c.put(e.request, copy)); return r; })
    .catch(() => caches.match(e.request, { ignoreSearch: true })));
});
