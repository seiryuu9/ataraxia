using UnityEngine;
using UnityEngine.InputSystem;

namespace Ataraxia.Generation
{
    public class DungeonManager : MonoBehaviour
    {
        [Header("Prepojenia")]
        [SerializeField] private DungeonTilemapRenderer tilemapRenderer;
        [SerializeField] private DungeonBlueprintView blueprintView;
        [SerializeField] private Transform player;

        [Header("Režim a ovládanie")]
        [SerializeField] private bool startInBlueprintMode = true;
        [SerializeField] private Key randomSeedKey = Key.R;
        [SerializeField] private Key deployKey = Key.Space;

        [Header("Nastavenie kamery")]
        [SerializeField] private bool adjustCameraZoom = true;
        [SerializeField] private float blueprintCameraSize = 38f;
        [SerializeField] private float gameplayCameraSize = 7f;
        [SerializeField] private bool lockCameraToRoom = true;
        [SerializeField] private float roomPadding = 1.5f; // priestor okolo stien miestnosti

        private DungeonRoom _currentRoom;
        private float _transitionCooldown;
        private bool _isBlueprintActive;

        public bool IsBlueprintActive => _isBlueprintActive;
        public DungeonData CurrentDungeon => tilemapRenderer != null ? tilemapRenderer.CurrentDungeon : null;

        private void Awake()
        {
            if (tilemapRenderer == null)
                tilemapRenderer = GetComponent<DungeonTilemapRenderer>();

            if (blueprintView == null)
                blueprintView = GetComponent<DungeonBlueprintView>();
        }

        private void Start()
        {
            if (tilemapRenderer == null)
            {
                Debug.LogWarning("DungeonManager: Chýba referencia na DungeonTilemapRenderer.");
                return;
            }

            if (startInBlueprintMode)
                ShowBlueprint();
            else
                EnterDungeon();
        }

        private void Update()
        {
            if (_transitionCooldown > 0f)
                _transitionCooldown -= Time.deltaTime;

            if (!_isBlueprintActive) return;

            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool randomPressed = randomSeedKey != Key.None && keyboard[randomSeedKey].wasPressedThisFrame;
            bool deployPressed = (deployKey != Key.None && keyboard[deployKey].wasPressedThisFrame)
                              || keyboard[Key.Enter].wasPressedThisFrame;

            if (randomPressed)
            {
                GenerateNewSeedLayout();
            }
            else if (deployPressed)
            {
                EnterDungeon();
            }
        }

        public void GenerateNewSeedLayout()
        {
            if (tilemapRenderer == null) return;

            tilemapRenderer.Config.seed = Random.Range(1, 999999);
            tilemapRenderer.GenerateLayoutOnly();
        }

        public void ShowBlueprint()
        {
            _isBlueprintActive = true;

            if (player != null)
                player.gameObject.SetActive(false);

            if (blueprintView != null)
                blueprintView.SetVisible(true);

            if (tilemapRenderer != null)
                tilemapRenderer.GenerateLayoutOnly();

            SetCameraForBlueprint();
        }

        public void EnterDungeon()
        {
            _isBlueprintActive = false;

            if (blueprintView != null)
                blueprintView.SetVisible(false);

            if (tilemapRenderer != null)
            {
                tilemapRenderer.RenderCurrentDungeon();
                SpawnPlayerInStartRoom();
                SetupDoorTransitions();
            }
        }

        private void SpawnPlayerInStartRoom()
        {
            DungeonRoom spawnRoom = CurrentDungeon?.SpawnRoom;
            if (spawnRoom == null) return;

            MoveToRoom(spawnRoom, new Vector3(spawnRoom.Bounds.center.x, spawnRoom.Bounds.center.y, 0f));
        }

        private void SetCameraForBlueprint()
        {
            var cam = Camera.main;
            if (cam == null || !adjustCameraZoom) return;

            cam.orthographicSize = blueprintCameraSize;

            if (tilemapRenderer != null && tilemapRenderer.Config != null)
            {
                float cx = tilemapRenderer.Config.mapWidth * 0.5f;
                float cy = tilemapRenderer.Config.mapHeight * 0.5f;
                cam.transform.position = new Vector3(cx, cy, cam.transform.position.z);
            }
        }

        private void SetupDoorTransitions()
        {
            var data = CurrentDungeon;
            if (data == null || tilemapRenderer == null) return;

            var doors = tilemapRenderer.SpawnedDoors;
            foreach (var door in doors)
            {
                if (door == null) continue;

                door.OnPlayerEnteredDoor -= HandlePlayerEnteredDoor;
                door.OnPlayerEnteredDoor += HandlePlayerEnteredDoor;

                DungeonRoom owner = FindClosestRoom(data, door.transform.position, null);
                DungeonRoom target = FindClosestRoom(data, door.transform.position, owner);

                if (owner != null && target != null)
                {
                    Vector2 dirToCenter = (target.Bounds.center - (Vector2)door.transform.position).normalized;
                    Vector3 spawnPos = new Vector3(
                        target.Bounds.center.x - dirToCenter.x * (Mathf.Min(target.Bounds.width, target.Bounds.height) * 0.25f),
                        target.Bounds.center.y - dirToCenter.y * (Mathf.Min(target.Bounds.width, target.Bounds.height) * 0.25f),
                        0f
                    );

                    door.SetupTransition(owner, target, spawnPos);
                }
            }
        }

        private DungeonRoom FindClosestRoom(DungeonData data, Vector3 pos, DungeonRoom exclude)
        {
            DungeonRoom best = null;
            float bestDist = float.MaxValue;

            foreach (var room in data.Rooms)
            {
                if (room == exclude) continue;
                float dist = (room.Bounds.center - (Vector2)pos).sqrMagnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = room;
                }
            }
            return best;
        }

        private void HandlePlayerEnteredDoor(RoomDoor door)
        {
            if (_transitionCooldown > 0f || door.TargetRoom == null) return;

            _transitionCooldown = 0.25f;
            MoveToRoom(door.TargetRoom, door.TargetSpawnPosition);
        }

        private void MoveToRoom(DungeonRoom room, Vector3 playerSpawnPos)
        {
            _currentRoom = room;

            if (player != null)
            {
                player.position = playerSpawnPos;
                player.gameObject.SetActive(true);
            }

            FocusCameraOnRoom(room);
        }

        private void FocusCameraOnRoom(DungeonRoom room)
        {
            var cam = Camera.main;
            if (cam == null || room == null) return;

            Vector2 center = room.Bounds.center;
            cam.transform.position = new Vector3(center.x, center.y, cam.transform.position.z);

            if (lockCameraToRoom)
            {
                float halfHeight = room.Bounds.height * 0.5f + roomPadding;
                float halfWidth = (room.Bounds.width * 0.5f + roomPadding) / cam.aspect;
                cam.orthographicSize = Mathf.Max(halfHeight, halfWidth);
            }
            else if (adjustCameraZoom)
            {
                cam.orthographicSize = gameplayCameraSize;
            }
        }
    }
}