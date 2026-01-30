using System.Collections.Generic;
using UnityEngine;

namespace CollapseBlast
{
    public sealed class BoardModel
    {
        // Move = one existing block moves from 'from' idx to 'to' idx.
        public struct Move
        {
            public int from;
            public int to;
            public int color;

            public Move(int from, int to, int color)
            {
                this.from = from;
                this.to = to;
                this.color = color;
            }
        }

        // Spawn = create new block that will fall into 'to' idx.
        public struct Spawn
        {
            public int to;
            public int color;

            public Spawn(int to, int color)
            {
                this.to = to;
                this.color = color;
            }
        }

        public const int MaxRows = 12;
        public const int MaxCols = 12;
        public const int MaxCells = MaxRows * MaxCols; // 144

        public const int Empty = -1;
        public const int Box = -2;

        // Special state: this cell is reserved for a moving tile (animation).
        public const int Moving = -3;

        public int rows;
        public int cols;
        public int cellCount;

        public int K;
        public int A;
        public int B;
        public int C;

        // cells: -3 moving, -2 box, -1 empty, 0..K-1 colors
        public readonly int[] cells = new int[MaxCells];

        // only for box cells
        public readonly byte[] boxHp = new byte[MaxCells];

        // iconTier: 0..3 (IconTier)
        public readonly byte[] iconTier = new byte[MaxCells];

        // movingColor is only valid when cells[idx] == Moving
        public readonly int[] movingColor = new int[MaxCells];

        // ---- internal buffers (no alloc) ----

        private readonly int[] tempIdx = new int[MaxCells];
        private readonly int[] tempCells = new int[MaxCells];

        private readonly int[] visitStamp = new int[MaxCells];
        private int stamp = 1;

        private readonly int[] queue = new int[MaxCells];
        private readonly int[] group = new int[MaxCells];

        // Setup board sizes and reset arrays.
        public void Configure(BoardConfigSO cfg)
        {
            cfg.Validate();

            rows = cfg.rows;
            cols = cfg.cols;
            cellCount = rows * cols;

            K = cfg.colorCount;
            A = cfg.A;
            B = cfg.B;
            C = cfg.C;

            int i;
            for (i = 0; i < cellCount; i++)
            {
                cells[i] = Empty;
                boxHp[i] = 0;
                iconTier[i] = 0;
                movingColor[i] = 0;
            }
        }

        // Fill board with random colors and maybe boxes.
        public void RandomFill(float boxChance, bool useSeed, int seed)
        {
            if (useSeed)
            {
                Random.InitState(seed);
            }

            int i;
            for (i = 0; i < cellCount; i++)
            {
                movingColor[i] = 0;

                if (Random.value < boxChance)
                {
                    cells[i] = Box;
                    boxHp[i] = 2;
                }
                else
                {
                    cells[i] = Random.Range(0, K);
                    boxHp[i] = 0;
                }

                iconTier[i] = 0;
            }
        }

        // Recompute the icon tier of every normal block (by connected group size).
        public void RecomputeIconTiers()
        {
            int s = NextStamp();

            int i;
            for (i = 0; i < cellCount; i++)
            {
                iconTier[i] = 0;
            }

            for (i = 0; i < cellCount; i++)
            {
                if (visitStamp[i] == s)
                {
                    continue;
                }

                int v = cells[i];
                if (v < 0)
                {
                    visitStamp[i] = s;
                    continue;
                }

                // BFS for this component
                int qh = 0;
                int qt = 0;
                int gCount = 0;

                queue[qt] = i;
                qt++;
                visitStamp[i] = s;

                while (qh < qt)
                {
                    int idx = queue[qh];
                    qh++;

                    group[gCount] = idx;
                    gCount++;

                    int r = idx / cols;
                    int c = idx % cols;

                    TryPush(r + 1, c, v, s, ref qt);
                    TryPush(r - 1, c, v, s, ref qt);
                    TryPush(r, c + 1, v, s, ref qt);
                    TryPush(r, c - 1, v, s, ref qt);
                }

                IconTier tier = GetTier(gCount);
                byte t = (byte)tier;

                int g;
                for (g = 0; g < gCount; g++)
                {
                    iconTier[group[g]] = t;
                }
            }
        }

