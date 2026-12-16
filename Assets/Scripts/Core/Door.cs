namespace BlockOut.Core
{
    /// <summary>
    /// A door sits outside one edge of the grid. A block of the same colour that is dropped on a
    /// door cell leaves the board. A door of another colour acts like a wall: the block stops in
    /// front of it.
    /// </summary>
    public sealed class Door
    {
        public Side Side { get; }

        /// <summary>First edge index covered by the door (column for top/bottom, row for left/right).</summary>
        public int From { get; }

        /// <summary>Last edge index covered by the door, inclusive.</summary>
        public int To { get; }

        public string Color { get; }

        public Door(Side side, int from, int to, string color)
        {
            Side = side;
            From = from;
            To = to;
            Color = color;
        }
    }
}
