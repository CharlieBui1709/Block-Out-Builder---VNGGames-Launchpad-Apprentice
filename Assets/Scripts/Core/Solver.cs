using System;
using System.Collections.Generic;

namespace BlockOut.Core
{
    public sealed class SolveResult
    {
        public bool Solved;

        /// <summary>True when the search stopped at a limit before finishing.</summary>
        public bool HitLimit;

        /// <summary>Fewest moves that clear the board. Only meaningful when <see cref="Solved"/> is true.</summary>
        public int MinMoves;

        public int StatesVisited;

        /// <summary>One shortest solution, as readable steps.</summary>
        public List<string> Steps = new List<string>();
    }

    /// <summary>
    /// A* search over board states. Every move comes from <see cref="Board.CollectMoves"/>, so the solver
    /// follows exactly the same rules as the game. The timer is not part of the search.
    /// The estimate is the sum, over blocks, of the fewest moves each would need on its own
    /// (ignoring the other blocks). That never overestimates, so the answer is the true minimum.
    /// Blocks of the same colour are interchangeable, which shrinks the search further.
    /// </summary>
    public static class Solver
    {
        private const int Unreachable = 1000;
        private static readonly int[] Dx = { 0, 1, 0, -1 };
        private static readonly int[] Dy = { -1, 0, 1, 0 };

        public static SolveResult Solve(LevelData level, int maxStates = 3000000, double maxSeconds = 20.0)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int popped = 0;
            var board = new Board(level);
            IReadOnlyList<Block> blocks = board.Blocks;
            int count = blocks.Count;
            int width = board.Width;
            var result = new SolveResult();

            // Same-colour blocks can swap places without changing the puzzle.
            var groups = new Dictionary<string, List<int>>();
            for (int i = 0; i < count; i++)
            {
                if (!groups.TryGetValue(blocks[i].Color, out List<int> members))
                    groups[blocks[i].Color] = members = new List<int>();
                members.Add(i);
            }

            var costs = new Dictionary<string, int[]>();
            foreach (string color in groups.Keys)
                costs[color] = RelaxedCosts(board, color);

            var blockCosts = new int[count][];
            for (int i = 0; i < count; i++)
                blockCosts[i] = costs[blocks[i].Color];

            int Estimate(int[] state)
            {
                int total = 0;
                for (int i = 0; i < count; i++)
                    if (state[i] >= 0) total += blockCosts[i][state[i]];
                return total;
            }

            var members2 = new List<List<int>>(groups.Values);
            void Canonicalize(int[] state)
            {
                foreach (List<int> members in members2)
                {
                    if (members.Count < 2) continue;
                    var values = new int[members.Count];
                    for (int k = 0; k < values.Length; k++) values[k] = state[members[k]];
                    Array.Sort(values);
                    for (int k = 0; k < values.Length; k++) state[members[k]] = values[k];
                }
            }

            var start = new int[count];
            for (int i = 0; i < count; i++)
                start[i] = blocks[i].Position.Y * width + blocks[i].Position.X;
            Canonicalize(start);

            var states = new List<int[]> { start };
            var parents = new List<int> { -1 };
            var steps = new List<string> { null };
            var costSoFar = new List<int> { 0 };
            var best = new BestCosts(count, board.Width * board.Height);
            best.Set(start, 0);

            int startEstimate = Estimate(start);
            if (startEstimate >= Unreachable)
            {
                result.StatesVisited = 1;
                return result; // some block can never reach a door of its colour
            }

            // Buckets of node indexes, indexed by f = moves so far + estimate.
            var buckets = new List<Queue<int>>();
            void Push(int node, int f)
            {
                while (buckets.Count <= f) buckets.Add(new Queue<int>());
                buckets[f].Enqueue(node);
            }

            if (IsGoal(start))
            {
                result.Solved = true;
                result.StatesVisited = 1;
                return result;
            }

            Push(0, startEstimate);
            var moves = new List<MoveResult>();

