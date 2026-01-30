using UnityEngine;

namespace CollapseBlast
{
    // This script reads mouse/touch input and sends click to BoardController.
    public class InputController : MonoBehaviour
    {
        public Camera cam;
        public BoardController board;

        void Start()
        {
            if (cam == null)
            {
                cam = Camera.main;
            }
        }

        void Update()
        {
            // only left mouse button for now (touch also works like this in editor)
            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }

            if (cam == null)
            {
                return;
            }

            if (board == null)
            {
                return;
            }

            Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
            Vector2 point = new Vector2(world.x, world.y);

            RaycastHit2D hit = Physics2D.Raycast(point, Vector2.zero);
            if (hit.collider == null)
            {
                return;
            }

            BlockView v = hit.collider.GetComponent<BlockView>();
            if (v == null)
            {
                return;
            }

            board.OnTileClicked(v);
        }
    }
}
