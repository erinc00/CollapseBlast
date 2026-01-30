using UnityEngine;

namespace CollapseBlast
{
    // This is the visual object for one tile.
    // It holds the sprite and it scales it to match the board cell size.
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class BlockView : MonoBehaviour
    {
        // Index in the board array
        public int idx;

        // True when this tile is moving (falling or shuffle)
        [HideInInspector]
        public bool isMoving;

        private SpriteRenderer sr;
        private BoxCollider2D col;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<BoxCollider2D>();
        }

        // Set sprite and fit it into the cell size (world units)
        public void SetSprite(Sprite sprite, float cellSize)
        {
            sr.sprite = sprite;

            if (sprite == null)
            {
                return;
            }

            Vector3 size = sprite.bounds.size; // world size
            float maxSide = Mathf.Max(size.x, size.y);

            if (maxSide < 0.0001f)
            {
                return;
            }

            // Fit to cell. We used a small multiplier to avoid tiny gaps.
            float scale = (cellSize * 1.14f) / maxSide;
            transform.localScale = new Vector3(scale, scale, 1f);

            // Collider matches sprite bounds
            col.size = size;
            col.offset = Vector2.zero;
        }
    }
}
