using UnityEngine;

namespace BlockOut.View
{
    public enum Symbol
    {
        Circle,
        Square,
        Triangle,
        Diamond,
        Cross,
        Ring
    }

    /// <summary>
    /// Maps the colour names used in levels.json to a colour and a shape, so that colour is never
    /// the only way to tell blocks and doors apart.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Background = Hex(0x1E1B3A);
        public static readonly Color Panel = Hex(0x322D66);
        public static readonly Color Cell = Hex(0x29245A);
        public static readonly Color Frame = Hex(0x4B45A1);
        public static readonly Color Wall = Hex(0x9A97B5);
        public static readonly Color WallMark = Hex(0x6B688A);
        public static readonly Color Warning = Hex(0xF5C518);
        public static readonly Color Danger = Hex(0xFF5C5C);

        // The bright theme. Text on light surfaces is Ink (12.9:1 on white); white text only goes on the
        // dark plates and the green, blue and coral buttons.
        public static readonly Color Ink = Hex(0x2A2D5B);
        public static readonly Color Floor = Hex(0xD6BE98);   // the tray colour that shows between the cells
        public static readonly Color Info = Hex(0x2F6FE0);    // banner of the pause card
        public static readonly Color Gold = Hex(0xFFC93C);
        public static readonly Color Coral = Hex(0xC9353F);

        public static Color ColorFor(string name)
        {
            switch (name)
            {
                case "red": return Hex(0xE5484D);
                case "blue": return Hex(0x3E7BFA);
                case "green": return Hex(0x30A46C);
                case "yellow": return Hex(0xE2A914);
                case "purple": return Hex(0x8E4EC6);
                case "orange": return Hex(0xF76B15);
                default:
                    // A new colour in the level data still works: any HTML name or #RRGGBB.
                    return ColorUtility.TryParseHtmlString(name, out Color parsed) ? parsed : Color.gray;
            }
        }

        public static Symbol SymbolFor(string name)
        {
            switch (name)
            {
                case "blue": return Symbol.Square;
                case "green": return Symbol.Triangle;
                case "yellow": return Symbol.Diamond;
                case "purple": return Symbol.Cross;
                case "orange": return Symbol.Ring;
                default: return Symbol.Circle;
            }
        }

        private static Color Hex(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
    }
}
