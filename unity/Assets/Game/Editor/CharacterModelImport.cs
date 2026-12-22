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

        public override uint GetVersion() => 4;

        // Keep the kit print in the bind pose. UV3 follows skinned vertices through every
        // clip, including keeper dives. Only the modular player's clothes use this channel.
        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.EndsWith(Folder + "Footballer.fbx", System.StringComparison.OrdinalIgnoreCase)) return;
            foreach (var part in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = part.sharedMesh;
                if (mesh == null) continue;
                var toBody = root.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                if (part.name.StartsWith("Head_", System.StringComparison.Ordinal))
                {
                    ShapeHead(part.name, mesh, toBody);
                    continue;
                }
                if (part.name != "Shirt" && part.name != "KeeperShirt" && part.name != "Socks") continue;   // نفس القطع اللي ArtMaterials يطبع عليها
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
        }
    }
}
