using UnityEngine;
using Ataraxia.Generation;

public class BspVisualizer : MonoBehaviour
{
    [SerializeField] private GenerationConfig config = new();
    [SerializeField] private bool showPartitions = false;

    private DungeonData _dungeon;
    private readonly DungeonGenerator _generator = new();

    private void OnValidate() => GeneratePreview();
    private void Start() => GeneratePreview();

    [ContextMenu("Vygenerovať znova")]
    public void GeneratePreview()
    {
        config ??= new GenerationConfig();
        _dungeon = _generator.Generate(config);
    }

    private void OnDrawGizmos()
    {
        if (_dungeon == null) return;

        // 1. Vykreslenie 2D mriežky podlahy a stien
        for (int x = 0; x < _dungeon.Width; x++)
        {
            for (int y = 0; y < _dungeon.Height; y++)
            {
                TileType tile = _dungeon.Grid[x, y];
                if (tile == TileType.Empty) continue;

                Gizmos.color = tile == TileType.Floor
                    ? new Color(0.12f, 0.75f, 0.7f, 0.35f)   // Tyrkysová podlaha
                    : new Color(0.95f, 0.2f, 0.55f, 0.85f);  // Neónová ružová stena

                Gizmos.DrawCube(new Vector3(x + 0.5f, y + 0.5f, 0f), Vector3.one * 0.96f);
            }
        }

        // 2. Zvýraznenie rolí miestností (Spawn = žltá, Boss = červená, Extrakcia = modrá)
        foreach (var room in _dungeon.Rooms)
        {
            if (room.Role == RoomRole.Normal) continue;

            Gizmos.color = room.Role switch
            {
                RoomRole.Spawn => new Color(1f, 0.85f, 0.1f, 0.55f),
                RoomRole.Boss => new Color(1f, 0.15f, 0.15f, 0.55f),
                _ => new Color(0.2f, 0.6f, 1f, 0.45f)
            };

            Gizmos.DrawCube(
                new Vector3(room.Bounds.center.x, room.Bounds.center.y, 0f),
                new Vector3(room.Bounds.width, room.Bounds.height, 0f)
            );
        }

        // 3. Zvýraznenie oddelených vchodov bielou mriežkou
        Gizmos.color = Color.white;
        foreach (var room in _dungeon.Rooms)
        {
            foreach (var entrance in room.RealEntrances)
            {
                Gizmos.DrawWireCube(
                    new Vector3(entrance.center.x, entrance.center.y, 0f),
                    new Vector3(entrance.width, entrance.height, 0f)
                );
            }
        }

        // 4. Voliteľné BSP regióny
        if (showPartitions)
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
            foreach (var leaf in _dungeon.Leaves)
            {
                Gizmos.DrawWireCube(
                    new Vector3(leaf.Area.center.x, leaf.Area.center.y, 0f),
                    new Vector3(leaf.Area.width, leaf.Area.height, 0f)
                );
            }
        }
    }
}