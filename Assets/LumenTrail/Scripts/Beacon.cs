using UnityEngine;

namespace LumenTrail
{
    /// <summary>终点灯塔：玩家抵达即通关。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class Beacon : MonoBehaviour
    {
        public Transform goalPoint;

        SpriteRenderer sr;
        Light beam;
        bool lit;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();

            var go = new GameObject("beam");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 1.4f, 0f);

            beam = go.AddComponent<Light>();
            beam.type = LightType.Point;
            beam.color = new Color(1f, 0.92f, 0.6f);
            beam.range = 9f;
            beam.intensity = 0.4f;

            Apply();
        }

        void Apply()
        {
            if (sr == null) return;
            var s = Art.Get(lit ? "beacon_on" : "beacon_off");
            if (s != null) sr.sprite = s;
        }

        void Update()
        {
            if (!lit && GameManager.Instance != null && GameManager.Instance.IsLevelComplete)
            {
                lit = true;
                Apply();
                if (beam != null) beam.intensity = 4f;
            }

            if (beam != null && lit)
                beam.intensity = 4f + Mathf.Sin(Time.time * 3f) * 0.7f;
        }

        float lastTryTime;

        void OnTriggerEnter2D(Collider2D c)
        {
            if (c.GetComponent<HeroController>() == null) return;
            if (GameManager.Instance == null) return;

            // 节流，避免站在灯塔上不停弹提示
            if (Time.time - lastTryTime < 1.5f) return;
            lastTryTime = Time.time;

            GameManager.Instance.ReachGoal();
        }
    }
}