        // Collect a connected group (same color) starting from startIdx.
        // Returns how many indices were written into outGroup.
        public int CollectGroup(int startIdx, int[] outGroup)
        {
            int color = cells[startIdx];
            if (color < 0)
            {
                return 0;
            }

            int s = NextStamp();
            int qh = 0;
            int qt = 0;

            queue[qt] = startIdx;
            qt++;
            visitStamp[startIdx] = s;

            int count = 0;

            while (qh < qt)
            {
                int idx = queue[qh];
                qh++;

                outGroup[count] = idx;
                count++;

                int r = idx / cols;
                int c = idx % cols;

                TryPush(r + 1, c, color, s, ref qt);
                TryPush(r - 1, c, color, s, ref qt);
                TryPush(r, c + 1, color, s, ref qt);
                TryPush(r, c - 1, color, s, ref qt);
            }

            return count;
        }

        // Blast (remove) the group at startIdx.
        // Returns true if blast happened (group size >= 2).
        public bool BlastAt(int startIdx, out int blastedCount)
        {
            blastedCount = 0;

            if (cells[startIdx] < 0)
            {
                return false;
            }

            int groupCount = CollectGroup(startIdx, group);
            if (groupCount < 2)
            {
                return false;
            }

            int i;
            for (i = 0; i < groupCount; i++)
            {
                int idx = group[i];
                cells[idx] = Empty;
                iconTier[idx] = 0;
                movingColor[idx] = 0;
            }

            blastedCount = groupCount;

            // After blast, damage boxes next to the group
            DamageAdjacentBoxes(group, groupCount);

            return true;
        }

        // Plan gravity moves + refill spawns.
        // This does NOT animate, it only changes the model to Moving states and fills the lists.
        public void PlanGravityAndRefill(List<Move> moves, List<Spawn> spawns)
        {
            moves.Clear();
            spawns.Clear();

            int c;
            for (c = 0; c < cols; c++)
            {
                int segStart = 0;

                int r;
                for (r = 0; r <= rows; r++)
                {
                    bool barrier;

                    if (r == rows)
                    {
                        barrier = true;
                    }
                    else
                    {
                        int idx = r * cols + c;
                        barrier = IsBarrier(idx);
                    }

                    if (!barrier)
                    {
                        continue;
                    }

                    int segEnd = r - 1;
                    if (segEnd >= segStart)
                    {
                        bool topSegment = (segEnd == rows - 1);
                        PlanSegment(c, segStart, segEnd, topSegment, moves, spawns);
                    }

                    segStart = r + 1;
                }
            }
        }

        // Convert all Moving cells to real colors (used before click / checks).
        public void CommitAllMoving()
        {
            int i;
            for (i = 0; i < cellCount; i++)
            {
                if (cells[i] == Moving)
                {
                    cells[i] = movingColor[i];
                    movingColor[i] = 0;
                }
            }
        }

