using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Ataraxia.Generation
{
    [Serializable]
    public struct BossFloorTileSet
    {
        public TileBase topLeft;
        public TileBase topCenter;
        public TileBase topRight;
        public TileBase left;
        public TileBase center;
        public TileBase right;
    }

    public class DungeonTilemapRenderer : MonoBehaviour
    {
        [Header("Konfigurácia generátora")]
        [SerializeField] private GenerationConfig config = new();

        [Header("Cieľové Tilemap vrstvy")]
        [SerializeField] private Tilemap floorTilemap;
        [SerializeField] private Tilemap wallTilemap;

        [Header("Základné dlaždice komplexu")]
        [SerializeField] private TileBase[] floorTiles;
        [SerializeField] private TileBase[] wallTiles;
        [SerializeField] private TileBase doorThresholdTile;
        [SerializeField] private bool includeDoorwayCell = true;

        [Header("Podlaha pre Boss Room (Cyan-Pink)")]
        [SerializeField] private BossFloorTileSet bossFloor;

        [Header("Obchody (3x2) a strešné nápisy (3x1) na severných stenách")]
        [SerializeField] private Sprite[] shopFacades;
        [SerializeField] private Sprite[] roofSigns;
        [Range(0f, 1f)]
        [SerializeField] private float buildingSpawnChance = 0.75f;

        [Header("Dvere a neónové svetlo")]
        [SerializeField] private RoomDoor doorPrefab;
        [SerializeField] private Sprite normalDoorOpen;
        [SerializeField] private Sprite normalDoorClosed;
        [SerializeField] private Sprite doorLightSprite;

        [Header("Dvojdielne dvere pre Boss Room")]
        [SerializeField] private Sprite bossDoorBottomSprite;
        [SerializeField] private Sprite bossDoorTopSprite;

        [Header("Kontajner pre vygenerované objekty")]
        [SerializeField] private Transform detailsContainer;

        public GenerationConfig Config => config;
        public DungeonData CurrentDungeon { get; private set; }
        public bool IsWorldRendered { get; private set; }
        public List<RoomDoor> SpawnedDoors { get; } = new();

        public event Action<DungeonData> OnLayoutGenerated;

        private readonly DungeonGenerator _generator = new();
        private readonly List<GameObject> _spawnedDetails = new();
        private bool _configDirty;

        private void OnValidate()
        {
            if (Application.isPlaying)
            {
                _configDirty = true;
            }
#if UNITY_EDITOR
            else
            {
                UnityEditor.EditorApplication.delayCall += () =>
                {
                    if (this == null) return;
                    if (IsWorldRendered)
                        GenerateAndRender();
                    else
                        GenerateLayoutOnly();
                };
            }
#endif
        }

        private void Update()
        {
            if (!_configDirty) return;
            _configDirty = false;

            if (IsWorldRendered)
                GenerateAndRender();
            else
                GenerateLayoutOnly();
        }

        [ContextMenu("Vygenerovať iba BSP náhľad")]
        public void GenerateLayoutOnly()
        {
            ClearWorldVisuals();

            config ??= new GenerationConfig();
            CurrentDungeon = _generator.Generate(config);
            OnLayoutGenerated?.Invoke(CurrentDungeon);
        }

        public void RenderCurrentDungeon()
        {
            if (CurrentDungeon == null)
                GenerateLayoutOnly();

            RenderDungeon(CurrentDungeon);
        }

        [ContextMenu("Vygenerovať a vykresliť celú mapu")]
        public void GenerateAndRender()
        {
            GenerateLayoutOnly();
            RenderDungeon(CurrentDungeon);
        }

        public void RenderDungeon(DungeonData data)
        {
            if (floorTilemap == null || wallTilemap == null)
            {
                Debug.LogWarning("DungeonTilemapRenderer: Priraď FloorTilemap aj WallTilemap v Inspectore.");
                return;
            }

            ClearWorldVisuals();

            RectInt bossBounds = data.BossRoom != null ? data.BossRoom.Bounds : default;
            bool hasBoss = data.BossRoom != null;

            for (int x = 0; x < data.Width; x++)
            {
                for (int y = 0; y < data.Height; y++)
                {
                    TileType type = data.Grid[x, y];
                    if (type == TileType.Empty) continue;

                    Vector3Int cellPos = new Vector3Int(x, y, 0);

                    if (type == TileType.Floor)
                    {
                        TileBase chosenFloor = (hasBoss && bossBounds.Contains(new Vector2Int(x, y)))
                            ? PickBossFloorTile(data, bossBounds, x, y)
                            : PickDeterministicTile(floorTiles, x, y, config.seed);

                        if (chosenFloor != null)
                            floorTilemap.SetTile(cellPos, chosenFloor);
                    }
                    else if (type == TileType.Wall)
                    {
                        TileBase chosenWall = PickDeterministicTile(wallTiles, x, y, config.seed);
                        if (chosenWall != null)
                            wallTilemap.SetTile(cellPos, chosenWall);
                    }
                }
            }

            PaintDoorThresholds(data);
            SpawnBuildingFacades(data);
            SpawnRoomDoorsAndLights(data);

            IsWorldRendered = true;
        }

        public void ClearWorldVisuals()
        {
            if (floorTilemap != null) floorTilemap.ClearAllTiles();
            if (wallTilemap != null) wallTilemap.ClearAllTiles();

            SpawnedDoors.Clear();
            _spawnedDetails.Clear();

            if (detailsContainer != null && detailsContainer != transform)
            {
                for (int i = detailsContainer.childCount - 1; i >= 0; i--)
                {
                    GameObject child = detailsContainer.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(child);
                    else DestroyImmediate(child);
                }
            }

            IsWorldRendered = false;
        }

        private void PaintDoorThresholds(DungeonData data)
        {
            if (doorThresholdTile == null) return;

            foreach (var room in data.Rooms)
            {
                if (room.Role == RoomRole.Boss) continue;

                foreach (var entrance in room.RealEntrances)
                {
                    Vector2Int inward = Vector2Int.zero;
                    if (entrance.yMin == room.Bounds.yMax) inward = Vector2Int.down;
                    else if (entrance.yMin == room.Bounds.yMin - 1) inward = Vector2Int.up;
                    else if (entrance.xMin == room.Bounds.xMin - 1) inward = Vector2Int.right;
                    else if (entrance.xMin == room.Bounds.xMax) inward = Vector2Int.left;

                    for (int x = entrance.xMin; x < entrance.xMax; x++)
                    {
                        for (int y = entrance.yMin; y < entrance.yMax; y++)
                        {
                            if (includeDoorwayCell && IsFloor(data, x, y))
                                floorTilemap.SetTile(new Vector3Int(x, y, 0), doorThresholdTile);

                            int frontX = x + inward.x;
                            int frontY = y + inward.y;
                            if (inward != Vector2Int.zero && IsFloor(data, frontX, frontY))
                                floorTilemap.SetTile(new Vector3Int(frontX, frontY, 0), doorThresholdTile);
                        }
                    }
                }
            }
        }

        private TileBase PickBossFloorTile(DungeonData data, RectInt b, int x, int y)
        {
            bool isTop = (y == b.yMax - 1) && !IsFloor(data, x, y + 1);
            bool isLeft = (x == b.xMin) && !IsFloor(data, x - 1, y);
            bool isRight = (x == b.xMax - 1) && !IsFloor(data, x + 1, y);

            if (isTop && isLeft && bossFloor.topLeft != null) return bossFloor.topLeft;
            if (isTop && isRight && bossFloor.topRight != null) return bossFloor.topRight;
            if (isTop && bossFloor.topCenter != null) return bossFloor.topCenter;
            if (isLeft && bossFloor.left != null) return bossFloor.left;
            if (isRight && bossFloor.right != null) return bossFloor.right;

            return bossFloor.center;
        }

        private void SpawnBuildingFacades(DungeonData data)
        {
            if (shopFacades == null || shopFacades.Length == 0) return;

            Transform parent = detailsContainer != null ? detailsContainer : transform;
            var rng = new System.Random(config.seed ^ 0x5F3759DF);

            foreach (var room in data.Rooms)
            {
                if (room.Role == RoomRole.Boss) continue;

                int wallY = room.Bounds.yMax;
                if (wallY + 1 >= data.Height) continue;

                int x = room.Bounds.xMin;
                while (x <= room.Bounds.xMax - 3)
                {
                    bool hasShopSpace = HasWallBlock(data, x, wallY, 3, 2) && HasFloorRow(data, x, wallY - 1, 3);

                    if (hasShopSpace && rng.NextDouble() <= buildingSpawnChance)
                    {
                        Sprite shop = shopFacades[rng.Next(shopFacades.Length)];
                        if (shop != null)
                        {
                            float shopH = shop.rect.height / shop.pixelsPerUnit;
                            Vector3 shopPos = new Vector3(x + 1.5f, wallY + shopH * 0.5f, 0f);
                            CreateDetailSprite($"Shop_Room_{room.Id}", shop, shopPos, Quaternion.identity, 2, parent);

                            bool hasSignSpace = HasWallBlock(data, x, wallY + 2, 3, 1);
                            if (hasSignSpace && roofSigns != null && roofSigns.Length > 0)
                            {
                                Sprite sign = roofSigns[rng.Next(roofSigns.Length)];
                                if (sign != null)
                                {
                                    float signH = sign.rect.height / sign.pixelsPerUnit;
                                    Vector3 signPos = new Vector3(x + 1.5f, wallY + shopH + signH * 0.5f, 0f);
                                    CreateDetailSprite($"Sign_Room_{room.Id}", sign, signPos, Quaternion.identity, 2, parent);
                                }
                            }
                        }
                        x += 3;
                    }
                    else
                    {
                        x++;
                    }
                }
            }
        }

        private static bool HasWallBlock(DungeonData data, int startX, int startY, int width, int height)
        {
            if (startY + height > data.Height || startX + width > data.Width) return false;
            for (int dx = 0; dx < width; dx++)
                for (int dy = 0; dy < height; dy++)
                    if (data.Grid[startX + dx, startY + dy] != TileType.Wall)
                        return false;
            return true;
        }

        private static bool HasFloorRow(DungeonData data, int startX, int y, int width)
        {
            if (y < 0 || y >= data.Height || startX + width > data.Width) return false;
            for (int dx = 0; dx < width; dx++)
                if (data.Grid[startX + dx, y] != TileType.Floor)
                    return false;
            return true;
        }

        private void SpawnRoomDoorsAndLights(DungeonData data)
        {
            if (doorPrefab == null) return;

            Transform parent = detailsContainer != null ? detailsContainer : transform;
            var placedPositions = new HashSet<Vector2Int>();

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

                    if (isBossRoom && bossDoorBottomSprite != null)
                    {
                        SpawnTwoPartBossDoor(room, entrance, parent);
                    }
                    else
                    {
                        Vector3 worldPos = new Vector3(entrance.center.x, entrance.center.y, 0f);
                        Quaternion rotation = entrance.height > entrance.width
                            ? Quaternion.Euler(0f, 0f, 90f)
                            : Quaternion.identity;

                        RoomDoor door = Instantiate(doorPrefab, worldPos, rotation, parent);
                        door.name = $"Door_Room_{room.Id}";
                        door.Initialize(normalDoorOpen, normalDoorClosed, false);
                        SpawnedDoors.Add(door);

                        bool isNorthEntrance = entrance.yMin == room.Bounds.yMax;
                        if (isNorthEntrance && doorLightSprite != null)
                        {
                            Vector3 lightPos = new Vector3(entrance.center.x, entrance.yMax + 0.5f, 0f);
                            CreateDetailSprite($"DoorLight_Room_{room.Id}", doorLightSprite, lightPos, Quaternion.identity, 3, parent);
                        }
                    }
                }
            }
        }

        private void SpawnTwoPartBossDoor(DungeonRoom room, RectInt entrance, Transform parent)
        {
            bool isHorizontal = entrance.width >= entrance.height;
            int count = isHorizontal ? entrance.width : entrance.height;
            Quaternion rot = isHorizontal ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f);

            for (int i = 0; i < count; i++)
            {
                Vector3 bottomPos = isHorizontal
                    ? new Vector3(entrance.xMin + i + 0.5f, entrance.yMin + 0.5f, 0f)
                    : new Vector3(entrance.xMin + 0.5f, entrance.yMin + i + 0.5f, 0f);

                bool singleTallSprite = bossDoorTopSprite == null && (bossDoorBottomSprite.rect.height > bossDoorBottomSprite.pixelsPerUnit);
                Vector3 spawnPos = singleTallSprite ? bottomPos + rot * (Vector3.up * 0.5f) : bottomPos;

                RoomDoor door = Instantiate(doorPrefab, spawnPos, rot, parent);
                door.name = $"BossDoor_Bottom_{room.Id}_{i}";
                door.Initialize(bossDoorBottomSprite, normalDoorClosed != null ? normalDoorClosed : bossDoorBottomSprite, false);
                SpawnedDoors.Add(door);

                if (bossDoorTopSprite != null)
                {
                    Vector3 topPos = bottomPos + rot * Vector3.up;
                    CreateDetailSprite($"BossDoor_Top_{room.Id}_{i}", bossDoorTopSprite, topPos, rot, 3, parent);
                }
            }
        }

        private void CreateDetailSprite(string objName, Sprite sprite, Vector3 position, Quaternion rotation, int sortingOrder, Transform parent)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;

            _spawnedDetails.Add(go);
        }

        private static bool IsFloor(DungeonData data, int x, int y)
        {
            if (x < 0 || x >= data.Width || y < 0 || y >= data.Height) return false;
            return data.Grid[x, y] == TileType.Floor;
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