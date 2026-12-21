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

        /// <summary>
        /// 请求暂停熔岩。返回是否真的开始了这次暂停。
        /// ignoreCooldown 供单人同步锁使用：单人每次重新踩下都应能暂停 8 秒，不受双人冷却限制。
        /// </summary>
        public bool SetPaused(bool wantPause, bool ignoreCooldown = false)
        {
            if (lava == null || !wantPause) return false;

            // 已经在暂停中：不叠加、不重置已有的 8 秒
            if (pauseRemaining > 0f) return false;
            if (!ignoreCooldown && cooldownRemaining > 0f) return false;

            pauseRemaining = pauseTime;
            cooldownRemaining = pauseTime + cooldown;
            lava.riseSpeed = 0f;
            return true;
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
