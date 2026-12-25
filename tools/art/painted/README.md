# الأجسام المرسومة (D-082)

يحول ورقة شخصية مرسومة (قدام + جنب + ورا) إلى مجسم 3D مربوط بهيكل لاعبنا، والرسمة نفسها هي الخامة.

1. حط ورق الشخصيات (`*.jpg`، الأسماء في `masks.py`) في مجلد العمل. الورق الأصلي ملك علي ومو محفوظ في المستودع (عنده في ملفات مشروع اللعبة).
2. `Footballer.fbx` الأصلي (LFS) في `/tmp/Footballer.fbx`.
3. من مجلد الورق:

```
pip install bpy scipy opencv-python-headless scikit-image fast-simplification xatlas trimesh pillow
python seg.py                 # فصل الخلفية
python go1.py kindle          # حجم من الظلال (قدام × جنب) ثم سطح
python stage2.py kindle 11000 # تبسيط، خامة 1024 من الرسمة، أوزان العظام
python bl.py kindle poses     # صور تجربة بحركات اللعبة في /tmp/pp
python bl.py kindle export <repo>/unity/Assets/Game/Presentation/Resources/Characters/Painted
```

الحارسين: `python stage2.py magmo 11000 keeper_fire` و`python stage2.py rime 11000 keeper_ice` (الألوان في `keeper.py`)، ونفس الطريقة لأي سكن.

مقاسات كل شخصية (عيون، كتوف، أكمام، أطراف الشعر) في `data.py`. شخصية جديدة = ورقة + سطر مقاسات. سكن جديد = خامة ثانية على نفس المجسم.
