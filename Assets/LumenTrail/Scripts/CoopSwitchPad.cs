using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 合作机关的"开关踏板"：玩家站上去就向 CoopNet 报告状态。
    /// 联机时通过事件同步给另一端，从而支持「两人各踩一块」。
    /// 旧版地上只有一块普通细木板 platform_thin_m，新玩家根本看不出要踩；
    /// 现在运行时替换成显眼的「协作星印」：脚下发光星盘 + 悬浮双环星徽 + 升腾光柱，亮金色待踩、亮青绿色已踩。
    /// 碰撞盒、trigger 触发、switchId、同步逻辑全部不变，只改外观与动画。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CoopSwitchPad : MonoBehaviour
    {
        public int switchId;
        public SpriteRenderer indicator;
        public CoopObjective owner;

        bool occupied;
        Transform sigilRoot, sigilCrestRt, sigilHaloRt, sigilBeamRt;
        SpriteRenderer sigilPad, sigilCrest, sigilHalo, sigilBeam;
        float sigilPhase;

        void Awake()
        {
            if (indicator == null) indicator = GetComponent<SpriteRenderer>();
            BuildSigil();
        }

        SpriteRenderer SigilSprite(string name, Sprite sprite, Vector3 pos, Vector3 scale, int order, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(sigilRoot, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = color; sr.sortingOrder = order;
            return sr;
        }

        void BuildSigil()
        {
            if (indicator == null) return;
            var padSp = Art.Get("coop_sigil_pad"); var crestSp = Art.Get("coop_sigil_crest");
            if (padSp == null || crestSp == null) return;
            indicator.enabled = false; // 旧木板隐藏；不再向玩家传递“这是个能踩的机关”的模糊信号
            var rootGo = new GameObject("CoopSigilBeacon_显眼星印");
            sigilRoot = rootGo.transform;
            // 父级可能带(1.5,1)的缩放，先设世界尺度和位置，再保留世界姿态挂到开关父级。
            sigilRoot.position = transform.position; sigilRoot.rotation = Quaternion.identity; sigilRoot.localScale = Vector3.one;
            sigilRoot.SetParent(transform.parent, true);
            sigilRoot.localPosition = new Vector3(transform.localPosition.x, sigilRoot.localPosition.y, 0f);
            sigilPhase = Mathf.Abs(transform.position.x) * 0.31f + switchId * 0.43f;
            var halo = Art.Get("endless_halo_64");
            if (halo != null)
            {
                // 第一版星印过大且光晕太亮，会挡住角色/平台视野；整体缩到约六成并降透明度，只留清楚的识别轮廓。
                sigilHalo = SigilSprite("SigilHalo", halo, new Vector3(0f, 0.94f, 0f), Vector3.one * 1.02f, 3, new Color(1f, 0.80f, 0.38f, 0.22f));
                sigilHaloRt = sigilHalo.transform;
            }
            var beam = Art.Get("coop_light_pillar");
            if (beam != null)
            {
                sigilBeam = SigilSprite("SigilBeam", beam, new Vector3(0f, 1.66f, 0f), new Vector3(0.78f, 1.72f, 1f), 2, new Color(1f, 0.82f, 0.42f, 0.13f));
                sigilBeamRt = sigilBeam.transform;
            }
            sigilPad = SigilSprite("SigilPad", padSp, new Vector3(0f, -0.02f, 0f), new Vector3(0.82f, 0.72f, 1f), 4, new Color(1f, 1f, 1f, 0.94f));
            sigilCrest = SigilSprite("SigilCrest", crestSp, new Vector3(0f, 0.94f, 0f), new Vector3(0.56f, 0.56f, 1f), 6, new Color(1f, 1f, 1f, 0.93f));
            sigilCrestRt = sigilCrest.transform;
        }

        void Update()
        {
            var on = CoopNet.IsLocalOn(switchId) || CoopNet.IsRemoteOn(switchId);
            on = on || CoopSeal.IsUnlocked; // 本关印记点亮后星印保持青绿，不再退回“未点亮”的暗金
            if (indicator != null)
            {
                indicator.color = on
                    ? new Color(0.45f, 1f, 0.60f, 1f)
                    : new Color(1f, 0.84f, 0.45f, 1f);
            }
            if (sigilRoot == null) return;
            float tt = Time.time + sigilPhase;
            float bob = Mathf.Sin(tt * 2.25f) * 0.055f;
            float breathe = 0.57f + 0.025f * Mathf.Sin(tt * 3.1f);
            sigilCrestRt.localPosition = new Vector3(0f, 0.94f + bob, 0f);
            sigilCrestRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(tt * 1.35f) * 2.4f);
            sigilCrestRt.localScale = new Vector3(breathe, breathe, 1f);
            sigilCrest.color = on ? new Color(0.80f, 1f, 0.94f, 0.98f) : new Color(1f, 1f, 1f, 0.93f);
            sigilPad.color = on ? new Color(0.73f, 1f, 0.90f, 0.98f) : new Color(1f, 1f, 1f, 0.94f);
            if (sigilHalo != null)
            {
                sigilHalo.color = on ? new Color(0.42f, 1f, 0.80f, 0.36f) : new Color(1f, 0.80f, 0.38f, 0.19f + 0.05f * breathe);
                sigilHaloRt.localScale = Vector3.one * (0.98f + 0.09f * Mathf.Sin(tt * 2.6f));
            }
            if (sigilBeam != null)
            {
                sigilBeam.color = on ? new Color(0.50f, 1f, 0.83f, 0.22f) : new Color(1f, 0.82f, 0.42f, 0.11f + 0.03f * breathe);
                sigilBeamRt.localScale = new Vector3(0.76f + 0.07f * breathe, 1.72f, 1f);
            }
        }

        void OnTriggerEnter2D(Collider2D c) { SetOccupied(c, true); }
        void OnTriggerStay2D(Collider2D c) { SetOccupied(c, true); }
        void OnTriggerExit2D(Collider2D c) { SetOccupied(c, false); }

        void SetOccupied(Collider2D c, bool on)
        {
            if (c.GetComponent<HeroController>() == null) return;
            if (occupied == on) return;

            occupied = on;
            CoopNet.SetLocal(switchId, on);
        }
    }
}
