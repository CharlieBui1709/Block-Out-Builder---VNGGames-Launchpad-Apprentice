using System.Text;

namespace BlockOut.View
{
    /// <summary>The kinds of sound the game can play. Each one belongs to a <see cref="SfxCategory"/>.</summary>
    public enum SfxCategory
    {
        Board,  // blocks being picked up, dropped, stopped and leaving through a door
        Ui,     // buttons, pause and resume
        Timer,  // the 3-2-1 countdown and the time-running-out warnings
        Result  // stars, win and lose
    }

    /// <summary>
    /// Every sound the game asks for. To give one a sound, drop an audio file named after it into
    /// Assets/Audio/Sfx, for example block_exit.wav for BlockExit. Several files named block_exit_1,
    /// block_exit_2 ... are played at random.
    /// </summary>
    public enum SfxId
    {
        // Board
        BlockPick,      // pressing a block
        BlockDrop,      // a block landing on a new cell
        BlockBlocked,   // a block stopped by a wall, another block or a narrow door
        BlockExit,      // a block leaving through its door

        // Ui
        ButtonClick,
        Pause,
        Resume,

        // Timer
        CountdownTick,  // each of 3, 2, 1
        CountdownGo,    // when play begins
        TimerCaution,   // less than 30% of the time left
        TimerDanger,    // less than 10% of the time left

        // Result
        StarLit,        // each star that lights up
        Win,
        Lose
    }

    /// <summary>The settings of each sound: its category, the file name it is found by, volume and spacing.</summary>
    public static class SfxInfo
    {
        public static SfxCategory CategoryOf(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                case SfxId.BlockExit:
                    return SfxCategory.Board;
                case SfxId.ButtonClick:
                case SfxId.Pause:
                case SfxId.Resume:
                    return SfxCategory.Ui;
                case SfxId.CountdownTick:
                case SfxId.CountdownGo:
                case SfxId.TimerCaution:
                case SfxId.TimerDanger:
                    return SfxCategory.Timer;
                default:
                    return SfxCategory.Result;
            }
        }

        /// <summary>BlockExit becomes "block_exit": the name an audio file must have to be used for it.</summary>
        public static string FileName(SfxId id)
        {
            string name = id.ToString();
            var builder = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i])) builder.Append('_');
                builder.Append(char.ToLowerInvariant(name[i]));
            }

            return builder.ToString();
        }

        /// <summary>How loud this sound is on its own, before the category and master volume. 0 to 1.</summary>
        public static float Volume(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick: return 0.6f;
                case SfxId.BlockDrop: return 0.8f;
                case SfxId.CountdownTick: return 0.7f;
                case SfxId.StarLit: return 0.8f;
                default: return 1f;
            }
        }

        /// <summary>How far the pitch may wander up or down on each play, so repeats do not sound identical.</summary>
        public static float PitchSpread(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                case SfxId.ButtonClick:
                    return 0.06f;
                default:
                    return 0f;
            }
        }

        /// <summary>The shortest time, in seconds, between two plays of the same sound.</summary>
        public static float Cooldown(SfxId id)
        {
            switch (id)
            {
                case SfxId.BlockPick:
                case SfxId.BlockDrop:
                case SfxId.BlockBlocked:
                    return 0.05f;
                case SfxId.ButtonClick:
                    return 0.08f;
                default:
                    return 0f;
            }
        }
    }
}
