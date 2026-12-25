using Game.Simulation.Config;
using Game.Simulation.State;
using Game.Simulation.Systems;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// الكاميرا بأوضاعها الثلاثة (GDD §9، D-007): تنافسي (افتراضي)، كلاسيكي، سينمائي. تنبدّل أثناء اللعب.
    /// كل وضع أرقامه في <see cref="CameraProfile"/>. المسافة تنحسب من "كم يبان من الملعب" ونسبة الشاشة.
    /// فيها كمان: تقريب لحظة الهدف، واهتزاز مع توقف الاصطدام والهدف.
    /// عرض فقط: تقرأ الحالة وما تأثر على المحاكاة أبداً، وتستخدم الوقت الحقيقي (مسموح هنا).
    /// </summary>
    public sealed class CameraRig
    {
        // أرقام عرض مشتركة بين الأوضاع
        private const float WidthMargin = 3f;          // متر زيادة على عرض الملعب (الجدران + هوا) لما لازم يبان كامل
        /// <summary>أعلى مكان لرأس اللاعب اللي عند الكرة (نسبة من ارتفاع الشاشة): فوقه لوحة النتيجة.</summary>
        public const float SafeTop = 0.85f;
        private const float SafeBottom = 0.16f;
        public const float SafeHeadHeight = 2.4f;
        private const float LengthMargin = 2.5f;       // متر بعد خط المرمى (عمق المرمى + الجدار) قبل ما توقف الكاميرا
        private const float GoalZoomRange = 15f;       // التقريب قرب المرمى يبدأ من هالمسافة عن خط المرمى
        private const float ZoomSmoothTime = 0.5f;
        private const float YawSmoothTime = 0.6f;
        private const float ModeBlendTime = 0.5f;      // انتقال ناعم بين الأوضاع بدل قفزة
        private const float GoalMomentZoom = 0.75f;    // لحظة الهدف: تقرب 25%
        private const float SpecialShotZoom = 0.85f;   // الضربة الخاصة طايرة: تقرب 15% (GDD §9: اللحظات الكبيرة)
        private const float GoalMomentSmoothTime = 0.25f;
        // الاهتزاز: نموذج "الصدمة" (trauma). الاهتزاز = صدمة²، فالصغيرة خفيفة والكبيرة واضحة
        private const float HitStopTrauma = 0.35f;
        private const float SpecialShotTrauma = 0.6f;   // تسديدة الضوء والضربة القاتلة
        private const float GoalTrauma = 0.7f;
        private const float TraumaDecayPerSecond = 1.5f;
        private const float ShakeMaxOffset = 0.45f;    // متر
        private const float ShakeMaxRollDegrees = 1.5f;
        private const float ShakeFrequency = 22f;

        private readonly Camera _camera;
        private readonly float _halfLength;
        private readonly float _halfWidth;
        private readonly float _tickRate;

        private CameraMode _mode;
        private bool _initialized;
        private Vector2 _focus;          // نقطة التركيز على الأرض (x, z)
        private float _zoom = 1f;        // تقريب قرب المرمى
        private float _moment = 1f;      // تقريب لحظة الهدف
        private float _yawDegrees;
        private int _attackSign = 1;

        private Vector3 _fromPosition;   // لقطة الوضع السابق وقت التبديل
        private Quaternion _fromRotation;
        private float _fromFov;
        private float _blend = 1f;
        private Vector3 _lastPosition;   // آخر وضعية بدون اهتزاز
        private Quaternion _lastRotation;

        private float _trauma;
        private float _shakeTime;
        private int _lastHitStopUntil;
        private MatchPhase _lastPhase;
        private int _lastSpecialShot;

        public CameraRig(Camera camera, MatchConfig config, CameraMode mode)
        {
            _camera = camera;
            _halfLength = config.Pitch.HalfLength.ToFloat();
            _halfWidth = config.Pitch.HalfWidth.ToFloat();
            _tickRate = config.TicksPerSecond;
            _mode = mode;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.07f, 0.08f, 0.12f);
        }

        public CameraMode Mode => _mode;

        /// <summary>دوران الكاميرا الأفقي الحالي (0 = جانبي). المدخلات تتحول بالنسبة له (CameraRelativeInput).</summary>
        public float YawDegrees => _yawDegrees;

        /// <summary>قوة الاهتزاز 0..1 (إعداد للاعب: اللي يدوخ من الاهتزاز يطفيه).</summary>
        public float ShakeStrength { get; set; } = 1f;

        /// <summary>يد اللاعب اللي على هالجهاز (الأونلاين: 0 أو 1). الكاميرا تميل للاعبه.</summary>
        public int LocalSlot { get; set; }

        public void SetMode(CameraMode mode)
        {
            if (mode == _mode) return;
            _fromPosition = _lastPosition;
            _fromRotation = _lastRotation;
            _fromFov = _camera.fieldOfView;
            _blend = 0f;
            _mode = mode;
        }

        /// <summary>يُستدعى كل إطار عرض بعد رسم المباراة.</summary>
        public void Update(MatchState state, MatchView view, float deltaTime)
        {
            var profile = CameraProfile.For(_mode);
            int subject = profile.FollowCarrier ? state.Ball.CarrierIndex : -1;
            Vector3 target = subject >= 0 ? view.PlayerPosition(subject) : view.BallPosition;
            if (profile.ControlledPull > 0f && LocalSlot < state.ControlledPlayer.Length)
                target = Vector3.Lerp(target, view.PlayerPosition(state.ControlledPlayer[LocalSlot]), profile.ControlledPull);
            UpdateAttackSign(state);
            bool restart = DetectImpacts(state);

            // المسافة: تكفي لطول الملعب المطلوب، وللتنافسي كمان لعرضه كامل
            float halfVFov = profile.VerticalFov * 0.5f * Mathf.Deg2Rad;
            float tanHalfH = Mathf.Tan(halfVFov) * _camera.aspect;
            float tilt = profile.PitchDegrees * Mathf.Deg2Rad;
            float depthPerMeter = Mathf.Sin(tilt) * (Cot(tilt - halfVFov) - Cot(tilt + halfVFov)); // عمق الأرض اللي يبان لكل متر بعد
            float distance = profile.VisibleLengthFraction * _halfLength / tanHalfH;
            if (profile.FitFullWidth)
                distance = Mathf.Max(distance, (_halfWidth * 2f + WidthMargin) / depthPerMeter);

            float goalLineGap = _halfLength - Mathf.Abs(target.x);
            float zoomGoal = 1f - profile.GoalZoomStrength * (1f - Mathf.Clamp01(goalLineGap / GoalZoomRange));
            float momentGoal = state.Phase == MatchPhase.GoalScored ? GoalMomentZoom
                : state.Ball.SpecialShot != BallState.SpecialNone ? SpecialShotZoom : 1f;
            float yawGoal = profile.DiagonalYawDegrees * _attackSign;

            float visibleHalf = distance * tanHalfH;
            // FarBias: نرفع التركيز شوي لبعيد عشان شريط النتيجة فوق ما يغطي الكرة
            Vector2 focusGoal = new Vector2(target.x + profile.LeadFraction * 2f * visibleHalf * _attackSign, target.z + profile.FarBias);
            // Lead a fast cross-field pass rather than chasing it with the ordinary dribbling camera.
            if (_mode == CameraMode.Arena && !state.Ball.IsCarried && state.Phase == MatchPhase.Playing)
            {
                Vector3 velocity = WorldSpace.Direction(state.Ball.Velocity);
                focusGoal += Vector2.ClampMagnitude(new Vector2(velocity.x, velocity.z) * .135f, 4.7f);
                zoomGoal += .105f * Mathf.InverseLerp(15f, 35f, velocity.magnitude);
            }
            // لاعبك (مثل مستقبل التمريرة عند الخط البعيد) يبان تحت لوحة النتيجة كمان، بشرط الكرة ما تطلع من تحت الشاشة
            if (_mode == CameraMode.Arena && LocalSlot < state.ControlledPlayer.Length)
            {
                float mine = view.PlayerPosition(state.ControlledPlayer[LocalSlot]).z - SafeDepthAhead(distance, tilt, halfVFov);
                focusGoal.y = Mathf.Max(focusGoal.y, Mathf.Min(mine, view.BallPosition.z + DepthBehind(distance, tilt, halfVFov, SafeBottom)));
            }
            // أول إطار، أو بداية جديدة من الوسط (اللاعبين انتقلوا لمواقعهم فجأة): قطع مباشر بدل ما تطير الكاميرا عبر الملعب
            if (!_initialized || restart)
            {
                _initialized = true;
                _focus = focusGoal;
                _zoom = zoomGoal;
                _yawDegrees = yawGoal;
                _moment = momentGoal;
                _blend = 1f;
            }

            float deadZone = profile.DeadZoneFraction * 2f * visibleHalf;
            focusGoal = new Vector2(ApplyDeadZone(_focus.x, focusGoal.x, deadZone), ApplyDeadZone(_focus.y, focusGoal.y, deadZone));
            _focus = Vector2.Lerp(_focus, focusGoal, Smoothing(profile.SmoothTime, deltaTime));
            _zoom = Mathf.Lerp(_zoom, zoomGoal, Smoothing(ZoomSmoothTime, deltaTime));
            _moment = Mathf.Lerp(_moment, momentGoal, Smoothing(GoalMomentSmoothTime, deltaTime));
            _yawDegrees = Mathf.Lerp(_yawDegrees, yawGoal, Smoothing(YawSmoothTime, deltaTime));

            distance *= _zoom * _moment;
            visibleHalf = distance * tanHalfH;
            ClampFocus(profile, visibleHalf, distance * depthPerMeter);
            // اللاعب عند الكرة ما يدخل تحت لوحة النتيجة أبداً (D-083)، حتى لو بان المدرج ورا الخط البعيد
            if (_mode == CameraMode.Arena) _focus.y = Mathf.Max(_focus.y, target.z - SafeDepthAhead(distance, tilt, halfVFov));

            PlaceCamera(_focus, distance, tilt, halfVFov, _yawDegrees, out Vector3 position, out Quaternion rotation);
            float fov = profile.VerticalFov;
            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + deltaTime / ModeBlendTime);
                float s = Mathf.SmoothStep(0f, 1f, _blend);
                position = Vector3.Lerp(_fromPosition, position, s);
                rotation = Quaternion.Slerp(_fromRotation, rotation, s);
                fov = Mathf.Lerp(_fromFov, fov, s);
            }
            _lastPosition = position;
            _lastRotation = rotation;

            if (state.Phase == MatchPhase.GoalScored && (_mode == CameraMode.Arena || _mode == CameraMode.Cinematic))
                CelebrationShot(state, view, ref position, ref rotation, ref fov);
            ApplyShake(ref position, ref rotation, deltaTime);
            _camera.transform.SetPositionAndRotation(position, rotation);
            _camera.fieldOfView = fov;
        }

        /// <summary>
        /// يحط الكاميرا بحيث نقطة التركيز تكون في نص الجزء اللي يبان من الأرض (مو بس في نص الشاشة)،
        /// فالقريب والبعيد من الملعب ياخذون نفس المساحة.
        /// </summary>
        public static void PlaceCamera(Vector2 focus, float distance, float tilt, float halfVFov, float yawDegrees, out Vector3 position, out Quaternion rotation)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            float height = distance * Mathf.Sin(tilt);
            float footprintMiddle = height * (Cot(tilt + halfVFov) + Cot(tilt - halfVFov)) * 0.5f;
            Vector3 ground = new Vector3(focus.x, 0f, focus.y) - forward * footprintMiddle;
            position = ground + Vector3.up * height;
            Vector3 lookAt = ground + forward * (height * Cot(tilt));
            rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
        }

        /// <summary>كم متر ورا نقطة التركيز (قريب للكاميرا) توصل الأرض عند هذا الارتفاع من الشاشة.</summary>
        private static float DepthBehind(float distance, float tilt, float halfVFov, float viewportY)
        {
            float height = distance * Mathf.Sin(tilt);
            float footprintMiddle = height * (Cot(tilt + halfVFov) + Cot(tilt - halfVFov)) * 0.5f;
            return footprintMiddle - height * Cot(tilt - Mathf.Atan((2f * viewportY - 1f) * Mathf.Tan(halfVFov)));
        }

        /// <summary>كم متر قدام نقطة التركيز يقدر يوقف لاعب ورأسه لسا تحت لوحة النتيجة.</summary>
        public static float SafeDepthAhead(float distance, float tilt, float halfVFov)
        {
            float height = distance * Mathf.Sin(tilt);
            float footprintMiddle = height * (Cot(tilt + halfVFov) + Cot(tilt - halfVFov)) * 0.5f;
            float topRay = tilt - Mathf.Atan((2f * SafeTop - 1f) * Mathf.Tan(halfVFov));
            return (height - SafeHeadHeight) * Cot(topRay) - footprintMiddle;
        }

        /// <summary>الكاميرا ما تروح أبعد من حدود الملعب: اللي يبان دائماً ملعب، مو فراغ.</summary>
        private void ClampFocus(in CameraProfile profile, float visibleHalf, float visibleDepth)
        {
            float maxX = Mathf.Max(0f, _halfLength + LengthMargin - visibleHalf);
            // الأوضاع القريبة: تقدر توصل لين يبان الجدار (ونص الخندق ورا) عشان الكرة عند الخط ما تختفي تحت الواجهة فوق
            float maxZ = profile.FitFullWidth ? 0f : Mathf.Max(0f, _mode == CameraMode.Arena ? _halfWidth + 0.5f : _halfWidth + WidthMargin * 1.5f - visibleDepth * 0.5f);
            // The foreground occupies more pixels than the far touchline. Reserve only a
            // narrow strip for the front row so the camera still shows passing options.
            float near = profile.FitFullWidth ? 0f : Mathf.Max(0f, _halfWidth + 1.55f - visibleDepth * .5f);
            _focus = new Vector2(Mathf.Clamp(_focus.x, -maxX, maxX), Mathf.Clamp(_focus.y, -near, maxZ));
        }

        // Keep the finish in view first, then cut to the scorer. Avoid the goal and perimeter walls.
        private void CelebrationShot(MatchState state, MatchView view, ref Vector3 position, ref Quaternion rotation, ref float fov)
        {
            float elapsed = (state.Tick - state.PhaseStartTick) / _tickRate;
            if (elapsed < .47f) return;
            int team = 1 - state.KickoffTeam;
            int scorer = state.Ball.LastKicker;
            if (scorer < 0 || state.Players[scorer].Team != team) scorer = ControlledOf(state, team);
            if (scorer < 0) return;
            Vector3 feet = view.PlayerPosition(scorer);
            if (feet.z < -_halfWidth + 5.8f || Mathf.Abs(feet.x) > _halfLength - 1.8f) return;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.47f, 2.45f, elapsed));
            float side = feet.x >= 0f ? -1f : 1f;
            var target = feet + Vector3.up * 1.26f;
            // Choose a clear view once, using the frozen post-goal formation, so the dolly never flips mid-shot.
            for (int i = 0; i < state.Players.Length; i++)
            {
                if (i == scorer) continue;
                Vector3 d = WorldSpace.ToWorld(state.Players[i].Position - state.Players[scorer].Position);
                if (d.z > -.25f || d.z < -5.6f || Mathf.Abs(d.x + d.z * side * .24f) > .94f) continue;
                side = -Mathf.Sign(d.x) * 1.7f;
                break;
            }
            position = feet + new Vector3(side * Mathf.Lerp(1.65f, .82f, t), 1.12f + .25f * t, -5.45f + .44f * t);
            rotation = Quaternion.LookRotation(target - position);
            fov = 34f;
        }

        public void FrameAttractMode(MatchView view)
        {
            var tr = _camera.transform;
            Vector3 point = _camera.WorldToViewportPoint(view.BallPosition);
            if (point.z <= 0f) return;
            float extent = point.z * Mathf.Tan(_camera.fieldOfView * .5f * Mathf.Deg2Rad) * _camera.aspect;
            tr.position -= tr.right * (2f * extent * Mathf.Clamp(.69f - point.x, -.28f, .36f));
        }

        /// <summary>اتجاه هجوم الفريق اللي معه الكرة (أو آخر من لعبها). للسبق والزاوية القطرية.</summary>
        private void UpdateAttackSign(MatchState state)
        {
            int owner = state.Ball.CarrierIndex >= 0 ? state.Ball.CarrierIndex : state.Ball.LastKicker;
            if (owner >= 0) _attackSign = PitchRules.AttackSign(state, state.Players[owner].Team);
        }

        /// <summary>
        /// يكشف بداية توقف اصطدام أو هدف جديد ويضيف صدمة. يقارن بآخر قيمة شافها، فما يفوت شي لو صارت عدة خطوات في إطار.
        /// يرجع true لو بدأت بداية جديدة من الوسط (بعد هدف أو شوط): الكاميرا تقطع للوسط.
        /// </summary>
        private bool DetectImpacts(MatchState state)
        {
            if (!_initialized)
            {
                _lastHitStopUntil = state.HitStopUntilTick;
                _lastPhase = state.Phase;
                return false;
            }
            bool restart = state.Phase == MatchPhase.Kickoff && _lastPhase != MatchPhase.Kickoff;
            if (state.HitStopUntilTick != _lastHitStopUntil && state.Tick < state.HitStopUntilTick)
                _trauma = Mathf.Min(1f, _trauma + HitStopTrauma);
            if (state.Phase == MatchPhase.GoalScored && _lastPhase != MatchPhase.GoalScored)
                _trauma = Mathf.Min(1f, _trauma + GoalTrauma);
            if (state.Ball.SpecialShot != BallState.SpecialNone && _lastSpecialShot == BallState.SpecialNone)
                _trauma = Mathf.Min(1f, _trauma + SpecialShotTrauma);
            _lastSpecialShot = state.Ball.SpecialShot;
            _lastHitStopUntil = state.HitStopUntilTick;
            _lastPhase = state.Phase;
            return restart;
        }

        private void ApplyShake(ref Vector3 position, ref Quaternion rotation, float deltaTime)
        {
            _trauma = Mathf.Max(0f, _trauma - TraumaDecayPerSecond * deltaTime);
            if (_trauma <= 0f) return;
            _shakeTime += deltaTime * ShakeFrequency;
            float shake = _trauma * _trauma * ShakeStrength;
            // ضجيج ناعم (Perlin) بدل عشوائي، عشان الاهتزاز يكون رجّة مو رعشة
            float x = Mathf.PerlinNoise(_shakeTime, 0.1f) * 2f - 1f;
            float y = Mathf.PerlinNoise(0.7f, _shakeTime) * 2f - 1f;
            float roll = Mathf.PerlinNoise(_shakeTime, 5.3f) * 2f - 1f;
            position += rotation * new Vector3(x, y, 0f) * (ShakeMaxOffset * shake);
            rotation *= Quaternion.Euler(0f, 0f, roll * ShakeMaxRollDegrees * shake);
        }

        private static float ApplyDeadZone(float current, float goal, float deadZone)
        {
            float diff = goal - current;
            if (Mathf.Abs(diff) <= deadZone) return current;
            return goal - Mathf.Sign(diff) * deadZone;
        }

        /// <summary>نسبة اللحاق في إطار: نعومة أُسية مستقلة عن عدد الإطارات.</summary>
        private static float Smoothing(float smoothTime, float deltaTime) =>
            smoothTime <= 0f ? 1f : 1f - Mathf.Exp(-deltaTime / smoothTime);

        private static float Cot(float radians) => 1f / Mathf.Tan(radians);
    
        /// <summary>اللاعب اللي يتحكم فيه أحد من الفريق (الأيدي ما تساوي الفرق دائماً: يد وحدة، أو 2 ضد 2).</summary>
        private static int ControlledOf(MatchState state, int team)
        {
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
            {
                int p = state.ControlledPlayer[c];
                if (p >= 0 && p < state.Players.Length && state.Players[p].Team == team) return p;
            }
            return -1;
        }
}
}
