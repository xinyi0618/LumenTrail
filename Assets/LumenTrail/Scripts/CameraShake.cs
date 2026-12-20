using UnityEngine;

namespace LumenTrail
{
    /// <summary>相机震动：角色死亡、重击时使用。</summary>
    public class CameraShake : MonoBehaviour
    {
        Vector3 basePos;
        float timer;
        float duration;
        float magnitude;

        void Awake()
        {
            basePos = transform.localPosition;
        }

        /// <summary>触发震动。</summary>
        public void Shake(float mag, float dur)
        {
            magnitude = Mathf.Max(magnitude, mag);
            duration = dur;
            timer = dur;
            basePos = transform.localPosition;
        }

        void LateUpdate()
        {
            if (timer <= 0f) return;

            timer -= Time.unscaledDeltaTime;

            if (timer <= 0f)
            {
                transform.localPosition = basePos;
                magnitude = 0f;
                return;
            }

            // 衰减系数：越接近结束震动越弱
            var k = Mathf.Clamp01(timer / Mathf.Max(0.01f, duration));
            var amp = magnitude * k * k;

            var offset = new Vector3(
                Random.Range(-1f, 1f) * amp,
                Random.Range(-1f, 1f) * amp,
                0f);

            transform.localPosition = basePos + offset;
        }
    }
}
