using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// إعداد استيراد مجسمات الملاعب (Resources/Arenas، من tools/art/build_fire_arena.py): مجسم ثابت بألوان رؤوس،
    /// بدون حركات ولا مواد مستوردة (اللعبة تحط موادها: Game/Rock). أي تغيير هنا يرفع GetVersion.
    /// </summary>
    public sealed class ArenaModelImport : AssetPostprocessor
    {
        private const string Folder = "/Resources/Arenas/";

        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains(Folder)) return;
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.useFileScale = true;
            importer.isReadable = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.meshCompression = ModelImporterMeshCompression.Off;
        }
    }
}
