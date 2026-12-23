// خادم تجربة الأونلاين: يعرض نسخة الويب، ويمرر حزم المباراة بين لاعبين في نفس الغرفة (WebSocket على /ws).
// الخادم ما يفهم اللعب: يعطي كل لاعب رقم يده (0 أو 1) وبذرة مشتركة، وبعدها ينقل البايتات بس.
// الرسايل: 0xF0 بداية [يد، بذرة 8 بايت] · 0xF2 الخصم طلع · 0xF3 الغرفة مليانة · 0x01/0x02 من لاعب للثاني.
// التشغيل: node server.mjs <مجلد نسخة الويب> [المنفذ]
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import crypto from 'node:crypto';
import { WebSocketServer } from 'ws';

const root = path.resolve(process.argv[2] || '../../game');
const port = Number(process.argv[3] || process.env.PORT || 8080);
const types = {
  '.html': 'text/html; charset=utf-8', '.js': 'application/javascript', '.wasm': 'application/wasm',
  '.data': 'application/octet-stream', '.json': 'application/json', '.png': 'image/png', '.ico': 'image/x-icon',
  '.css': 'text/css', '.mp4': 'video/mp4',
};
const compressible = new Set(['.html', '.js', '.wasm', '.data', '.json', '.css']);
const gzCache = new Map();   // ملف -> {mtime, body}: نضغط مرة وحدة (التحميل على الجوال أسرع بكثير)

const server = http.createServer((req, res) => {
  let file;
  try {
    let rel = decodeURIComponent(new URL(req.url, 'http://x').pathname);
    if (rel.includes('\0')) throw new Error('nul');
    if (rel.endsWith('/')) rel += 'index.html';
    file = path.resolve(root, '.' + rel);
  } catch { res.writeHead(400).end(); return; }
  if (!file.startsWith(root + path.sep)) { res.writeHead(403).end(); return; }   // ما نطلع برا مجلد اللعبة
  fs.stat(file, (err, st) => {
    if (err || !st.isFile()) { res.writeHead(404).end('not found'); return; }
    const ext = path.extname(file);
    const headers = { 'Content-Type': types[ext] || 'application/octet-stream', 'Cache-Control': 'no-cache' };
    if (compressible.has(ext) && /\bgzip\b/.test(req.headers['accept-encoding'] || '')) {
      let entry = gzCache.get(file);
      try {
        if (!entry || entry.mtime !== st.mtimeMs) {
          entry = { mtime: st.mtimeMs, body: zlib.gzipSync(fs.readFileSync(file), { level: 6 }) };
          gzCache.set(file, entry);
        }
      } catch { res.writeHead(500).end(); return; }
      res.writeHead(200, { ...headers, 'Content-Encoding': 'gzip', 'Content-Length': entry.body.length, Vary: 'Accept-Encoding' });
      res.end(entry.body);
      return;
    }
    res.writeHead(200, { ...headers, 'Content-Length': st.size });
    fs.createReadStream(file).on('error', () => res.destroy()).pipe(res);
  });
});
server.on('error', (e) => console.error('http error', e.message));

const rooms = new Map();   // اسم الغرفة -> مصفوفة اللاعبين (كل اتصال يعرف مصفوفته، فاتصال قديم ما يخرب غرفة جديدة)
const wss = new WebSocketServer({ server, path: '/ws', maxPayload: 4096 });
wss.on('error', (e) => console.error('ws error', e.message));

wss.on('connection', (ws, req) => {
  ws.on('error', () => ws.terminate());   // رسالة أكبر من اللازم أو اتصال خربان: نقطعه بدون ما يطيح الخادم
  ws.alive = true;
  ws.on('pong', () => { ws.alive = true; });

  const room = (new URL(req.url, 'http://x').searchParams.get('room') || 'play').toLowerCase().replace(/[^a-z0-9-]/g, '').slice(0, 24) || 'play';
  let players = rooms.get(room);
  if (!players) { players = []; rooms.set(room, players); }
  if (players.length >= 2) { ws.send(Buffer.from([0xF3])); ws.close(); return; }
  players.push(ws);
  ws.players = players;
  console.log(`room ${room}: ${players.length} player(s)`);

  if (players.length === 2) {
    const seed = crypto.randomBytes(8);
    players.forEach((p, slot) => { p.paired = true; p.send(Buffer.concat([Buffer.from([0xF0, slot]), seed])); });
    console.log(`room ${room}: match started`);
  }

  // حد بسيط: أكثر من 1000 رسالة بالثانية = شي غلط (اللعبة ترسل ~60، وأكثر شوي لما تنتظر)
  let windowStart = Date.now(), count = 0;
  ws.on('message', (data, isBinary) => {
    const now = Date.now();
    if (now - windowStart > 1000) { windowStart = now; count = 0; }
    if (++count > 1000) { ws.terminate(); return; }
    if (!isBinary || data.length < 1 || (data[0] !== 0x01 && data[0] !== 0x02)) return;
    const other = ws.players.find((p) => p !== ws);
    if (other && other.readyState === 1) other.send(data, { binary: true });
  });

  ws.on('close', () => {
    const list = ws.players;
    const i = list.indexOf(ws);
    if (i >= 0) list.splice(i, 1);
    if (ws.paired) list.forEach((p) => { if (p.readyState === 1) { p.send(Buffer.from([0xF2])); p.close(); } });
    if (rooms.get(room) === list && (list.length === 0 || ws.paired)) rooms.delete(room);
    console.log(`room ${room}: player left`);
  });
});

// اتصال ميت (جوال قفل الشاشة أو غيّر الشبكة): ما يرد على ping خلال 10 ثواني فنقطعه، والخصم يعرف
setInterval(() => wss.clients.forEach((c) => {
  if (!c.alive) { c.terminate(); return; }
  c.alive = false;
  c.ping();
}), 10000).unref();

server.listen(port, () => console.log(`game on http://localhost:${port}/  (online relay on /ws), serving ${root}`));
