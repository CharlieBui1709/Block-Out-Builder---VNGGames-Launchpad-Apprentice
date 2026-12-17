using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// Lets hand-drawn art replace the shapes the game draws in code. Put sprites in
    /// Assets/Resources/Skin/ with these names; anything missing falls back to the built-in shapes.
    ///
    ///   block_red, block_blue, ...   a block of that colour, already coloured
    ///   block                        any block, tinted with the colour from levels.json
    ///   door_red, ... / door         a door, the same way
    ///   wall                         one wall cell
    ///   cell                         one empty cell of the floor
    ///   symbol_red, ...              the mark on blocks and doors that keeps colour from being the only cue
    ///
    /// A rectangular block is one stretched image, so give block sprites a 9-slice border in the sprite
    /// editor (Border L/R/T/B) and they will keep their corners at any size. Other shapes (such as an L)
    /// use the sprite once per cell, so make that sprite fit a single cell.
    /// </summary>
    public static class Skin
    {
        private const string Folder = "Skin/";

        public static Sprite Find(string name)
        {
            return Resources.Load<Sprite>(Folder + name);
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
