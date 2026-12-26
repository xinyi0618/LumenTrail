using UnityEngine;

namespace LumenTrail
{
    /// <summary>道具类型。</summary>
    public enum PickupKind
    {
        Heart,       // 回血
        JumpBoots,   // 临时多一段跳
        Shield,      // 短暂无敌
        Magnet,      // 自动吸取光屑与灯芯
        Feather,     // 缓降，免疫坠落伤害
        Hourglass,   // 敌人与机关减速
        Lucky,       // 幸运方块：随机开出其他道具
        LifeLamp,    // 生命灯：回满生命并提升 1 格上限（任务书要求的道具）
        DashCrystal  // 冲刺水晶：本关空中冲刺次数 +1（任务书要求的道具）
    }

    /// <summary>
    /// 可拾取道具。
    /// 限时类（跳跃鞋 / 护盾 / 磁铁 / 护符 / 沙漏）会在 HUD 显示剩余时间。
    /// 幸运方块拾取后随机开出一种奖励。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Pickup : MonoBehaviour
    {
        public PickupKind kind = PickupKind.Heart;

        [Tooltip("回血数量 / 增加跳跃次数")]
        public int amount = 1;

        [Tooltip("持续时间（秒），回血类设为 0 表示立即生效")]
        public float duration = 0f;

        SpriteRenderer sr;
        Vector3 home;
        float phase;
        float t;
        bool taken;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            // 关卡里的拾取物贴图是编辑期烘焙的引用；进入关卡（单人 / 局域网双人）时重新按当前热更层取图，
            // 否则本地玩家与远端玩家会看到旧版默认的羽毛/幸运方块。没有热更时 Art.Get 仍返回原素材。
            if (sr != null)
            {
                var themed = Art.Get(SpriteName(kind));
                if (themed != null) sr.sprite = themed;
            }
            LumenFx.ApplyPulse(sr);
            home = transform.position;
            phase = Random.Range(0f, 6.28f);
        }

        void Update()
        {
            if (taken) return;

            t += Time.deltaTime;

            // 幸运方块：原地缓慢旋转 + 更夸张的浮动
            if (kind == PickupKind.Lucky)
            {
                transform.position = home + new Vector3(0f, Mathf.Sin(t * 2.2f + phase) * 0.22f, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, t * 45f);   // 45°/秒自转
            }
            else
            {
                transform.position = home + new Vector3(0f, Mathf.Sin(t * 2.6f + phase) * 0.15f, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f + phase) * 8f);
            }

