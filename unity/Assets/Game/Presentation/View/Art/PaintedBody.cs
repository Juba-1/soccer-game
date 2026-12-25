using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// جسم الشخصية المرسوم (D-082): مجسم واحد مبني من رسمة علي نفسها (قدام وجنب وورا، tools/art/painted)، والرسمة هي الخامة.
    /// الملف Resources/Characters/Painted/&lt;kit&gt;.fbx فيه نفس عظام لاعبنا، فنركب مجسمه على عظام اللاعب مباشرة وكل الحركات تشتغل.
    /// الفرق الوحيد أماكن مفاصل الذراع (كتوف الضخام أعرض)، ونرجعها بعد كل عينة حركة (ApplyProportions).
    /// السكن الجديد = خامة ثانية (أو مجسم ثاني) بنفس الاسم الجديد، بدون أي تغيير في الحركات.
    /// </summary>
    public sealed class PaintedBody
    {
        public const string Folder = "Characters/Painted/";
        private static readonly string[] ArmJoints = { "UpperArm.L", "LowerArm.L", "Wrist.L", "UpperArm.R", "LowerArm.R", "Wrist.R" };
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        public SkinnedMeshRenderer Renderer { get; private set; }
        private readonly List<(Transform bone, Vector3 local)> _joints = new List<(Transform, Vector3)>();

        /// <summary>حارس كل عنصر: جسم مقنّع بألوانه الخاصة (ذهبي للنار، أخضر جليدي للثلج)، فما يشبه أي لاعب قدامه.</summary>
        public static string KeeperOf(TeamElement element) => element == TeamElement.Fire ? "keeper_fire" : element == TeamElement.Ice ? "keeper_ice" : null;

        /// <summary>يركب الجسم المرسوم على عظام model. null = مو موجود أو هيكله ما يطابق (اللعبة تكمل بالقطع العادية).</summary>
        public static PaintedBody Attach(Transform model, string kit)
        {
            var prefab = Resources.Load<GameObject>(Folder + kit);
            if (prefab == null || Resources.Load<Texture2D>(Folder + kit + "_paint") == null) return null;
            var source = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (source == null || source.sharedMesh == null) { Debug.LogError($"PaintedBody: '{kit}' has no skinned mesh."); return null; }

            var byName = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
            var bones = new Transform[source.bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (source.bones[i] == null || !byName.TryGetValue(source.bones[i].name, out bones[i]))
                { Debug.LogError($"PaintedBody: '{kit}' bone {i} is not on the player rig."); return null; }

            var body = new PaintedBody();
            var go = new GameObject("Painted_" + kit);
            go.transform.SetParent(model, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = source.sharedMesh;
            r.bones = bones;
            r.rootBone = byName.TryGetValue("Hips", out var hips) ? hips : bones[0];
            r.updateWhenOffscreen = true;
            r.quality = Game.Presentation.Match.DeviceTier.Low ? SkinQuality.Bone2 : SkinQuality.Bone4;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            body.Renderer = r;
            foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                if (System.Array.IndexOf(ArmJoints, t.name) >= 0 && byName.TryGetValue(t.name, out var mine)) body._joints.Add((mine, t.localPosition));
            return body;
        }

        /// <summary>بعد كل عينة حركة: مفاصل الذراع ترجع لأماكن الشخصية (الدوران من الحركة كما هو).</summary>
        public void ApplyProportions()
        {
            foreach (var (bone, local) in _joints) bone.localPosition = local;
        }

        /// <summary>الشيدر الكرتوني مع الرسمة كخامة. مادة وحدة لكل شخصية.</summary>
        public static Material MaterialFor(string kit)
        {
            if (Materials.TryGetValue(kit, out var m) && m != null) return m;
            m = ArtMaterials.Create(ArtMaterials.Toon, Color.white);
            m.mainTexture = Resources.Load<Texture2D>(Folder + kit + "_paint");
            m.SetFloat("_Surface", 6f);   // رسمة فيها إضاءتها: الشيدر يضيف ظل خفيف بس
            m.SetFloat("_OutlinePush", 0.07f);
            Materials[kit] = m;
            return m;
        }
    }
}
