using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>图鉴条目（供主菜单「图鉴」页展示）。</summary>
    public class CodexEntry
    {
        public string id;
        public string name;
        public string desc;
        public string sprite;
        public bool unlocked;
        public Color tint = Color.white;
    }

    /// <summary>成就条目（根据账号进度与累计统计动态计算）。</summary>
    public class AchievementInfo
    {
        public string id;
        public string title;
        public string desc;
        public int current;
        public int target;
        public bool unlocked;
        public string ProgressText { get { return unlocked ? "已达成" : Mathf.Min(current, target) + " / " + target; } }
    }

    /// <summary>
    /// 收集图鉴 + 成就目录。
    /// 已发现/累计统计写入 Account（JSON 存档）：
    ///   Codex.Pickup.0..6   拾取过的道具种类
    ///   Codex.Enemy.beetle / moth   击败过的敌人
    ///   Stat.Dust / Stat.Wicks / Stat.Enemies / Stat.Lucky   累计统计
    /// </summary>
    public static class CodexCatalog
    {
        static readonly PickupKind[] Pickups =
        {
            PickupKind.Heart, PickupKind.JumpBoots, PickupKind.Shield, PickupKind.Magnet,
            PickupKind.Feather, PickupKind.Hourglass, PickupKind.Lucky,
            PickupKind.LifeLamp, PickupKind.DashCrystal
        };

        static readonly string[] PickupDescs =
        {
            "回复 1 格生命；满血时会提升生命上限。",
            "额外一段跳跃，持续一段时间。",
            "短暂无敌，可以硬闯尖刺。",
            "自动吸附附近的光屑与灯芯。",
            "缓降，并且坠落不会受伤。",
            "让敌人与机关减速一段时间。",
            "随机开出一种奖励道具。",
            "立刻回满生命，并提升 1 格生命上限。",
            "本关内空中冲刺次数 +1，最多叠加 2 次。"
        };

        static readonly string[] EnemyIds = { "beetle", "moth" };
        static readonly string[] EnemyNames = { "苔甲虫", "灯蛾" };
        static readonly string[] EnemyDescs =
        {
            "地面巡逻的甲虫，踩头可击退，连续两次击倒。",
            "在空中盘旋后俯冲，再回巢休息；趁它休息时通过。"
        };
        static readonly string[] EnemySprites = { "beetle_0", "moth_0" };

        // ---------------- 发现记录

        public static void DiscoverPickup(PickupKind kind)
        {
            if (!Account.IsLoggedIn) return;
            Account.SetInt("Codex.Pickup." + (int)kind, 1);
        }

        public static bool IsPickupDiscovered(PickupKind kind)
        {
            return Account.GetInt("Codex.Pickup." + (int)kind, 0) != 0;
        }

        public static void DiscoverEnemy(string id)
        {
            if (!Account.IsLoggedIn) return;
            Account.SetInt("Codex.Enemy." + id, 1);
        }

        public static bool IsEnemyDiscovered(string id)
        {
            return Account.GetInt("Codex.Enemy." + id, 0) != 0;
        }

        // ---------------- 图鉴列表

        public static List<CodexEntry> Entries()
        {
            var list = new List<CodexEntry>();

            list.Add(new CodexEntry
            {
                id = "dust", name = "光屑", desc = "散落在关卡里的微光，集齐后才能点亮灯塔。",
                sprite = "dust_0", unlocked = true, tint = new Color(1f, 0.9f, 0.55f)
            });
            list.Add(new CodexEntry
            {
                id = "wick", name = "灯芯", desc = "每关三枚，常藏在高处；集齐且满血可得 S 级。",
                sprite = "wick_0", unlocked = true, tint = new Color(1f, 0.86f, 0.5f)
            });

            for (var i = 0; i < Pickups.Length; i++)
            {
                var kind = Pickups[i];
                var found = IsPickupDiscovered(kind);
                list.Add(new CodexEntry
                {
                    id = "pickup_" + (int)kind,
                    name = found ? Pickup.DisplayName(kind) : "？？？",
                    desc = found ? PickupDescs[i] : "尚未拾取，在关卡里找到它就会解锁。",
                    sprite = Pickup.SpriteName(kind),
                    unlocked = found,
                    tint = found ? Color.white : new Color(0.36f, 0.42f, 0.55f, 0.55f)
                });
            }

            for (var i = 0; i < EnemyIds.Length; i++)
            {
                var found = IsEnemyDiscovered(EnemyIds[i]);
                list.Add(new CodexEntry
                {
                    id = "enemy_" + EnemyIds[i],
                    name = found ? EnemyNames[i] : "？？？",
                    desc = found ? EnemyDescs[i] : "尚未遭遇，击败它就会解锁。",
                    sprite = EnemySprites[i],
                    unlocked = found,
                    tint = found ? Color.white : new Color(0.36f, 0.42f, 0.55f, 0.55f)
                });
            }

            var chars = CharacterCatalog.All();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                var found = CharacterCatalog.IsUnlocked(i);
                list.Add(new CodexEntry
                {
                    id = "char_" + c.id,
                    name = found ? c.displayName + " · " + c.title : "？？？",
                    desc = found ? c.description : CharacterCatalog.UnlockHint(i),
                    sprite = c.SpritePrefix + "idle_0",
                    unlocked = found,
                    tint = found ? Color.white : new Color(0.36f, 0.42f, 0.55f, 0.55f)
                });
            }

            return list;
        }

        public static int UnlockedEntryCount(out int total)
        {
            var list = Entries();
            total = list.Count;
            var n = 0;
            foreach (var e in list) if (e.unlocked) n++;
            return n;
        }

        // ---------------- 成就

        static int CountGradeAtLeast(int grade)
        {
            var n = 0;
            for (var i = 0; i < LevelCatalog.LevelCount; i++)
                if (LevelCatalog.Grade(i) >= grade) n++;
            return n;
        }

        public static List<AchievementInfo> Achievements()
        {
            var cleared = Account.ClearedCount();
            var dust = Account.IsLoggedIn ? Account.GetInt("Stat.Dust", 0) : 0;
            var wicks = Account.IsLoggedIn ? Account.GetInt("Stat.Wicks", 0) : 0;
            var enemies = Account.IsLoggedIn ? Account.GetInt("Stat.Enemies", 0) : 0;
            var lucky = Account.IsLoggedIn ? Account.GetInt("Stat.Lucky", 0) : 0;
            var sCount = CountGradeAtLeast(3);

            var list = new List<AchievementInfo>
            {
                Make("first_light", "初燃灯火", "通关任意一个关卡", cleared, 1),
                Make("all_clear", "五境巡行", "通关全部五个关卡", cleared, LevelCatalog.LevelCount),
                Make("dust_100", "拾光成河", "累计拾取 100 个光屑", dust, 100),
                Make("wick_10", "灯芯守望", "累计拾取 10 枚灯芯", wicks, 10),
                Make("enemy_15", "虫蛾克星", "累计击退 15 个敌人", enemies, 15),
                Make("lucky_5", "幸运常客", "累计打开 5 个幸运方块", lucky, 5),
                Make("grade_s", "无瑕引路", "任意一关拿到 S 评级", sCount, 1)
            };
            return list;
        }

        static AchievementInfo Make(string id, string title, string desc, int current, int target)
        {
            return new AchievementInfo
            {
                id = id, title = title, desc = desc,
                current = current, target = target, unlocked = current >= target
            };
        }

        public static int UnlockedAchievementCount(out int total)
        {
            var list = Achievements();
            total = list.Count;
            var n = 0;
            foreach (var a in list) if (a.unlocked) n++;
            return n;
        }
    }
}
