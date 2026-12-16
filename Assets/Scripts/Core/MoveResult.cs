namespace BlockOut.Core
{
    public enum MoveKind
    {
        /// <summary>The drag was not allowed (diagonal, unknown block, block already exited, or outside the board).</summary>
        Invalid,

        /// <summary>The block was released on its own cell. Nothing changes and no move is counted.</summary>
        NoChange,

        /// <summary>The block could not move at all. It stays where it was.</summary>
        Blocked,

        /// <summary>The block moved to a new cell. The cell may differ from the release cell if the path was blocked.</summary>
        Moved,

        /// <summary>The block left the board through a door of its colour.</summary>
        Exited
    }

    public readonly struct MoveResult
    {
        public MoveKind Kind { get; }
        public GridPos From { get; }
        public GridPos To { get; }

        /// <summary>True when this result changes the board and counts as one move.</summary>
        public bool CountsAsMove => Kind == MoveKind.Moved || Kind == MoveKind.Exited;

        private MoveResult(MoveKind kind, GridPos from, GridPos to)
        {
            Kind = kind;
            From = from;
            To = to;
        }

        public static MoveResult Invalid(GridPos from, GridPos to) => new MoveResult(MoveKind.Invalid, from, to);

        public static MoveResult NoChange(GridPos at) => new MoveResult(MoveKind.NoChange, at, at);

        public static MoveResult Blocked(GridPos at) => new MoveResult(MoveKind.Blocked, at, at);

        public static MoveResult Moved(GridPos from, GridPos to) => new MoveResult(MoveKind.Moved, from, to);

        public static MoveResult Exited(GridPos from, GridPos door) => new MoveResult(MoveKind.Exited, from, door);
    }
}
