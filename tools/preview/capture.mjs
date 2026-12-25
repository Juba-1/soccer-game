// يصوّر نسخة الويب في متصفح بدون شاشة (CI): صور ثابتة ومقطع قصير من وضع العرض (الكمبيوتر يلعب الجهتين).
// الاستخدام: node capture.mjs <رابط نسخة الويب> <مجلد الإخراج>
// Chrome بدون كرت شاشة يرسم بـSwiftShader (بطيء). المقطع يتسجل داخل الصفحة (MediaRecorder على الكانفس)،
// فيطلع بسرعة الرسم الحقيقية، وffmpeg يحوله mp4 بعدين. رسائل الصفحة كلها في console.txt.
import puppeteer from 'puppeteer-core';
import fs from 'node:fs';
import path from 'node:path';

const [base, outDir] = process.argv.slice(2);
fs.mkdirSync(outDir, { recursive: true });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const launchOptions = {
  protocolTimeout: 300000,   // نسختين من اللعبة بنفس الوقت على معالج بدون كرت شاشة تبطئ كل شي
  executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome',
  headless: true,
  args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox',
         '--autoplay-policy=no-user-gesture-required', '--window-size=1280,720',
         // صفحتين أونلاين بنفس الوقت: لا نخلي المتصفح يبطئ الصفحة اللي في الخلفية
         '--disable-background-timer-throttling', '--disable-renderer-backgrounding', '--disable-backgrounding-occluded-windows'],
};
const browser = await puppeteer.launch(launchOptions);

async function open(query) {
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 720 });
  page.on('console', (m) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[${query}] ${m.type()}: ${m.text()}\n`));
  page.on('pageerror', (e) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[${query}] pageerror: ${e.message}\n`));
  await page.goto(`${base}?${query}`, { waitUntil: 'load', timeout: 180000 });
  // Unity يحمل ويبدأ: ننتظر لين الكانفس يرسم شي غير أسود
  await page.waitForSelector('canvas', { timeout: 180000 });
  await sleep(25000);
  return page;
}

async function shoot(page, name) {
  const canvas = await page.$('canvas');
  const file = path.join(outDir, name);
  await canvas.screenshot({ path: file });
  console.log('shot', file);
}

