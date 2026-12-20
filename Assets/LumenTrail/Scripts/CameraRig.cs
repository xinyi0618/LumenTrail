using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 相机跟随：水平 + 垂直双向跟随，支持垂直边界随时长放宽。
    /// 保证高处的灯塔 / 灯芯能被镜头看到。
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public Transform target;
        public float smooth = 7f;
        public Vector2 offset = new Vector2(2f, 2.4f);
        public float lookAhead = 2.2f;
        public float lookSmooth = 3f;

        [Header("边界")]
        public float minX = -8f, maxX = 50f;
        public float minY = 3f;
        public float maxY = 24f;          // 允许上升到很高
        public bool followVertical = true;

        [Tooltip("垂直跟随的额外延迟，避免小跳时镜头抖动")]
        public float verticalDeadZone = 1.6f;
        public float verticalSmooth = 4.5f;

        HeroController hero;
        float ahead;
        float currentY;
        float shakeT, shakeAmp;
        Vector2 shakeOff;

        void Awake()
        {
            if (target == null)
            {
                hero = FindObjectOfType<HeroController>();
                if (hero != null) target = hero.transform;
            }
            else hero = target.GetComponent<HeroController>();
        }

        void Start()
        {
            if (target == null) return;

            var x = Mathf.Clamp(target.position.x + offset.x, minX, maxX);
            var y = Mathf.Clamp(target.position.y + offset.y, minY, maxY);
            currentY = y;

            transform.position = new Vector3(x, y, transform.position.z);
        }

        public void Shake(float amp, float dur)
        {
            shakeAmp = Mathf.Max(shakeAmp, amp);
            shakeT = Mathf.Max(shakeT, dur);
        }

        /// <summary>动态放宽垂直上限（进入高塔区域时调用）。</summary>
        public void SetVerticalBounds(float min, float max)
        {
            minY = min;
            maxY = max;
        }

        void LateUpdate()
        {
            if (target == null) return;

            // ---- 水平前瞻
            var want = 0f;
            if (hero != null) want = hero.FacingSign * lookAhead * Mathf.Clamp01(hero.Speed01 + 0.35f);
            ahead = Mathf.Lerp(ahead, want, 1f - Mathf.Exp(-lookSmooth * Time.deltaTime));

            var targetX = Mathf.Clamp(target.position.x + offset.x + ahead, minX, maxX);

            // ---- 垂直：带死区，只在明显高于/低于阈值时才移动
            var desiredY = target.position.y + offset.y;

            if (followVertical)
            {
                var dy = desiredY - currentY;

                // 死区：小幅度上下跳动不改镜头
                if (Mathf.Abs(dy) > verticalDeadZone)
                {
                    var delta = dy - Mathf.Sign(dy) * verticalDeadZone;
                    currentY += delta * (1f - Mathf.Exp(-verticalSmooth * Time.deltaTime));
                }

                currentY = Mathf.Clamp(currentY, minY, maxY);
            }
            else
            {
                currentY = Mathf.Clamp(minY, minY, maxY);
            }

            // ---- 屏震
            if (shakeT > 0f)
            {
                shakeT -= Time.deltaTime;
                var k = Mathf.Clamp01(shakeT * 8f);
                shakeOff = new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * shakeAmp * k;
                if (shakeT <= 0f) shakeAmp = 0f;
            }
            else shakeOff = Vector2.zero;

            var targetPos = new Vector3(targetX, currentY, transform.position.z) + (Vector3)shakeOff;
            transform.position = Vector3.Lerp(transform.position, targetPos,
                1f - Mathf.Exp(-smooth * Time.deltaTime));
        }
    }
}