            // 呼吸光效
            if (sr != null)
            {
                var pulse = 0.85f + Mathf.Sin(t * 4f) * 0.15f;

                switch (kind)
                {
                    case PickupKind.Heart:
                        sr.color = new Color(1f, 0.55f * pulse, 0.58f * pulse, 1f);
                        break;
                    case PickupKind.JumpBoots:
                        sr.color = new Color(0.55f * pulse, 1f, 0.72f * pulse, 1f);
                        break;
                    case PickupKind.Shield:
                        sr.color = new Color(0.62f * pulse, 0.86f * pulse, 1f, 1f);
                        break;
                    case PickupKind.Magnet:
                        sr.color = new Color(1f, 0.88f * pulse, 0.42f * pulse, 1f);
                        break;
                    case PickupKind.Feather:
                        sr.color = new Color(1f, 1f, 1f, 0.92f + Mathf.Sin(t * 3f) * 0.08f);
                        break;
                    case PickupKind.Hourglass:
                        sr.color = new Color(1f, 0.86f * pulse, 0.55f * pulse, 1f);
                        break;
        case PickupKind.Lucky:
            // 幸运方块：颜色在 6 种间循环，营造「随机」感
            // 应用热更皮肤时保持主题原色（圣诞红绿礼盒 / 跨年蓝紫礼盒 / 新春朱红福盒），不再用彩虹色染花。
            sr.color = HotUpdateRuntime.GetSprite("pickup_lucky") != null ? Color.white : RainbowColor(t * 0.6f);
            break;

                    case PickupKind.LifeLamp:
                        sr.color = new Color(1f, 0.90f * pulse, 0.55f * pulse, 1f);
                        break;

                    case PickupKind.DashCrystal:
                        sr.color = new Color(0.55f * pulse, 0.92f * pulse, 1f, 1f);
                        break;
                }
            }
        }

        /// <summary>彩虹循环色（用于幸运方块）。</summary>
        static Color RainbowColor(float h)
        {
            var c = Color.HSVToRGB(Mathf.Repeat(h, 1f), 0.35f, 1f);
            return new Color(c.r, c.g, c.b, 1f);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            if (taken) return;

            var hero = c.GetComponent<HeroController>();
            if (hero == null) return;
            if (GameManager.Instance == null) return;

            taken = true;

            var gm = GameManager.Instance;
            ApplyEffect(kind, gm, hero);

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Collect(transform.position, EffectColor(kind));
                fx.Ring(transform.position);
            }

            gameObject.SetActive(false);
            Destroy(gameObject, 0.6f);
        }

        /// <summary>应用道具效果（幸运方块会递归调用）。</summary>
        void ApplyEffect(PickupKind k, GameManager gm, HeroController hero)
        {
            // 收集图鉴 & 成就统计（幸运方块开出的奖励道具也算解锁）
            CodexCatalog.DiscoverPickup(k);
            if (k == PickupKind.Lucky) Account.AddInt("Stat.Lucky", 1);

            switch (k)
            {
                case PickupKind.Heart:
                    gm.Heal(amount);
                    gm.Toast("生命 +" + amount);
                    Sound.Play("wick");
                    break;

                case PickupKind.JumpBoots:
                    hero.AddTemporaryJump(amount, duration);
                    gm.Toast("跳跃鞋！额外跳跃 +" + amount + "（" + duration.ToString("0") + " 秒）");
                    Sound.Play("doublejump");
                    break;

                case PickupKind.Shield:
                    gm.GrantShield(duration);
                    gm.Toast("护盾 " + duration.ToString("0") + " 秒");
                    Sound.Play("checkpoint");
                    break;

                case PickupKind.Magnet:
                    gm.GrantMagnet(duration);
                    gm.Toast("光之磁铁！自动吸取光屑（" + duration.ToString("0") + " 秒）");
                    Sound.Play("dust");
                    break;

                case PickupKind.Feather:
                    hero.GrantFeather(duration);
                    gm.Toast("缓冲护符！缓降且免疫坠落（" + duration.ToString("0") + " 秒）");
                    Sound.Play("doublejump");
                    break;

                case PickupKind.Hourglass:
                    EnemyContact.GrantGlobalSlow(0.5f, duration);
                    gm.Toast("时光沙漏！敌人减速 50%（" + duration.ToString("0") + " 秒）");
                    Sound.Play("ui");
                    break;

                case PickupKind.Lucky:
                    RollLucky(gm, hero);
                    break;

                case PickupKind.LifeLamp:
                {
                    var before = gm.MaxHearts;
                    gm.HealFull();          // 先回满
                    gm.Heal(1);             // 满血状态下再吃 → 生命上限 +1（内部有 8 格硬上限）
                    var up = gm.MaxHearts - before;
                    gm.Toast(up > 0 ? "生命灯！生命回满，上限 +" + up : "生命灯！生命回满");
                    Sound.Play("wick");
                    break;
                }

                case PickupKind.DashCrystal:
                    hero.AddAirDash(amount);
                    gm.Toast("冲刺水晶！空中冲刺 +" + hero.BonusAirDashes + "（本关有效）");
                    Sound.Play("dash");
                    break;
            }
        }

        /// <summary>
        /// 测试钩子：>= 0 时强制幸运方块开出指定奖励（-1 = 正常随机）。
        /// 仅供自动化测试使用，正常游戏不会设置。
        /// </summary>
        public static int ForceLuckyIndex = -1;

        /// <summary>幸运方块：先播开箱动画，动画结束后再应用奖励。</summary>
        void RollLucky(GameManager gm, HeroController hero)
        {
            // 奖励池：权重越高越常见
            var pool = new[]
            {
                new { kind = PickupKind.Heart,     weight = 30, amount = 1, dur = 0f  },
                new { kind = PickupKind.JumpBoots, weight = 22, amount = 1, dur = 20f },
                new { kind = PickupKind.Shield,    weight = 15, amount = 1, dur = 12f },
                new { kind = PickupKind.Magnet,    weight = 15, amount = 1, dur = 15f },
                new { kind = PickupKind.Feather,   weight = 10, amount = 1, dur = 12f },
                new { kind = PickupKind.Hourglass, weight = 8,  amount = 1, dur = 10f },
            };

            var total = 0;
            foreach (var p in pool) total += p.weight;

            var roll = Random.Range(0, total);
            if (ForceLuckyIndex >= 0 && ForceLuckyIndex < pool.Length)
                roll = 0;
            var acc = 0;

            var picked = PickupKind.Heart;
            var pickedAmount = 1;
            var pickedDur = 0f;
            var pickedIndex = 0;

            for (var i = 0; i < pool.Length; i++)
            {
                var p = pool[i];
                acc += p.weight;
                if (roll < acc)
                {
                    picked = p.kind;
                    pickedAmount = p.amount;
                    pickedDur = p.dur;
                    pickedIndex = i;
                    break;
                }
            }

            // 测试钩子：直接跳到指定奖励
            if (ForceLuckyIndex >= 0 && ForceLuckyIndex < pool.Length)
            {
                picked = pool[ForceLuckyIndex].kind;
                pickedAmount = pool[ForceLuckyIndex].amount;
                pickedDur = pool[ForceLuckyIndex].dur;
            }

            // 关键修复：把抽中的 amount / duration 写回组件字段再应用。
            // 以前这里只传了 kind，而 ApplyEffect 读的是组件自己的 duration（幸运方块恒为 0），
            // 导致除红心外的所有道具「抽到了但没有任何效果」。
            var pos = transform.position;
            var amountLocal = pickedAmount;
            var durLocal = pickedDur;
            var kindLocal = picked;

            // 先播开箱动画，结束后再发放奖励
            LuckyReveal.Show(picked, pos, () =>
            {
                amount = amountLocal;
                duration = durLocal;
                if (gm != null && hero != null)
                    ApplyEffect(kindLocal, gm, hero);
            });
        }

        public static string DisplayName(PickupKind k)
        {
            switch (k)
            {
                case PickupKind.Heart: return "回血红心";
                case PickupKind.JumpBoots: return "跳跃鞋";
                case PickupKind.Shield: return "护盾";
                case PickupKind.Magnet: return "光之磁铁";
                case PickupKind.Feather: return "缓冲护符";
                case PickupKind.Hourglass: return "时光沙漏";
                case PickupKind.Lucky: return "幸运方块";
                case PickupKind.LifeLamp: return "生命灯";
                case PickupKind.DashCrystal: return "冲刺水晶";
                default: return "道具";
            }
        }

        public static Color EffectColor(PickupKind k)
        {
            switch (k)
            {
                case PickupKind.Heart: return new Color(1f, 0.5f, 0.55f);
                case PickupKind.JumpBoots: return new Color(0.5f, 1f, 0.7f);
                case PickupKind.Shield: return new Color(0.6f, 0.9f, 1f);
                case PickupKind.Magnet: return new Color(1f, 0.85f, 0.4f);
                case PickupKind.Feather: return new Color(0.95f, 0.98f, 1f);
                case PickupKind.Hourglass: return new Color(1f, 0.75f, 0.35f);
                case PickupKind.Lucky: return new Color(1f, 0.95f, 0.6f);
                case PickupKind.LifeLamp: return new Color(1f, 0.82f, 0.42f);
                case PickupKind.DashCrystal: return new Color(0.45f, 0.9f, 1f);
                default: return Color.white;
            }
        }

        /// <summary>按类型返回精灵名。</summary>
        public static string SpriteName(PickupKind k)
        {
            switch (k)
            {
                case PickupKind.Heart: return "pickup_heart";
                case PickupKind.JumpBoots: return "pickup_boots";
                case PickupKind.Shield: return "pickup_shield";
                case PickupKind.Magnet: return "pickup_magnet";
                case PickupKind.Feather: return "pickup_feather";
                case PickupKind.Hourglass: return "pickup_hourglass";
                case PickupKind.Lucky: return "pickup_lucky";
                case PickupKind.LifeLamp: return "pickup_liflamp";
                case PickupKind.DashCrystal: return "pickup_dashcrystal";
                default: return "pickup_heart";
            }
        }
    }
}
