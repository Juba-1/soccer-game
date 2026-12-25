using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// إعداد استيراد الشخصيات من الكود بدل ملف .meta مكتوب باليد:
    /// حركات Legacy (اللعبة ترسمها بنفسها من حالة المحاكاة، PlayerAvatar)، بدون كاميرات وأضواء.
    /// أي تغيير هنا يرفع GetVersion عشان Unity يعيد استيراد الملفات.
    /// </summary>
    public sealed class CharacterModelImport : AssetPostprocessor
    {
        private const string Folder = "/Resources/Characters/";

        public override uint GetVersion() => 8;

        // Keep the kit print in the bind pose. UV3 follows skinned vertices through every
        // clip, including keeper dives. Only the modular player's clothes use this channel.
        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.Contains(Folder)) return;
            ShapeFootballer(root);
            // Smooth outline directions for every character mesh (after any reshaping above).
            foreach (var skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skinned.sharedMesh != null) StoreSmoothNormals(skinned.sharedMesh);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null) StoreSmoothNormals(filter.sharedMesh);
        }

        /// <summary>
        /// خط الشخصية (CharacterToon، D-071) يكبّر المجسم على اتجاه النورمال. المجسمات فيها حواف حادة (نورمال مختلف لنفس النقطة)
        /// فالخط ينكسر عندها، فنحسب نورمال ناعم (متوسط كل النقاط في نفس المكان) ونحطه في الـtangent (Unity يحركه مع العظام)
        /// وw = 2 علامة إنه نورمال مو tangent. الشيدر ما يستخدم الـtangent لشي ثاني.
        /// </summary>
        private static void StoreSmoothNormals(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals == null || normals.Length != vertices.Length || vertices.Length == 0) return;
            var sums = new Dictionary<Vector3Int, Vector3>(vertices.Length);
            var keys = new Vector3Int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i] * 10000f;
                var key = new Vector3Int(Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.y), Mathf.RoundToInt(v.z));
                keys[i] = key;
                sums.TryGetValue(key, out var sum);
                sums[key] = sum + normals[i];
            }
            var tangents = new Vector4[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var n = sums[keys[i]];
                n = n.sqrMagnitude > 1e-8f ? n.normalized : normals[i];
                tangents[i] = new Vector4(n.x, n.y, n.z, 2f);
            }
            mesh.tangents = tangents;
        }

        // الرؤوس الأصلية تتشكل هنا. رؤوس شخصيات علي (Head_Kindle...) متشكلة أصلاً في build_roster.py (نفس الأرقام + أكبر 10%).
        private static readonly HashSet<string> StockHeads = new HashSet<string>
            { "Head_Casual", "Head_Beach", "Head_Beard", "Head_Hoodie", "Head_Mohawk", "Head_Neat" };

        private void ShapeFootballer(GameObject root)
        {
            bool kit = assetPath.EndsWith(Folder + "Roster/FootballerKit.fbx", System.StringComparison.OrdinalIgnoreCase);
            if (!kit && !assetPath.EndsWith(Folder + "Footballer.fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            foreach (var part in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = part.sharedMesh;
                if (mesh == null) continue;
                var toBody = root.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                if (part.name.StartsWith("Head_", System.StringComparison.Ordinal))
                {
                    if (StockHeads.Contains(part.name)) ShapeHead(part.name, mesh, toBody);
                    continue;
                }
                // نفس القطع اللي ArtMaterials يطبع عليها، وقطع الشخصيات كلها (D-081: قميصها فيه الطبعة، والباقي ياخذ تدرج الطول)
                bool garment = part.name == "Shirt" || part.name == "KeeperShirt" || part.name == "Socks";
                if (!garment && !(kit && part.name.StartsWith("Acc_", System.StringComparison.Ordinal))) continue;
                var rest = new List<Vector3>(mesh.vertexCount);
                foreach (var point in mesh.vertices) rest.Add(toBody.MultiplyPoint3x4(point));
                mesh.SetUVs(2, rest);
            }
        }

        // Keep the neck and skin weights untouched. All coincident points (including
        // eyebrows, beard and earrings) move together, so no submesh seams can open.
        private static void ShapeHead(string style, Mesh mesh, Matrix4x4 toBody)
        {
            var vertices = mesh.vertices;
            var fromBody = toBody.inverse;
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = toBody.MultiplyPoint3x4(vertices[i]);
                if (p.y <= 1.54f) continue;
                float face = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.54f, 1.65f, p.y));
                float crown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.735f, 1.88f, p.y));
                float width = style == "Head_Beard" ? 0.17f - 0.07f * crown
                            : style == "Head_Mohawk" ? 0.085f : 0.11f;
                p.x *= 1f + width * face;
                p.z += (p.z - 0.047f) * (0.075f * face);
                p.y += (p.y - 1.54f) * 0.065f * face;
                if (style == "Head_Mohawk") p.z -= 0.046f * crown;
                if (style == "Head_Neat") p.x += 0.023f * crown;
                if (style == "Head_Casual") p.z -= 0.031f * crown;
                vertices[i] = fromBody.MultiplyPoint3x4(p);
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        /// <summary>
        /// حركات الموشن كابتشر (FootballerMocap.fbx، D-077) ملف هيكل بدون مجسمات، وUnity يرتب جذره غير ترتيب Footballer.fbx
        /// (عقدة الهيكل "Footballer" ممكن تصير الجذر نفسه)، فمسارات المنحنيات ما تلقى عظامها في لاعبنا.
        /// نخلي لكل منحنى نسختين: بالمسار ومع/بدون "Footballer/" قدامه، واللي ما يلقى عظمته يتجاهله Animation.
        /// منحنيات الجذر نفسه نشيلها: الحركة ما تحرك اللاعب كله أبداً (المحاكاة هي اللي تحركه).
        /// </summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!assetPath.EndsWith(Folder + "FootballerMocap.fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            const string armature = "Footballer";
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                string path = binding.path;
                bool prefixed = path.StartsWith(armature + "/", System.StringComparison.Ordinal);
                string bare = prefixed ? path.Substring(armature.Length + 1) : path == armature ? "" : path;
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (bare.Length == 0 || curve == null)
                {
                    AnimationUtility.SetEditorCurve(clip, binding, null);
                    continue;
                }
                var twin = binding;
                twin.path = prefixed ? bare : armature + "/" + bare;
                AnimationUtility.SetEditorCurve(clip, twin, curve);
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.useFileScale = true;
        }

        /// <summary>
        /// خامات الشخصيات المولدة (Tripo) مقسومة لجزر صغيرة كثيرة: الـmipmaps تخلط ألوان الجزر المتجاورة من بعيد،
        /// فنقفلها ونخلي الدقة كاملة.
        /// </summary>
        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.filterMode = UnityEngine.FilterMode.Bilinear;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            if (assetPath.Contains("/Painted/"))
            {
                // الرسمة ملفوفة بجزر كبيرة وحواف ممددة: مستويات تصغير ناعمة (بدونها اللاعب البعيد يلمع ويرجف)
                importer.mipmapEnabled = true;
                importer.mipMapBias = -0.6f;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
        }
    }
}
