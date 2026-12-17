using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// Which audio clips belong to which <see cref="SfxId"/>. It is written by the editor
    /// (Tools > Block Out > Rebuild Sound Index) from the files in Assets/Audio/Sfx, matched by file name,
    /// and lives in Resources/SfxBank.asset so the game can load it.
    /// </summary>
    public sealed class SfxBank : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public SfxId Id;
            public AudioClip[] Clips = new AudioClip[0];
        }

        [SerializeField] private List<Entry> _entries = new List<Entry>();

        private Dictionary<SfxId, AudioClip[]> _byId;

        public IReadOnlyList<Entry> Entries => _entries;

        public void SetEntries(List<Entry> entries)
        {
            _entries = entries;
            _byId = null;
        }

        /// <summary>The clips for a sound, or an empty array when no file was supplied for it.</summary>
        public AudioClip[] ClipsFor(SfxId id)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<SfxId, AudioClip[]>();
                foreach (Entry entry in _entries) _byId[entry.Id] = entry.Clips;
            }

            return _byId.TryGetValue(id, out AudioClip[] clips) ? clips : Array.Empty<AudioClip>();
        }
    }
}