            for (int f = 0; f < buckets.Count; f++)
            {
                while (buckets[f].Count > 0)
                {
                    int head = buckets[f].Dequeue();
                    int[] state = states[head];
                    int g = costSoFar[head];

                    if (best.Get(state) < g) continue; // a cheaper way here was found later

                    // Keep the editor responsive: give up on a level that takes too long.
                    if ((++popped & 1023) == 0 && clock.Elapsed.TotalSeconds > maxSeconds)
                    {
                        result.HitLimit = true;
                        result.StatesVisited = states.Count;
                        return result;
                    }

                    if (IsGoal(state))
                        return Finish(result, head, parents, steps, states.Count);

                    // Put the shared board into this state.
                    for (int i = 0; i < count; i++)
                    {
                        blocks[i].Exited = state[i] < 0;
                        if (state[i] >= 0)
                            blocks[i].Position = new GridPos(state[i] % width, state[i] / width);
                    }

                    for (int i = 0; i < count; i++)
                    {
                        if (state[i] < 0) continue;

                        Block block = blocks[i];
                        moves.Clear();
                        board.CollectMoves(block, moves);

                        foreach (MoveResult move in moves)
                        {
                            int[] next = (int[])state.Clone();
                            next[i] = move.Kind == MoveKind.Exited ? -1 : move.To.Y * width + move.To.X;
                            Canonicalize(next);

                            int nextCost = g + 1;
                            if (best.TryGet(next, out int known) && nextCost >= known) continue;

                            best.Set(next, nextCost);
                            states.Add(next);
                            parents.Add(head);
                            costSoFar.Add(nextCost);
                            steps.Add(block.Color + " " + move.From + " to " + move.To
                                + (move.Kind == MoveKind.Exited ? " (exits)" : ""));

                            int estimate = Estimate(next);
                            if (estimate < Unreachable)
                                Push(states.Count - 1, nextCost + estimate);

                            if (states.Count >= maxStates)
                            {
                                result.HitLimit = true;
                                result.StatesVisited = states.Count;
                                return result;
                            }
                        }
                    }
                }
            }

            result.StatesVisited = states.Count;
            return result;
        }

        // For each cell: the fewest moves a lone block of this colour needs to leave the board when
        // only walls and doors matter. Other blocks are ignored, so this is a lower bound.
        private static int[] RelaxedCosts(Board board, string color)
        {
            int width = board.Width;
            int height = board.Height;
            var costs = new int[width * height];

            for (int start = 0; start < costs.Length; start++)
            {
                costs[start] = board.IsWall(new GridPos(start % width, start / width))
                    ? Unreachable
                    : RelaxedFrom(board, color, start);
            }

            return costs;
        }

        private static int RelaxedFrom(Board board, string color, int start)
        {
            int width = board.Width;
            var distance = new Dictionary<int, int> { { start, 0 } };
            var queue = new Queue<int>();
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int x = current % width;
                    int y = current / width;
                    while (true)
                    {
                        x += Dx[d];
                        y += Dy[d];
                        var p = new GridPos(x, y);

                        if (board.TryGetDoorAt(p, out Door door))
                        {
                            if (door.Color == color) return distance[current] + 1;
                            break;
                        }

                        if (!board.IsInside(p) || board.IsWall(p)) break;

                        int cell = y * width + x;
                        if (!distance.ContainsKey(cell))
                        {
                            distance[cell] = distance[current] + 1;
                            queue.Enqueue(cell);
                        }
                    }
                }
            }

            return Unreachable;
        }

        private static SolveResult Finish(SolveResult result, int goal, List<int> parents, List<string> steps, int visited)
        {
            result.Solved = true;
            result.StatesVisited = visited;
            for (int node = goal; node > 0; node = parents[node])
                result.Steps.Add(steps[node]);

            result.Steps.Reverse();
            result.MinMoves = result.Steps.Count;
            return result;
        }

        private static bool IsGoal(int[] state)
        {
            foreach (int value in state)
                if (value >= 0) return false;
            return true;
        }

        /// <summary>
        /// The cheapest known cost to reach each state. States are packed into one 64-bit number when
        /// they fit (the usual case), which is much faster than building a string for every state.
        /// </summary>
        private sealed class BestCosts
        {
            private readonly int _bits;
            private readonly bool _packed;
            private readonly Dictionary<ulong, int> _byNumber = new Dictionary<ulong, int>();
            private readonly Dictionary<string, int> _byText = new Dictionary<string, int>();

            public BestCosts(int blockCount, int cellCount)
            {
                _bits = 1;
                while ((1 << _bits) < cellCount + 1) _bits++;
                _packed = blockCount * _bits <= 64;
            }

            public bool TryGet(int[] state, out int cost)
            {
                return _packed ? _byNumber.TryGetValue(Pack(state), out cost) : _byText.TryGetValue(Text(state), out cost);
            }

            public int Get(int[] state)
            {
                TryGet(state, out int cost);
                return cost;
            }

            public void Set(int[] state, int cost)
            {
                if (_packed) _byNumber[Pack(state)] = cost;
                else _byText[Text(state)] = cost;
            }

            private ulong Pack(int[] state)
            {
                ulong key = 0;
                foreach (int value in state)
                    key = (key << _bits) | (ulong)(value + 1);
                return key;
            }

            private static string Text(int[] state)
            {
                var chars = new char[state.Length];
                for (int i = 0; i < state.Length; i++)
                    chars[i] = (char)(state[i] + 1);
                return new string(chars);
            }
        }
    }
}
