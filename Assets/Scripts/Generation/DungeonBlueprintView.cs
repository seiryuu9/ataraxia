using UnityEngine;

namespace Ataraxia.Generation
{
    public class DungeonBlueprintView : MonoBehaviour
    {
        [Header("Prepojenie na Tilemap Renderer")]
        [SerializeField] private DungeonTilemapRenderer tilemapRenderer;

        [Header("Farby BSP schémy")]
        [SerializeField] private bool overrideCameraBackground = true;
        [SerializeField] private Color blueprintBackgroundColor = Color.white;
        [SerializeField] private Color bspPartitionColor = new(0.541f, 0.541f, 0.588f, 1f); // #8A8A96
        [SerializeField] private Color corridorColor = new(0.400f, 0.400f, 0.449f, 1f);     // #666672
        [SerializeField] private Color normalRoomColor = new(0.294f, 0.294f, 0.333f, 1f);   // #4B4B55
        [SerializeField] private Color spawnRoomColor = new(0.949f, 0.776f, 0.839f, 1f);    // #F2C6D6
        [SerializeField] private Color extractionRoomColor = new(0.831f, 0.416f, 0.573f, 1f); // #D46A92
        [SerializeField] private Color bossRoomColor = new(0.4f, 0.122f, 0.310f, 1f);       // #8E1F4F

        [Header("Hrúbka čiar")]
        [SerializeField] private float bspLineWidth = 0.22f;
        [SerializeField] private float roomBorderWidth = 0.16f;

        private GameObject _blueprintRoot;
        private Sprite _whitePixelSprite;
        private bool _isVisible;
        private Color _originalBackgroundColor;
        private bool _hasSavedBackgroundColor;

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

        public void SetVisible(bool visible)
        {
            _isVisible = visible;

            if (visible)
            {
                ApplyBlueprintBackground();
            }
            else
            {
                RestoreCameraBackground();
                ClearVisuals();
            }
        }

        private void HandleLayoutGenerated(DungeonData data)
        {
            if (!_isVisible && Application.isPlaying) return;
            BuildBlueprintVisuals(data);
        }

        private void ClearVisuals()
        {
            if (_blueprintRoot == null) return;

            if (Application.isPlaying) Destroy(_blueprintRoot);
            else DestroyImmediate(_blueprintRoot);
        }

        private void ApplyBlueprintBackground()
        {
            if (!overrideCameraBackground) return;

            var cam = Camera.main;
            if (cam == null) return;

            if (!_hasSavedBackgroundColor)
            {
                _originalBackgroundColor = cam.backgroundColor;
                _hasSavedBackgroundColor = true;
            }

            cam.backgroundColor = blueprintBackgroundColor;
        }

        private void RestoreCameraBackground()
        {
            if (!_hasSavedBackgroundColor) return;

            var cam = Camera.main;
            if (cam != null)
                cam.backgroundColor = _originalBackgroundColor;

            _hasSavedBackgroundColor = false;
        }

        private void BuildBlueprintVisuals(DungeonData data)
        {
            if (data == null) return;

            ClearVisuals();

            _blueprintRoot = new GameObject("InGame_BSP_Blueprint");
            _blueprintRoot.transform.SetParent(transform, false);

            EnsureRuntimeResources();

            foreach (var leaf in data.Leaves)
            {
                CreateOutline($"Leaf_{leaf.Area.x}_{leaf.Area.y}", leaf.Area, bspPartitionColor, bspLineWidth, 0);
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

                Color border = Color.Lerp(fill, Color.black, 0.25f);
                CreateFilledRect($"Room_{room.Id}_{room.Role}", room.Bounds, fill, 2);
                CreateOutline($"RoomBorder_{room.Id}", room.Bounds, border, roomBorderWidth, 3);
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
            var root = new GameObject(objName);
            root.transform.SetParent(_blueprintRoot.transform, false);

            float cx = rect.center.x;
            float cy = rect.center.y;

            CreateLineSegment(root.transform, "Bottom", new Vector3(cx, rect.yMin, 0f), new Vector3(rect.width + lineWidth, lineWidth, 1f), color, sortingOrder);
            CreateLineSegment(root.transform, "Top",    new Vector3(cx, rect.yMax, 0f), new Vector3(rect.width + lineWidth, lineWidth, 1f), color, sortingOrder);
            CreateLineSegment(root.transform, "Left",   new Vector3(rect.xMin, cy, 0f), new Vector3(lineWidth, rect.height + lineWidth, 1f), color, sortingOrder);
            CreateLineSegment(root.transform, "Right",  new Vector3(rect.xMax, cy, 0f), new Vector3(lineWidth, rect.height + lineWidth, 1f), color, sortingOrder);
        }

        private void CreateLineSegment(Transform parent, string objName, Vector3 pos, Vector3 scale, Color color, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _whitePixelSprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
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