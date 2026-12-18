using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// The object that holds the sound effects and the music. Both scenes have one, so each scene can be played on its own,
    /// but only the first stays: it lives on across scene changes, so the music does not restart when you go to the menu.
    /// </summary>
    public sealed class AudioRoot : MonoBehaviour
    {
        private static AudioRoot _instance;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                gameObject.SetActive(false); // before its Start methods run, so the copy cannot start a second song
                Destroy(gameObject);
                return;
            }

            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
        }
    }
}
