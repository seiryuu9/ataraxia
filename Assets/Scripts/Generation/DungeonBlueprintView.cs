using UnityEngine;
using UnityEngine.InputSystem;

namespace Ataraxia.Generation
{
    public class DungeonBlueprintView : MonoBehaviour
    {
        [Header("Prepojenie na Tilemap Renderer")]
        [SerializeField] private DungeonTilemapRenderer tilemapRenderer;

        [Header("Ovládanie náhľadu")]
        [SerializeField] private bool startInBlueprintMode = true;
        [SerializeField] private Key randomSeedKey = Key.R;
        [SerializeField] private Key deployKey = Key.Space;

        [Header("Farby BSP schémy")]
        [SerializeField] private Color bspPartitionColor = new(1f, 1f, 1f, 0.25f);
        [SerializeField] private Color corridorColor = new(0.2f, 0.85f, 0.9f, 0.35f);
        [SerializeField] private Color normalRoomColor = new(0.3f, 0.45f, 0.65f, 0.35f);
        [SerializeField] private Color spawnRoomColor = new(0f, 0.95f, 1f, 0.45f);
        [SerializeField] private Color bossRoomColor = new(1f, 0.12f, 0.55f, 0.5f);
        [SerializeField] private Color extractionRoomColor = new(0.2f, 1f, 0.5f, 0.45f);

        private GameObject _blueprintRoot;
        private Sprite _whitePixelSprite;
        private Material _lineMaterial;
        private bool _isBlueprintActive;

        public bool IsBlueprintActive => _isBlueprintActive;

        private void Awake()
        {
            if (tilemapRenderer == null)
                tilemapRenderer = GetComponent<DungeonTilemapRenderer>();
        }

        private void OnEnable()
        {
            if (tilemapRenderer != null)
                tilemapRenderer.OnLayoutGenerated += HandleLayoutGenerated;
        }

        private void OnDisable()
        {
            if (tilemapRenderer != null)
                tilemapRenderer.OnLayoutGenerated -= HandleLayoutGenerated;
        }

        private void Start()
        {
            if (tilemapRenderer == null) return;

            if (startInBlueprintMode)
            {
                _isBlueprintActive = true;
                tilemapRenderer.GenerateLayoutOnly();
            }
            else
            {
                EnterDungeon();
            }
        }

        private void Update()
        {
            if (!_isBlueprintActive) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool randomPressed = randomSeedKey != Key.None && keyboard[randomSeedKey].wasPressedThisFrame;
            bool deployPressed = (deployKey != Key.None && keyboard[deployKey].wasPressedThisFrame)
                              || keyboard[Key.Enter].wasPressedThisFrame;

            if (randomPressed)
            {
                tilemapRenderer.Config.seed = UnityEngine.Random.Range(1, 999999);
                tilemapRenderer.GenerateLayoutOnly();
            }
            else if (deployPressed)
            {
                EnterDungeon();
            }
        }

        private void HandleLayoutGenerated(DungeonData data)
        {
            if (!_isBlueprintActive && Application.isPlaying) return;
            BuildBlueprintVisuals(data);
        }

        public void ShowBlueprint()
        {
            _isBlueprintActive = true;
            if (tilemapRenderer != null)
                tilemapRenderer.GenerateLayoutOnly();
        }

        public void EnterDungeon()
        {
            _isBlueprintActive = false;

            if (_blueprintRoot != null)
            {
                if (Application.isPlaying) Destroy(_blueprintRoot);
                else DestroyImmediate(_blueprintRoot);
            }

            if (tilemapRenderer != null)
                tilemapRenderer.RenderCurrentDungeon();
        }

        private void BuildBlueprintVisuals(DungeonData data)
        {
            if (data == null) return;

            if (_blueprintRoot != null)
            {
                if (Application.isPlaying) Destroy(_blueprintRoot);
                else DestroyImmediate(_blueprintRoot);
            }

            _blueprintRoot = new GameObject("InGame_BSP_Blueprint");
            _blueprintRoot.transform.SetParent(transform, false);

            EnsureRuntimeResources();

            foreach (var leaf in data.Leaves)
            {
                CreateOutline($"Leaf_{leaf.Area.x}_{leaf.Area.y}", leaf.Area, bspPartitionColor, 0.06f, 0);
            }

            foreach (var corridor in data.Corridors)
            {
                CreateFilledRect("Corridor", corridor, corridorColor, 1);
            }

            foreach (var room in data.Rooms)
            {
                Color fill = room.Role switch
                {
                    RoomRole.Spawn => spawnRoomColor,
                    RoomRole.Boss => bossRoomColor,
                    RoomRole.Extraction => extractionRoomColor,
                    _ => normalRoomColor
                };

                Color border = new Color(fill.r, fill.g, fill.b, 0.95f);
                CreateFilledRect($"Room_{room.Id}_{room.Role}", room.Bounds, fill, 2);
                CreateOutline($"RoomBorder_{room.Id}", room.Bounds, border, 0.12f, 3);
            }
        }

        private void CreateFilledRect(string objName, RectInt rect, Color color, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(_blueprintRoot.transform, false);
            go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);
            go.transform.localScale = new Vector3(rect.width, rect.height, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whitePixelSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
        }

        private void CreateOutline(string objName, RectInt rect, Color color, float lineWidth, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(_blueprintRoot.transform, false);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 4;
            lr.startWidth = lineWidth;
            lr.endWidth = lineWidth;
            lr.material = _lineMaterial;
            lr.startColor = color;
            lr.endColor = color;
            lr.sortingOrder = sortingOrder;

            lr.SetPositions(new[]
            {
                new Vector3(rect.xMin, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMin, 0f),
                new Vector3(rect.xMax, rect.yMax, 0f),
                new Vector3(rect.xMin, rect.yMax, 0f)
            });
        }

        private void EnsureRuntimeResources()
        {
            if (_whitePixelSprite == null)
            {
                var tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                _whitePixelSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            }

            if (_lineMaterial == null)
            {
                _lineMaterial = new Material(Shader.Find("Sprites/Default"));
            }
        }

        private void OnDrawGizmos()
        {
            if (tilemapRenderer == null || tilemapRenderer.CurrentDungeon == null) return;

            var data = tilemapRenderer.CurrentDungeon;
            foreach (var leaf in data.Leaves)
            {
                Gizmos.color = bspPartitionColor;
                Gizmos.DrawWireCube(new Vector3(leaf.Area.center.x, leaf.Area.center.y, 0f), new Vector3(leaf.Area.width, leaf.Area.height, 0f));
            }

            foreach (var corridor in data.Corridors)
            {
                Gizmos.color = corridorColor;
                Gizmos.DrawCube(new Vector3(corridor.center.x, corridor.center.y, 0f), new Vector3(corridor.width, corridor.height, 0f));
            }

            foreach (var room in data.Rooms)
            {
                Gizmos.color = room.Role switch
                {
                    RoomRole.Spawn => spawnRoomColor,
                    RoomRole.Boss => bossRoomColor,
                    RoomRole.Extraction => extractionRoomColor,
                    _ => normalRoomColor
                };
                Gizmos.DrawCube(new Vector3(room.Bounds.center.x, room.Bounds.center.y, 0f), new Vector3(room.Bounds.width, room.Bounds.height, 0f));
            }
        }
    }
}