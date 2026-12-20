using UnityEngine;

namespace LumenTrail
{
    public class CoopDoor : MonoBehaviour
    {
        public bool isOpen;

        SpriteRenderer sr;
        Collider2D col;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
            Apply();
        }

        public void SetOpen(bool open)
        {
            if (isOpen == open) return;
            isOpen = open;
            Apply();
        }

        void Apply()
        {
            var s = Art.Get(isOpen ? "door_open" : "door_closed");
            if (sr != null && s != null) sr.sprite = s;
            if (col != null) col.enabled = !isOpen;
        }
    }
}
