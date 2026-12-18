using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace BlockOut.View
{
    // ============================================================================================================
    //  SOUND EFFECTS
    //
    //  Everything about sound effects is in this one file:
    //    1. the kinds of sound (SfxCategory)          2. the list of sounds (SfxId)
    //    3. each sound's settings (SfxInfo)           4. the short way to play one (Sfx.Play)
    //    5. the SfxManager component, with a slot for every sound's audio file
    //
    //  To give a sound its audio file: select Managers > SfxManager in the Hierarchy and drag a file onto the slot
    //  with that sound's name. Drag several files onto one slot and they are played at random.
    //  A slot left empty is a silent sound. The game runs the same with none, some or all of them filled.
    // ============================================================================================================

    /// <summary>The kinds of sound. Each has its own volume, for a settings screen.</summary>
    public enum SfxCategory
    {
        Board,
        Ui,
        Timer,
        Result
    }

    /// <summary>Every sound the game asks for.</summary>
    public enum SfxId
    {
        // ---- Board ----
        BlockPick,        // pressing a block
        BlockDrop,        // a block landing on a new cell
        BlockBlocked,     // a block stopped by a wall, another block or a narrow door
        BlockExit,        // a block leaving through its door

        // ---- Ui ----
        ButtonClick,
        Pause,
        Resume,

        // ---- Timer ----
        CountdownTick,    // each of 3, 2, 1
        CountdownGo,      // when play begins
        TimerCaution,     // less than 30% of the time left
        TimerDanger,      // less than 10% of the time left

        // ---- Result ----
        StarLit,          // each star that lights up
        Win,
        Lose
    }

    /// <summary>The settings of each sound. Change a number here to make one louder, quieter or less repetitive.</summary>
    public static class SfxInfo
    {
        /// <summary>Which kind of sound this is.</summary>
        public static SfxCategory CategoryOf(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                case SfxId.BlockExit:
                    return SfxCategory.Board;

                case SfxId.ButtonClick:
                case SfxId.Pause:
                case SfxId.Resume:
                    return SfxCategory.Ui;

                case SfxId.CountdownTick:
                case SfxId.CountdownGo:
                case SfxId.TimerCaution:
                case SfxId.TimerDanger:
                    return SfxCategory.Timer;

                default:
                    return SfxCategory.Result;
            }
        }

        /// <summary>How loud this sound is on its own, before the category and master volume. 0 to 1.</summary>
        public static float Volume(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                    return 0.6f;

                case SfxId.BlockDrop:
                    return 0.8f;

                case SfxId.CountdownTick:
                    return 0.7f;

                case SfxId.StarLit:
                    return 0.8f;

                default:
                    return 1f;
            }
        }

        /// <summary>How far the pitch may wander up or down on each play, so repeats do not sound identical.</summary>
        public static float PitchSpread(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                case SfxId.ButtonClick:
                    return 0.06f;

                default:
                    return 0f;
            }
        }

        /// <summary>The shortest time, in seconds, between two plays of the same sound.</summary>
        public static float Cooldown(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                    return 0.05f;

                case SfxId.ButtonClick:
                    return 0.08f;

                default:
                    return 0f;
            }
        }
    }

    /// <summary>
    /// The short way to play a sound from anywhere: <c>Sfx.Play(SfxId.BlockExit)</c>.
    /// The volume controls are for a settings screen.
    /// </summary>
    public static class Sfx
    {
        public static void Play(SfxId id)
        {
            SfxManager.Instance.Play(id);
        }

        /// <summary>Master mute.</summary>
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

        public static float GetVolume(SfxCategory category)
        {
            return SfxManager.Instance.GetVolume(category);
        }

        public static void SetVolume(SfxCategory category, float volume)
        {
            SfxManager.Instance.SetVolume(category, volume);
        }
    }

    public sealed class SfxManager : MonoBehaviour
    {
        // ------------------------------------------------------------------------------------------------------
        //  THE SLOTS: one for each sound. Drag audio files onto them in the Inspector.
        // ------------------------------------------------------------------------------------------------------

        [Header("Board")]
        [Tooltip("Pressing a block.")]
        [SerializeField] private AudioClip[] _blockPick;

        [Tooltip("A block landing on a new cell.")]
        [SerializeField] private AudioClip[] _blockDrop;

        [Tooltip("A block stopped by a wall, another block or a door that is too narrow.")]
        [SerializeField] private AudioClip[] _blockBlocked;

        [Tooltip("A block leaving through its door.")]
        [SerializeField] private AudioClip[] _blockExit;

        [Header("Ui")]
        [Tooltip("Any button.")]
        [SerializeField] private AudioClip[] _buttonClick;

        [Tooltip("The pause card opening.")]
        [SerializeField] private AudioClip[] _pause;

        [Tooltip("Resuming from the pause card.")]
        [SerializeField] private AudioClip[] _resume;

        [Header("Timer")]
        [Tooltip("Each of 3, 2, 1 in the countdown.")]
        [SerializeField] private AudioClip[] _countdownTick;

        [Tooltip("The moment play begins.")]
        [SerializeField] private AudioClip[] _countdownGo;

        [Tooltip("Less than 30% of the time is left.")]
        [SerializeField] private AudioClip[] _timerCaution;

        [Tooltip("Less than 10% of the time is left.")]
        [SerializeField] private AudioClip[] _timerDanger;

        [Header("Result")]
        [Tooltip("Each star that lights up on the win card.")]
        [SerializeField] private AudioClip[] _starLit;

        [Tooltip("The win card appearing.")]
        [SerializeField] private AudioClip[] _win;

        [Tooltip("The lose card appearing.")]
        [SerializeField] private AudioClip[] _lose;

        // ------------------------------------------------------------------------------------------------------
        //  THE MIXER: so sound effects can be turned up or down apart from the background music.
        // ------------------------------------------------------------------------------------------------------

        [Header("Audio Mixer (optional)")]
        [Tooltip("The mixer group for sound effects, for example SFX in a mixer called MainMixer. Empty: no mixer.")]
        [SerializeField] private AudioMixerGroup _mixerGroup;

        // ------------------------------------------------------------------------------------------------------

        private const int Voices = 8; // sounds that can overlap
        private const string MutedKey = "sfx.muted";
        private const string MasterKey = "sfx.master";
        private const string CategoryKey = "sfx.category.";

        private static SfxManager _instance;

        private AudioSource[] _voices;
        private int _nextVoice;
        private readonly float[] _lastPlayed = new float[System.Enum.GetValues(typeof(SfxId)).Length];
        private readonly int[] _lastVariant = new int[System.Enum.GetValues(typeof(SfxId)).Length];
        private float[] _categoryVolume;

        private bool _muted;
        private float _master = 1f;

        /// <summary>The manager in the scene, or a new silent one if there is none, so a call to Sfx.Play never fails.</summary>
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

        public float GetVolume(SfxCategory category)
        {
            return _categoryVolume[(int)category];
        }

        public void SetVolume(SfxCategory category, float volume)
        {
            _categoryVolume[(int)category] = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(CategoryKey + category, _categoryVolume[(int)category]);
        }

        /// <summary>The sounds that have no audio file yet, for the editor's "Report Sounds" menu.</summary>
        public List<SfxId> MissingSounds()
        {
            var missing = new List<SfxId>();
            foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
            {
                AudioClip[] clips = ClipsFor(id);
                if (clips == null || clips.Length == 0) missing.Add(id);
            }

            return missing;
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

        // Loads the saved volumes and makes the voices. Safe to call twice.
        private void Prepare()
        {
            if (_voices != null) return;

            int categories = System.Enum.GetValues(typeof(SfxCategory)).Length;
            _categoryVolume = new float[categories];
            for (int i = 0; i < categories; i++)
            {
                _categoryVolume[i] = PlayerPrefs.GetFloat(CategoryKey + (SfxCategory)i, 1f);
            }

            _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;
            _master = PlayerPrefs.GetFloat(MasterKey, 1f);

            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var voice = new GameObject("Voice " + i).AddComponent<AudioSource>();
                voice.transform.SetParent(transform, false);
                voice.playOnAwake = false;
                voice.spatialBlend = 0f;                        // plain 2D sound
                voice.outputAudioMixerGroup = _mixerGroup;      // null means straight to the output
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
            if (!Application.isPlaying || _muted) return;

            AudioClip[] clips = ClipsFor(id);
            if (clips == null || clips.Length == 0) return;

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

        // The slot that belongs to a sound.
        private AudioClip[] ClipsFor(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                    return _blockPick;

                case SfxId.BlockDrop:
                    return _blockDrop;

                case SfxId.BlockBlocked:
                    return _blockBlocked;

                case SfxId.BlockExit:
                    return _blockExit;

                case SfxId.ButtonClick:
                    return _buttonClick;

                case SfxId.Pause:
                    return _pause;

                case SfxId.Resume:
                    return _resume;

                case SfxId.CountdownTick:
                    return _countdownTick;

                case SfxId.CountdownGo:
                    return _countdownGo;

                case SfxId.TimerCaution:
                    return _timerCaution;

                case SfxId.TimerDanger:
                    return _timerDanger;

                case SfxId.StarLit:
                    return _starLit;

                case SfxId.Win:
                    return _win;

                case SfxId.Lose:
                    return _lose;

                default:
                    return null;
            }
        }
    }
}
