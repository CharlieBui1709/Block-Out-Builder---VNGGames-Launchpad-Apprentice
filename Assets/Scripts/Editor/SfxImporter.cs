using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BlockOut.View;
using UnityEditor;
using UnityEngine;

namespace BlockOut.Editor
{
    /// <summary>
    /// Keeps the game's sounds in step with the audio files in Assets/Audio/Sfx. A file is matched to a sound by its
    /// name: block_exit.wav is for SfxId.BlockExit, and block_exit_1, block_exit_2 ... are played at random.
    /// The folders inside Sfx (Board, Ui, Timer, Result) are only for tidiness: the name is what counts.
    /// </summary>
    public class SfxImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/Audio/Sfx/";
        private const string BankPath = "Assets/Resources/SfxBank.asset";

        // Short effects: mono keeps a WebGL build small, and loading them up front means no delay on the first play.
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Folder)) return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
        }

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

        // Only an audio file under Assets/Audio/Sfx counts. Folders, notes and .meta files do not, or the index
        // would be rebuilt (and its warnings repeated) every time anything in that folder is touched.
        private static bool Touches(string[] paths)
        {
            foreach (string path in paths)
            {
                if (!path.StartsWith(Folder)) continue;

                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (extension == ".wav" || extension == ".ogg" || extension == ".mp3" || extension == ".aif"
                    || extension == ".aiff" || extension == ".flac")
                    return true;
            }

            return false;
        }

        [MenuItem("Tools/Block Out/Rebuild Sound Index")]
        public static void RebuildIndex()
        {
            var clipsById = new Dictionary<SfxId, List<AudioClip>>();
            var strays = new List<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio/Sfx" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;

                if (TryMatch(Path.GetFileNameWithoutExtension(path), out SfxId id))
                {
                    if (!clipsById.TryGetValue(id, out List<AudioClip> list)) clipsById[id] = list = new List<AudioClip>();
                    list.Add(clip);
                }
                else
                {
                    strays.Add(path);
                }
            }

            var entries = new List<SfxBank.Entry>();
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                if (!clipsById.TryGetValue(id, out List<AudioClip> list)) continue;

                list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
                entries.Add(new SfxBank.Entry { Id = id, Clips = list.ToArray() });
            }

            var bank = AssetDatabase.LoadAssetAtPath<SfxBank>(BankPath);
            if (bank == null)
            {
                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources"));
                bank = ScriptableObject.CreateInstance<SfxBank>();
                AssetDatabase.CreateAsset(bank, BankPath);
            }

            bank.SetEntries(entries);
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();

            foreach (string stray in strays)
                Debug.LogWarning("Sound index: " + stray + " matches no sound, so the game will not play it. Names are listed in SfxId.cs.");
            Debug.Log("Sound index: " + entries.Count + " of " + Enum.GetValues(typeof(SfxId)).Length + " sounds have a file.");
        }

        // block_exit and block_exit_1 both match SfxId.BlockExit.
        private static bool TryMatch(string fileName, out SfxId found)
        {
            foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
            {
                if (Regex.IsMatch(fileName, "^" + Regex.Escape(SfxInfo.FileName(id)) + "(_\\d+)?$", RegexOptions.IgnoreCase))
                {
                    found = id;
                    return true;
                }
            }

            found = default;
            return false;
        }

        [MenuItem("Tools/Block Out/Report Sounds")]
        private static void Report()
        {
            var bank = AssetDatabase.LoadAssetAtPath<SfxBank>(BankPath);
            var report = new StringBuilder("Sounds (file name to use, and how many files it has):\n");
            foreach (SfxCategory category in Enum.GetValues(typeof(SfxCategory)))
            {
                report.AppendLine("[" + category + "]");
                foreach (SfxId id in Enum.GetValues(typeof(SfxId)))
                {
                    if (SfxInfo.CategoryOf(id) != category) continue;

                    int count = bank != null ? bank.ClipsFor(id).Length : 0;
                    report.AppendLine("  " + SfxInfo.FileName(id).PadRight(18) + (count > 0 ? count + " file(s)" : "missing (silent)"));
                }
            }

            Debug.Log(report.ToString());
        }
    }
}
