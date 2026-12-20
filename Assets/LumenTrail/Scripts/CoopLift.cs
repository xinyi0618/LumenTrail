using UnityEngine;

namespace LumenTrail
{
    public class CoopLift : MonoBehaviour
    {
        public float lowerY;
        public float upperY;
        public float speed = 2.5f;

        bool powered;
        bool atTop;
        Rigidbody2D body;
        Collider2D col;

        readonly System.Collections.Generic.List<Rigidbody2D> riders =
            new System.Collections.Generic.List<Rigidbody2D>();

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
            }

            col = GetComponent<Collider2D>();
            lowerY = transform.position.y;
            if (upperY <= lowerY) upperY = lowerY + 8f;
        }

        public void SetEnabled(bool on) { powered = on; }

        void FixedUpdate()
        {
            if (!powered || body == null) return;

            var pos = (Vector2)transform.position;
            var targetY = atTop ? lowerY : upperY;
            var next = Vector2.MoveTowards(pos, new Vector2(pos.x, targetY),
                speed * Time.fixedDeltaTime);

            var delta = next - pos;
            if (delta != Vector2.zero)
            {
                body.MovePosition(next);
                MoveRiders(delta);
            }

            if (Mathf.Abs(next.y - targetY) < 0.05f) atTop = !atTop;
        }

        void MoveRiders(Vector2 delta)
        {
            for (var i = riders.Count - 1; i >= 0; i--)
            {
                var rb = riders[i];
                if (rb == null) { riders.RemoveAt(i); continue; }
                if (!IsStandingOn(rb)) { riders.RemoveAt(i); continue; }
                rb.MovePosition(rb.position + delta);
            }
        }

        bool IsStandingOn(Rigidbody2D rb)
        {
            if (col == null) return false;
            var b = col.bounds;
            var p = rb.position;
            var footY = p.y - 0.75f;
            return Mathf.Abs(footY - b.max.y) < 0.65f
                && p.x > b.min.x - 0.35f
                && p.x < b.max.x + 0.35f;
        }

        void OnCollisionEnter2D(Collision2D c) { Register(c); }
        void OnCollisionStay2D(Collision2D c) { Register(c); }

        void Register(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            foreach (var ct in c.contacts)
            {
                if (ct.normal.y < -0.3f)
                {
                    var rb = hero.GetComponent<Rigidbody2D>();
                    if (rb != null && !riders.Contains(rb)) riders.Add(rb);
                    return;
                }
            }
        }

        void OnCollisionExit2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;
            var rb = hero.GetComponent<Rigidbody2D>();
            if (rb != null) riders.Remove(rb);
        }
    }
}
