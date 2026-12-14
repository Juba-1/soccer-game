// خادم تجربة الأونلاين: يعرض نسخة الويب، ويمرر حزم المباراة بين لاعبين في نفس الغرفة (WebSocket على /ws).
// الخادم ما يفهم اللعب: يعطي كل لاعب رقم يده (0 أو 1) وبذرة مشتركة، وبعدها ينقل البايتات بس.
// الرسايل: 0xF0 بداية [يد، بذرة 8 بايت] · 0xF2 الخصم طلع · 0xF3 الغرفة مليانة · 0x01/0x02 من لاعب للثاني.
// التشغيل: node server.mjs <مجلد نسخة الويب> [المنفذ]
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { WebSocketServer } from 'ws';

const root = path.resolve(process.argv[2] || '../../game');
const port = Number(process.argv[3] || process.env.PORT || 8080);
const types = {
  '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm',
  '.data': 'application/octet-stream', '.json': 'application/json', '.png': 'image/png', '.ico': 'image/x-icon',
  '.css': 'text/css', '.mp4': 'video/mp4',
};

const server = http.createServer((req, res) => {
  let rel = decodeURIComponent(new URL(req.url, 'http://x').pathname);
  if (rel.endsWith('/')) rel += 'index.html';
  const file = path.resolve(root, '.' + rel);
  if (!file.startsWith(root + path.sep) && file !== root) { res.writeHead(403).end(); return; }   // ما نطلع برا مجلد اللعبة
  fs.stat(file, (err, st) => {
    if (err || !st.isFile()) { res.writeHead(404).end('not found'); return; }
    res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream', 'Content-Length': st.size, 'Cache-Control': 'no-cache' });
    fs.createReadStream(file).pipe(res);
  });
});

const rooms = new Map();   // اسم الغرفة -> [لاعب، لاعب]
const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 4096 });

wss.on('connection', (ws, req) => {
  const room = (new URL(req.url, 'http://x').searchParams.get('room') || 'play').toLowerCase().replace(/[^a-z0-9-]/g, '').slice(0, 24) || 'play';
  const players = rooms.get(room) || [];
  if (players.length >= 2) { ws.send(Buffer.from([0xF3])); ws.close(); return; }
  players.push(ws);
  rooms.set(room, players);
  console.log(`room ${room}: ${players.length} player(s)`);

  if (players.length === 2) {
    const seed = crypto.randomBytes(8);
    players.forEach((p, slot) => p.send(Buffer.concat([Buffer.from([0xF0, slot]), seed])));
    console.log(`room ${room}: match started`);
  }

  let windowStart = Date.now(), count = 0;
  ws.on('message', (data, isBinary) => {
    // حد بسيط: لاعب يرسل أكثر من 300 رسالة بالثانية = شي غلط، نقطعه
    const now = Date.now();
    if (now - windowStart > 1000) { windowStart = now; count = 0; }
    if (++count > 300) { ws.close(); return; }
    if (!isBinary || data.length < 1 || (data[0] !== 0x01 && data[0] !== 0x02)) return;
    const other = (rooms.get(room) || []).find((p) => p !== ws);
    if (other && other.readyState === 1) other.send(data, { binary: true });
  });

  ws.on('close', () => {
    const list = (rooms.get(room) || []).filter((p) => p !== ws);
    list.forEach((p) => { if (p.readyState === 1) { p.send(Buffer.from([0xF2])); p.close(); } });
    rooms.delete(room);
    console.log(`room ${room}: closed`);
  });
});

server.listen(port, () => console.log(`game on http://localhost:${port}/  (online relay on /ws), serving ${root}`));
