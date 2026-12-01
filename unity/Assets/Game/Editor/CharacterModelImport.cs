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

        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimationsInRoot;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.useFileScale = true;
        }
    }
}
