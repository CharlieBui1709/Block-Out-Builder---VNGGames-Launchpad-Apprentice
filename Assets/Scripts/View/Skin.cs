using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// Finds the hand-drawn art that replaces the shapes the game draws in code. The sprites live in
    /// Assets/UI, grouped by use, and are looked up by file name through <see cref="UiSkin"/>.
    /// A sprite that is missing falls back to the built-in shape, so the game never needs all of them.
    ///
    ///   Board        block, block_studs, cell, wall, door, frame, origin
    ///   Symbols      symbol_red ... symbol_purple      the mark that keeps colour from being the only cue
    ///   Buttons      button_blue_*, button_green_*, button_coral_* (normal, hover, pressed), button_gold_normal ...
    ///   Banners      banner, banner_gold, banner_coral   the strip behind a card's title
    ///   Panels       panel_white (cards), overlay_dimmer (the shade behind a card)
    ///   HUD          timer_normal/caution/danger, progress_track/green/yellow/red, message_pill, pill
    ///   Icons        icon_pause, icon_restart, icon_timer, star_empty, star_filled, icon_lock, icon_alert
    ///   Controls     toggle_on, toggle_off
    ///   Backgrounds  background
    ///
    /// block, door, banner and the like are plain white or grey art that the game tints with a colour from
    /// levels.json or from <see cref="Palette"/>. Sprites drawn with their colour already in them are used as they are.
    /// </summary>
    public static class Skin
    {
        private const string LegacyFolder = "Skin/";
        private static UiSkin _index;

        public static Sprite Find(string name)
        {
            if (_index == null) _index = Resources.Load<UiSkin>("UiSkin");

            Sprite sprite = _index != null ? _index.Find(name) : null;
            return sprite != null ? sprite : Resources.Load<Sprite>(LegacyFolder + name);
        }

        public static Sprite Pick(string name, Sprite fallback)
        {
            Sprite sprite = Find(name);
            return sprite != null ? sprite : fallback;
        }

        /// <summary>
        /// Looks for "kind_colour" first (art that already has its colour), then for plain "kind"
        /// (art that the game tints). Returns null when neither exists.
        /// </summary>
        public static Sprite Coloured(string kind, string color, out bool alreadyColoured)
        {
            Sprite sprite = Find(kind + "_" + color);
            if (sprite != null)
            {
                alreadyColoured = true;
                return sprite;
            }

            alreadyColoured = false;
            return Find(kind);
        }
    }
}
