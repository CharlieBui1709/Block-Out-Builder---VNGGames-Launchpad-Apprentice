using UnityEngine;

namespace BlockOut.View
{
    /// <summary>
    /// Lets hand-drawn art replace the shapes the game draws in code. Put sprites in
    /// Assets/Resources/Skin/ with these names; anything missing falls back to the built-in shapes.
    ///
    ///   block_red, block_blue, ...   a block of that colour, already coloured
    ///   block                        any block, tinted with the colour from levels.json
    ///   block_studs                  the studs of ONE cell, drawn on every cell of every block
    ///   door_red, ... / door         a door, the same way. Draw it as a door on the TOP edge (long side
    ///                                horizontal, arrow pointing up); the game turns it for the other edges
    ///   wall                         one wall cell
    ///   cell                         one empty cell of the floor
    ///   frame                        the border around the board
    ///   panel                        the card behind the win, lose and pause messages
    ///   button                       the buttons (restart, pause and the ones on the cards)
    ///   origin                       the faint shape left behind while a block is dragged
    ///   symbol_red, ...              the mark on blocks and doors that keeps colour from being the only cue
    ///   pill                         the plate behind the timer number
    ///   banner                       the strip behind the title on the win, lose and pause cards
    ///   icon_pause, icon_restart     pictures that replace the words on the two top buttons
    ///
    /// A block is made of one or more stretched rectangles, so give block, door, frame, panel, button,
    /// pill, banner and origin sprites a 9-slice border in the sprite editor (Border L/R/T/B) and they keep their corners at
    /// any size. Draw block_studs, wall, cell and the symbols to fit a single cell.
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
