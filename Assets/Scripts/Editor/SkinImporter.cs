using UnityEditor;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Every PNG dropped into Assets/Resources/Skin becomes a Sprite (2D and UI) and gets the 9-slice border
    /// that suits its name, so art can be swapped without touching the Sprite Editor.
    /// Tools > Block Out > Reimport Skin applies it to files already there.
    /// </summary>
    public class SkinImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Resources/Skin/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = BorderFor(System.IO.Path.GetFileNameWithoutExtension(assetPath));
        }

        // Border order is left, bottom, right, top.
        private static Vector4 BorderFor(string name)
        {
            if (name.StartsWith("block_studs") || name.StartsWith("symbol_") || name.StartsWith("icon_")
                || name.StartsWith("wall") || name.StartsWith("cell"))
                return Vector4.zero;

            if (name.StartsWith("frame") || name.StartsWith("panel")) return new Vector4(40, 40, 40, 40);
            if (name.StartsWith("block") || name.StartsWith("origin")) return new Vector4(34, 34, 34, 34);
            if (name.StartsWith("door") || name.StartsWith("button") || name.StartsWith("banner"))
                return new Vector4(22, 22, 22, 22);
            if (name.StartsWith("pill")) return new Vector4(22, 20, 22, 20);
            return Vector4.zero;
        }

        [MenuItem("Tools/Block Out/Reimport Skin")]
        private static void Reimport()
        {
            AssetDatabase.ImportAsset(Folder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
    }
}
