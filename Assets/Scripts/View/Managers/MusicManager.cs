using UnityEngine;
using UnityEngine.Audio;

namespace BlockOut.View
{
    /// <summary>
    /// Plays one looping background track. It is kept apart from the sound effects, and goes through its own mixer
    /// group, so the two can be mixed separately. With no track dragged in, it does nothing.
    /// </summary>
    public sealed class MusicManager : MonoBehaviour
    {
        private const string MutedKey = "music.muted";
        private const string VolumeKey = "music.volume";

        [Header("Background music")]
        [Tooltip("Drag the music track here. Empty: the game has no music.")]
        [SerializeField] private AudioClip _track;

        [Range(0f, 1f)]
        [SerializeField] private float _volume = 0.5f;

        [Header("Audio Mixer (optional)")]
        [Tooltip("The mixer group for music, for example Music in a mixer called MainMixer. Empty: no mixer.")]
        [SerializeField] private AudioMixerGroup _mixerGroup;

        private AudioSource _source;
        private bool _muted;

        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
                Apply();
            }
        }

        public float Volume
        {
            get => _volume;
            set
            {
                _volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(VolumeKey, _volume);
                Apply();
            }
        }

        private void Start()
        {
            _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            _volume = PlayerPrefs.GetFloat(VolumeKey, _volume);

            if (_track == null) return;

            _source = new GameObject("Music").AddComponent<AudioSource>();
            _source.transform.SetParent(transform, false);
            _source.clip = _track;
            _source.loop = true;
            _source.spatialBlend = 0f;
            _source.outputAudioMixerGroup = _mixerGroup;
            Apply();
            _source.Play();
        }

        private void Apply()
        {
            if (_source == null) return;

            _source.mute = _muted;
            _source.volume = _volume;
        }
    }
}
