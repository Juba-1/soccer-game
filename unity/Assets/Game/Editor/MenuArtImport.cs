using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// إعداد استيراد صور القوائم (Resources/Menu: الخلفيات المرسومة وصور الشخصيات المقصوصة، D-079):
    /// شفافية نظيفة بدون حواف غامقة، بدون تكرار عند الأطراف، بدون تكبير لمقاس قوة 2، ومستويات تصغير للبطاقات الصغيرة.
    /// </summary>
    public sealed class MenuArtImport : AssetPostprocessor
    {
        private const string Folder = "/Resources/Menu/";

        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains(Folder)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.isReadable = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
