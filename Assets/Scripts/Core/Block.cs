namespace BlockOut.Core
{
    /// <summary>A movable 1x1 block. Footprints larger than one cell come in a later step.</summary>
    public sealed class Block
    {
        public string Id { get; }
        public string Color { get; }
        public GridPos Position { get; internal set; }
        public bool Exited { get; internal set; }

        public Block(string id, string color, GridPos position)
        {
            Id = id;
            Color = color;
            Position = position;
        }
    }
}
