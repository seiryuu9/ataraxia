using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Ataraxia.Generation
{
    public class DungeonTilemapRenderer : MonoBehaviour
    {
        [Header("Konfigurácia generátora")]
        [SerializeField] private GenerationConfig config = new();

        [Header("Cieľové Tilemap vrstvy")]
        [SerializeField] private Tilemap floorTilemap;
        [SerializeField] private Tilemap wallTilemap;

        [Header("Bežné dlaždice komplexu")]
        [SerializeField] private TileBase[] floorTiles;
        [SerializeField] private TileBase wallTile;

        [Header("Dlaždice pre predsieň pred Bossom (Cyan-Pink)")]
        [SerializeField] private TileBase[] preBossFloorTiles;
        [SerializeField] private TileBase preBossWallTile;

        [Header("Dvere na vchodoch miestností")]
        [SerializeField] private RoomDoor doorPrefab;
        [SerializeField] private Sprite normalDoorOpen;
        [SerializeField] private Sprite normalDoorClosed;
        [SerializeField] private Sprite bossEntranceSprite;
        [SerializeField] private Transform doorsContainer;

        public DungeonData CurrentDungeon { get; private set; }
        public List<RoomDoor> SpawnedDoors { get; } = new();

        private readonly DungeonGenerator _generator = new();

        private void Start()
        {
            GenerateAndRender();
        }

        [ContextMenu("Vygenerovať a vykresliť mapu")]
        public void GenerateAndRender()
        {
            if (floorTilemap == null || wallTilemap == null)
            {
                Debug.LogWarning("DungeonTilemapRenderer: Priraď FloorTilemap aj WallTilemap v Inspectore.");
                return;
            }

            config ??= new GenerationConfig();
            CurrentDungeon = _generator.Generate(config);
            RenderDungeon(CurrentDungeon);
        }

        public void RenderDungeon(DungeonData data)
        {
            floorTilemap.ClearAllTiles();
            wallTilemap.ClearAllTiles();
            ClearSpawnedDoors();

            // Oblasť miestnosti pred Bossom rozšírená o 1 políčko na obvodové steny
            RectInt preBossZone = default;
            bool hasPreBoss = data.PreBossRoom != null;
            if (hasPreBoss)
            {
                RectInt b = data.PreBossRoom.Bounds;
                preBossZone = new RectInt(b.xMin - 1, b.yMin - 1, b.width + 2, b.height + 2);
            }

            for (int x = 0; x < data.Width; x++)
            {
                for (int y = 0; y < data.Height; y++)
                {
                    TileType type = data.Grid[x, y];
                    if (type == TileType.Empty) continue;

                    Vector3Int cellPos = new Vector3Int(x, y, 0);
                    bool isPreBossCell = hasPreBoss && preBossZone.Contains(new Vector2Int(x, y));

                    if (type == TileType.Floor)
                    {
                        TileBase[] palette = (isPreBossCell && preBossFloorTiles != null && preBossFloorTiles.Length > 0)
                            ? preBossFloorTiles
                            : floorTiles;

                        TileBase tile = PickDeterministicTile(palette, x, y, config.seed);
                        if (tile != null)
                            floorTilemap.SetTile(cellPos, tile);
                    }
                    else if (type == TileType.Wall)
                    {
                        TileBase chosenWall = (isPreBossCell && preBossWallTile != null) ? preBossWallTile : wallTile;
                        if (chosenWall != null)
                            wallTilemap.SetTile(cellPos, chosenWall);
                    }
                }
            }

            SpawnRoomDoors(data);
        }

        private void SpawnRoomDoors(DungeonData data)
        {
            if (doorPrefab == null) return;

            Transform parent = doorsContainer != null ? doorsContainer : transform;
            var placedPositions = new HashSet<Vector2Int>();

            // Spracujeme BossRoom ako prvú, aby jej špeciálny portálový vchod mal vždy prednosť
            var orderedRooms = data.Rooms
                .OrderByDescending(r => r.Role == RoomRole.Boss)
                .ToList();

            foreach (var room in orderedRooms)
            {
                bool isBossRoom = room.Role == RoomRole.Boss;

                foreach (var entrance in room.RealEntrances)
                {
                    Vector2Int key = new Vector2Int(Mathf.RoundToInt(entrance.center.x * 10), Mathf.RoundToInt(entrance.center.y * 10));
                    if (!placedPositions.Add(key))
                        continue;

                    Vector3 worldPos = new Vector3(entrance.center.x, entrance.center.y, 0f);
                    Quaternion rotation = entrance.height > entrance.width
                        ? Quaternion.Euler(0f, 0f, 90f)
                        : Quaternion.identity;

                    RoomDoor door = Instantiate(doorPrefab, worldPos, rotation, parent);
                    door.name = isBossRoom ? $"BossEntrance_Room_{room.Id}" : $"Door_Room_{room.Id}";

                    if (isBossRoom && bossEntranceSprite != null)
                        door.Initialize(bossEntranceSprite, normalDoorClosed != null ? normalDoorClosed : bossEntranceSprite, false);
                    else
                        door.Initialize(normalDoorOpen, normalDoorClosed, false);

                    SpawnedDoors.Add(door);
                }
            }
        }

        private void ClearSpawnedDoors()
        {
            for (int i = SpawnedDoors.Count - 1; i >= 0; i--)
            {
                if (SpawnedDoors[i] != null)
                {
                    if (Application.isPlaying)
                        Destroy(SpawnedDoors[i].gameObject);
                    else
                        DestroyImmediate(SpawnedDoors[i].gameObject);
                }
            }
            SpawnedDoors.Clear();
        }

        private static TileBase PickDeterministicTile(TileBase[] tiles, int x, int y, int seed)
        {
            if (tiles == null || tiles.Length == 0) return null;
            if (tiles.Length == 1) return tiles[0];

            int hash = Mathf.Abs((x * 73856093) ^ (y * 19349663) ^ (seed * 83492791));
            return tiles[hash % tiles.Length];
        }
    }
}