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
// القائمة الرئيسية (بدون أي خيار في الرابط = تفتح القائمة فوق مباراة عرض)
const menu = await open('');
await shoot(menu, 'menu_main.png');
await menu.close();
// مباراة حقيقية بأزرار اللمس (على الكمبيوتر نجبرها تطلع)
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
await browser.close();
