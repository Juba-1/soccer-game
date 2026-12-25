using System.Collections.Generic;
using Game.Presentation.View.Art;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// شخصيات علي الست على هيكل لاعبنا (D-081): كل شخصية تشير لرأسها وقطعها في ملف الأطقم، وملف الأطقم (لو انبنى)
    /// فيه نفس هيكل Footballer وحركاته، ورأس كل شخصية وقطعها مربوطة بعظام.
    /// </summary>
    public sealed class RosterKitTests
    {
        [Test]
        public void EveryRosterCharacterUsesItsKitParts()
        {
            foreach (var c in CharacterRoster.All)
            {
                var look = c.LookFor(0);
                Assert.AreEqual(c.Id, look.Kit, c.Id);
                Assert.AreEqual(CharacterRoster.HeadFor(c.Id), look.Head, c.Id);
                Assert.AreEqual(c.Fallback.Head, look.AltHead, c.Id);
                Assert.That(look.Bulk, Is.GreaterThanOrEqualTo(1f), c.Id);
                Assert.IsTrue(string.IsNullOrEmpty(look.Model), $"{c.Id}: kit characters stay on the shared rig");
            }
            Assert.AreEqual("Head_Kindle", CharacterRoster.HeadFor("kindle_gold"));
        }

        [Test]
        public void KitModelHasTheRigClipsAndEveryCharacter()
        {
            var kitAsset = Resources.Load<GameObject>("Characters/Roster/FootballerKit");
            if (kitAsset == null) Assert.Ignore("Roster kit not built in this checkout (tools/art/build_roster.sh); the stock player is used.");
            var kit = Object.Instantiate(kitAsset);
            var stock = Object.Instantiate(Resources.Load<GameObject>("Characters/Footballer"));
            try { Check(kit, stock); }
            finally { Object.DestroyImmediate(kit); Object.DestroyImmediate(stock); }
        }

        private static void Check(GameObject kit, GameObject stock)
        {
            var kitClips = new HashSet<string>();
            foreach (AnimationState s in kit.GetComponentInChildren<Animation>()) kitClips.Add(Tail(s.name));
            foreach (AnimationState s in stock.GetComponentInChildren<Animation>())
                Assert.IsTrue(kitClips.Contains(Tail(s.name)), $"kit misses clip {s.name}");

            var parts = new Dictionary<string, SkinnedMeshRenderer>();
            foreach (var r in kit.GetComponentsInChildren<SkinnedMeshRenderer>(true)) parts[r.name] = r;
            foreach (var r in stock.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Assert.IsTrue(parts.ContainsKey(r.name), $"kit misses stock part {r.name}");
            foreach (var c in CharacterRoster.All)
            {
                Assert.IsTrue(parts.ContainsKey(CharacterRoster.HeadFor(c.Id)), $"{c.Id}: head missing");
                int acc = 0;
                foreach (var pair in parts)
                {
                    if (!pair.Key.StartsWith("Acc_" + c.Id + "_")) continue;
                    acc++;
                    Assert.That(pair.Value.bones.Length, Is.GreaterThan(0), $"{pair.Key} is not skinned");
                    Assert.That(pair.Value.sharedMesh.vertexCount, Is.GreaterThan(0), pair.Key);
                }
                Assert.That(acc, Is.GreaterThan(2), $"{c.Id}: too few kit parts");
            }
        }

        /// <summary>الأجسام المرسومة (D-082): موجودة للست، بخامتها، وعظامها كلها على هيكل لاعبنا وبنفس الوحدة.</summary>
        [Test]
        public void EveryCharacterHasAPaintedBodyOnOurRig()
        {
            var stock = Object.Instantiate(Resources.Load<GameObject>("Characters/Footballer"));
            try
            {
                var rig = new Dictionary<string, Transform>();
                foreach (var t in stock.GetComponentsInChildren<Transform>(true)) rig[t.name] = t;
                var ids = new List<string> { PaintedBody.KeeperOf(TeamElement.Fire), PaintedBody.KeeperOf(TeamElement.Ice) };
                foreach (var c in CharacterRoster.All) ids.Add(c.Id);
                foreach (var id in ids)
                {
                    Assert.IsNotNull(Resources.Load<Texture2D>(PaintedBody.Folder + id + "_paint"), id + ": texture");
                    var body = PaintedBody.Attach(stock.transform, id);
                    Assert.IsNotNull(body, id);
                    var mesh = body.Renderer.sharedMesh;
                    Assert.That((int)mesh.GetIndexCount(0) / 3, Is.InRange(4000, 13000), id + ": triangles");
                    Assert.AreEqual(mesh.bindposes.Length, body.Renderer.bones.Length, id);
                    var prefab = Resources.Load<GameObject>(PaintedBody.Folder + id);
                    foreach (var t in prefab.GetComponentsInChildren<Transform>(true))
                        if (t.name == "LowerLeg.L")
                            Assert.That(Vector3.Distance(t.localPosition, rig[t.name].localPosition), Is.LessThan(0.02f * rig[t.name].localPosition.magnitude + 1e-4f), id + ": unit scale");
                }
            }
            finally { Object.DestroyImmediate(stock); }
        }

        private static string Tail(string clip)
        {
            int bar = clip.LastIndexOf('|');
            return bar >= 0 ? clip.Substring(bar + 1) : clip;
        }
    }
}
