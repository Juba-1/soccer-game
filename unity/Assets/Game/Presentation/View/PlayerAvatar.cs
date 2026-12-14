using System.Collections.Generic;
using Game.Presentation.View.Art;
using Game.Simulation.Config;
using Game.Simulation.State;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// لاعب مرسوم بشخصية حقيقية (Quaternius، CC0، ASSETS.md) بدل الكبسولة.
    ///
    /// المحاكاة هي اللي تقرر، والحركة تتبعها: كل إطار نختار الحركة ووقتها من حالة اللاعب نفسها
    /// (الفعل وإطار بدايته)، ونرسمها بـAnimation.Sample. فما فيه حالة مخفية في Animator ممكن تختلف بعد الـrollback،
    /// واللمسة تنرسم في نفس إطار انطلاق الكرة: التجهيز ينضغط لين لحظة التلامس، والباقي متابعة.
    /// الجسم ما يتحرك من الأنيميشن أبداً (بدون Root Motion): الموقع من المحاكاة بس.
    /// </summary>
    public sealed class PlayerAvatar
    {
        private const string DefaultModel = "Characters/Footballer";

        // مقاسة في Blender (tools/art/footballer.json). أسماء الحركات وتوقيتاتها لكل شخصية في MoveSet،
        // ونسبة الرأس للطول تجي من Look.
        private const float DefaultHeadRatio = 1.587f / 1.86f;
        private const float MaxRunRate = 2.3f;                  // أسرع من كذا تصير الخطوات هستيرية؛ الباقي ميلان للأمام
        private const float FadeSeconds = 0.09f;
        private const float GetUpSeconds = 0.28f;
        private const float TurnRate = 22f;                     // تنعيم الالتفاف (عرض فقط)

        private readonly Transform _root;
        private readonly Transform _model;
        private readonly Animation _anim;
        private readonly Dictionary<string, AnimationState> _clips = new Dictionary<string, AnimationState>();
        private readonly Renderer[] _renderers;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly float _scale;
        private readonly float _phaseOffset;
        private readonly MoveSet _moves = MoveSet.Footballer;

        private float _runPhase;
        private string _lastClip;
        private float _lastTime;
        private string _fadeClip;
        private float _fadeTime;
        private float _fadeLeft;
        private int _releaseTick = int.MinValue;
        private PlayerAction _lastAction;
        private Quaternion _yaw = Quaternion.identity;
        private bool _hasYaw;
        // حيوية الحركة (عرض فقط): ميلان في اللفات، ضغط وتمدد لحظة الضربة، وارتداد لما ينضرب
        private float _bank;          // ميلان جانبي ناعم بالدرجات
        private float _squash;        // >0 ينضغط (هبوط، تلامس)، <0 يتمدد
        private float _squashVel;
        private float _lastDekeK;
        private float _pitch;         // ميلان أمام/ورا ناعم للتحضير والضربة (ما ينط بين إطارين)
        private float _prevElapsed;

        public Transform Root => _root;
        public bool IsValid => _anim != null;

        public PlayerAvatar(Transform parent, string name, TeamKit kit, int slot, bool keeper, float playerHeight)
        {
            _root = new GameObject(name).transform;
            _root.SetParent(parent, false);
            _phaseOffset = slot * 0.37f;

            var look = kit.Looks[slot % kit.Looks.Length];
            string modelPath = keeper || string.IsNullOrEmpty(look.Model) ? DefaultModel : look.Model;
            var prefab = Resources.Load<GameObject>(modelPath);
            if (prefab == null) { Debug.LogError($"PlayerAvatar: model '{modelPath}' missing."); return; }
            _model = Object.Instantiate(prefab, _root, false).transform;
            _model.name = "Model";
            _anim = _model.GetComponentInChildren<Animation>();
            if (_anim == null) { Debug.LogError("PlayerAvatar: model has no legacy Animation (check CharacterModelImport)."); return; }
            foreach (AnimationState st in _anim)
            {
                string clip = st.name;
                int bar = clip.LastIndexOf('|');
                if (bar >= 0) clip = clip.Substring(bar + 1);
                _clips[clip] = st;
                st.wrapMode = WrapMode.ClampForever;
                st.enabled = false;
            }
            _anim.playAutomatically = false;

            bool custom = modelPath != DefaultModel;
            if (custom && look.Moves != null) _moves = look.Moves;
            Material textured = custom ? TexturedMaterial(look, kit) : null;
            _renderers = _model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in _renderers)
            {
                string part = r.gameObject.name;
                bool show = part.StartsWith("Head_") ? part == look.Head
                    : part == "Shirt" ? !keeper
                    : part == "KeeperShirt" ? keeper
                    : true;
                r.gameObject.SetActive(show);
                if (!show) continue;
                var shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                    shared[m] = textured != null ? textured
                        : ArtMaterials.Get(ArtMaterials.Toon, ColorFor(shared[m] != null ? shared[m].name : "", kit, look, keeper));
                r.sharedMaterials = shared;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }

            // الحجم من عظمة الرأس (يشتغل مهما كانت وحدة الاستيراد)
            Sample(_moves.Idle, 0f);
            var head = FindDeep(_model, "Head");
            float ratio = custom && look.HeadRatio > 0f ? look.HeadRatio : DefaultHeadRatio;
            float headY = head != null ? head.position.y - _root.position.y : ratio * playerHeight;
            _scale = playerHeight * ratio / Mathf.Max(0.01f, headY);
            _model.localScale = _model.localScale * _scale;
        }

        /// <summary>
        /// شخصية بخامة مرسومة (مثل مجسمات Tripo): نفس الشيدر الكرتوني مع الخامة، ولون الطقم المرسوم
        /// (نطاق Hue في Look) يتحول للون الفريق عشان يبان من أي فريق.
        /// </summary>
        private static Material TexturedMaterial(TeamKit.Look look, TeamKit kit)
        {
            var m = ArtMaterials.Create(ArtMaterials.Toon, Color.white);
            var tex = string.IsNullOrEmpty(look.Texture) ? null : Resources.Load<Texture2D>(look.Texture);
            if (tex == null) Debug.LogError($"PlayerAvatar: texture '{look.Texture}' missing.");
            else m.mainTexture = tex;
            if (look.KitHue >= 0f)
            {
                m.SetColor("_KeyTarget", kit.Primary);
                m.SetVector("_KeyHue", new Vector4(look.KitHue, 0.06f, 0.5f, 1f));
            }
            return m;
        }

        private static Color ColorFor(string material, TeamKit kit, TeamKit.Look look, bool keeper)
        {
            int space = material.IndexOf(' ');
            string m = space > 0 ? material.Substring(0, space) : material;
            int dot = m.IndexOf('.');
            if (dot > 0) m = m.Substring(0, dot);
            switch (m)
            {
                case "Skin": return look.Skin;
                case "Hair": return look.Hair;
                case "Eyebrows": return look.Hair * 0.8f;
                case "Eye": return new Color(0.06f, 0.05f, 0.05f);
                case "Shirt": return keeper ? kit.KeeperShirt : kit.Shirt;
                case "Shorts": return keeper ? kit.KeeperShorts : kit.Shorts;
                case "ShortsTrim": return keeper ? kit.KeeperShirt : kit.Shorts.grayscale > 0.6f ? kit.Primary : kit.Trim;   // الخطوط تبان على الشورت
                case "Socks": return keeper ? kit.KeeperSocks : kit.Socks;
                case "Boots": return kit.Boots;
                case "BootsTrim": return kit.Primary;
                default: return new Color(0.85f, 0.75f, 0.35f);
            }
        }

        /// <summary>يرسم اللاعب لهذا الإطار. كل شي من حالة المحاكاة (cur/prev) والزمن بينهم (alpha).</summary>
        public void Render(in PlayerState prev, in PlayerState cur, MatchState state, MatchConfig config, int index,
                           Vector3 ground, Quaternion look, float alpha, float deltaTime)
        {
            if (_anim == null) { _root.SetPositionAndRotation(ground, look); return; }
            float tps = config.TicksPerSecond;
            float now = state.Tick - 1 + alpha;                       // خطوة كسرية بين prev وcur
            float elapsed = Mathf.Max(0f, (now - cur.ActionStartTick) / tps);
            if (cur.Action == PlayerAction.Recovery && _lastAction != PlayerAction.Recovery) _releaseTick = state.Tick;
            _lastAction = cur.Action;

            Vector3 velocity = Vector3.Lerp(WorldSpace.Direction(prev.Velocity), WorldSpace.Direction(cur.Velocity), alpha);
            float speed = velocity.magnitude;
            // كم باقي على اللفة (درجات) قبل ما نحدث الاتجاه: نستخدمه للميلان داخل اللفات
            float turnError = _hasYaw ? Mathf.DeltaAngle(_yaw.eulerAngles.y, look.eulerAngles.y) : 0f;

            Vector3 offset = Vector3.zero;
            Quaternion extra = Quaternion.identity;
            float kick = 0f;   // نبضة ضغط/تمدد هالإطار
            bool snapTurn = cur.Action != PlayerAction.None && cur.Action != PlayerAction.Protect;
            if (!_hasYaw || snapTurn) { _yaw = look; _hasYaw = true; }
            else _yaw = Quaternion.Slerp(_yaw, look, 1f - Mathf.Exp(-TurnRate * deltaTime));
            float flash = 0f;
            string clip;
            float time;
            var mv = _moves;

            switch (cur.Action)
            {
                case PlayerAction.PassWindup:
                case PlayerAction.ShotWindup:
                {
                    int startup = config.TicksFor(cur.Action == PlayerAction.PassWindup ? config.Kick.GroundPassStartup : config.Kick.ShotStartup);
                    float k = Mathf.Clamp01((now - cur.ActionStartTick) / Mathf.Max(1, startup));
                    // تحضير: يبدأ بطيء ويهدى قبل النهاية (smoothstep)، والجسم يميل لورا وينزل شوي كأنه يجمع قوة
                    float ease = k * k * (3f - 2f * k);
                    clip = mv.Kick; time = ease * mv.KickContact * 0.9f;    // يقف قبل التلامس لين الإفلات (الشحن)
                    if (cur.Action == PlayerAction.ShotWindup)
                    {
                        extra = Quaternion.Euler(SmoothPitch(-7f * ease, deltaTime), 0f, 0f);
                        offset.y = -0.06f * ease * _scale;
                    }
                    break;
                }
                case PlayerAction.SpotlightWindup:
                {
                    int windup = config.TicksFor(config.Specials.SpotlightShotWindup);
                    float k = Mathf.Clamp01((now - cur.ActionStartTick) / Mathf.Max(1, windup));
                    clip = mv.Kick; time = k * mv.KickContact * 0.95f;
                    offset.y = Mathf.Sin(k * Mathf.PI) * 1.1f;             // قفزة الضوء
                    break;
                }
                case PlayerAction.Recovery:
                {
                    int release = _releaseTick == int.MinValue ? cur.RecoveryEndTick - 16 : _releaseTick;
                    float k = Mathf.Clamp01((now - release) / Mathf.Max(1, cur.RecoveryEndTick - release));
                    // بعد التلامس: يمر بسرعة ثم يهدى (ease-out)، فالضربة تحس قوية
                    float fast = 1f - (1f - k) * (1f - k);
                    clip = mv.Kick; time = mv.KickContact + fast * (mv.KickLength - mv.KickContact);
                    if (now - release < 1f) kick = -0.09f;                  // تمدد لحظة التلامس
                    extra = Quaternion.Euler(SmoothPitch(9f * (1f - k), deltaTime), 0f, 0f);   // يندفع للأمام ويرجع
                    break;
                }
                case PlayerAction.Hit:
                {
                    var c = config.Contact;
                    float startup = config.TicksFor(c.HitStartup) / tps;
                    float rest = (config.TicksFor(c.HitActive) + config.TicksFor(c.HitRecovery)) / tps;
                    clip = mv.Punch;
                    time = elapsed < startup ? elapsed / startup * mv.PunchImpact
                        : mv.PunchImpact + Mathf.Clamp01((elapsed - startup) / rest) * (mv.PunchLength - mv.PunchImpact);
                    // اندفاع بالكتف لحظة الضربة
                    float lunge = elapsed < startup ? -0.4f * (elapsed / startup) : Mathf.Exp(-(elapsed - startup) * 9f);
                    extra = Quaternion.Euler(SmoothPitch(14f * lunge, deltaTime), 0f, 0f);
                    float prevE = _prevAction == PlayerAction.Hit ? _prevElapsed : -1f;
                    if (prevE < startup && elapsed >= startup) kick = -0.07f;   // لحظة الضربة بالضبط
                    break;
                }
                case PlayerAction.Slide:
                {
                    if (mv.Slide != null)
                    {
                        // حركة غطسة خاصة: من الانطلاق لين يلمس الأرض
                        clip = mv.Slide; time = Mathf.Min(mv.SlideFrom + elapsed * mv.SlideRate, mv.SlideTo);
                        break;
                    }
                    // زحلقة بالرجل: الرجل ممدودة (لحظة الركلة)، الجسم مايل لورا وواطي
                    float k = Mathf.Clamp01(elapsed / 0.12f);
                    clip = mv.Kick; time = mv.KickContact;
                    extra = Quaternion.Euler(-62f * k, 0f, 0f);
                    offset.y = -0.35f * k * _scale;
                    break;
                }
                case PlayerAction.Deke:
                {
                    float dur = (config.TicksFor(config.Contact.DekeStartup) + config.TicksFor(config.Contact.DekeActive)) / tps;
                    float k = Mathf.Clamp01(elapsed / dur);
                    if (mv.Deke != null)
                    {
                        // شقلبة فوق المدافع على طول المراوغة والرجوع
                        float all = dur + config.TicksFor(config.Contact.DekeRecovery) / tps;
                        clip = mv.Deke; time = Mathf.Lerp(mv.DekeFrom, mv.DekeTo, Mathf.Clamp01(elapsed / all));
                    }
                    else { clip = mv.Run; time = Locomotion(speed, deltaTime); }
                    offset.y = Mathf.Sin(k * Mathf.PI) * 0.75f;
                    if (k >= 1f && _lastDekeK < 1f) kick = 0.14f;         // ضغط لحظة الهبوط
                    _lastDekeK = k;
                    break;
                }
                case PlayerAction.Protect:
                    clip = mv.Run; time = Locomotion(speed, deltaTime);
                    extra = Quaternion.Euler(0f, elapsed * 1500f, 0f);
                    break;
                case PlayerAction.Dodge:
                {
                    clip = mv.Dodge; time = Locomotion(speed, deltaTime);
                    float k = Mathf.Sin(Mathf.Clamp01(elapsed / 0.3f) * Mathf.PI);
                    extra = Quaternion.Euler(0f, 0f, -28f * k);
                    break;
                }
                case PlayerAction.KnockedDown:
                {
                    clip = mv.Death;
                    float left = (cur.RecoveryEndTick - now) / tps;
                    time = left < GetUpSeconds ? Mathf.Lerp(0f, mv.DeathFallEnd, Mathf.Clamp01(left / GetUpSeconds))
                                               : Mathf.Min(elapsed * 1.5f, mv.DeathFallEnd);
                    flash = Mathf.Clamp01(1f - elapsed / 0.12f) * 0.8f;
                    // ارتداد: الجسم ينثني لورا بقوة أول الضربة ثم يطيح
                    extra = Quaternion.Euler(-22f * Mathf.Exp(-elapsed * 10f), 0f, 0f);
                    if (elapsed < deltaTime + 1e-3f) kick = 0.12f;
                    break;
                }
                case PlayerAction.GkDive:
                {
                    // طيران الحارس: يميل على جنبه باتجاه الكرة ويديه قدامه
                    Vector3 right = _yaw * Vector3.right;
                    float side = Vector3.Dot(velocity, right) >= 0f ? 1f : -1f;
                    float k = Mathf.Clamp01(elapsed / 0.12f);
                    clip = mv.Hold; time = 0.2f;
                    extra = Quaternion.Euler(0f, 0f, -side * 78f * k);
                    offset = right * side * 0.4f * k + Vector3.up * (0.45f * k);
                    break;
                }
                default:
                {
                    bool holding = cur.IsGoalkeeper && state.Ball.CarrierIndex == index;
                    if (state.Phase == MatchPhase.GoalScored && !holding)
                    {
                        bool scored = state.KickoffTeam != cur.Team;   // بعد الهدف، اللي استقبل يبدأ
                        clip = scored ? mv.Wave : mv.Disappointed;
                        time = Mathf.Repeat(Time.time * (scored ? 1.2f : 0.6f) + _phaseOffset, mv.CelebrateCycle);
                    }
                    else if (holding) { clip = mv.Hold; time = Mathf.Repeat(Time.time + _phaseOffset, mv.IdleCycle); }
                    else
                    {
                        float run = Mathf.InverseLerp(0.3f, 2.5f, speed);
                        if (run <= 0f) { clip = mv.Idle; time = Mathf.Repeat(Time.time + _phaseOffset, mv.IdleCycle); }
                        else
                        {
                            clip = mv.Run; time = Locomotion(speed, deltaTime);
                            // سرعة أعلى من خطوة الحركة: ميلان للأمام يبين الاندفاع (التيربو)
                            float lean = Mathf.Clamp01((speed - 8f) / 4f) * 10f;
                            // ميلان داخل اللفة مثل العداء (أقوى مع السرعة)
                            float bankTarget = Mathf.Clamp(-turnError * 0.3f * Mathf.Clamp01(speed / 7f), -16f, 16f);
                            _bank = Mathf.Lerp(_bank, bankTarget, 1f - Mathf.Exp(-10f * deltaTime));
                            extra = Quaternion.Euler(lean, 0f, _bank);
                            _banked = true;
                        }
                    }
                    break;
                }
            }

            if (!_banked) _bank = Mathf.Lerp(_bank, 0f, 1f - Mathf.Exp(-12f * deltaTime));
            _banked = false;
            if (!_pitched) _pitch = Mathf.Lerp(_pitch, 0f, 1f - Mathf.Exp(-20f * deltaTime));
            _pitched = false;
            _prevElapsed = elapsed;
            _prevAction = cur.Action;
            if (cur.Action != PlayerAction.Deke) _lastDekeK = 0f;

            // ضغط وتمدد: نابض مخمد (يرجع للحجم الطبيعي بسرعة مع ارتداد صغير). الحجم ثابت تقريباً
            if (kick != 0f) _squash = kick;
            float dt = Mathf.Min(deltaTime, 0.033f);   // النابض يثبت حتى لو الإطار طال
            _squashVel += (-_squash * 420f - _squashVel * 26f) * dt;
            _squash += _squashVel * dt;
            float sq = Mathf.Clamp(_squash, -0.15f, 0.15f);
            _root.localScale = new Vector3(1f + sq * 0.5f, 1f - sq, 1f + sq * 0.5f);

            _root.SetPositionAndRotation(ground + offset, _yaw * extra);
            Blend(clip, time, deltaTime);
            SetFlash(flash);
        }

        private bool _banked, _pitched;
        private PlayerAction _prevAction;

        /// <summary>يقرب الميلان للهدف بسرعة (~40 ملي ثانية) بدل ما ينط.</summary>
        private float SmoothPitch(float target, float deltaTime)
        {
            _pitch = Mathf.Lerp(_pitch, target, 1f - Mathf.Exp(-30f * deltaTime));
            _pitched = true;
            return _pitch;
        }

        /// <summary>طور حركة الجري: يتقدم بسرعة اللاعب عشان القدم ما تتزحلق (لين حد معين).</summary>
        private float Locomotion(float speed, float deltaTime)
        {
            float rate = Mathf.Min(MaxRunRate, speed / (_moves.RunFootSpeed * _scale));
            _runPhase = Mathf.Repeat(_runPhase + deltaTime * Mathf.Max(0.6f, rate), _moves.RunCycle);
            return _runPhase;
        }

        /// <summary>انتقال قصير بين الحركات: الحركة القديمة تثبت على آخر وقت وتخف.</summary>
        private void Blend(string clip, float time, float deltaTime)
        {
            if (_lastClip != null && clip != _lastClip)
            {
                _fadeClip = _lastClip; _fadeTime = _lastTime; _fadeLeft = FadeSeconds;
            }
            _lastClip = clip; _lastTime = time;
            _fadeLeft = Mathf.Max(0f, _fadeLeft - deltaTime);

            foreach (var st in _clips.Values) st.enabled = false;
            if (!_clips.TryGetValue(clip, out var main)) return;
            main.enabled = true; main.time = time; main.weight = 1f;
            if (_fadeLeft > 0f && _fadeClip != clip && _clips.TryGetValue(_fadeClip, out var old))
            {
                float w = _fadeLeft / FadeSeconds;
                old.enabled = true; old.time = _fadeTime; old.weight = w;
                main.weight = 1f - w;
            }
            _anim.Sample();
        }

        private void Sample(string clip, float time)
        {
            if (!_clips.TryGetValue(clip, out var st)) return;
            foreach (var s in _clips.Values) s.enabled = false;
            st.enabled = true; st.time = time; st.weight = 1f;
            _anim.Sample();
            st.enabled = false;
        }

        private float _lastFlash = -1f;
        private void SetFlash(float flash)
        {
            if (Mathf.Approximately(flash, _lastFlash)) return;
            _lastFlash = flash;
            _block.SetFloat("_Flash", flash);
            foreach (var r in _renderers) if (r.gameObject.activeSelf) r.SetPropertyBlock(_block);
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = FindDeep(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
