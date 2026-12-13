// يصوّر نسخة الويب في متصفح بدون شاشة (CI): صور ثابتة ومقطع قصير من وضع العرض (الكمبيوتر يلعب الجهتين).
// الاستخدام: node capture.mjs <رابط نسخة الويب> <مجلد الإخراج>
// Chrome بدون كرت شاشة يرسم بـSwiftShader (بطيء)، فالمقطع يتجمع من لقطات متتالية ويتركب بـffmpeg بعدين.
import puppeteer from 'puppeteer-core';
import fs from 'node:fs';
import path from 'node:path';

const [base, outDir] = process.argv.slice(2);
fs.mkdirSync(outDir, { recursive: true });
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const browser = await puppeteer.launch({
  executablePath: process.env.CHROME_PATH || '/usr/bin/google-chrome',
  headless: true,
  args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--no-sandbox',
         '--autoplay-policy=no-user-gesture-required', '--window-size=1280,720'],
});

async function open(query) {
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 720 });
  page.on('console', (m) => { const t = m.text(); if (/error|exception/i.test(t)) console.log('[page]', t.slice(0, 300)); });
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
// مقطع: لقطات بأسرع ما يقدر ونسجل الوقت عشان السرعة تطلع صحيحة
const frames = path.join(outDir, 'frames');
fs.mkdirSync(frames, { recursive: true });
const t0 = Date.now(); let n = 0;
while (Date.now() - t0 < 30000) { await (await fire.$('canvas')).screenshot({ path: path.join(frames, `f${String(n).padStart(4, '0')}.png`) }); n++; }
const fps = n / ((Date.now() - t0) / 1000);
fs.writeFileSync(path.join(outDir, 'fps.txt'), fps.toFixed(2));
console.log('frames', n, 'fps', fps.toFixed(2));
// نظرة واسعة على الملعب كامل (الكاميرا التنافسية)
await fire.close();
const wide = await open('demo=1&arena=fire&cam=competitive');
await shoot(wide, 'fire_wide.png');
await wide.close();
// قبل: الملعب الكلاسيكي بالكاميرا التنافسية (للمقارنة)
const before = await open('demo=1&arena=classic&cam=competitive');
await shoot(before, 'before_classic_competitive.png');
await before.close();
await browser.close();