        // Deadlock check: at least one adjacent pair of same color (only normal blocks).
        public bool HasAnyMove()
        {
            int r;
            for (r = 0; r < rows; r++)
            {
                int rowBase = r * cols;

                int c;
                for (c = 0; c < cols; c++)
                {
                    int idx = rowBase + c;
                    int v = cells[idx];

                    if (v < 0)
                    {
                        continue;
                    }

                    // right neighbor
                    if (c + 1 < cols)
                    {
                        int right = idx + 1;
                        if (cells[right] == v)
                        {
                            return true;
                        }
                    }

                    // up neighbor
                    if (r + 1 < rows)
                    {
                        int up = idx + cols;
                        if (cells[up] == v)
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Resolve deadlock by shuffling colors. If still deadlock, force one pair.
        public void ResolveDeadlock(bool useSeed, int seed)
        {
            if (useSeed)
            {
                Random.InitState(seed);
            }

            // collect all normal blocks
            int count = 0;
            int i;
            for (i = 0; i < cellCount; i++)
            {
                int v = cells[i];
                if (v >= 0)
                {
                    queue[count] = i; // idx list
                    group[count] = v; // color list
                    count++;
                }
            }

            if (count < 2)
            {
                return;
            }

            // Fisher-Yates shuffle on colors
            for (i = count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);

                int tmp = group[i];
                group[i] = group[j];
                group[j] = tmp;
            }

            // write back shuffled colors
            for (i = 0; i < count; i++)
            {
                int idx = queue[i];
                cells[idx] = group[i];
                iconTier[idx] = 0;
                movingColor[idx] = 0;
            }

            if (!HasAnyMove())
            {
                ForceOneMove();
            }
        }

        // Plan shuffle moves for deadlock (no spawn).
        public void PlanDeadlockShuffleMoves(List<Move> moves, bool useSeed, int seed)
        {
            moves.Clear();

            if (useSeed)
            {
                Random.InitState(seed);
            }

            // make sure no moving stays
            CommitAllMoving();

            // snapshot cells
            int i;
            for (i = 0; i < cellCount; i++)
            {
                tempCells[i] = cells[i];
            }

            // collect normal block indices
            int count = 0;
            for (i = 0; i < cellCount; i++)
            {
                if (tempCells[i] >= 0)
                {
                    queue[count] = i;
                    count++;
                }
            }

            if (count < 2)
            {
                return;
            }

            // dst list = copy of src list
            for (i = 0; i < count; i++)
            {
                tempIdx[i] = queue[i];
            }

            // shuffle destination list
            for (i = count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);

                int t = tempIdx[i];
                tempIdx[i] = tempIdx[j];
                tempIdx[j] = t;
            }

            // try to guarantee at least one adjacent match
            ForcePermutationHasOneAdjacentMatch(count);

            // write colors to new places and record moves
            for (i = 0; i < count; i++)
            {
                int src = queue[i];
                int dst = tempIdx[i];
                int color = tempCells[src];

                cells[dst] = color;
                iconTier[dst] = 0;
                movingColor[dst] = 0;

                moves.Add(new Move(src, dst, color));
            }
        }

        // ---- private helpers ----

        private IconTier GetTier(int size)
        {
            if (size <= A)
            {
                return IconTier.Default;
            }

            if (size <= B)
            {
                return IconTier.First;
            }

            if (size <= C)
            {
                return IconTier.Second;
            }

            return IconTier.Third;
        }

        // Stamp trick so we don't clear visit arrays every BFS.
        private int NextStamp()
        {
            int s = ++stamp;

            if (s == int.MaxValue)
            {
                int i;
                for (i = 0; i < cellCount; i++)
                {
                    visitStamp[i] = 0;
                }

                stamp = 1;
                s = ++stamp;
            }

            return s;
        }

        private void TryPush(int nr, int nc, int color, int s, ref int qt)
        {
            if ((uint)nr >= (uint)rows || (uint)nc >= (uint)cols)
            {
                return;
            }

            int nIdx = nr * cols + nc;

            if (visitStamp[nIdx] == s)
            {
                return;
            }

            if (cells[nIdx] != color)
            {
                return;
            }

            visitStamp[nIdx] = s;
            queue[qt] = nIdx;
            qt++;
        }

        private void DamageAdjacentBoxes(int[] grp, int groupCount)
        {
            int s = NextStamp();

            int i;
            for (i = 0; i < groupCount; i++)
            {
                int idx = grp[i];
                int r = idx / cols;
                int c = idx % cols;

                TryDamageBox(r + 1, c, s);
                TryDamageBox(r - 1, c, s);
                TryDamageBox(r, c + 1, s);
                TryDamageBox(r, c - 1, s);
            }
        }

        private void TryDamageBox(int r, int c, int s)
        {
            if ((uint)r >= (uint)rows || (uint)c >= (uint)cols)
            {
                return;
            }

            int idx = r * cols + c;

            if (cells[idx] != Box)
            {
                return;
            }

            // Use visitStamp to avoid hitting same box multiple times
            if (visitStamp[idx] == s)
            {
                return;
            }

            visitStamp[idx] = s;

            if (boxHp[idx] > 0)
            {
                boxHp[idx]--;
            }

            if (boxHp[idx] == 0)
            {
                cells[idx] = Empty;
                iconTier[idx] = 0;
                movingColor[idx] = 0;
            }
        }

        private bool IsBarrier(int idx)
        {
            int v = cells[idx];

            if (v == Box)
            {
                return true;
            }

            if (v == Moving)
            {
                return true;
            }

            return false;
        }

        // Plan one segment in a column (between barriers).
        private void PlanSegment(int c, int segStart, int segEnd, bool topSegment,
                                 List<Move> moves, List<Spawn> spawns)
        {
            // collect normal blocks inside segment
            int count = 0;
            int r;

            for (r = segStart; r <= segEnd; r++)
            {
                int idx = r * cols + c;
                int v = cells[idx];

                if (v >= 0)
                {
                    queue[count] = idx;
                    count++;
                }
            }

            // compress down: targets are segStart..segStart+count-1
            int i;
            for (i = 0; i < count; i++)
            {
                int fromIdx = queue[i];
                int color = cells[fromIdx];

                int toR = segStart + i;
                int toIdx = toR * cols + c;

                if (fromIdx == toIdx)
                {
                    continue;
                }

                moves.Add(new Move(fromIdx, toIdx, color));

                // reserve target as Moving
                cells[fromIdx] = Empty;
                iconTier[fromIdx] = 0;

                cells[toIdx] = Moving;
                movingColor[toIdx] = color;
                iconTier[toIdx] = 0;
            }

            // safety: anything above compressed area becomes empty
            for (r = segStart; r <= segEnd; r++)
            {
                int idx = r * cols + c;
                int v = cells[idx];

                if (v >= 0)
                {
                    if (r >= segStart + count)
                    {
                        cells[idx] = Empty;
                        iconTier[idx] = 0;
                        movingColor[idx] = 0;
                    }
                }
            }

            if (!topSegment)
            {
                return;
            }

            // refill for top segment only
            for (r = segStart; r <= segEnd; r++)
            {
                int idx = r * cols + c;

                if (cells[idx] == Empty)
                {
                    int color = Random.Range(0, K);

                    spawns.Add(new Spawn(idx, color));

                    cells[idx] = Moving;
                    movingColor[idx] = color;
                    iconTier[idx] = 0;
                }
            }
        }

        // Guarantee one move by forcing two adjacent normal cells to same color.
        private void ForceOneMove()
        {
            int r;
            for (r = 0; r < rows; r++)
            {
                int rowBase = r * cols;

                int c;
                for (c = 0; c < cols; c++)
                {
                    int idx = rowBase + c;
                    int v = cells[idx];

                    if (v < 0)
                    {
                        continue;
                    }

                    if (c + 1 < cols)
                    {
                        int right = idx + 1;
                        if (cells[right] >= 0)
                        {
                            cells[right] = v;
                            iconTier[idx] = 0;
                            iconTier[right] = 0;
                            movingColor[idx] = 0;
                            movingColor[right] = 0;
                            return;
                        }
                    }

                    if (r + 1 < rows)
                    {
                        int up = idx + cols;
                        if (cells[up] >= 0)
                        {
                            cells[up] = v;
                            iconTier[idx] = 0;
                            iconTier[up] = 0;
                            movingColor[idx] = 0;
                            movingColor[up] = 0;
                            return;
                        }
                    }
                }
            }
        }

        // Try to adjust permutation so we get at least one adjacent pair in result.
        private void ForcePermutationHasOneAdjacentMatch(int count)
        {
            // find adjacent destination slots
            int d1 = -1;
            int d2 = -1;

            int r;
            for (r = 0; r < rows && d1 < 0; r++)
            {
                int c;
                for (c = 0; c < cols && d1 < 0; c++)
                {
                    int idx = r * cols + c;

                    if (tempCells[idx] < 0)
                    {
                        continue;
                    }

                    if (c + 1 < cols)
                    {
                        int right = idx + 1;
                        if (tempCells[right] >= 0)
                        {
                            d1 = idx;
                            d2 = right;
                            break;
                        }
                    }

                    if (r + 1 < rows)
                    {
                        int up = idx + cols;
                        if (tempCells[up] >= 0)
                        {
                            d1 = idx;
                            d2 = up;
                            break;
                        }
                    }
                }
            }

            if (d1 < 0)
            {
                return;
            }

            // find two sources with same color
            int s1 = -1;
            int s2 = -1;

            int[] first = new int[6];
            int i;
            for (i = 0; i < 6; i++)
            {
                first[i] = -1;
            }

            for (i = 0; i < count; i++)
            {
                int src = queue[i];
                int col = tempCells[src];

                if (col < 0 || col >= 6)
                {
                    continue;
                }

                if (first[col] < 0)
                {
                    first[col] = src;
                }
                else
                {
                    s1 = first[col];
                    s2 = src;
                    break;
                }
            }

            if (s1 < 0)
            {
                return;
            }

            int posS1 = -1;
            int posS2 = -1;

            for (i = 0; i < count; i++)
            {
                if (queue[i] == s1)
                {
                    posS1 = i;
                }
                else if (queue[i] == s2)
                {
                    posS2 = i;
                }
            }

            if (posS1 < 0 || posS2 < 0)
            {
                return;
            }

            int posD1 = FindPos(tempIdx, count, d1);
            if (posD1 >= 0)
            {
                Swap(tempIdx, posS1, posD1);
            }

            int posD2 = FindPos(tempIdx, count, d2);
            if (posD2 >= 0)
            {
                Swap(tempIdx, posS2, posD2);
            }
        }

        private int FindPos(int[] arr, int count, int value)
        {
            int i;
            for (i = 0; i < count; i++)
            {
                if (arr[i] == value)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Swap(int[] arr, int a, int b)
        {
            if (a == b)
            {
                return;
            }

            int t = arr[a];
            arr[a] = arr[b];
            arr[b] = t;
        }
    }
}
