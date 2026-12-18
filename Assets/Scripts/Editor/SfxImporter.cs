using System.Text;
using BlockOut.View;
using UnityEditor;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Import settings for the audio under Assets/Audio, and a report of which sound effects still have no file.
    /// The files themselves are dragged onto the slots of the SfxManager in the Inspector; nothing is matched by name.
    /// </summary>
    public class SfxImporter : AssetPostprocessor
    {
        private const string SfxFolder = "Assets/Audio/Sfx/";

        // Short effects: mono keeps a WebGL build small, and loading them up front means no delay on the first play.
        // Background music is left alone, since it is long and better streamed.
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(SfxFolder)) return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }

        [MenuItem("Tools/Block Out/Report Sounds")]
        private static void Report()
        {
            var manager = Object.FindFirstObjectByType<SfxManager>();
            if (manager == null)
            {
                Debug.LogWarning("There is no SfxManager in the open scene. Run Tools > Block Out > Build Game Scene.");
                return;
            }

            var missing = manager.MissingSounds();
            var report = new StringBuilder();
            report.AppendLine(missing.Count == 0
                ? "Every sound effect has an audio file."
                : missing.Count + " sound effect(s) still have no audio file (they play silently):");

            foreach (SfxId id in missing)
            {
                report.AppendLine("  " + SfxInfo.CategoryOf(id) + " / " + id);
            }

            Debug.Log(report.ToString());
        }
    }
}
