using System;
using UnityEngine;

namespace Ataraxia.Generation
{
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class RoomDoor : MonoBehaviour
    {
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Sprite closedSprite;

        private SpriteRenderer _spriteRenderer;
        private BoxCollider2D _doorCollider;

        public bool IsLocked { get; private set; }
        public DungeonRoom OwnerRoom { get; private set; }
        public DungeonRoom TargetRoom { get; private set; }
        public Vector3 TargetSpawnPosition { get; private set; }

        public event Action<RoomDoor> OnPlayerEnteredDoor;

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _doorCollider = GetComponent<BoxCollider2D>();
        }

        public void Initialize(Sprite open, Sprite closed, bool startLocked = false)
        {
            openSprite = open;
            closedSprite = closed;
            SetLocked(startLocked);
        }

        public void SetupTransition(DungeonRoom owner, DungeonRoom target, Vector3 targetSpawnPos)
        {
            OwnerRoom = owner;
            TargetRoom = target;
            TargetSpawnPosition = targetSpawnPos;
        }

        public void SetLocked(bool locked)
        {
            IsLocked = locked;

            if (_doorCollider != null)
            {
                _doorCollider.enabled = true;
                // Keď sú dvere zamknuté = pevná stena. Keď sú odomknuté = trigger prechod.
                _doorCollider.isTrigger = !locked;
            }

            if (_spriteRenderer != null)
                _spriteRenderer.sprite = locked ? closedSprite : openSprite;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (IsLocked || TargetRoom == null) return;
            if (!other.CompareTag("Player")) return;

            OnPlayerEnteredDoor?.Invoke(this);
        }
    }
}