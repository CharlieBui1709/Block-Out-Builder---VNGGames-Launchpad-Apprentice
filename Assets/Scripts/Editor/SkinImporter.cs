using System.Collections.Generic;
using System.IO;
using BlockOut.View;
using UnityEditor;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Every PNG under Assets/UI becomes a Sprite (2D and UI). The 9-slice border comes from the file name and
    /// is scaled to the size the image was exported at, so a 128 px sprite and the same art at 512 px behave
    /// the same. Afterwards the list of sprites the game looks up by name (Resources/UiSkin.asset) is rewritten.
    /// Tools > Block Out > Reimport Skin and Rebuild Skin Index do the two steps by hand.
    /// </summary>
    public class SkinImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/UI/";
        private const string IndexPath = "Assets/Resources/UiSkin.asset";

        // Everything is drawn on a 128 px grid (one board cell), except the full-screen background, drawn at 1000 px.
        private const float CellArt = 128f;
        private const float ScreenArt = 1000f;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder)) return;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            float drawnAt = name == "background" ? ScreenArt : CellArt;
            int width = ReadPngWidth(assetPath);
            float scale = width > 0 ? width / drawnAt : 1f;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = name == "background" ? 1024 : 2048; // 4000 px of sky would be 80 MB in a WebGL build
            importer.spritePixelsPerUnit = 100f * scale;                  // keeps the size on screen the same at any export scale
            importer.spriteBorder = BorderFor(name) * scale;

            // Sliced sprites need the full rectangle, not a tight outline mesh.
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        // Border order is left, bottom, right, top, in units of the 128 px grid.
        private static Vector4 BorderFor(string name)
        {
            if (name == "block" || name == "origin") return Square(34);
            if (name == "panel" || name == "panel_white") return Square(40);

            // The frame is all rim: outer ring, light band and the brown line fill 40 on the top and sides and 47 at the
            // bottom, where the dark lip is. The border is exactly that, so the corners are never stretched and the game
            // can widen the rim to the width of a door without distorting anything.
            if (name == "frame") return new Vector4(40, 47, 40, 40);
            if (name == "door" || name.StartsWith("banner")) return Square(22);

            // The button art has 28 px corners, so its border must be at least that wide. Keep twice the border
            // below the smallest height a button is shown at (70 px), or Unity squeezes the corners.
            if (name.StartsWith("button")) return Square(28);

            // Pill-shaped bars are 48 px high, so the corner is half of that.
            if (name == "pill" || name == "message_pill" || name.StartsWith("timer_") || name.StartsWith("progress_"))
                return Square(24);

            return Vector4.zero; // cells, walls, studs, symbols, icons, stars, toggles, dimmer, background
        }

        private static Vector4 Square(float size) => new Vector4(size, size, size, size);

        // The width of a PNG is in its header: 4 bytes, big-endian, starting at byte 16.
        private static int ReadPngWidth(string assetPath)
        {
            string file = Path.Combine(Application.dataPath, "..", assetPath);
            if (!File.Exists(file)) return 0;

            var header = new byte[24];
            using (FileStream stream = File.OpenRead(file))
            {
                if (stream.Read(header, 0, 24) < 24) return 0;
            }

            return (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
        }

        // Runs after any import. When something under Assets/UI changed, the index has to follow.
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!Touches(imported) && !Touches(deleted) && !Touches(moved) && !Touches(movedFrom)) return;

            ScheduleRebuild();
        }

        // Rebuilds once, on the next editor tick, however many files arrived together. EditorApplication.update is used
        // rather than delayCall because delayCall waits for the editor window to repaint, which it may not for a long time.
        private static bool _rebuildScheduled;

        private static void ScheduleRebuild()
        {
            if (_rebuildScheduled) return;

            _rebuildScheduled = true;
            EditorApplication.update += RebuildOnce;
        }

        private static void RebuildOnce()
        {
            EditorApplication.update -= RebuildOnce;
            _rebuildScheduled = false;
            RebuildIndex();
        }

        private static bool Touches(string[] paths)
        {
            foreach (string path in paths)
                if (path.StartsWith(Folder) && path.EndsWith(".png")) return true;
            return false;
        }

        [MenuItem("Tools/Block Out/Rebuild Skin Index")]
        public static void RebuildIndex()
        {
            var sprites = new List<Sprite>();
            var seen = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/UI" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) continue;
                if (!seen.Add(sprite.name))
                {
                    Debug.LogWarning("Two sprites are called '" + sprite.name + "'. The game can only find one of them: " + path);
                    continue;
                }

                sprites.Add(sprite);
            }

            sprites.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(IndexPath);
            if (skin == null)
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));
                skin = ScriptableObject.CreateInstance<UiSkin>();
                AssetDatabase.CreateAsset(skin, IndexPath);
            }

            skin.SetSprites(sprites);
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            Debug.Log("Skin index: " + sprites.Count + " sprites from Assets/UI.");
        }

        [MenuItem("Tools/Block Out/Reimport Skin")]
        private static void Reimport()
        {
            AssetDatabase.ImportAsset(Folder.TrimEnd('/'), ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }
    }
}
