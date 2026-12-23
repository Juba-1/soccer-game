// اتصال WebSocket بسيط لنسخة الويب (الأونلاين). C# يقرأ الرسايل بالدور (Poll) بدل ما المتصفح ينادي C#.
// الرسايل بايتات (ArrayBuffer). صاحبه في C#: Game/Presentation/Net/WebSocketLink.cs
mergeInto(LibraryManager.library, {
  NetSocket_Connect: function (urlPtr) {
    if (!window.__netSockets) window.__netSockets = { next: 1, map: {} };
    var reg = window.__netSockets;
    var id = reg.next++;
    var entry = { ws: null, queue: [], state: 0 };
    reg.map[id] = entry;
    try {
      var url = UTF8ToString(urlPtr);
      // رابط نسبي ("/ws?room=x") = نفس الموقع اللي فتح اللعبة، بـwss لو الصفحة https
      if (url.charAt(0) === '/') url = (location.protocol === 'https:' ? 'wss://' : 'ws://') + location.host + url;
      var ws = new WebSocket(url);
      ws.binaryType = 'arraybuffer';
      ws.onopen = function () { entry.state = 1; };
      ws.onclose = function () { entry.state = 2; };
      ws.onerror = function () { entry.state = 2; };
      ws.onmessage = function (e) {
        if (e.data instanceof ArrayBuffer && entry.queue.length < 4096) entry.queue.push(new Uint8Array(e.data));
      };
      entry.ws = ws;
    } catch (err) { entry.state = 2; }
    return id;
  },
  NetSocket_State: function (id) {
    var e = window.__netSockets && window.__netSockets.map[id];
    return e ? e.state : 2;
  },
  NetSocket_Send: function (id, ptr, len) {
    var e = window.__netSockets && window.__netSockets.map[id];
    if (!e || e.state !== 1) return 0;
    e.ws.send(HEAPU8.slice(ptr >>> 0, (ptr >>> 0) + len));
    return 1;
  },
  // ينسخ أول رسالة في الطابور للـbuffer ويرجع طولها (0 = ما فيه، -1 = أكبر من الـbuffer فانرمت)
  NetSocket_Recv: function (id, ptr, max) {
    var e = window.__netSockets && window.__netSockets.map[id];
    if (!e || e.queue.length === 0) return 0;
    var m = e.queue.shift();
    if (m.length > max) return -1;
    HEAPU8.set(m, ptr >>> 0);
    return m.length;
  },
  NetSocket_Close: function (id) {
    var reg = window.__netSockets;
    var e = reg && reg.map[id];
    if (!e) return;
    try { if (e.ws) e.ws.close(); } catch (err) {}
    delete reg.map[id];
  }
});
