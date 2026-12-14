# الأونلاين من المتصفح والجوال (بحث 2026-12-14)

- **Unity WebRTC الرسمي ما يدعم WebGL:** https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html
- **Unity Transport فوق WebSockets** (الافتراضي في WebGL، يشتغل مع Relay): https://docs.unity3d.com/Packages/com.unity.transport@2.5/manual/websockets.html — TCP تحت، فضياع حزمة يأخر اللي بعدها.
- **Unity Relay المجاني:** 50 لاعب بنفس الوقت بالمتوسط الشهري، 3 GiB لكل واحد لحد 150 GiB بالشهر: https://unity.com/products/gaming-services/pricing — قيود WebGL: https://docs.unity.com/en-us/relay/limitations
- **Cloudflare Durable Objects (إشارة):** https://developers.cloudflare.com/durable-objects/platform/pricing
- **Cloudflare TURN:** 1000 GB مجاني بالشهر: https://developers.cloudflare.com/realtime/pricing/ — الصلاحية 48 ساعة: https://developers.cloudflare.com/realtime/turn/faq/
- **Open Relay (احتياط TURN، 20 GB):** https://metered.ca/tools/openrelay/
- **PeerJS cloud:** بدون شروط ولا TURN، نتجنبه: https://peerjs.com/server/cloud
- **WebTransport في سفاري 26.4:** https://webrtc.ventures/2026/04/webtransport-is-now-baseline-what-it-means-for-real-time-media/ — يحتاج خادم HTTP/3، نأجله.
- **مراجع مفتوحة:** FishyWebRTC (MIT) https://www.github.com/cakeslice/FishyWebRTC، netplayjs (ISC) https://www.npmjs.com/package/netplayjs، GGRS (MIT/Apache) https://github.com/gschup/ggrs

## الحجم
حوالي 100 بايت × 60 بالثانية × 2 = تقريباً 45 MB بالساعة للمباراة (تقدير). الحد المجاني يكفي آلاف الساعات.

## مخاطر
سفاري يوقف الوقت لما الصفحة تروح الخلفية (اللعبة الحين توقف وتفتح الإيقاف). ذاكرة WebGL على الآيفون. الحتمية بين المتصفحات: المحاكاة أعداد صحيحة، بس لازم نتأكد على آيفون ضد كمبيوتر بفحص DesyncFrame.
