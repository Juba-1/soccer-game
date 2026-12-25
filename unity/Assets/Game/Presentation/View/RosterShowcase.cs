using Game.Presentation.View.Art;
using UnityEngine;

namespace Game.Presentation.View
{
    /// <summary>
    /// صف شخصيات علي الست قريب من الكاميرا (للصور في CI، D-081): ?demo=1&amp;showcase=idle (أو kick، run، back).
    /// نفس PlayerAvatar ونفس المواد والألوان اللي في المباراة، بس بوضعية ثابتة، والمباراة نفسها مخفية وواقفة.
    /// بعد ما تجهز يكتب SHOWCASE_READY في الكونسول عشان سكربت التصوير يصور.
    /// </summary>
    public sealed class RosterShowcase
    {
        private const float Height = 2.2f;     // نفس طول اللاعب في MatchView
        private const float Spacing = 1.6f;
        private readonly Transform _root;
        private readonly Camera _camera;
        private readonly PlayerAvatar[] _avatars;
        private readonly string _pose;
        private int _frames;

        public RosterShowcase(Camera camera, string pose)
        {
            _camera = camera;
            _pose = string.IsNullOrEmpty(pose) ? "idle" : pose;
            _root = new GameObject("RosterShowcase").transform;
            // النار يسار والثلج يمين، بنفس ترتيب قائمة الاختيار
            var teams = new[] { TeamKit.Volcanoes, TeamKit.Glaciers };
            // الحارسين على الأطراف، وبينهم الست بنفس ترتيب الاختيار
            _avatars = new PlayerAvatar[8];
            _avatars[0] = new PlayerAvatar(_root, "ShowcaseKeeper0", teams[0], 0, true, Height);
            _avatars[7] = new PlayerAvatar(_root, "ShowcaseKeeper1", teams[1], 0, true, Height);
            for (int t = 0; t < 2; t++)
                for (int s = 0; s < 3; s++)
                    _avatars[1 + t * 3 + s] = new PlayerAvatar(_root, $"Showcase{t}{s}", teams[t], 1 + s, false, Height);
        }

        public void Update()
        {
            bool back = _pose == "back";
            for (int i = 0; i < _avatars.Length; i++)
            {
                var a = _avatars[i];
                if (a == null || !a.IsValid) continue;
                var mv = a.Moves;
                float x = (i - 3.5f) * Spacing;
                // كل واحد ملفوف شوي للكاميرا عشان الشكل يبان (ثلاثة أرباع)
                float yaw = back ? 0f : 180f - (i - 3.5f) * 4f + (_pose == "kick" ? 70f : 0f);
                string clip = mv.Idle;
                float time = 0.35f;
                if (_pose == "kick") { clip = "Kick_Right"; time = 0.5f; }   // ركلة Quaternius (مقطع الموشن كابتشر يبان كامل بس وهو يتحرك)
                else if (_pose == "run") { clip = mv.Run; time = mv.RunCycle * 0.3f; }
                a.Pose(clip, time, new Vector3(x, 0f, 0f), Quaternion.Euler(0f, yaw, 0f));
            }
            // الكاميرا قدامهم، على مستوى الصدر تقريباً، تشوف الثمانية كلهم على أي نسبة شاشة
            float distance = 4.35f * Spacing / (Mathf.Tan(19f * Mathf.Deg2Rad) * _camera.aspect);
            _camera.transform.position = new Vector3(0f, 1.7f, -distance);
            _camera.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.2f, 0f) - _camera.transform.position);
            _camera.fieldOfView = 38f;
            if (++_frames == 30) Debug.Log("SHOWCASE_READY " + _pose);
        }
    }
}
