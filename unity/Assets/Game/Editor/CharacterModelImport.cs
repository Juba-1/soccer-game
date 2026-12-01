using UnityEditor;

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

        public override uint GetVersion() => 2;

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
