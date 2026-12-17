using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// A list of every sprite under Assets/UI, so the game can find one by name at run time no matter which
    /// folder it sits in. The asset lives in Resources/UiSkin.asset and is rewritten by the editor
    /// (Tools > Block Out > Rebuild Skin Index) whenever a sprite in Assets/UI changes.
    /// </summary>
    public sealed class UiSkin : ScriptableObject
    {
        [SerializeField] private List<Sprite> _sprites = new List<Sprite>();

        private Dictionary<string, Sprite> _byName;

        public IReadOnlyList<Sprite> Sprites => _sprites;

        public void SetSprites(List<Sprite> sprites)
        {
            _sprites = sprites;
            _byName = null;
        }

        public Sprite Find(string name)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, Sprite>();
                foreach (Sprite sprite in _sprites)
                    if (sprite != null) _byName[sprite.name] = sprite;
            }

            _byName.TryGetValue(name, out Sprite found);
            return found;
        }
    }
}
