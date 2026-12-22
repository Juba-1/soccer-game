using System.Collections.Generic;
using Game.Presentation.View.Art;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// حركات الموشن كابتشر المنقولة وقت البناء (D-077): كل منحنى لازم يلقى عظمته في لاعبنا، والركلة تحرك القدم فعلاً.
    /// بدون الحزمة (نسخة محلية أو فرع بدون السر) الاختبار يتجاهل نفسه، واللعبة تستخدم الحركات القديمة.
    /// </summary>
    public sealed class MocapLibraryTests
    {
        [Test]
        public void BakedClipsBindToTheFootballerAndMoveIt()
        {
            if (Resources.Load<TextAsset>("Characters/FootballerMocapTimings") == null)
                Assert.Ignore("Mocap pack not baked in this checkout; stock clips are used.");
            var moves = MocapLibrary.Moves;
            Assert.NotNull(moves, "timings present but MocapLibrary found no usable clips");

            var go = Object.Instantiate(Resources.Load<GameObject>("Characters/Footballer"));
            try
            {
                var animation = go.GetComponentInChildren<Animation>();
                var states = new Dictionary<string, AnimationState>();
                MocapLibrary.AddTo(animation, states);
                Assert.That(states.Count, Is.GreaterThan(0));
                foreach (var pair in states)
                {
                    // كل منحنى له نسختين (بمسارين، CharacterModelImport)؛ المطلوب كل عظمة تلقى نسخة وحدة على الأقل
                    var clip = pair.Value.clip;
                    var bones = new HashSet<string>();
                    var bound = new HashSet<string>();
                    string sample = null;
                    foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    {
                        Assert.That(binding.path, Is.Not.Empty, $"{pair.Key}: a curve moves the model root");
                        int slash = binding.path.LastIndexOf('/');
                        string bone = slash >= 0 ? binding.path.Substring(slash + 1) : binding.path;
                        bones.Add(bone);
                        if (AnimationUtility.GetAnimatedObject(go, binding) != null) bound.Add(bone);
                        else sample = sample ?? binding.path;
                    }
                    bones.ExceptWith(bound);
                    Debug.Log($"Mocap clip {pair.Key}: {clip.length:F3}s, {bound.Count} bones bound, {bones.Count} unbound" +
                              (bones.Count > 0 ? $" (e.g. {string.Join(",", bones)})" : "") + (sample != null ? $"; unused twin path e.g. {sample}" : ""));
                    Assert.That(bones, Is.Empty, $"{pair.Key}: bones with no matching transform");
                    Assert.That(bound.Count, Is.GreaterThan(20));
                }

                Assert.NotNull(moves.Kick);
                var kick = states[moves.Kick].clip;
                var left = Find(go.transform, "Foot.L");
                var right = Find(go.transform, "Foot.R");
                var body = Find(go.transform, "Body");
                kick.SampleAnimation(go, 0f);
                Vector3 l0 = left.position, r0 = right.position;
                float hips = body.position.y - go.transform.position.y;
                kick.SampleAnimation(go, moves.KickContact);
                float moved = Mathf.Max((left.position - l0).magnitude, (right.position - r0).magnitude);
                Debug.Log($"Mocap shot: hips {hips:F2} at start, kicking foot moved {moved:F2} by contact {moves.KickContact:F3}s");
                Assert.That(hips, Is.InRange(0.5f, 1.1f), "hips height off: retarget or ground broken");
                Assert.That(moved, Is.GreaterThan(0.15f), "the kick clip does not move the foot: curves not bound");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var f = Find(t.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
