using System;

namespace BlockOut.Core
{
    // Plain data classes. Unity's JsonUtility can read them because they are [Serializable]
    // and use only public fields. Keep field names in sync with levels.json.

    [Serializable]
    public class LevelsFile
    {
        public LevelData[] levels;
    }

    [Serializable]
    public class LevelData
    {
        public int id;
        public int w;
        public int h;
        public int time;

        /// <summary>
        /// Fewest moves that solve the level. Optional: 0 or left out means the win screen shows no par.
        /// A test checks it against the solver, so it cannot drift away from the layout.
        /// </summary>
        public int par;
        public BlockData[] blocks;
        public DoorData[] doors;
        public WallData[] walls;
    }

    [Serializable]
    public class BlockData
    {
        public string id;
        public string color;

        /// <summary>Top-left corner of the block's bounding box.</summary>
        public int x;
        public int y;

        /// <summary>Size of a rectangular block in cells. Both default to 1 when left out.</summary>
        public int w;
        public int h;

        /// <summary>
        /// Any other shape: the occupied cells, relative to the top-left corner (x and y are at least 0).
        /// When this is set it wins over w and h. Left out, the block is a plain rectangle.
        /// </summary>
        public CellData[] cells;
    }

    [Serializable]
    public class CellData
    {
        public int x;
        public int y;
    }

    [Serializable]
    public class DoorData
    {
        /// <summary>"top", "right", "bottom" or "left".</summary>
        public string side;
        public int from;
        public int to;
        public string color;
    }

    [Serializable]
    public class WallData
    {
        public int x;
        public int y;
    }
}
