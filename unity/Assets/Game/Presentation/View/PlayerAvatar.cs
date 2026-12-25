using System.Collections.Generic;
using Game.Presentation.Match;
using Game.Presentation.View.Art;
using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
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
        private const string StockModel = "Characters/Footballer";
        // ملف الأطقم (D-081): نفس Footballer (هيكل وحركات) + رؤوس وقطع شخصيات علي الست. يتولد وقت البناء
        // (tools/art/build_roster.sh)؛ لو مو موجود نرجع للاعب العادي، والشخصيات تطلع بالرأس البديل.
        private const string KitModel = "Characters/Roster/FootballerKit";
        private static string _defaultModel;
        private static string DefaultModel
        {
            get
            {
                if (_defaultModel == null) _defaultModel = Resources.Load<GameObject>(KitModel) != null ? KitModel : StockModel;
                return _defaultModel;
            }
        }
        // ظل أجرأ (D-076): كفوف وأحذية أكبر شوي مثل شخصيات الأركيد (القفازات أكبر للحارس). عرض فقط
        private const float HandScale = 1.22f, KeeperHandScale = 1.38f, FootScale = 1.16f;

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

        private float _runPhase, _carryPhase;
        private string _lastClip;
        private float _lastTime;
        private string _fadeClip;
        private float _fadeTime;
        private float _fadeLeft;
        private readonly AvatarPose _pose;
        private readonly int _style;
        private int _lastTick = -1;
        private float _clock, _drive, _watch;
        private bool _walking, _shot;
        private float _saveLeft, _saveTime;
        private string _saveClip;
        private Quaternion _saveRotation;
        private Vector3 _saveOffset;
        private Quaternion _yaw = Quaternion.identity;
        private bool _hasYaw;
        // حيوية الحركة (عرض فقط): ميلان في اللفات، ضغط وتمدد لحظة الضربة، وارتداد لما ينضرب
        private float _bank;          // ميلان جانبي ناعم بالدرجات
        private float _squash;        // >0 ينضغط (هبوط، تلامس)، <0 يتمدد
        private float _squashVel;
        private float _pitch;         // ميلان أمام/ورا ناعم للتحضير والضربة (ما ينط بين إطارين)
        private float _prevElapsed;

        public Transform Root => _root;
        public bool IsValid => _anim != null;

        public PlayerAvatar(Transform parent, string name, TeamKit kit, int slot, bool keeper, float playerHeight)
        {
            _root = new GameObject(name).transform;
            _root.SetParent(parent, false);
            _style = (slot + (int)kit.Element) % 3;
            _phaseOffset = slot * 0.37f + (int)kit.Element * 0.23f;
            _block.SetFloat("_Jersey", keeper ? 1 : kit.NumberFor(slot));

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
            else if (!custom && MocapLibrary.Moves != null)
            {
                // موشن كابتشر حقيقي (D-077) إذا انبنى مع النسخة؛ وإلا الحركات القديمة
                MocapLibrary.AddTo(_anim, _clips);
                _moves = MocapLibrary.Moves;
            }
            Material textured = custom ? TexturedMaterial(look, kit) : null;
            _renderers = _model.GetComponentsInChildren<Renderer>(true);
            // قطع الشخصية (D-081): Acc_<kit>_* بس، والقطع البديلة تخفي القميص/الشورت/الحذاء العادية.
            // الحارس دائماً بالطقم العادي. لو رأس الشخصية مو في الملف (ملف الأطقم ما انبنى) نرجع للرأس البديل.
            string kitPrefix = !keeper && !custom && !string.IsNullOrEmpty(look.Kit) ? "Acc_" + look.Kit + "_" : null;
            string headName = look.Head;
            var replaced = new HashSet<string>();
            bool hasHead = false;
            foreach (var r in _renderers)
            {
                string part = r.gameObject.name;
                if (part == headName) hasHead = true;
                if (kitPrefix != null && part.StartsWith(kitPrefix, System.StringComparison.Ordinal)) replaced.Add(part.Substring(kitPrefix.Length));
            }
            if (!hasHead && !string.IsNullOrEmpty(look.AltHead)) headName = look.AltHead;
            // الجسم المرسوم (D-082): مجسم كامل من رسمة علي نفسها على نفس العظام، يغطي عن كل القطع. لو مو موجود تبقى قطع D-081
            string paintKit = keeper ? PaintedBody.KeeperOf(kit.Element) : kitPrefix != null ? look.Kit : null;
            var painted = paintKit != null ? PaintedBody.Attach(_model, paintKit) : null;
            foreach (var r in _renderers)
            {
                string part = r.gameObject.name;
                bool show = painted != null ? false
                    : part.StartsWith("Head_") ? part == headName
                    : part.StartsWith("Acc_", System.StringComparison.Ordinal) ? kitPrefix != null && part.StartsWith(kitPrefix, System.StringComparison.Ordinal)
                    : replaced.Contains(part) ? false
                    : part == "Shirt" ? !keeper
                    : part == "KeeperShirt" ? keeper
                    : true;
                r.gameObject.SetActive(show);
                if (!show) continue;
                var shared = r.sharedMaterials;
                for (int m = 0; m < shared.Length; m++)
                    shared[m] = textured != null ? textured
                        : ArtMaterials.Athlete(kit, keeper, shared[m] != null ? shared[m].name : "", ColorFor(shared[m] != null ? shared[m].name : "", kit, look, keeper));
                r.sharedMaterials = shared;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
            if (painted != null)
            {
                painted.Renderer.sharedMaterial = PaintedBody.MaterialFor(paintKit);
                _renderers = new Renderer[] { painted.Renderer };
            }

            // الحجم من عظمة الرأس (يشتغل مهما كانت وحدة الاستيراد)
            Sample(_moves.Idle, 0f);
            var head = FindDeep(_model, "Head");
            float ratio = custom && look.HeadRatio > 0f ? look.HeadRatio : DefaultHeadRatio;
            float headY = head != null ? head.position.y - _root.position.y : ratio * playerHeight;
            _scale = playerHeight * ratio / Mathf.Max(0.01f, headY);
            if (!keeper && look.Bulk > 1f) _scale *= look.Bulk;   // الضخام (ماجمو، توندرا، رايم) أكبر شوي: عرض فقط
            _model.localScale = _model.localScale * _scale;
            _pose = new AvatarPose(_model, painted != null ? 1.08f : keeper ? KeeperHandScale : HandScale, painted != null ? 1.05f : FootScale, painted);
            _runPhase = Mathf.Repeat(_phaseOffset, _moves.RunCycle);
        }

        /// <summary>
        /// شخصية بخامة مرسومة (مثل مجسمات Tripo): نفس الشيدر الكرتوني مع الخامة، ولون الطقم المرسوم
        /// (نطاق Hue في Look) يتحول للون الفريق عشان يبان من أي فريق.
        /// </summary>
        private static Material TexturedMaterial(TeamKit.Look look, TeamKit kit)
        {
            var m = ArtMaterials.Create(ArtMaterials.Toon, Color.white);
            m.SetFloat("_Surface", -1f);   // الجلد يُعرف من لون الخامة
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
                case "BootsTrim": return keeper ? kit.KeeperShirt : kit.Trim;
                default: return KitPalette.TryGet(m, out var fixedColor) ? fixedColor : new Color(0.85f, 0.75f, 0.35f);
            }
        }

        /// <summary>يرسم اللاعب لهذا الإطار. كل شي من حالة المحاكاة (cur/prev) والزمن بينهم (alpha).</summary>
        public void Render(in PlayerState prev, in PlayerState cur, MatchState state, MatchConfig config, int index,
                           Vector3 ground, Quaternion look, float alpha, float deltaTime)
        {
            if (_anim == null) { _root.SetPositionAndRotation(ground, look); return; }
            float tps = config.TicksPerSecond;
            bool frozen = state.Tick <= state.HitStopUntilTick;
            bool reset = state.Tick < _lastTick || _lastTick < 0 ||
                         (state.Phase == MatchPhase.Kickoff && state.PhaseStartTick > _lastTick);
            if (reset)
            {
                _hasYaw = false;
                _lastClip = _fadeClip = null;
                _fadeLeft = _bank = _drive = _pitch = _watch = _saveLeft = _squash = _squashVel = 0f;
                _prevAction = PlayerAction.None;
                _clock = 0f;
                _runPhase = Mathf.Repeat(_phaseOffset, _moves.RunCycle);
            }
            _lastTick = state.Tick;
            if (frozen) deltaTime = 0f;
            _clock += deltaTime;
            float now = state.Tick - 1 + (frozen ? 0f : alpha);
            float elapsed = cur.ActionStartTick == MatchState.Never ? 0f : Mathf.Max(0f, (now - cur.ActionStartTick) / tps);
            float phaseTime = Mathf.Max(0f, (now - state.PhaseStartTick) / tps);
            bool goal = state.Phase == MatchPhase.GoalScored && phaseTime > 0.12f;
            int celebrant = state.Ball.LastKicker;
            if (goal && (celebrant < 0 || state.Players[celebrant].Team == state.KickoffTeam))
            {
                celebrant = -1;
                foreach (int controlled in state.ControlledPlayer)
                {
                    if (controlled < 0 || state.Players[controlled].Team == state.KickoffTeam) continue;
                    celebrant = controlled;
                    break;
                }
            }
            bool scorer = goal && index == celebrant;
            bool holding = cur.IsGoalkeeper && state.Ball.CarrierIndex == index;
            bool keeperReady = cur.IsGoalkeeper && !holding && !goal && cur.Action == PlayerAction.None;
            Vector3 toBall = WorldSpace.ToWorld(state.Ball.Position) - ground;
            Vector3 velocity = Vector3.Lerp(WorldSpace.Direction(prev.Velocity), WorldSpace.Direction(cur.Velocity), frozen ? 1f : alpha);
            float speed = velocity.magnitude;
            float acceleration = (WorldSpace.Direction(cur.Velocity).magnitude - WorldSpace.Direction(prev.Velocity).magnitude) * tps;
            float drive = Mathf.Clamp(acceleration / 34f, -1f, 1f);
            _drive = Mathf.Lerp(_drive, drive, 1f - Mathf.Exp(-17f * deltaTime));

            // اتجاه الحارس في المحاكاة وقت الطيران هو مسار القفزة، وصدره يبقى مواجهاً للملعب.
            if (cur.Action == PlayerAction.GkDive || keeperReady)
            {
                Vector3 forward = Vector3.right * PitchRules.AttackSign(state, cur.Team);
                if (keeperReady && toBall.sqrMagnitude > 0.01f)
                    forward = Vector3.RotateTowards(forward, toBall.normalized, 0.92f, 0f);
                look = Quaternion.LookRotation(forward);
            }
            if (scorer && phaseTime >= 0.25f) look = Quaternion.LookRotation(Vector3.back);
            float turnError = _hasYaw ? Mathf.DeltaAngle(_yaw.eulerAngles.y, look.eulerAngles.y) : 0f;
            bool snapTurn = !goal && cur.Action != PlayerAction.None && cur.Action != PlayerAction.Protect;
            if (!_hasYaw || snapTurn) { _yaw = look; _hasYaw = true; }
            else _yaw = Quaternion.Slerp(_yaw, look, 1f - Mathf.Exp(-(scorer ? 9f : TurnRate) * deltaTime));

            Vector3 offset = Vector3.zero, chest = Vector3.zero, head = Vector3.zero;
            Vector3 upper = Vector3.zero, lower = Vector3.zero;
            float leftArm = 0f, rightArm = 0f, slideWeight = 0f;
            Quaternion extra = Quaternion.identity;
            float kick = 0f, flash = 0f;
            string clip;
            float time;
            var mv = _moves;
            var contact = config.Contact;
            bool entered = _prevAction != cur.Action;
            bool immediate = false;
            float breath = Mathf.Sin((_clock + _phaseOffset) * (3.5f + 0.23f * _style));
            if (goal)
            {
                bool won = state.KickoffTeam != cur.Team;
                float beat = Mathf.Max(0f, phaseTime - 0.12f - (scorer ? 0f : 0.09f * (_style + 1)));
                float react = Ease(beat / 0.25f);
                clip = won ? mv.Wave : mv.Disappointed;
                time = Mathf.Repeat(beat * (won ? 1.12f : 0.62f) + _phaseOffset, mv.CelebrateCycle);
                if (won && mv.Celebrations != null)
                {
                    // احتفال حقيقي كامل: كل لاعب احتفال (المسجل الأول)، مرة وحدة بدون ذراعين بالكود
                    int pick = (scorer ? 0 : 1 + _style) % mv.Celebrations.Length;
                    clip = mv.Celebrations[pick];
                    time = Mathf.Min(beat, mv.CelebrationLengths[pick]);
                    head.x = -3f * react;
                }
                else if (won)
                {
                    float jump = Mathf.Clamp01((beat - 0.12f) / (scorer ? 0.57f : 0.42f));
                    float air = 4f * jump * (1f - jump);
                    float pump = Mathf.Sin(beat * 10f);
                    if (scorer || _style != 2) offset.y = air * (scorer ? 0.59f : 0.28f);
                    chest.x = -react * (7f + 5f * air);
                    head.x = -5f * react;
                    float lift = scorer || _style == 0 ? 0.86f : _style == 1 ? 0.12f : 0.55f;
                    upper = new Vector3(0.83f, lift + pump * 0.14f, 0.14f);
                    lower = new Vector3(_style == 1 && !scorer ? 1f : 0.12f, lift + 0.3f, 0.22f);
                    leftArm = react;
                    rightArm = !scorer && _style == 2 ? 0f : react;
                    extra = Quaternion.Euler(0f, react * Mathf.Sin(beat * 4f) * (scorer ? 29f : 12f), 0f);
                }
                else
                {
                    chest.x = react * (10f + _style * 3f);
                    head.x = react * 19f;
                    head.y = react * 12f * Mathf.Sin(beat * 6f);
                    upper = new Vector3(0.35f, -1f, -0.26f);
                    lower = new Vector3(-0.4f, -0.7f, 0.75f);
                    leftArm = rightArm = react * 0.88f;
                }
            }
            else switch (cur.Action)
            {
                case PlayerAction.PassWindup:
                case PlayerAction.ShotWindup:
                {
                    bool shot = cur.Action == PlayerAction.ShotWindup;
                    int startup = config.TicksFor(shot ? config.Kick.ShotStartup : config.Kick.GroundPassStartup);
                    float prepare = Ease(elapsed * tps / Mathf.Max(1, startup));
                    float charge = shot ? Mathf.InverseLerp(startup, config.TicksFor(config.Kick.FullChargeTime), elapsed * tps) : 0f;
                    bool side = !shot && mv.Pass != null;
                    clip = side ? mv.Pass : mv.Kick;
                    float top = side ? mv.PassTop : mv.KickTop;
                    bool real = top > 0f;
                    if (real)
                    {
                        // موشن كابتشر: التحضير يوصل نص المرجحة لين نهاية التجهيز، والشحن يرجع القدم لفوق.
                        // اللمسة نفسها (أول Recovery) = إطار انطلاق الكرة في المحاكاة.
                        float contactAt = side ? mv.PassContact : mv.KickContact;
                        time = Mathf.Lerp(top, contactAt, shot ? 0.6f * (1f - charge) : 0.7f) * prepare;
                    }
                    else time = mv.KickContact * prepare * (shot ? 0.84f - 0.10f * charge : 0.92f);
                    extra = Quaternion.Euler(SmoothPitch(-(shot ? 5f : 2f) * prepare, deltaTime), 0f, 0f);
                    float pose = (real ? 0.25f : 1f) * (GameSession.Has(VisualFx.Anticipation) ? 1f : 0f);   // الحركة الحقيقية فيها لفة الجذع والذراعين أصلاً
                    chest.y = (shot ? 17f + 10f * charge : 8f) * prepare * pose;
                    chest.z = prepare * (shot ? 7f : 3f) * pose;
                    head.y = -chest.y * 0.8f;
                    upper = new Vector3(1f, -0.26f, 0.15f);
                    lower = new Vector3(1f, 0.17f, 0.4f);
                    leftArm = real ? 0f : prepare * (shot ? 0.88f : 0.45f);
                    break;
                }
                case PlayerAction.SpotlightWindup:
                {
                    float k = Mathf.Clamp01(elapsed * tps / Mathf.Max(1, config.TicksFor(config.Specials.SpotlightShotWindup)));
                    clip = mv.Kick; time = Ease(k) * mv.KickContact * 0.95f;
                    float arc = 4f * k * (1f - k);
                    offset.y = arc * 1.1f;
                    chest.y = 25f * arc;
                    upper = new Vector3(1f, 0.56f, 0.2f);
                    lower = new Vector3(0.8f, 0.25f, 0.6f);
                    leftArm = rightArm = arc;
                    break;
                }
                case PlayerAction.Recovery:
                {
                    // يتقدم قفل الالتقاط مع التجميد، لذلك يعطي لحظة إطلاق صحيحة حتى بعد الرجوع أو تفويت إطار.
                    int release = cur.PickupLockUntilTick == MatchState.Never ? cur.RecoveryEndTick - config.TicksFor(config.Kick.ShotRecovery)
                        : cur.PickupLockUntilTick - config.TicksFor(config.Kick.KickerPickupLock);
                    float k = Mathf.Clamp01((now - release) / Mathf.Max(1, cur.RecoveryEndTick - release));
                    if (entered) _shot = state.Ball.LastKicker == index && state.Ball.LastKickKind == BallState.KickShot;
                    float follow = 1f - (1f - k) * (1f - k);
                    bool side = !_shot && mv.Pass != null;
                    clip = side ? mv.Pass : mv.Kick;
                    time = side ? Mathf.Lerp(mv.PassContact, mv.PassLength, follow) : Mathf.Lerp(mv.KickContact, mv.KickLength, follow);
                    immediate = true;
                    if (entered && k < 0.25f) kick = _shot ? -0.072f : -0.035f;
                    extra = Quaternion.Euler(SmoothPitch((_shot ? 9f : 4f) * (1f - k), deltaTime), 0f, 0f);
                    float pose = (side ? mv.PassTop : mv.KickTop) > 0f ? 0.25f : 1f;
                    chest.y = -(_shot ? 19f : 8f) * (1f - follow) * pose;
                    chest.z = 5f * (1f - follow) * pose;
                    head.y = -chest.y * 0.8f;
                    break;
                }
                case PlayerAction.Hit:
                {
                    float startup = Mathf.Max(1, config.TicksFor(contact.HitStartup)) / tps;
                    int recovery = cur.ActionRecoveryOverride == MatchState.Never ? config.TicksFor(contact.HitRecovery) : cur.ActionRecoveryOverride;
                    float rest = Mathf.Max(1, config.TicksFor(contact.HitActive) + recovery) / tps;
                    float prepare = Mathf.Clamp01(elapsed / startup);
                    float settle = Mathf.Clamp01((elapsed - startup) / rest);
                    clip = mv.Punch;
                    time = elapsed < startup ? Ease(prepare) * mv.PunchImpact
                        : Mathf.Lerp(mv.PunchImpact, mv.PunchLength, 1f - (1f - settle) * (1f - settle));
                    float lunge = elapsed < startup ? -Mathf.Sin(prepare * Mathf.PI) * 0.45f : Mathf.Exp(-settle * 6f);
                    if (mv.RealHit) lunge *= 0.35f;        // الاندفاعة الحقيقية فيها ميلان الجسم أصلاً
                    extra = Quaternion.Euler(SmoothPitch(13f * lunge, deltaTime), 0f, 0f);
                    chest.y = -16f * lunge;
                    if ((entered || _prevElapsed < startup) && elapsed >= startup) kick = -0.065f;
                    immediate = elapsed >= startup;
                    break;
                }
                case PlayerAction.Slide:
                {
                    int startup = config.TicksFor(contact.SlideStartup);
                    int active = config.TicksFor(contact.SlideActive);
                    int recovery = cur.ActionRecoveryOverride == MatchState.Never ? config.TicksFor(contact.SlideHitRecovery) : cur.ActionRecoveryOverride;
                    float frame = elapsed * tps;
                    float down = Ease(frame / Mathf.Max(1, startup));
                    float rise = Ease((frame - startup - active) / Mathf.Max(1, recovery));
                    float low = down * (1f - rise);
                    if (mv.Slide != null)
                    {
                        clip = mv.Slide;
                        float progress = Mathf.Clamp01(frame / Mathf.Max(1, startup + active));
                        time = Mathf.Lerp(mv.SlideFrom, mv.SlideTo, progress * (1f - rise));
                    }
                    else
                    {
                        // ارتكاز منخفض مع ساق ممدودة وأخرى مثنية. اتجاه الساقين مستقل عن ميل الجذع.
                        clip = mv.Idle;
                        time = 0f;
                        slideWeight = low;
                        extra = Quaternion.Euler(-47f * low, -6f * low, 10f * low);
                        offset = _yaw * new Vector3(0.08f, -0.36f, 0.44f) * low;
                        chest.x = 12f * low;
                        head.x = 22f * low;
                        upper = new Vector3(0.59f, -0.8f, -0.62f);
                        lower = new Vector3(0.35f, -1f, -0.55f);
                        leftArm = rightArm = low;
                    }
                    if ((entered || _prevElapsed * tps < startup) && frame >= startup) kick = 0.085f;
                    immediate = frame >= startup;
                    break;
                }
                case PlayerAction.Deke:
                {
                    float airborne = Mathf.Max(1, config.TicksFor(contact.DekeStartup) + config.TicksFor(contact.DekeActive)) / tps;
                    float k = Mathf.Clamp01(elapsed / airborne);
                    if (mv.Deke != null)
                    {
                        float all = airborne + config.TicksFor(contact.DekeRecovery) / tps;
                        clip = mv.Deke; time = Mathf.Lerp(mv.DekeFrom, mv.DekeTo, elapsed / all);
                    }
                    else
                    {
                        clip = mv.Run; time = Locomotion(Mathf.Max(speed, 4f), deltaTime);
                        upper = new Vector3(1f, 0.32f, -0.3f);
                        lower = new Vector3(0.65f, 0.55f, 0.5f);
                        leftArm = rightArm = Mathf.Sin(k * Mathf.PI);
                        chest.z = 13f * leftArm;
                    }
                    offset.y = 4f * k * (1f - k) * 0.75f;
                    if (k >= 1f && (entered || _prevElapsed < airborne)) kick = 0.12f;
                    break;
                }
                case PlayerAction.Protect:
                {
                    int startup = config.TicksFor(contact.ProtectStartup);
                    int active = config.TicksFor(contact.ProtectActive);
                    int recovery = config.TicksFor(contact.ProtectRecovery);
                    float k = Ease(elapsed * tps / Mathf.Max(1, startup + active + recovery));
                    float twist = Mathf.Sin(k * Mathf.PI);
                    clip = mv.Run; time = Locomotion(Mathf.Max(speed, 3.5f), deltaTime);
                    extra = Quaternion.Euler(5f * twist, (_style == 1 ? -360f : 360f) * k, 0f);
                    upper = new Vector3(1f, -0.38f, 0.25f);
                    lower = new Vector3(-0.35f, 0.09f, 0.96f);
                    leftArm = rightArm = twist;
                    break;
                }
                case PlayerAction.Dodge:
                {
                    float duration = Mathf.Max(1, config.TicksFor(contact.DodgeStartup) + config.TicksFor(contact.DodgeActive)
                                     + config.TicksFor(contact.DodgeRecovery)) / tps;
                    float k = Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI);
                    float side = _style == 1 && mv.StrafeLeft != null ? -1f : 1f;
                    clip = side < 0f ? mv.StrafeLeft : mv.Dodge;
                    time = Cycle(clip, elapsed / duration);
                    extra = Quaternion.Euler(0f, 0f, -side * 15f * k);
                    chest.z = -side * 13f * k;
                    head.z = side * 12f * k;
                    break;
                }
                case PlayerAction.KnockedDown:
                {
                    // KnockDown يضبط ActionStartTick فقط. مدة السقوط مأخوذة من نفس إعداد المحاكاة.
                    float duration = config.TicksFor(contact.KnockdownTime) / tps;
                    float rise = Mathf.Min(GetUpSeconds, duration * 0.42f);
                    float fall = Ease(elapsed / Mathf.Max(0.01f, (duration - rise) * 0.79f));
                    float getUp = Ease((duration - elapsed) / Mathf.Max(0.01f, rise));
                    clip = mv.Death;
                    time = mv.DeathFallEnd * fall * getUp;
                    flash = Mathf.Clamp01(1f - elapsed / 0.12f) * 0.8f;
                    extra = Quaternion.Euler(-16f * Mathf.Exp(-elapsed * 12f), 0f, 0f);
                    if (entered) kick = 0.10f;
                    else if (elapsed >= duration - rise && _prevElapsed < duration - rise) kick = 0.06f;
                    break;
                }
                case PlayerAction.GkDive:
                {
                    float fly = config.TicksFor(config.Goalkeeper.DiveTime) / tps;
                    float recover = config.TicksFor(config.Goalkeeper.DiveRecovery) / tps;
                    float side = Vector3.Dot(WorldSpace.Direction(cur.Facing), _yaw * Vector3.right) >= 0f ? 1f : -1f;
                    float air = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fly));
                    float reach = Ease(air / 0.33f) * (1f - Ease((elapsed - fly) / Mathf.Max(0.01f, recover)));
                    if (mv.SaveLeft != null)
                    {
                        // غطسة حقيقية: من الانطلاق لين يلمس الأرض على طول الطيران، وبعدها النزول على طول الرجوع.
                        // المحاكاة تحرك الحارس جانبياً، فالمقطع بدون حركة أفقية للجسم.
                        clip = side > 0f ? mv.SaveRight : mv.SaveLeft;
                        time = elapsed < fly ? Mathf.Lerp(mv.SaveTakeoff, mv.SaveLand, air)
                            : Mathf.Lerp(mv.SaveLand, mv.SaveLength, Mathf.Clamp01((elapsed - fly) / Mathf.Max(0.01f, recover)));
                        // ميلان جانبي خفيف فوق الحركة الحقيقية عشان الطيران يبان غطسة من كاميرا الملعب العالية
                        extra = Quaternion.Euler(0f, 0f, -side * 32f * reach);
                        offset = Vector3.up * (0.12f * 4f * air * (1f - air));
                        _saveClip = clip; _saveTime = time;
                        _saveRotation = _yaw * extra; _saveOffset = offset;
                        _saveLeft = 0.35f;
                        if (_prevElapsed < fly && elapsed >= fly) kick = 0.085f;
                        break;
                    }
                    _saveClip = null;
                    clip = mv.Hold; time = 0.2f;
                    extra = Quaternion.Euler(0f, 0f, -side * 76f * reach);
                    // الدوران حول الوسط يترك مركز اللاعب فوق ظله ولا يضاعف مسافة التصدي.
                    offset = (_yaw * Vector3.right) * (-side * 0.78f * reach) +
                             Vector3.up * (0.16f * reach + 0.4f * 4f * air * (1f - air));
                    upper = new Vector3(0.26f, 1f, 0.24f);
                    lower = new Vector3(-0.18f, 1f, 0.26f);
                    leftArm = rightArm = reach;
                    _saveRotation = _yaw * extra;
                    _saveOffset = offset;
                    _saveLeft = 0.18f * reach;
                    if (_prevElapsed < fly && elapsed >= fly) kick = 0.085f;
                    break;
                }
                default:
                {
                    float effort = Mathf.InverseLerp(0.3f, 7f, speed);
                    float sprint = Mathf.InverseLerp(config.Movement.RunSpeed.ToFloat(), config.Movement.TurboSpeed.ToFloat(), speed);
                    bool carrying = state.Ball.CarrierIndex == index;
                    if (holding)
                    {
                        clip = mv.Hold;
                        time = Cycle(clip, (_clock + _phaseOffset) / mv.IdleCycle);
                        float caught = Mathf.Max(0f, (now - state.Ball.CarrierSinceTick) / tps);
                        chest.x = 5f + 12f * Mathf.Exp(-caught * 9f);
                        head.x = 14f;
                    }
                    else if (speed < 0.31f)
                    {
                        clip = mv.Idle;
                        time = Cycle(clip, (_clock + _phaseOffset) / mv.IdleCycle);
                    }
                    else
                    {
                        _walking = mv.Walk != null && speed < (_walking ? 3.05f : 2.45f);
                        clip = _walking ? mv.Walk : mv.Run;
                        // دورة اللمسات الحقيقية بطيئة: تنعرض لين حد سرعتها المعقول، وأسرع من كذا جري عادي
                        bool dribble = carrying && !_walking && mv.Carry != null && speed < mv.CarrySpeed * _scale * MaxRunRate;
                        if (keeperReady)
                        {
                            Vector3 local = Quaternion.Inverse(_yaw) * velocity.normalized;
                            if (Mathf.Abs(local.x) > 0.65f)
                                clip = (local.x < 0f ? mv.StrafeLeft : mv.StrafeRight) ?? clip;
                            else if (local.z < -0.55f) clip = mv.Backpedal ?? clip;
                        }
                        float phase = Locomotion(speed, deltaTime) / mv.RunCycle;
                        time = Cycle(clip, phase);
                        if (dribble)
                        {
                            // دورة لمسات حقيقية: تتقدم بسرعة اللاعب عشان القدم ما تتزحلق (لين حد معين)
                            float rate = Mathf.Min(MaxRunRate, speed / Mathf.Max(0.1f, mv.CarrySpeed * _scale));
                            _carryPhase = Mathf.Repeat(_carryPhase + deltaTime * Mathf.Max(0.6f, rate) / mv.CarryCycle, 1f);
                            clip = mv.Carry;
                            time = Cycle(clip, _carryPhase);
                        }
                    }

                    float bankTarget = keeperReady ? 0f : Mathf.Clamp(-turnError * 0.35f * effort, -15f, 15f);
                    _bank = Mathf.Lerp(_bank, bankTarget, 1f - Mathf.Exp(-13f * deltaTime));
                    _banked = true;
                    float lean = 6f * sprint + 4.5f * _drive * effort;
                    extra = Quaternion.Euler(lean, 0f, _bank * 0.65f);
                    chest.x += 2.4f + breath * 1.8f + 4f * sprint + 4f * _drive + (carrying ? 4f : 0f);
                    chest.z = _bank * 0.42f;
                    chest.y = Mathf.Clamp(turnError * 0.28f, -12f, 12f);
                    head.z = -0.62f * _bank;
                    Vector3 ballLocal = Quaternion.Inverse(_yaw) * toBall;
                    float glance = carrying || toBall.sqrMagnitude < 0.01f ? 0f :
                        Mathf.Clamp(Mathf.Atan2(ballLocal.x, ballLocal.z) * Mathf.Rad2Deg, -37f, 37f);
                    _watch = Mathf.Lerp(_watch, glance, 1f - Mathf.Exp(-8f * deltaTime));
                    head.y = _watch * (1f - 0.54f * effort) + chest.y * 0.3f;
                    head.x += carrying ? 7f + 3f * breath : -3f * effort;
                    if (keeperReady)
                    {
                        float alert = cur.GkAlertTick == MatchState.Never ? 0f : Ease((now - cur.GkAlertTick + 1f) / 5f);
                        chest.x += 9f + 8f * alert;
                        head.x -= 9f;
                        upper = new Vector3(0.68f + alert * 0.36f, -0.80f + alert * 0.64f, 0.25f);
                        lower = new Vector3(0.36f, 0.12f + alert * 0.46f, 0.88f);
                        leftArm = rightArm = 0.86f + 0.14f * alert;
                    }
                    else if (!holding && effort < 0.45f)
                    {
                        upper = new Vector3(0.33f + 0.09f * _style, -1f, -0.14f);
                        lower = new Vector3(-0.1f, -0.64f + 0.1f * breath, 0.73f);
                        leftArm = rightArm = 0.7f * (1f - effort / 0.45f);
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

            if (kick != 0f) { _squash = kick; _squashVel = 0f; }
            float dt = Mathf.Min(deltaTime, 0.033f);
            _squashVel += (-_squash * 420f - _squashVel * 26f) * dt;
            _squash += _squashVel * dt;
            float sq = GameSession.Has(VisualFx.Squash) ? Mathf.Clamp(_squash, -0.15f, 0.15f) : 0f;
            _root.localScale = new Vector3(1f + sq * 0.5f, 1f - sq, 1f + sq * 0.5f);

            Quaternion rotation = _yaw * extra;
            if (_saveLeft > 0f && cur.Action != PlayerAction.GkDive)
            {
                // الإمساك أو الصد ينهيان فعل الغطسة فوراً في المحاكاة. نكمل النزول بصرياً فقط.
                _saveLeft = !goal && cur.Action == PlayerAction.None ? Mathf.Max(0f, _saveLeft - deltaTime) : 0f;
                if (_saveClip != null && _saveLeft > 0f)
                {
                    // المقطع الحقيقي يكمل نزول الحارس للأرض بعد الإمساك أو الصد، وبعدها يرجع للوقفة بانتقال قصير
                    _saveTime = Mathf.Min(_saveTime + deltaTime, _moves.SaveLength);
                    clip = _saveClip; time = _saveTime;
                    upper = lower = Vector3.zero; leftArm = rightArm = 0f;
                }
                float follow = Ease(_saveLeft / 0.18f);
                rotation = Quaternion.Slerp(rotation, _saveRotation, follow);
                offset = Vector3.Lerp(offset, _saveOffset, follow);
            }

            _pose.Restore();
            _root.SetPositionAndRotation(ground + offset, rotation);
            Blend(clip, time, deltaTime, immediate);
            _pose.Apply(rotation, chest, head, upper, lower, leftArm, rightArm);
            if (slideWeight > 0f) _pose.Slide(_yaw, slideWeight);
            SetFlash(flash);
        }

        /// <summary>وضعية ثابتة خارج المباراة (عرض الشخصيات، ?showcase=): مقطع ووقته، بدون أي حالة من المحاكاة.</summary>
        public void Pose(string clip, float time, Vector3 position, Quaternion rotation)
        {
            if (_anim == null) return;
            _pose.Restore();
            _root.SetPositionAndRotation(position, rotation);
            Sample(clip ?? _moves.Idle, time);
            _pose.Apply(rotation, Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, 0f, 0f);
        }

        public MoveSet Moves => _moves;

        private static float Ease(float progress)
        {
            float k = Mathf.Clamp01(progress);
            return k * k * (3f - 2f * k);
        }

        private float Cycle(string clip, float phase)
        {
            return _clips.TryGetValue(clip, out var state) ? Mathf.Repeat(phase, 1f) * state.length : 0f;
        }


        private bool _banked, _pitched;
        private PlayerAction _prevAction;

        /// <summary>يقرب الميلان للهدف بسرعة (~40 ملي ثانية) بدل ما ينط.</summary>
        private float SmoothPitch(float target, float deltaTime)
        {
            if (!GameSession.Has(VisualFx.Anticipation)) target = 0f;   // مفتاح التحضير والميلان (D-078)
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
        private void Blend(string clip, float time, float deltaTime, bool immediate)
        {
            if (_lastClip != null && clip != _lastClip)
            {
                _fadeClip = _lastClip; _fadeTime = _lastTime; _fadeLeft = FadeSeconds;
            }
            _lastClip = clip; _lastTime = time;
            _fadeLeft = immediate ? 0f : Mathf.Max(0f, _fadeLeft - deltaTime);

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
            // نوقف التشغيل التلقائي بعد أخذ العينة حتى لا تمسح Unity وضعية الذراعين لاحقاً.
            main.enabled = false;
            if (_fadeClip != null && _clips.TryGetValue(_fadeClip, out var fading)) fading.enabled = false;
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

        // التقاط المفاصل بعد عينة الحركة وتعديلها في محاور اللاعب، لا في المحاور المختلفة لكل هيكل.
        // نعكس الإضافات قبل العينة التالية حتى لو كان المقطع لا يحرّك هذا المفصل.
        private sealed class AvatarPose
        {
            private readonly Transform _chest, _head;
            private readonly Limb _left, _right, _lead, _trail;
            private readonly Transform[] _hands, _feet;
            private readonly Vector3 _handScale, _footScale;
            private Quaternion _chestBase, _headBase;
            private bool _applied;

            private readonly PaintedBody _painted;

            public AvatarPose(Transform model, float hand, float foot, PaintedBody painted)
            {
                _painted = painted;
                _hands = new[] { FindDeep(model, "Wrist.L") ?? FindDeep(model, "LeftHand"), FindDeep(model, "Wrist.R") ?? FindDeep(model, "RightHand") };
                _feet = new[] { FindDeep(model, "Foot.L") ?? FindDeep(model, "LeftFoot"), FindDeep(model, "Foot.R") ?? FindDeep(model, "RightFoot") };
                _handScale = Vector3.one * hand;
                _footScale = Vector3.one * foot;
                _chest = FindDeep(model, "Chest") ?? FindDeep(model, "Spine2");
                _head = FindDeep(model, "Head");
                _left = new Limb(model, "UpperArm.L", "LowerArm.L", "Wrist.L", "Left");
                _right = new Limb(model, "UpperArm.R", "LowerArm.R", "Wrist.R", "Right");
                _lead = new Limb(model, "UpperLeg.R", "LowerLeg.R", "Foot.R");
                _trail = new Limb(model, "UpperLeg.L", "LowerLeg.L", "Foot.L");
            }

            public void Restore()
            {
                if (!_applied) return;
                if (_chest != null) _chest.localRotation = _chestBase;
                if (_head != null) _head.localRotation = _headBase;
                _left.Restore();
                _right.Restore();
                _lead.Restore();
                _trail.Restore();
                _applied = false;
            }

            public void Apply(Quaternion frame, Vector3 chest, Vector3 head, Vector3 upper,
                              Vector3 lower, float leftWeight, float rightWeight)
            {
                _applied = true;
                _painted?.ApplyProportions();   // طول ذراعين الشخصية نفسها (الحركة فيها أطوال اللاعب العادي)
                // بعد كل عينة حركة (لو المقطع فيه منحنى حجم يرجعه 1)
                foreach (var t in _hands) if (t != null) t.localScale = _handScale;
                foreach (var t in _feet) if (t != null) t.localScale = _footScale;
                if (_chest != null)
                {
                    _chestBase = _chest.localRotation;
                    _chest.rotation = frame * Quaternion.Euler(chest) * Quaternion.Inverse(frame) * _chest.rotation;
                }
                if (_head != null)
                {
                    _headBase = _head.localRotation;
                    _head.rotation = frame * Quaternion.Euler(head) * Quaternion.Inverse(frame) * _head.rotation;
                }
                _left.Reach(frame, new Vector3(-upper.x, upper.y, upper.z), new Vector3(-lower.x, lower.y, lower.z), leftWeight);
                _right.Reach(frame, upper, lower, rightWeight);
            }

            public void Slide(Quaternion forward, float weight)
            {
                _lead.Reach(forward, new Vector3(0.12f, -0.16f, 1f), new Vector3(0.08f, -0.22f, 1f), weight);
                _trail.Reach(forward, new Vector3(-0.50f, 0.46f, 0.85f), new Vector3(0.18f, -0.65f, 0.86f), weight);
            }

            private sealed class Limb
            {
                private readonly Transform _upper, _middle, _end;
                private Quaternion _upperBase, _middleBase;
                private bool _posed;

                public Limb(Transform model, string upper, string middle, string end, string armSide = null)
                {
                    _upper = FindDeep(model, upper);
                    _middle = FindDeep(model, middle);
                    _end = FindDeep(model, end);
                    if (armSide == null) return;
                    _upper = _upper ?? FindDeep(model, armSide + "Arm");
                    _middle = _middle ?? FindDeep(model, armSide + "ForeArm");
                    _end = _end ?? FindDeep(model, armSide + "Hand");
                }

                public void Restore()
                {
                    if (!_posed) return;
                    _upper.localRotation = _upperBase;
                    _middle.localRotation = _middleBase;
                    _posed = false;
                }

                public void Reach(Quaternion frame, Vector3 upper, Vector3 lower, float strength)
                {
                    if (strength <= 0f || _upper == null || _middle == null || _end == null) return;
                    _upperBase = _upper.localRotation;
                    _middleBase = _middle.localRotation;
                    _posed = true;
                    Aim(_upper, _middle, frame * upper, strength);
                    Aim(_middle, _end, frame * lower, strength);
                }

                private static void Aim(Transform joint, Transform end, Vector3 direction, float strength)
                {
                    Vector3 bone = end.position - joint.position;
                    if (bone.sqrMagnitude < 1e-7f || direction.sqrMagnitude < 1e-7f) return;
                    var delta = Quaternion.FromToRotation(bone, direction);
                    joint.rotation = Quaternion.Slerp(Quaternion.identity, delta, strength) * joint.rotation;
                }
            }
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
