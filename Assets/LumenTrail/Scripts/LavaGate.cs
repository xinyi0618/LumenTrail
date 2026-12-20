using UnityEngine;

namespace LumenTrail
{
    public class LavaGate : MonoBehaviour
    {
        public RisingLava lava;
        public float pauseTime = 8f;
        public float cooldown = 6f;

        float pauseRemaining;
        float cooldownRemaining;
        float baseRiseSpeed;
        bool hasBase;

        public bool IsPaused { get { return pauseRemaining > 0f; } }

        void Start()
        {
            if (lava == null) lava = FindObjectOfType<RisingLava>();
            if (lava != null) { baseRiseSpeed = lava.riseSpeed; hasBase = true; }
        }

        public void SetPaused(bool wantPause)
        {
            if (lava == null) return;

            if (wantPause)
            {
                if (cooldownRemaining > 0f || pauseRemaining > 0f) return;
                pauseRemaining = pauseTime;
                cooldownRemaining = pauseTime + cooldown;
                lava.riseSpeed = 0f;
            }
        }

        void Update()
        {
            if (cooldownRemaining > 0f) cooldownRemaining -= Time.deltaTime;

            if (pauseRemaining > 0f)
            {
                pauseRemaining -= Time.deltaTime;
                if (pauseRemaining <= 0f && hasBase) lava.riseSpeed = baseRiseSpeed;
            }
        }
    }
}
