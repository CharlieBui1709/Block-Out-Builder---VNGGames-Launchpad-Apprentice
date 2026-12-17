using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// The one place the game asks for sound: <c>Sfx.Play(SfxId.BlockExit)</c>. A sound with no audio file is
    /// simply silent, so the game runs the same with none, some or all of them supplied.
    /// Volume is set per <see cref="SfxCategory"/> and overall, and is remembered between runs.
    /// </summary>
    public static class Sfx
    {
        public static void Play(SfxId id) => SfxManager.Instance.Play(id);

        /// <summary>Master mute, for a sound switch in the settings.</summary>
        public static bool Muted
        {
            get => SfxManager.Instance.Muted;
            set => SfxManager.Instance.Muted = value;
        }

        public static float MasterVolume
        {
            get => SfxManager.Instance.MasterVolume;
            set => SfxManager.Instance.MasterVolume = value;
        }

        public static float GetVolume(SfxCategory category) => SfxManager.Instance.GetVolume(category);

        public static void SetVolume(SfxCategory category, float volume) => SfxManager.Instance.SetVolume(category, volume);
    }

    public sealed class SfxManager : MonoBehaviour
    {
        private const int Voices = 8; // sounds that can overlap
        private const string MutedKey = "sfx.muted";
        private const string MasterKey = "sfx.master";
        private const string CategoryKey = "sfx.category.";

        private static SfxManager _instance;

        private SfxBank _bank;
        private AudioSource[] _voices;
        private int _nextVoice;
        private readonly float[] _lastPlayed = new float[System.Enum.GetValues(typeof(SfxId)).Length];
        private readonly int[] _lastVariant = new int[System.Enum.GetValues(typeof(SfxId)).Length];
        private float[] _categoryVolume;

        private bool _muted;
        private float _master = 1f;

        /// <summary>The manager in the scene, or a new one if there is none, so a call to Sfx.Play never fails.</summary>
        public static SfxManager Instance
        {
            get
            {
                if (_instance != null) return _instance;

                _instance = FindFirstObjectByType<SfxManager>();
                if (_instance == null) _instance = new GameObject("SfxManager").AddComponent<SfxManager>();
                _instance.Prepare();
                return _instance;
            }
        }

        public bool Muted
        {
            get => _muted;
            set
            {
                _muted = value;
                PlayerPrefs.SetInt(MutedKey, value ? 1 : 0);
            }
        }

        public float MasterVolume
        {
            get => _master;
            set
            {
                _master = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(MasterKey, _master);
            }
        }

        public float GetVolume(SfxCategory category) => _categoryVolume[(int)category];

        public void SetVolume(SfxCategory category, float volume)
        {
            _categoryVolume[(int)category] = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(CategoryKey + category, _categoryVolume[(int)category]);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            Prepare();
        }

        // Loads the sound index and the saved volumes, and makes the voices. Safe to call twice.
        private void Prepare()
        {
            if (_voices != null) return;

            _bank = Resources.Load<SfxBank>("SfxBank");

            int categories = System.Enum.GetValues(typeof(SfxCategory)).Length;
            _categoryVolume = new float[categories];
            for (int i = 0; i < categories; i++)
                _categoryVolume[i] = PlayerPrefs.GetFloat(CategoryKey + (SfxCategory)i, 1f);

            _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            _master = PlayerPrefs.GetFloat(MasterKey, 1f);

            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var voice = new GameObject("Voice " + i).AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 0f; // plain 2D sound
                _voices[i] = voice;
            }

            for (int i = 0; i < _lastPlayed.Length; i++)
            {
                _lastPlayed[i] = float.NegativeInfinity;
                _lastVariant[i] = -1;
            }

            // One that Sfx.Play had to create is a root object and is kept across scenes. One placed under Managers in
            // the scene stays with its scene (DontDestroyOnLoad only accepts root objects).
            if (Application.isPlaying && transform.parent == null) DontDestroyOnLoad(gameObject);
        }

        public void Play(SfxId id)
        {
            if (!Application.isPlaying || _muted || _bank == null) return;

            AudioClip[] clips = _bank.ClipsFor(id);
            if (clips.Length == 0) return;

            int index = (int)id;
            if (Time.unscaledTime - _lastPlayed[index] < SfxInfo.Cooldown(id)) return;

            float volume = _master * _categoryVolume[(int)SfxInfo.CategoryOf(id)] * SfxInfo.Volume(id);
            if (volume <= 0f) return;

            // Several files for one sound are played in turn at random, never the same one twice in a row.
            int variant = Random.Range(0, clips.Length);
            if (clips.Length > 1 && variant == _lastVariant[index]) variant = (variant + 1) % clips.Length;
            _lastVariant[index] = variant;
            _lastPlayed[index] = Time.unscaledTime;

            AudioSource voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;

            float spread = SfxInfo.PitchSpread(id);
            voice.pitch = spread > 0f ? 1f + Random.Range(-spread, spread) : 1f;
            voice.volume = volume;
            voice.clip = clips[variant];
            voice.Play();
        }
    }
}
