using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lab07.PCG
{
    public enum GeneratorKind { BSP, CellularAutomata }

    public static class LevelGenerator
    {
        public const int Wall = 1;
        public const int Floor = 0;
        public const int Start = 2;
        public const int Finish = 3;

        public sealed class Metrics
        {
            public int FloorCells;
            public int ReachedCells;
            public int PathLength;
            public float ReachRatio;
            public float FloorRatio;
            public bool Playable;
        }

        private sealed class Leaf
        {
            public int X, Y, Width, Height;
            public Leaf Left, Right;
            public Vector2Int RoomCenter;
            public bool HasRoom;

            public Leaf(int x, int y, int width, int height)
            {
                X = x; Y = y; Width = width; Height = height;
            }
        }

        public static int[,] Generate(GeneratorKind kind, int width, int height, int seed)
        {
            if (width < 24 || height < 20)
                throw new ArgumentOutOfRangeException(nameof(width), "Grid must be at least 24x20.");

            var grid = new int[height, width];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    grid[y, x] = Wall;

            var rng = new System.Random(seed);
            if (kind == GeneratorKind.BSP)
                GenerateBsp(grid, rng);
            else
                GenerateCaves(grid, rng);

            PlaceMarkers(grid);
            return grid;
        }

        public static Metrics Validate(int[,] grid)
        {
            int height = grid.GetLength(0), width = grid.GetLength(1);
            int startX = -1, startY = -1, walkable = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (grid[y, x] != Wall) walkable++;
                    if (grid[y, x] == Start) { startX = x; startY = y; }
                }

            var distances = new int[height, width];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) distances[y, x] = -1;

            var queue = new Queue<Vector2Int>();
            if (startX >= 0)
            {
                distances[startY, startX] = 0;
                queue.Enqueue(new Vector2Int(startX, startY));
            }
            int reached = 0, maxDistance = 0;
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                Vector2Int p = queue.Dequeue();
                reached++;
                int distance = distances[p.y, p.x];
                if (distance > maxDistance) maxDistance = distance;
                for (int i = 0; i < 4; i++)
                {
                    int nx = p.x + dx[i], ny = p.y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height ||
                        grid[ny, nx] == Wall || distances[ny, nx] >= 0) continue;
                    distances[ny, nx] = distance + 1;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }

            return new Metrics
            {
                FloorCells = walkable,
                ReachedCells = reached,
                PathLength = maxDistance,
                ReachRatio = walkable == 0 ? 0 : (float)reached / walkable,
                FloorRatio = (float)walkable / (width * height),
                Playable = walkable > 0 && reached == walkable && maxDistance >= 20
            };
        }

        private static void GenerateBsp(int[,] grid, System.Random rng)
        {
            int height = grid.GetLength(0), width = grid.GetLength(1);
            var root = new Leaf(1, 1, width - 2, height - 2);
            var leaves = new List<Leaf> { root };
            for (int depth = 0; depth < 5; depth++)
            {
                var next = new List<Leaf>();
                foreach (Leaf leaf in leaves)
                {
                    bool canHorizontal = leaf.Height >= 20;
                    bool canVertical = leaf.Width >= 20;
                    if (!canHorizontal && !canVertical) { next.Add(leaf); continue; }
                    bool horizontal = canHorizontal && canVertical ? rng.Next(2) == 0 : canHorizontal;
                    int span = horizontal ? leaf.Height : leaf.Width;
                    int cut = rng.Next(10, span - 9);
                    if (horizontal)
                    {
                        leaf.Left = new Leaf(leaf.X, leaf.Y, leaf.Width, cut);
                        leaf.Right = new Leaf(leaf.X, leaf.Y + cut, leaf.Width, leaf.Height - cut);
                    }
                    else
                    {
                        leaf.Left = new Leaf(leaf.X, leaf.Y, cut, leaf.Height);
                        leaf.Right = new Leaf(leaf.X + cut, leaf.Y, leaf.Width - cut, leaf.Height);
                    }
                    next.Add(leaf.Left);
                    next.Add(leaf.Right);
                }
                leaves = next;
            }
            BuildBsp(root, grid, rng);
        }

        private static Vector2Int BuildBsp(Leaf leaf, int[,] grid, System.Random rng)
        {
            if (leaf.Left == null || leaf.Right == null)
            {
                int roomWidth = rng.Next(4, Math.Max(5, leaf.Width - 1));
                int roomHeight = rng.Next(4, Math.Max(5, leaf.Height - 1));
                int roomX = leaf.X + rng.Next(1, Math.Max(2, leaf.Width - roomWidth));
                int roomY = leaf.Y + rng.Next(1, Math.Max(2, leaf.Height - roomHeight));
                roomWidth = Math.Min(roomWidth, grid.GetLength(1) - roomX - 1);
                roomHeight = Math.Min(roomHeight, grid.GetLength(0) - roomY - 1);
                for (int y = roomY; y < roomY + roomHeight; y++)
                    for (int x = roomX; x < roomX + roomWidth; x++) grid[y, x] = Floor;
                leaf.RoomCenter = new Vector2Int(roomX + roomWidth / 2, roomY + roomHeight / 2);
                leaf.HasRoom = true;
                return leaf.RoomCenter;
            }

            Vector2Int a = BuildBsp(leaf.Left, grid, rng);
            Vector2Int b = BuildBsp(leaf.Right, grid, rng);
            CarveL(grid, a, b, rng.Next(2) == 0);
            return a;
        }

        private static void GenerateCaves(int[,] grid, System.Random rng)
        {
            int height = grid.GetLength(0), width = grid.GetLength(1);
            for (int y = 1; y < height - 1; y++)
                for (int x = 1; x < width - 1; x++) grid[y, x] = rng.NextDouble() < 0.45 ? Wall : Floor;

            for (int iteration = 0; iteration < 5; iteration++)
            {
                var next = (int[,])grid.Clone();
                for (int y = 1; y < height - 1; y++)
                    for (int x = 1; x < width - 1; x++)
                    {
                        int walls = CountWalls(grid, x, y);
                        next[y, x] = grid[y, x] == Wall ? (walls >= 4 ? Wall : Floor) : (walls >= 5 ? Wall : Floor);
                    }
                Array.Copy(next, grid, next.Length);
            }
            ConnectFloorRegions(grid);
        }

        private static int CountWalls(int[,] grid, int x, int y)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if ((dx != 0 || dy != 0) && grid[y + dy, x + dx] == Wall) count++;
            return count;
        }

        private static void ConnectFloorRegions(int[,] grid)
        {
            List<List<Vector2Int>> groups = FindFloorRegions(grid);
            if (groups.Count == 0)
            {
                grid[grid.GetLength(0) / 2, grid.GetLength(1) / 2] = Floor;
                return;
            }
            List<Vector2Int> main = groups[0];
            foreach (List<Vector2Int> group in groups)
            {
                if (ReferenceEquals(group, main)) continue;
                Vector2Int from = group[0], to = main[0];
                int bestDistance = int.MaxValue;
                foreach (Vector2Int b in main)
                {
                    int distance = Mathf.Abs(from.x - b.x) + Mathf.Abs(from.y - b.y);
                    if (distance < bestDistance) { bestDistance = distance; to = b; }
                }
                CarveL(grid, from, to, ((from.x + from.y + to.x + to.y) & 1) == 0);
            }
        }

        private static List<List<Vector2Int>> FindFloorRegions(int[,] grid)
        {
            int h = grid.GetLength(0), w = grid.GetLength(1);
            var seen = new bool[h, w];
            var groups = new List<List<Vector2Int>>();
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (grid[y, x] != Floor || seen[y, x]) continue;
                    var group = new List<Vector2Int>();
                    var queue = new Queue<Vector2Int>();
                    var origin = new Vector2Int(x, y);
                    seen[y, x] = true;
                    queue.Enqueue(origin);
                    while (queue.Count > 0)
                    {
                        Vector2Int p = queue.Dequeue();
                        group.Add(p);
                        for (int i = 0; i < 4; i++)
                        {
                            int nx = p.x + dx[i], ny = p.y + dy[i];
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen[ny, nx] || grid[ny, nx] != Floor) continue;
                            seen[ny, nx] = true;
                            queue.Enqueue(new Vector2Int(nx, ny));
                        }
                    }
                    groups.Add(group);
                }
            groups.Sort((a, b) => b.Count.CompareTo(a.Count));
            return groups;
        }

        private static void CarveL(int[,] grid, Vector2Int a, Vector2Int b, bool horizontalFirst)
        {
            if (horizontalFirst)
            {
                for (int x = Math.Min(a.x, b.x); x <= Math.Max(a.x, b.x); x++) grid[a.y, x] = Floor;
                for (int y = Math.Min(a.y, b.y); y <= Math.Max(a.y, b.y); y++) grid[y, b.x] = Floor;
            }
            else
            {
                for (int y = Math.Min(a.y, b.y); y <= Math.Max(a.y, b.y); y++) grid[y, a.x] = Floor;
                for (int x = Math.Min(a.x, b.x); x <= Math.Max(a.x, b.x); x++) grid[b.y, x] = Floor;
            }
        }

        private static void PlaceMarkers(int[,] grid)
        {
            int h = grid.GetLength(0), w = grid.GetLength(1);
            int sx = -1, sy = -1;
            float best = float.MaxValue;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (grid[y, x] == Floor)
                    {
                        float d = (x - w / 2f) * (x - w / 2f) + (y - h / 2f) * (y - h / 2f);
                        if (d < best) { best = d; sx = x; sy = y; }
                    }
            if (sx < 0) throw new InvalidOperationException("Generated map contains no floor.");
            grid[sy, sx] = Start;

            int[,] distance = new int[h, w];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) distance[y, x] = -1;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(sx, sy));
            distance[sy, sx] = 0;
            Vector2Int farthest = new Vector2Int(sx, sy);
            int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                Vector2Int p = queue.Dequeue();
                if (distance[p.y, p.x] > distance[farthest.y, farthest.x]) farthest = p;
                for (int i = 0; i < 4; i++)
                {
                    int nx = p.x + dx[i], ny = p.y + dy[i];
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || grid[ny, nx] == Wall || distance[ny, nx] >= 0) continue;
                    distance[ny, nx] = distance[p.y, p.x] + 1;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }
            grid[farthest.y, farthest.x] = Finish;
        }
    }
}
