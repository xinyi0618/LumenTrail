using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 压力板：铁球压上或玩家站上去时触发，用来开门 / 升起平台。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class PressurePlate : MonoBehaviour
    {
        [Header("触发")]
        public bool needsIronBall = false;
        public float requiredHoldTime = 0f;

        [Header("联动")]
        public KeyDoor targetDoor;
        public MovingPlatform targetPlatform;

        SpriteRenderer sr;
        bool pressed;
        float holdTimer;
        Vector3 basePos;

        void Awake()
        {
            // 压力板视觉是子物体 Visual（避免整体缩放把触发器也放大），找不到就退回自身
            sr = GetComponentInChildren<SpriteRenderer>();
            basePos = transform.position;
        }

        void OnTriggerEnter2D(Collider2D c) { TryHero(c); }
        void OnTriggerStay2D(Collider2D c) { TryHero(c); }

        void TryHero(Collider2D c)
        {
            if (c == null) return;
            if (c.GetComponent<HeroController>() == null) return;
            PressByPlayer();
        }

        void Update()
        {
            if (!pressed) return;

            if (requiredHoldTime > 0f && holdTimer > 0f)
            {
                holdTimer -= Time.deltaTime;
                if (holdTimer <= 0f) Activate();
            }

            // 视觉：下沉
            if (sr != null)
            {
                var k = pressed ? 0.12f : 0f;
                transform.position = Vector3.Lerp(transform.position, basePos + Vector3.down * k, Time.deltaTime * 10f);
            }
        }

        public void Press(IronBall ball)
        {
            if (pressed) return;
            if (requiredHoldTime > 0f) { pressed = true; holdTimer = requiredHoldTime; return; }
            Activate();
        }

        public void PressByPlayer()
        {
            if (pressed) return;
            if (needsIronBall) return;
            Activate();
        }

        void Activate()
        {
            if (pressed && requiredHoldTime <= 0f) { }
            pressed = true;

            if (targetDoor != null) targetDoor.ForceOpen();
            if (targetPlatform != null) targetPlatform.StartMoving();

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(transform.position + Vector3.up * 0.3f, new Color(1f, 0.9f, 0.5f));

            Sound.Play("door");

            if (sr != null) sr.color = new Color(0.6f, 1f, 0.6f, 1f);
        }

        public bool IsPressed { get { return pressed; } }
    }
}
