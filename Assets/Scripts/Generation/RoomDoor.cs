using UnityEngine;

namespace Ataraxia.Generation
{
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class RoomDoor : MonoBehaviour
    {
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Sprite closedSprite;

        private SpriteRenderer _spriteRenderer;
        private BoxCollider2D _blockingCollider;

        public bool IsLocked { get; private set; }

        private void Awake()
        {
            _spriteRenderer = GetComponent<SpriteRenderer>();
            _blockingCollider = GetComponent<BoxCollider2D>();
        }

        public void Initialize(Sprite open, Sprite closed, bool startLocked = false)
        {
            openSprite = open;
            closedSprite = closed;
            SetLocked(startLocked);
        }

        public void SetLocked(bool locked)
        {
            IsLocked = locked;

            if (_blockingCollider != null)
                _blockingCollider.enabled = locked;

            if (_spriteRenderer != null)
                _spriteRenderer.sprite = locked ? closedSprite : openSprite;
        }
    }
}