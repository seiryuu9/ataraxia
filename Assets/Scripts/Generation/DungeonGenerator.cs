using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ataraxia.Generation
{
    public class DungeonData
    {
        public int Width { get; }
        public int Height { get; }
        public TileType[,] Grid { get; }
        public List<BspNode> Leaves { get; }
        public List<DungeonRoom> Rooms { get; }
        public List<RectInt> Corridors { get; }
        public DungeonRoom SpawnRoom { get; set; }
        public DungeonRoom PreBossRoom { get; set; }
        public DungeonRoom BossRoom { get; set; }

        public DungeonData(int width, int height, List<BspNode> leaves, List<DungeonRoom> rooms, List<RectInt> corridors)
        {
            Width = width;
            Height = height;
            Grid = new TileType[width, height];
            Leaves = leaves;
            Rooms = rooms;
            Corridors = corridors;
        }
    }

    public class DungeonGenerator
    {
        public DungeonData Generate(GenerationConfig config)
        {
            config ??= new GenerationConfig();
            config.Sanitize();

            return Generate(
                config.mapWidth,
                config.mapHeight,
                config.minLeafSize,
                config.maxIterations,
                config.roomPadding,
                config.minRoomSize,
                config.corridorWidth,
                config.seed
            );
        }

        public DungeonData Generate(
            int width,
            int height,
            int minLeafSize,
            int maxIterations,
            int roomPadding,
            int minRoomSize,
            int corridorWidth,
            int seed)
        {
            var rng = new System.Random(seed);
            var root = new BspNode(new RectInt(0, 0, width, height));

            // 1. Rekurzívne delenie BSP
            var currentLevel = new List<BspNode> { root };
            for (int i = 0; i < maxIterations; i++)
            {
                var nextLevel = new List<BspNode>();
                foreach (var node in currentLevel)
                {
                    if (node.Split(minLeafSize, rng))
                    {
                        nextLevel.Add(node.Left);
                        nextLevel.Add(node.Right);
                    }
                }
                if (nextLevel.Count == 0) break;
                currentLevel = nextLevel;
            }

            // 2. Vytvorenie miestností v listoch
            List<BspNode> leaves = root.GetLeaves();
            var rooms = new List<DungeonRoom>();
            int nextRoomId = 0;

            foreach (var leaf in leaves)
            {
                int maxW = leaf.Area.width - roomPadding * 2;
                int maxH = leaf.Area.height - roomPadding * 2;
                int actualMinW = Mathf.Clamp(minRoomSize, 5, maxW);
                int actualMinH = Mathf.Clamp(minRoomSize, 5, maxH);

                int roomW = rng.Next(actualMinW, maxW + 1);
                int roomH = rng.Next(actualMinH, maxH + 1);
                int roomX = rng.Next(leaf.Area.x + roomPadding, leaf.Area.xMax - roomPadding - roomW + 1);
                int roomY = rng.Next(leaf.Area.y + roomPadding, leaf.Area.yMax - roomPadding - roomH + 1);

                var room = new DungeonRoom(nextRoomId++, new RectInt(roomX, roomY, roomW, roomH));
                leaf.Room = room;
                rooms.Add(room);
            }

            // 3. Prepojenie miestností cez oddelené stenové vchody
            var corridors = new List<RectInt>();
            var adjacency = rooms.ToDictionary(r => r.Id, _ => new List<int>());
            var pairs = root.CollectRoomPairs();

            foreach (var (roomA, roomB) in pairs)
            {
                Vector2 delta = roomB.Bounds.center - roomA.Bounds.center;
                WallSide sideA, sideB;

                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                {
                    sideA = delta.x >= 0 ? WallSide.Right : WallSide.Left;
                    sideB = delta.x >= 0 ? WallSide.Left : WallSide.Right;
                }
                else
                {
                    sideA = delta.y >= 0 ? WallSide.Top : WallSide.Bottom;
                    sideB = delta.y >= 0 ? WallSide.Bottom : WallSide.Top;
                }

                if (!roomA.TryReserveDoorway(sideA, roomB.Bounds.center, corridorWidth, rng, out Doorway doorA))
                    continue;
                if (!roomB.TryReserveDoorway(sideB, roomA.Bounds.center, corridorWidth, rng, out Doorway doorB))
                    continue;

                corridors.Add(doorA.ThresholdRect);
                corridors.Add(doorA.StepOutRect);
                corridors.Add(doorB.ThresholdRect);
                corridors.Add(doorB.StepOutRect);

                ConnectStepOuts(doorA, doorB, corridorWidth, corridors);

                adjacency[roomA.Id].Add(roomB.Id);
                adjacency[roomB.Id].Add(roomA.Id);
            }

            var data = new DungeonData(width, height, leaves, rooms, corridors);

            // 4. Rasterizácia do 2D mriežky a vygenerovanie stien
            RasterizeGrid(data);
            DetectRealEntrances(data);
            AssignRoomRoles(data, adjacency);

            return data;
        }

        private static void ConnectStepOuts(Doorway doorA, Doorway doorB, int width, List<RectInt> corridors)
        {
            Vector2Int p1 = doorA.StepOutAnchor;
            Vector2Int p2 = doorB.StepOutAnchor;

            bool aHorizontal = doorA.Side == WallSide.Left || doorA.Side == WallSide.Right;
            bool bHorizontal = doorB.Side == WallSide.Left || doorB.Side == WallSide.Right;

            if (aHorizontal && bHorizontal)
            {
                // Z-chodba: kolmo von -> zvislý prechod v strede medzery -> kolmo dnu
                int midX = (p1.x + p2.x) / 2;
                corridors.Add(MakeHorizontal(p1.x, midX, p1.y, width));
                corridors.Add(MakeVertical(p1.y, p2.y, midX, width));
                corridors.Add(MakeHorizontal(midX, p2.x, p2.y, width));
            }
            else if (!aHorizontal && !bHorizontal)
            {
                // Z-chodba pre vertikálne vchody
                int midY = (p1.y + p2.y) / 2;
                corridors.Add(MakeVertical(p1.y, midY, p1.x, width));
                corridors.Add(MakeHorizontal(p1.x, p2.x, midY, width));
                corridors.Add(MakeVertical(midY, p2.y, p2.x, width));
            }
            else if (aHorizontal)
            {
                // L-chodba: vodorovne z A po X-súradnicu B, potom zvisle do B
                corridors.Add(MakeHorizontal(p1.x, p2.x, p1.y, width));
                corridors.Add(MakeVertical(p1.y, p2.y, p2.x, width));
            }
            else
            {
                // L-chodba: zvisle z A po Y-súradnicu B, potom vodorovne do B
                corridors.Add(MakeVertical(p1.y, p2.y, p1.x, width));
                corridors.Add(MakeHorizontal(p1.x, p2.x, p2.y, width));
            }
        }

        private static RectInt MakeHorizontal(int x1, int x2, int y, int width)
        {
            int minX = Mathf.Min(x1, x2);
            int maxX = Mathf.Max(x1, x2) + width;
            return new RectInt(minX, y, maxX - minX, width);
        }

        private static RectInt MakeVertical(int y1, int y2, int x, int width)
        {
            int minY = Mathf.Min(y1, y2);
            int maxY = Mathf.Max(y1, y2) + width;
            return new RectInt(x, minY, width, maxY - minY);
        }

        private static void RasterizeGrid(DungeonData data)
        {
            foreach (var room in data.Rooms)
                CarveFloor(data, room.Bounds);

            foreach (var corridor in data.Corridors)
                CarveFloor(data, corridor);

            // Steny okolo každej podlahovej dlaždice (vrátane rohov cez 8-susednosť)
            for (int x = 0; x < data.Width; x++)
            {
                for (int y = 0; y < data.Height; y++)
                {
                    if (data.Grid[x, y] != TileType.Empty)
                        continue;

                    if (HasAdjacentFloor(data, x, y))
                        data.Grid[x, y] = TileType.Wall;
                }
            }
        }

        private static void CarveFloor(DungeonData data, RectInt rect)
        {
            int xStart = Mathf.Clamp(rect.xMin, 1, data.Width - 2);
            int xEnd = Mathf.Clamp(rect.xMax, 1, data.Width - 1);
            int yStart = Mathf.Clamp(rect.yMin, 1, data.Height - 2);
            int yEnd = Mathf.Clamp(rect.yMax, 1, data.Height - 1);

            for (int x = xStart; x < xEnd; x++)
            {
                for (int y = yStart; y < yEnd; y++)
                {
                    data.Grid[x, y] = TileType.Floor;
                }
            }
        }

        private static bool HasAdjacentFloor(DungeonData data, int cx, int cy)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx;
                    int ny = cy + dy;
                    if (nx >= 0 && nx < data.Width && ny >= 0 && ny < data.Height)
                    {
                        if (data.Grid[nx, ny] == TileType.Floor)
                            return true;
                    }
                }
            }
            return false;
        }

        private static void DetectRealEntrances(DungeonData data)
        {
            // Spočítame skutočné prerušenia obvodovej steny každej miestnosti
            foreach (var room in data.Rooms)
            {
                room.RealEntrances.Clear();
                ScanEdge(data, room, WallSide.Top);
                ScanEdge(data, room, WallSide.Bottom);
                ScanEdge(data, room, WallSide.Left);
                ScanEdge(data, room, WallSide.Right);
            }
        }

        private static void ScanEdge(DungeonData data, DungeonRoom room, WallSide side)
        {
            bool isHorizontal = side == WallSide.Top || side == WallSide.Bottom;
            int start = isHorizontal ? room.Bounds.xMin : room.Bounds.yMin;
            int end = isHorizontal ? room.Bounds.xMax : room.Bounds.yMax;
            int fixedCoord = side switch
            {
                WallSide.Top => room.Bounds.yMax,
                WallSide.Bottom => room.Bounds.yMin - 1,
                WallSide.Left => room.Bounds.xMin - 1,
                _ => room.Bounds.xMax
            };

            int runStart = -1;
            for (int i = start; i <= end; i++)
            {
                bool isFloor = false;
                if (i < end)
                {
                    int gx = isHorizontal ? i : fixedCoord;
                    int gy = isHorizontal ? fixedCoord : i;
                    if (gx >= 0 && gx < data.Width && gy >= 0 && gy < data.Height)
                        isFloor = data.Grid[gx, gy] == TileType.Floor;
                }

                if (isFloor && runStart == -1)
                {
                    runStart = i;
                }
                else if (!isFloor && runStart != -1)
                {
                    int length = i - runStart;
                    RectInt entrance = isHorizontal
                        ? new RectInt(runStart, fixedCoord, length, 1)
                        : new RectInt(fixedCoord, runStart, 1, length);
                    room.RealEntrances.Add(entrance);
                    runStart = -1;
                }
            }
        }

        private static void AssignRoomRoles(DungeonData data, Dictionary<int, List<int>> adjacency)
        {
            if (data.Rooms.Count == 0) return;

            Vector2 mapCenter = new Vector2(data.Width / 2f, data.Height / 2f);

            // 1. Spawn: stredová miestnosť s >= 2 reálnymi východmi (ak existuje s >= 3, má prednosť)
            var multiExitRooms = data.Rooms.Where(r => r.RealEntranceCount >= 2).ToList();
            var threePlusRooms = multiExitRooms.Where(r => r.RealEntranceCount >= 3).ToList();
            var spawnCandidates = threePlusRooms.Count > 0 ? threePlusRooms : (multiExitRooms.Count > 0 ? multiExitRooms : data.Rooms);

            DungeonRoom spawn = spawnCandidates
                .OrderBy(r => (r.Bounds.center - mapCenter).sqrMagnitude)
                .First();
            spawn.Role = RoomRole.Spawn;
            data.SpawnRoom = spawn;

            // 2. BFS vzdialenosť zo Spawnu po grafe miestností (počet prechodov od štartu)
            var distances = new Dictionary<int, int> { [spawn.Id] = 0 };
            var queue = new Queue<int>();
            queue.Enqueue(spawn.Id);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (int neighbor in adjacency[current])
                {
                    if (!distances.ContainsKey(neighbor))
                    {
                        distances[neighbor] = distances[current] + 1;
                        queue.Enqueue(neighbor);
                    }
                }
            }

            // Pravidlo: miestnosť nesmie priamo susediť so Spawnom (vzdialenosť aspoň 2 miestnosti)
            bool IsFarEnoughFromSpawn(DungeonRoom room) =>
                room.Id != spawn.Id &&
                !adjacency[spawn.Id].Contains(room.Id) &&
                distances.TryGetValue(room.Id, out int dist) &&
                dist >= 2;

            // 3. Boss: slepá ulička (práve 1 reálny vchod), najďalej od Spawnu + uloženie PreBossRoom
            var deadEnds = data.Rooms
                .Where(r => r.Id != spawn.Id && r.RealEntranceCount == 1)
                .OrderByDescending(r => distances.TryGetValue(r.Id, out int d) ? d : -1)
                .ThenByDescending(r => (r.Bounds.center - spawn.Bounds.center).sqrMagnitude)
                .ToList();

            DungeonRoom boss = deadEnds.Count > 0
                ? deadEnds[0]
                : data.Rooms.Where(r => r.Id != spawn.Id).OrderBy(r => r.RealEntranceCount).LastOrDefault();

            if (boss != null)
            {
                boss.Role = RoomRole.Boss;
                data.BossRoom = boss;

                if (adjacency.TryGetValue(boss.Id, out var bossNeighbors) && bossNeighbors.Count > 0)
                {
                    int preBossId = bossNeighbors
                        .OrderBy(id => distances.TryGetValue(id, out int d) ? d : int.MaxValue)
                        .First();

                    DungeonRoom preBoss = data.Rooms.FirstOrDefault(r => r.Id == preBossId);
                    if (preBoss != null && preBoss.Id != spawn.Id)
                    {
                        data.PreBossRoom = preBoss;
                    }
                }
            }

            // 4. Extraction: ak je mapa príliš malá (menej než 6 miestností), extrakčný bod negenerujeme
            const int minRoomsForExtraction = 6;
            if (data.Rooms.Count < minRoomsForExtraction)
                return;

            var validExtractionDeadEnds = deadEnds
                .Where(r => r != boss && r != data.PreBossRoom && IsFarEnoughFromSpawn(r))
                .ToList();

            int assignedExtractions = 0;
            for (int i = 0; i < validExtractionDeadEnds.Count && assignedExtractions < 2; i++)
            {
                validExtractionDeadEnds[i].Role = RoomRole.Extraction;
                assignedExtractions++;
            }

            // Záložný plán: ak na väčšom seede neostala žiadna slepá ulička s odstupom >= 2,
            // pridelíme najvzdialenejšiu bežnú miestnosť (stále mimo okolia Spawnu), aby sa dalo vždy uniknúť
            if (assignedExtractions == 0)
            {
                var fallbackRoom = data.Rooms
                    .Where(r => r != boss && r != data.PreBossRoom && IsFarEnoughFromSpawn(r))
                    .OrderByDescending(r => distances[r.Id])
                    .FirstOrDefault();

                if (fallbackRoom != null)
                {
                    fallbackRoom.Role = RoomRole.Extraction;
                }
            }
        }
    }
}