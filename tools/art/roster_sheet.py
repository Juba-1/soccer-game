# يجمع صور roster_preview.py في ورقة لكل شخصية (والرسمة الأصلية جنبها لو انعطت، للمقارنة المحلية فقط:
# رسومات علي ما تنرفع ولا تنشر). الاستخدام: python roster_sheet.py <in_dir> <out_dir> [concepts_dir]
import sys, os
from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
concepts = sys.argv[3] if len(sys.argv) > 3 else None
CONCEPT = {'kindle': 'fire_dreads_7', 'flint': 'fire_headband_10', 'magmo': 'fire_luchador',
           'sleet': 'ice_goggles_11', 'tundra': 'ice_brute_1', 'rime': 'ice_beanie_4'}
VIEWS = ['front', 'side', 'back', 'three', 'kick', 'run', 'roll', 'punch']
os.makedirs(out, exist_ok=True)
lineup = []
for cid in CONCEPT:
    tiles = [os.path.join(src, f'{cid}_{v}.png') for v in VIEWS]
    if not all(os.path.exists(t) for t in tiles): continue
    ims = [Image.open(t).convert('RGB') for t in tiles]
    w, h = ims[0].size
    rows = 2
    sheet = Image.new('RGB', (w * 4, h * rows), (30, 32, 38))
    for i, im in enumerate(ims): sheet.paste(im, ((i % 4) * w, (i // 4) * h))
    d = ImageDraw.Draw(sheet); d.text((8, 6), cid.upper(), fill=(255, 255, 255))
    sheet.save(os.path.join(out, f'{cid}_sheet.png'))
    lineup.append(ims[0])
    if concepts:
        c = Image.open(os.path.join(concepts, CONCEPT[cid] + '.jpg')).convert('RGB')
        c = c.resize((int(c.width * sheet.height / c.height / 1.0), sheet.height))
        both = Image.new('RGB', (sheet.width + c.width, sheet.height))
        both.paste(sheet, (0, 0)); both.paste(c, (sheet.width, 0))
        both.save(os.path.join(out, f'{cid}_compare.png'))
if lineup:
    w, h = lineup[0].size
    row = Image.new('RGB', (w * len(lineup), h))
    for i, im in enumerate(lineup): row.paste(im, (i * w, 0))
    row.save(os.path.join(out, 'lineup.png'))
print('sheets in', out)