// 1) ملعب النار بكاميرا الأركيد: لقطات متفرقة من المباراة
const fire = await open('demo=1&arena=fire&cam=arena');
for (let i = 0; i < 8; i++) { await shoot(fire, `fire_arena_${i}.png`); await sleep(4000); }
// مقطع 20 ثانية: تسجيل الكانفس من داخل الصفحة
const b64 = await fire.evaluate(async (ms) => {
  const canvas = document.querySelector('canvas');
  const stream = canvas.captureStream(30);
  const rec = new MediaRecorder(stream, { mimeType: 'video/webm;codecs=vp8', videoBitsPerSecond: 6_000_000 });
  const chunks = [];
  rec.ondataavailable = (e) => e.data.size && chunks.push(e.data);
  const done = new Promise((r) => (rec.onstop = r));
  rec.start(1000);
  await new Promise((r) => setTimeout(r, ms));
  rec.stop();
  await done;
  const buf = await new Blob(chunks, { type: 'video/webm' }).arrayBuffer();
  let bin = ''; const bytes = new Uint8Array(buf);
  for (let i = 0; i < bytes.length; i += 0x8000) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
  return btoa(bin);
}, 20000);
fs.writeFileSync(path.join(outDir, 'clip.webm'), Buffer.from(b64, 'base64'));
console.log('clip bytes', Buffer.from(b64, 'base64').length);
// نظرة واسعة على الملعب كامل (الكاميرا التنافسية)
await fire.close();
const wide = await open('demo=1&arena=fire&cam=competitive');
await shoot(wide, 'fire_wide.png');
await wide.close();
// قبل: الملعب الكلاسيكي بالكاميرا التنافسية (للمقارنة)
const before = await open('demo=1&arena=classic&cam=competitive');
await shoot(before, 'before_classic_competitive.png');
await before.close();
// القوائم (D-079): نمشي الطريق كامل بالكيبورد مثل لاعب: العنوان ← الرئيسية ← الصعوبة ← الجهة ← التشكيلة ← المواجهة ← المباراة ← الإيقاف.
// الضغطة طويلة شوي (المتصفح هنا بطيء، والضغطة القصيرة ممكن تبدأ وتخلص في نفس الإطار فما تنحسب)
const key = async (page, k, wait = 1500) => { await page.keyboard.press(k, { delay: 350 }); await sleep(wait); };
try {
  const flow = await open('');
  await shoot(flow, 'menu_title.png');
  await key(flow, 'Enter'); await shoot(flow, 'menu_main.png');
  await key(flow, 'Enter'); await shoot(flow, 'menu_difficulty.png');
  await key(flow, 'Enter'); await shoot(flow, 'menu_side.png');
  await key(flow, 'Enter', 2500); await shoot(flow, 'menu_squad.png');
  await key(flow, 'ArrowRight', 600); await key(flow, 'Enter', 2200); await shoot(flow, 'menu_squad_captain.png');
  await key(flow, 'Enter', 1200); await shoot(flow, 'menu_squad_ready.png');
  await key(flow, 'Enter', 1800); await shoot(flow, 'menu_vs.png');
  await sleep(14000); await shoot(flow, 'match_squads_kickoff.png');
  await sleep(6000); await shoot(flow, 'match_squads_play.png');
  await key(flow, 'Escape'); await shoot(flow, 'menu_pause.png');
  await flow.close();
} catch (e) { fs.appendFileSync(path.join(outDir, 'console.txt'), `[menus] flow error: ${e.message}\n`); }
// شاشات بعينها من الرابط (?screen=)
for (const [q, name] of [['screen=online', 'menu_online.png'], ['screen=code', 'menu_code.png'], ['play=1&arena=fire&screen=fulltime', 'menu_fulltime.png'], ['screen=select&mode=versus', 'menu_select_link.png']]) {
  try { const pg = await open(q); await sleep(1500); await shoot(pg, name); await pg.close(); }
  catch (e) { fs.appendFileSync(path.join(outDir, 'console.txt'), `[menus] ${q} error: ${e.message}\n`); }
}
// مباراة حقيقية بأزرار اللمس (على الكمبيوتر نجبرها تطلع)
// مفاتيح المؤثرات على نفس الإطار (D-078): F8 يجمد اللقطة ويطفي كلها، صورة، F8 يرجعها، صورة
try {
  const fx = await open('demo=1&arena=fire&cam=arena&fxkeys=1');
  await fx.keyboard.press('F8');
  await sleep(2500);
  await shoot(fx, 'fx_same_off.png');
  await fx.keyboard.press('F8');
  await sleep(2500);
  await shoot(fx, 'fx_same_on.png');
  await fx.close();
} catch (e) { console.log('fx same-moment shots failed', e.message); }
// شخصيات علي الست (D-081): صف قريب من الكاميرا (?showcase=)، نفس مواد المباراة. ننتظر SHOWCASE_READY ثم نصور.
for (const pose of ['idle', 'back', 'kick', 'run']) {
  try {
    const page = await browser.newPage();
    await page.setViewport({ width: 1600, height: 720, deviceScaleFactor: 2 });
    let ready;
    const done = new Promise((r) => (ready = r));
    page.on('console', (m) => {
      fs.appendFileSync(path.join(outDir, 'console.txt'), `[showcase ${pose}] ${m.type()}: ${m.text()}\n`);
      if (m.text().includes('SHOWCASE_READY')) ready(true);
    });
    await page.goto(`${base}?demo=1&arena=fire&showcase=${pose}`, { waitUntil: 'load', timeout: 180000 });
    await page.waitForSelector('canvas', { timeout: 180000 });
    const ok = await Promise.race([done, sleep(150000).then(() => false)]);
    await sleep(1500);
    await (await page.$('canvas')).screenshot({ path: path.join(outDir, `roster_${pose}.png`) });
    console.log('shot roster', pose, ok ? 'ready' : 'TIMEOUT (no SHOWCASE_READY)');
    await page.close();
  } catch (e) { console.log('roster showcase failed', pose, e.message); }
}
// مؤثرات العناصر (D-080): ضربة خارقة مبرمجة (?fxdemo=) تتجمد في لحظة محددة بعد الركلة، بوقت ثابت 1/60 لكل إطار،
// فالصورة نفسها كل مرة مهما كان المتصفح بطيء. ننتظر FXDEMO_READY من الكونسول ثم نصور.
{
  const phoneProfile = { viewport: { width: 844, height: 390, deviceScaleFactor: 2, isMobile: true, hasTouch: true, isLandscape: true },
    userAgent: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36' };
  const fxShots = [
    ['fx_iceshot', 'iceshot', false], ['fx_iceshot_late', 'iceshot@0.72', false],
    ['fx_fireshot', 'fireshot', false], ['fx_fireshot_late', 'fireshot@0.72', false],
    ['fx_iceshot_phone', 'iceshot', true], ['fx_fireshot_phone', 'fireshot', true],
    ['fx_iceshot_icearena', 'iceshot', false, 'ice'],
  ];
  for (const [name, demo, phone, arena = 'fire'] of fxShots) {
    try {
      const page = await browser.newPage();
      if (phone) await page.emulate(phoneProfile); else await page.setViewport({ width: 1280, height: 720 });
      let ready;
      const done = new Promise((r) => (ready = r));
      page.on('console', (m) => {
        fs.appendFileSync(path.join(outDir, 'console.txt'), `[${name}] ${m.type()}: ${m.text()}\n`);
        if (m.text().includes('FXDEMO_READY')) ready(true);
      });
      page.on('pageerror', (e) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[${name}] pageerror: ${e.message}\n`));
      await page.goto(`${base}?demo=1&arena=${arena}&cam=arena&fxdemo=${demo}`, { waitUntil: 'load', timeout: 180000 });
      await page.waitForSelector('canvas', { timeout: 180000 });
      const ok = await Promise.race([done, sleep(180000).then(() => false)]);
      await sleep(1500);
      if (phone) await page.screenshot({ path: path.join(outDir, `${name}.png`) });
      else await (await page.$('canvas')).screenshot({ path: path.join(outDir, `${name}.png`) });
      console.log('shot', name, ok ? 'ready' : 'TIMEOUT (no FXDEMO_READY)');
      await page.close();
    } catch (e) { console.log('fx demo shot failed', name, e.message); }
  }
}
// ملعب الثلج (D-080، تجريبي: ?arena=ice)
try {
  const ice = await open('demo=1&arena=ice&cam=arena');
  await shoot(ice, 'ice_arena_0.png');
  await sleep(4000);
  await shoot(ice, 'ice_arena_1.png');
  await ice.close();
  const iceWide = await open('demo=1&arena=ice&cam=competitive');
  await shoot(iceWide, 'ice_wide.png');
  await iceWide.close();
} catch (e) { console.log('ice arena shots failed', e.message); }
// الستايل عن قرب (D-080): الكاميرا السينمائية تقرب من حامل الكرة، عشان نشوف تظليل الشخصيات والخط
try {
  const close = await open('demo=1&arena=fire&cam=cinematic');
  await shoot(close, 'style_close_0.png');
  await sleep(3000);
  await shoot(close, 'style_close_1.png');
  await close.close();
} catch (e) { console.log('style close shots failed', e.message); }
const touch = await open('play=1&arena=fire&touch=1');
await shoot(touch, 'touch_controls.png');
await touch.close();
// محاكاة جوال بالعرض: شاشة 844x390، لمس، والمؤثرات الخفيفة
{
  const page = await browser.newPage();
  await page.emulate({
    viewport: { width: 844, height: 390, deviceScaleFactor: 2, isMobile: true, hasTouch: true, isLandscape: true },
    userAgent: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36',
  });
  page.on('console', (m) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[mobile] ${m.type()}: ${m.text()}\n`));
  page.on('pageerror', (e) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[mobile] pageerror: ${e.message}\n`));
  await page.goto(`${base}?play=1&arena=fire`, { waitUntil: 'load', timeout: 180000 });
  await page.waitForSelector('canvas', { timeout: 180000 });
  await sleep(30000);
  await page.screenshot({ path: path.join(outDir, 'mobile_landscape.png') });
  console.log('shot mobile');
  // القوائم على الجوال بالعرض (أزرار اللمس، النتوء، حجم النص)
  for (const [q, name] of [['screen=main', 'mobile_menu_main.png'], ['screen=select', 'mobile_menu_squad.png'], ['screen=side', 'mobile_menu_side.png'], ['screen=vs', 'mobile_menu_vs.png'], ['screen=code', 'mobile_menu_code.png']]) {
    try {
      await page.goto(`${base}?${q}`, { waitUntil: 'load', timeout: 180000 });
      await page.waitForSelector('canvas', { timeout: 180000 });
      await sleep(26000);
      await page.screenshot({ path: path.join(outDir, name) });
      console.log('shot', name);
    } catch (e) { fs.appendFileSync(path.join(outDir, 'console.txt'), `[mobile] ${q} error: ${e.message}\n`); }
  }
  await page.close();
}
// أونلاين: صفحتين تدخلان نفس الغرفة عبر خادم الترحيل، والكمبيوتر يلعب في الاثنين (?bot=1).
// صغار وبالمؤثرات الخفيفة (نسختين من Unity على معالج بس). أي خطأ هنا ما يوقف باقي المعاينة.
try {
  // كل لاعب في متصفح لحاله: الصفحة اللي في الخلفية بنفس المتصفح ما ترسم (المتصفح يوقف requestAnimationFrame)
  const launchArgs = { ...launchOptions };
  const browserB = await puppeteer.launch(launchArgs);
  const small = async (b, query) => {
    const page = await b.newPage();
    await page.setViewport({ width: 960, height: 600 });
    page.on('console', (m) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[${query}] ${m.type()}: ${m.text()}\n`));
    page.on('pageerror', (e) => fs.appendFileSync(path.join(outDir, 'console.txt'), `[${query}] pageerror: ${e.message}\n`));
    await page.goto(`${base}?${query}`, { waitUntil: 'load', timeout: 180000 });
    return page;
  };
  const host = await small(browser, 'online=1&room=ci&arena=fire&bot=1&low=1&side=host');
  await sleep(20000);
  const guest = await small(browserB, 'online=1&room=ci&arena=fire&bot=1&low=1&side=guest');
  await sleep(60000);
  await host.screenshot({ path: path.join(outDir, 'online_host.png') });
  await guest.screenshot({ path: path.join(outDir, 'online_guest.png') });
  await host.close();
  await guest.close();
  await browserB.close();
} catch (e) {
  fs.appendFileSync(path.join(outDir, 'console.txt'), `[online] capture error: ${e.message}\n`);
}
// فحص: الطرفين بدأوا، وما فيه عدم تزامن أو انقطاع
{
  const log = fs.readFileSync(path.join(outDir, 'console.txt'), 'utf8').split('\n').filter((l) => l.includes('Online:') || l.includes('[online]'));
  const started = log.filter((l) => l.includes('Online: started')).length;
  const bad = log.filter((l) => !l.includes('Online: started'));
  const verdict = `online started=${started} problems=${bad.length}\n` + log.join('\n');
  fs.writeFileSync(path.join(outDir, 'online_check.txt'), verdict + '\n');
  console.log(verdict);
}
// مفاتيح المؤثرات (D-078): نفس المشهد مع كل مؤثر مطفي، ونقيس متوسط زمن الإطار (rAF) 8 ثواني بعد التحميل.
// المتصفح هنا يرسم بالمعالج (SwiftShader)، فالأرقام نسبية: الفرق بين الحالات هو المهم، مو الرقم نفسه.
if (process.env.FX_PERF === 'true') try {
  const measure = async (page) => page.evaluate(() => new Promise((done) => {
    const t = []; let last = performance.now(); const end = last + 8000;
    const tick = (now) => { t.push(now - last); last = now; if (now < end) requestAnimationFrame(tick); else { t.sort((a, b) => a - b); done({ avg: t.reduce((a, b) => a + b, 0) / t.length, p95: t[Math.floor(t.length * 0.95)], n: t.length }); } };
    requestAnimationFrame(tick);
  }));
  const configs = ['', 'cel', 'rim', 'bloom', 'squash', 'anticipation', 'particles', 'all'];
  const lines = ['fx off        | desktop avg ms | p95 | phone avg ms | p95'];
  const phone = { viewport: { width: 844, height: 390, deviceScaleFactor: 2, isMobile: true, hasTouch: true, isLandscape: true },
    userAgent: 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36' };
  for (const off of configs) {
    const q = `demo=1&arena=fire&cam=arena${off ? '&fxoff=' + off : ''}`;
    const d = await open(q);
    const dm = await measure(d);
    if (off === '' || off === 'all') await shoot(d, `fx_${off || 'on'}.png`);
    await d.close();
    let pm = null;
    if (['', 'bloom', 'particles', 'all'].includes(off)) {
      const pg = await browser.newPage();
      await pg.emulate(phone);
      await pg.goto(`${base}?${q}`, { waitUntil: 'load', timeout: 180000 });
      await pg.waitForSelector('canvas', { timeout: 180000 });
      await sleep(20000);
      pm = await measure(pg);
      if (off === '' || off === 'all') await pg.screenshot({ path: path.join(outDir, `fx_phone_${off || 'on'}.png`) });
      await pg.close();
    }
    const f = (m) => m ? `${m.avg.toFixed(1)} | ${m.p95.toFixed(1)}` : '- | -';
    lines.push(`${(off || 'none (all on)').padEnd(13)} | ${f(dm)} | ${f(pm)}`);
    console.log(lines[lines.length - 1]);
  }
  fs.writeFileSync(path.join(outDir, 'fx_perf.txt'), lines.join('\n') + '\n');
} catch (e) {
  fs.writeFileSync(path.join(outDir, 'fx_perf.txt'), 'fx perf failed: ' + e.message + '\n');
}
await browser.close();
