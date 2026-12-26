using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【合作印记】每关一个。只有和队友一起完成本关的合作机关，印记才会点亮，
    /// 灯塔也才会响应（否则 ReachGoal 会拒绝结算并提示）。
    ///
    /// 单人模式：同样的机关对单人也可用（站上去/踩下去即点亮），保证单人仍可通关。
    /// 双人模式：需要两人配合（见各机关的判定条件）。
    /// </summary>
    public class CoopSeal : MonoBehaviour
    {
        public static CoopSeal Instance { get; private set; }

        [Tooltip("本关合作机关的提示文字")]
        public string hint = "";

        [Tooltip("点亮后的提示")]
        public string unlockedText = "合作印记已点亮！灯塔可以激活了";

        public bool unlocked;

        /// <summary>按当前单人或双人模式给出对应的操作说明。</summary>
        public string CurrentHint
        {
            get
            {
                if (!GameManager.TwoPlayerMode)
                {
                    var gm = GameManager.Instance;
                    var idx = gm != null ? gm.levelIndex : LevelCatalog.CurrentIndex;
                    var def = LevelCatalog.CoopFor(idx);
                    if (def != null && !string.IsNullOrEmpty(def.soloHint)) return def.soloHint;
                }
                return hint;
            }
        }

        public static bool IsUnlocked
        {
            get { return Instance != null && Instance.unlocked; }
        }

        void Awake()
        {
            Instance = this;
            // 旧的0.375格小星屑太容易被当成普通环境闪光；现已由每块合作机关上的大型「协作星印」接替提示。
            var oldSpark = transform.Find("SealVis");
            if (oldSpark != null) oldSpark.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>点亮印记（重复调用无效）。</summary>
        public void Unlock()
        {
            if (unlocked) return;
            unlocked = true;

            Debug.Log("[CoopSeal] 点亮 本关=" + (GameManager.Instance != null ? GameManager.Instance.levelIndex : -1));

            if (GameManager.Instance != null)
                GameManager.Instance.Toast(unlockedText);

            Sound.Play("goal");

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(transform.position, new Color(1f, 0.92f, 0.55f));
        }
    }
}
