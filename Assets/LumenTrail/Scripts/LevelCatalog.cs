using UnityEngine;

namespace LumenTrail
{
    /// <summary>载人台阶配置：起点 + 路径点。</summary>
    [System.Serializable]
    public class CarrierDef
    {
        public Vector2 start;
        public Vector2[] path;
        public float speed = 2.2f;
        public float stopTime = 1.0f;
    }

    /// <summary>五关各不相同的“必须下蹲”机关类型。</summary>
    public enum CrouchTrialKind
    {
        LowTunnel,      // 第一关：矮崖苔洞，低姿钻过去
        WindSweep,      // 第二关：风匣低膛，站立会被逆风推回
        EchoSeal,       // 第三关：回声钟印，蹲下蓄能才升起屏障
        ShadowBridge,   // 第四关：眠月影桥，只有低伏时才会凝实
        EmberHaze       // 第五关：余烬低语，站立会被热浪灼伤
    }

    /// <summary>五关各不相同的“必须滑铲”机关类型。</summary>
    public enum SlideTrialKind
    {
        ThornStrip,     // 第一关：棘苔滑道，靠滑铲的无敌低姿穿过
        WindRail,       // 第二关：风轨切线，只有滑铲不被逆风推回
        BellTimer,      // 第三关：回声落闸，必须在 0.5 秒内滑出去
        Launch,         // 第四关：裂隙滑索，滑上弹射檐后飞越真实裂隙
        LavaChase       // 第五关：追焰滑道，熔潮从背后追来，滑铲跑得更快
    }

    [System.Serializable]
    public class CrouchTrialDef
    {
        public CrouchTrialKind kind;
        public string name;
        public string hint;
        [Tooltip("关卡格坐标的中心 x。")]
        public float x;
        [Tooltip("该机关落脚处的地表顶面世界高度。")]
        public float floorY;
        [Tooltip("机关沿地面的主要宽度（格/世界单位）。")]
        public float width;
        [Tooltip("EchoSeal 专用：屏障所在的关卡格 x。")]
        public float gateX;
    }

    [System.Serializable]
    public class SlideTrialDef
    {
        public SlideTrialKind kind;
        public string name;
        public string hint;
        [Tooltip("关卡格坐标的中心 x。")]
        public float x;
        [Tooltip("该机关落脚处的地表顶面世界高度。")]
        public float floorY;
        [Tooltip("机关沿地面的主要宽度（格/世界单位）。")]
        public float width;
        [Tooltip("Launch 专用：弹射檐所在的关卡格 x（在裂隙左侧的地面上）。")]
        public float padX;
    }

    /// <summary>关卡定义。</summary>
    [System.Serializable]
    public class LevelDef
    {
        public string id;
        public string displayName;
        public string subtitle;
        public string hint;
        public int length;
        public int[] heights;

        public Vector3Int[] platforms;
        public Vector3Int[] thinPlatforms;
        public Vector3[] beetles;
        public Vector3[] moths;
        public Vector3[] spikes;
        public Vector2[] dust;
        public Vector2[] wicks;
        public Vector2[] checkpoints;
        public Vector2[] movingPlatformA;
        public Vector2[] movingTravel;
        public Vector2[] springs;
        public Vector2[] crates;
        public Vector2[] ironBalls;
        public Vector2[] plates;
        public CarrierDef[] carriers;      // 会载人的移动台阶
        public Vector2[] coopPlates;       // 双人协作踏板（两人各踩一个才开门）
        public Vector2 keyPos;
        public bool hasKeyDoor;
        public Vector2 doorPos;
        public Vector2 goal;
        [Tooltip("守塔首领位置：x=关卡格坐标，y=站立表面世界高度（俯视脚底）")]
        public Vector2 bossPos;
        public float camMinX, camMaxX;
        public float camMinY = 3f, camMaxY = 12f;

        public int unlockCharacter;
        [Tooltip("本关唯一的必蹲机关（每关机制不同）。")]
        public CrouchTrialDef crouchTrial;
        [Tooltip("本关唯一的必滑铲机关（每关机制不同）。")]
        public SlideTrialDef slideTrial;
    }

    /// <summary>
    /// 五关：苔径、风廊、高塔、裂缝、熔心。
    /// 每关解锁一个角色，后续关卡设计依赖该角色能力。
    /// </summary>
    public static class LevelCatalog
    {
        public const float OriginX = -18f;

        static LevelDef[] cached;

        public static LevelDef[] All()
        {
            if (cached != null) return cached;

            // 优先读取 ScriptableObject 关卡数据库（可在 Inspector 里调关卡数据）
            var db = Resources.Load<LevelDatabase>("Config/LevelDatabase");
            if (db != null && db.levels != null && db.levels.Length > 0)
            {
                cached = db.levels;
                return cached;
            }

            cached = Defaults();
            return cached;
        }

        /// <summary>代码内置的默认关卡（ScriptableObject 缺失时的回退，也用于首次生成资产）。</summary>
        public static LevelDef[] Defaults()
        {
            return new[] { Level1(), Level2(), Level3(), Level4(), Level5() };
        }

        // ==================================================== 双人合作机关配置
        //  每关一种，互不重复（见 CoopDef.cs 的 CoopKind）
        //  坐标为关卡坐标：x = 格子，y = 高度

        public static CoopDef CoopFor(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0:
                    // 【第一关】双人共鸣石台：两人各站一块石台 → 光桥浮现跨越缺口
                    return new CoopDef
                    {
                        kind = CoopKind.Resonance,
                        title = "协作星印·共鸣",
                        hint = "两人各踩亮一枚协作星印，让光桥浮现",
                        soloHint = "单人：找到金色大星徽「协作星印」并踩上去，光桥会浮现",
                        switchPos = new[]
                        {
                            new Vector2(16f, 0.5f), new Vector2(20f, 0.5f)
                        },
                        switchIds = new[] { 0, 1 },
                        groupSize = 2,
                        // 光桥抬到 3.6：桥底 3.4 高于桥下甲虫顶部 3.275，激活时不会把甲虫挤飞
                        targetPos = new Vector2(24f, 3.6f),
                        targetSize = new Vector2(5f, 0.4f)
                    };

                case 1:
                    // 【第二关】双人踏板开门：两人各踩一块 → 通道门打开
                    return new CoopDef
                    {
                        kind = CoopKind.PlateDoor,
                        title = "协作星印·风门",
                        hint = "两人各踩亮一枚协作星印，打开前面的门",
                        soloHint = "单人：找到发光的「协作星印」踩上去，门会保持开启",
                        switchPos = new[]
                        {
                            new Vector2(26f, 0.5f), new Vector2(29f, 0.5f)
                        },
                        switchIds = new[] { 2, 3 },
                        groupSize = 2,
                        targetPos = new Vector2(34f, 0.75f),
                        targetSize = new Vector2(1f, 1.5f)
                    };

                case 2:
                    // 【第三关】合作升降台：一人踩踏板，另一人乘梯上塔
                    return new CoopDef
                    {
                        kind = CoopKind.Lift,
                        title = "协作星印·升降",
                        hint = "一人踩住协作星印，另一人乘升降台上去",
                        soloHint = "单人：踩亮发光的「协作星印」，升降台会持续运行",
                        switchPos = new[]
                        {
                            new Vector2(40f, 0.5f)
                        },
                        switchIds = new[] { 4 },
                        groupSize = 1,
                        targetPos = new Vector2(43f, 1.0f),
                        targetSize = new Vector2(2f, 0.5f),
                        liftTopY = 12f
                    };

                case 3:
                    // 【第四关】双人传送闸：一人踩开关，另一人才能用传送门
                    return new CoopDef
                    {
                        kind = CoopKind.SyncPortal,
                        title = "协作星印·传送",
                        hint = "一人踩住协作星印，另一人才能使用传送门",
                        soloHint = "单人：踩亮发光的「协作星印」启动传送门，之后可反复使用",
                        switchPos = new[]
                        {
                            new Vector2(52f, 0.5f)
                        },
                        switchIds = new[] { 5 },
                        groupSize = 1,
                        targetPos = new Vector2(52f, 2f),
                        targetSize = new Vector2(1f, 1f)
                    };

                default:
                    // 【第五关】双人同步锁：两人同时踩锁 → 熔岩暂停
                    return new CoopDef
                    {
                        kind = CoopKind.SyncLock,
                        title = "协作星印·熔心锁",
                        hint = "两人同时踩住协作星印，让熔岩暂停",
                        soloHint = "单人：踩亮任意一枚「协作星印」，熔岩会暂停 8 秒",
                        switchPos = new[]
                        {
                            new Vector2(50f, 0.5f), new Vector2(52f, 0.5f)
                        },
                        switchIds = new[] { 6, 7 },
                        groupSize = 2,
                        targetPos = new Vector2(51f, 1f),
                        targetSize = new Vector2(1f, 1f),
                        pauseSeconds = 8f
                    };
            }
        }

        // ---------------- 存档（按账号隔离） ----------------
        public static int CurrentIndex
        {
            get { return Mathf.Clamp(Account.GetInt("Level", 0), 0, All().Length - 1); }
            set { Account.SetInt("Level", Mathf.Clamp(value, 0, All().Length - 1)); }
        }

        public static int Grade(int i) { return Account.GetInt("Grade" + i, 0); }

        public static void StoreGrade(int i, int g)
        {
            var cur = Account.GetInt("Grade" + i, 0);
            if (g > cur) Account.SetInt("Grade" + i, g);
        }

        public static int BestTime(int i) { return Account.GetInt("Time" + i, 0); }

        public static void StoreBestTime(int i, float sec)
        {
            var ms = Mathf.RoundToInt(sec * 100f);
            var cur = Account.GetInt("Time" + i, 0);
            if (cur == 0 || ms < cur) Account.SetInt("Time" + i, ms);
        }

        public static bool Unlocked(int i)
        {
            if (i <= 0) return true;
            return Grade(i - 1) > 0;
        }

        public static int LevelCount { get { return All().Length; } }

        static int[] H(int len, params int[][] ranges)
        {
            var m = new int[len];
            foreach (var r in ranges)
                for (var i = r[0]; i <= r[1] && i < len; i++) m[i] = r[2];
            return m;
        }

        // ==================================================== 第一关：苔径

        static LevelDef Level1()
        {
            var l = new LevelDef
            {
                id = "level1",
                displayName = "第一关 · 苔径",
                subtitle = "教学 · 跳跃、二段跳与下蹲",
                hint = "先用下蹲钻过苔帘低拱；其余路程用阿跃标准二段跳",
                length = 70,
                unlockCharacter = 1
            };

            l.heights = H(70,
                new[] { 10, 13, 1 }, new[] { 22, 25, 2 }, new[] { 34, 37, 1 },
                new[] { 46, 49, 2 }, new[] { 58, 61, 1 });

            l.platforms = new[]
            {
                new Vector3Int(15, 6, 3), new Vector3Int(19, 8, 2),
                new Vector3Int(27, 6, 3), new Vector3Int(31, 8, 3),
                new Vector3Int(40, 5, 2), new Vector3Int(43, 8, 3),
                new Vector3Int(52, 7, 3), new Vector3Int(56, 9, 2),
                new Vector3Int(64, 6, 3)
            };

            l.thinPlatforms = new[]
            {
                new Vector3Int(17, 11, 2), new Vector3Int(35, 11, 2), new Vector3Int(47, 11, 2)
            };

            l.beetles = new[]
            {
                new Vector3(12f, 2f, 1.8f), new Vector3(24f, 2f, 2f),
                new Vector3(36f, 2f, 1.5f), new Vector3(50f, 2f, 2f), new Vector3(60f, 1.5f, 1.8f)
            };

            l.moths = new[]
            {
                new Vector3(20f, 8f, 0f), new Vector3(33f, 9f, 0f), new Vector3(48f, 8f, 0f)
            };

            l.spikes = new[]
            {
                new Vector3(8f, 0f, 0f), new Vector3(28f, 0f, 0f),
                new Vector3(42f, 0f, 0f), new Vector3(55f, 1f, 0f)
            };

            l.dust = new[]
            {
                new Vector2(5f, 1.6f), new Vector2(11f, 2.6f), new Vector2(16f, 7.2f),
                new Vector2(20f, 10.2f), new Vector2(28f, 7.2f), new Vector2(32f, 9.2f),
                new Vector2(41f, 6.2f), new Vector2(44f, 9.2f), new Vector2(53f, 8.2f),
                new Vector2(57f, 10.2f), new Vector2(65f, 7.2f), new Vector2(67f, 1.6f)
            };

            l.wicks = new[]
            {
                new Vector2(18f, 12.5f), new Vector2(35.5f, 12.5f), new Vector2(57f, 11.2f)
            };

            l.checkpoints = new[] { new Vector2(0f, 0f), new Vector2(28f, 0f), new Vector2(53f, 0f) };
            l.springs = new[] { new Vector2(45f, 0f) };
            l.crates = new Vector2[0];
            l.movingPlatformA = new Vector2[0];
            l.movingTravel = new Vector2[0];

            // 教学关：一个简单的水平载人台阶
            l.carriers = new[]
            {
                new CarrierDef
                {
                    start = new Vector2(24f, 3.5f),
                    path = new[] { Vector2.zero, new Vector2(6f, 0f) },
                    speed = 1.8f, stopTime = 1.2f
                }
            };

            l.ironBalls = new Vector2[0];
            l.plates = new Vector2[0];
            l.hasKeyDoor = false;
            l.goal = new Vector2(68f, 0f);
            l.bossPos = new Vector2(65f, 0.5f);
            l.camMinX = 10f; l.camMaxX = 60f;
            l.coopPlates = new Vector2[0];
            l.camMinY = 3f; l.camMaxY = 14f;
            l.crouchTrial = new CrouchTrialDef
            {
                kind = CrouchTrialKind.LowTunnel, name = "苔帘低拱",
                hint = "按住 S 下蹲钻过苔帘；站立或滑铲都会被挡住",
                x = 5f, floorY = 0.5f, width = 4f
            };
            l.slideTrial = new SlideTrialDef
            {
                kind = SlideTrialKind.ThornStrip, name = "棘苔滑道",
                hint = "按住 C 滑铲，借无敌低姿滑过整条棘苔；站着、蹲着都会被刺",
                x = 40.5f, floorY = 0.5f, width = 4.8f
            };
            return l;
        }

        // ==================================================== 第二关：风廊

        static LevelDef Level2()
        {
            var l = new LevelDef
            {
                id = "level2",
                displayName = "第二关 · 风廊",
                subtitle = "机关 · 载人台阶与压力板",
                hint = "先下蹲逆风穿过风匣低膛，再踩移动台阶、推铁球压板开门",
                length = 84,
                unlockCharacter = 2
            };

            l.heights = H(84,
                // 风廊开场：一段被风磨出的起伏小丘（拾级上行再顺坡下行），不再是平地+方台
                new[] { 0, 1, 1 }, new[] { 2, 3, 2 }, new[] { 4, 5, 3 }, new[] { 6, 7, 2 }, new[] { 8, 9, 1 },
                new[] { 18, 21, 4 }, new[] { 30, 33, 1 },
                new[] { 42, 45, 3 }, new[] { 54, 57, 5 }, new[] { 66, 69, 2 }, new[] { 76, 79, 4 });

            l.platforms = new[]
            {
                new Vector3Int(13, 7, 2), new Vector3Int(24, 9, 3), new Vector3Int(28, 6, 2),
                new Vector3Int(36, 8, 3), new Vector3Int(40, 11, 2), new Vector3Int(48, 8, 3),
                new Vector3Int(52, 11, 2), new Vector3Int(60, 9, 3), new Vector3Int(72, 8, 3)
            };

            l.thinPlatforms = new[]
            {
                new Vector3Int(16, 11, 2), new Vector3Int(45, 12, 2), new Vector3Int(63, 12, 2)
            };

            l.beetles = new[]
            {
                new Vector3(13f, 2f, 1.6f), new Vector3(20f, 2f, 1.5f),
                new Vector3(31f, 2f, 2f), new Vector3(43f, 2f, 1.8f),
                new Vector3(55f, 2f, 2f), new Vector3(68f, 2f, 1.5f), new Vector3(71f, 1.5f, 1.5f)
            };

            l.moths = new[]
            {
                new Vector3(7f, 9f, 0f), new Vector3(16f, 10f, 0f), new Vector3(25f, 11f, 0f),
                new Vector3(38f, 10f, 0f), new Vector3(50f, 11f, 0f),
                new Vector3(62f, 12f, 0f), new Vector3(74f, 10f, 0f)
            };

            l.spikes = new[]
            {
                new Vector3(11f, 0f, 0f), new Vector3(14f, 2f, 0f), new Vector3(25f, 4f, 0f),
                new Vector3(32f, 1f, 0f), new Vector3(45f, 3f, 0f), new Vector3(56f, 5f, 0f),
                new Vector3(67f, 2f, 0f), new Vector3(79f, 4f, 0f)
            };

            l.dust = new[]
            {
                new Vector2(13.5f, 8.2f), new Vector2(19f, 5.2f), new Vector2(25f, 12.2f),
                new Vector2(29f, 7.2f), new Vector2(37f, 9.2f), new Vector2(41f, 12.2f),
                new Vector2(49f, 9.2f), new Vector2(53f, 12.2f), new Vector2(61f, 10.2f),
                new Vector2(73f, 9.2f), new Vector2(80f, 5.2f)
            };

            l.wicks = new[]
            {
                new Vector2(16.5f, 12.5f), new Vector2(45.5f, 13.5f), new Vector2(63.5f, 13.5f)
            };

            l.checkpoints = new[] { new Vector2(0f, 0f), new Vector2(31f, 0f), new Vector2(63f, 0f) };
            l.springs = new[] { new Vector2(23f, 0f), new Vector2(59f, 0f) };

            l.movingPlatformA = new[] { new Vector2(70f, 6f) };
            l.movingTravel = new[] { new Vector2(0f, 4f) };

            // 载人台阶：横跨大沟
            l.carriers = new[]
            {
                new CarrierDef
                {
                    start = new Vector2(34f, 5f),
                    path = new[] { Vector2.zero, new Vector2(0f, 6f), new Vector2(8f, 6f), new Vector2(8f, 0f) },
                    speed = 2.0f, stopTime = 1.0f
                },
                new CarrierDef
                {
                    start = new Vector2(46f, 4f),
                    path = new[] { Vector2.zero, new Vector2(6f, 0f) },
                    speed = 1.6f, stopTime = 0.8f
                }
            };

            l.crates = new[] { new Vector2(21f, 4f), new Vector2(44f, 3f) };

            l.ironBalls = new[] { new Vector2(58f, 5.5f) };
            l.plates = new[] { new Vector2(64f, 5.05f) };

            l.hasKeyDoor = true;
            l.keyPos = new Vector2(66f, 8.2f);
            l.doorPos = new Vector2(74f, 4f);
            l.goal = new Vector2(81f, 0f);
            // 守塔首领站在通往灯塔的高台（76~79 格）；原甲虫/地刺让出战斗位
            l.bossPos = new Vector2(77f, 4.5f);
            l.camMinX = 10f; l.camMaxX = 72f;
            // 双人协作：两块踏板，两人各站一块才能开启通往终点的门
            l.coopPlates = new[]
            {
                new Vector2(70f, 6.5f),
                new Vector2(78f, 2.5f)
            };
            l.camMinY = 3f; l.camMaxY = 16f;
            l.crouchTrial = new CrouchTrialDef
            {
                kind = CrouchTrialKind.WindSweep, name = "风匣低膛",
                hint = "逆风只卷高处：按住 S 低伏前进，站立会被吹回",
                x = 11f, floorY = 0.5f, width = 2.6f
            };
            l.slideTrial = new SlideTrialDef
            {
                kind = SlideTrialKind.WindRail, name = "风轨切线",
                hint = "站姿和蹲行都会被风轨吹回；按住 C 滑铲切线穿过",
                x = 26.5f, floorY = 0.5f, width = 5.0f
            };
            return l;
        }

        // ==================================================== 第三关：高塔

        static LevelDef Level3()
        {
            var l = new LevelDef
            {
                id = "level3",
                displayName = "第三关 · 高塔",
                subtitle = "垂直攀登 · 灯塔在塔顶",
                hint = "灯塔在塔顶；在顶层钟印上蹲下蓄满回声，升起屏障",
                length = 76,
                unlockCharacter = 3
            };

            l.heights = H(76,
                // 高塔开场：层层收窄的塔基台阶（1→2→3→4 级），从地面直接拔高
                new[] { 1, 2, 1 }, new[] { 3, 4, 2 }, new[] { 5, 6, 3 }, new[] { 7, 9, 4 }, new[] { 10, 11, 2 },
                new[] { 16, 19, 4 }, new[] { 30, 33, 1 },
                new[] { 44, 47, 5 }, new[] { 58, 61, 3 }, new[] { 68, 71, 6 });

            l.platforms = new[]
            {
                new Vector3Int(10, 8, 2),
                new Vector3Int(13, 13, 2),
                new Vector3Int(11, 18, 2),
                new Vector3Int(15, 23, 3),
                new Vector3Int(21, 12, 2),
                new Vector3Int(24, 17, 2),
                new Vector3Int(27, 22, 2),
                new Vector3Int(35, 10, 2),
                new Vector3Int(38, 16, 2),
                new Vector3Int(35, 22, 3),
                new Vector3Int(50, 12, 2),
                new Vector3Int(53, 18, 2),
                // 新增：原来从 (53,18) 顶面 18.5 直接到 (50,24) 顶面 24.5 要升 6 格，
                // 而阿跃二段跳最大只升 6.13，几乎跳不上去 —— 这就是「第三关最高点很难跳」。
                // 加一级中间平台，两跳各升 3 格。
                new Vector3Int(51, 21, 2),
                // 守塔首领竞技台：顶平台向左加宽 2 格（48~52），保留原三格上的灯芯/光屑
                new Vector3Int(48, 24, 5),
                new Vector3Int(64, 14, 3),
                new Vector3Int(70, 20, 3)
            };

            l.thinPlatforms = new[]
            {
                new Vector3Int(18, 8, 2), new Vector3Int(41, 12, 2),
                new Vector3Int(56, 14, 2), new Vector3Int(67, 10, 2)
            };

            l.beetles = new[]
            {
                new Vector3(4f, 2f, 1f), new Vector3(17f, 4f, 1.5f),
                new Vector3(31f, 1f, 1.8f), new Vector3(45f, 5f, 2f),
                new Vector3(59f, 3f, 1.5f), new Vector3(69f, 6f, 1.2f),
                new Vector3(24f, 12f, 1.5f), new Vector3(38f, 16f, 1.8f)
            };

            l.moths = new[]
            {
                new Vector3(8f, 11f, 0f), new Vector3(14f, 15f, 0f), new Vector3(26f, 19f, 0f),
                new Vector3(39f, 18f, 0f), new Vector3(52f, 20f, 0f),
                new Vector3(66f, 16f, 0f)
            };

            l.spikes = new[]
            {
                new Vector3(12f, 0f, 0f), new Vector3(20f, 4f, 0f), new Vector3(34f, 0f, 0f),
                new Vector3(48f, 5f, 0f), new Vector3(62f, 3f, 0f)
            };

            l.dust = new[]
            {
                new Vector2(11f, 9.2f), new Vector2(14f, 14.2f), new Vector2(12f, 19.2f),
                new Vector2(16f, 24.2f), new Vector2(22f, 13.2f), new Vector2(25f, 18.2f),
                new Vector2(28f, 23.2f), new Vector2(36f, 11.2f), new Vector2(39f, 17.2f),
                new Vector2(36f, 23.2f), new Vector2(51f, 13.2f), new Vector2(54f, 19.2f),
                new Vector2(51f, 25.2f), new Vector2(65f, 15.2f), new Vector2(71f, 21.2f)
            };

            l.wicks = new[]
            {
                new Vector2(16f, 25.5f),
                new Vector2(36f, 25.5f),
                new Vector2(51f, 26.5f)
            };

            l.checkpoints = new[] { new Vector2(0f, 0f), new Vector2(35f, 0f), new Vector2(64f, 0f) };
            l.springs = new[] { new Vector2(9f, 0f), new Vector2(49f, 0f) };
            l.movingPlatformA = new Vector2[0];
            l.movingTravel = new Vector2[0];

            // 垂直载人台阶：把玩家送到高处
            l.carriers = new[]
            {
                new CarrierDef
                {
                    start = new Vector2(30f, 4f),
                    path = new[] { Vector2.zero, new Vector2(0f, 8f), new Vector2(4f, 8f) },
                    speed = 2.4f, stopTime = 1.2f
                },
                new CarrierDef
                {
                    start = new Vector2(44f, 8f),
                    path = new[] { Vector2.zero, new Vector2(0f, 10f) },
                    speed = 2.2f, stopTime = 1.0f
                }
            };

            l.crates = new Vector2[0];
            l.ironBalls = new Vector2[0];
            l.plates = new Vector2[0];
            l.hasKeyDoor = false;

            // 灯塔在塔顶
            l.goal = new Vector2(52f, 25.2f);
            l.bossPos = new Vector2(49.3f, 24.5f);
            l.camMinX = 10f; l.camMaxX = 64f;
            l.coopPlates = new Vector2[0];
            l.camMinY = 3f; l.camMaxY = 34f;
            l.crouchTrial = new CrouchTrialDef
            {
                kind = CrouchTrialKind.EchoSeal, name = "回声钟印",
                hint = "在钟印上按住 S 下蹲 1.2 秒，钟声蓄满后屏障升起",
                x = 50.55f, floorY = 24.5f, width = 1.2f, gateX = 51.15f
            };
            l.slideTrial = new SlideTrialDef
            {
                kind = SlideTrialKind.BellTimer, name = "回声落闸",
                hint = "踏入回廊后不到半秒就会落闸：按住 C 滑铲一口气冲出去",
                x = 39f, floorY = 0.5f, width = 4.5f
            };
            return l;
        }

        // ==================================================== 第四关：裂缝

        static LevelDef Level4()
        {
            var l = new LevelDef
            {
                id = "level4",
                displayName = "第四关 · 裂缝",
                subtitle = "宽沟 · 需要空中双冲刺",
                hint = "眠月影桥必须按住 S 蹲行才能凝实；阿闪的空中冲刺 x2 能飞越最宽的沟",
                length = 92,
                unlockCharacter = -1
            };

            l.heights = H(92,
                // 裂缝开场：高低错落的碎岩尖柱（平地起脊：2-1-3-2-4-3）锯齿形断面
                new[] { 4, 5, 2 }, new[] { 6, 8, 1 }, new[] { 9, 10, 3 },
                new[] { 12, 13, 2 }, new[] { 14, 15, 4 }, new[] { 18, 21, 3 }, new[] { 32, 35, 1 },
                new[] { 46, 49, 4 }, new[] { 60, 63, 2 }, new[] { 74, 77, 5 },
                // 蛛后的战斗高台向左扩 2 格（84~89）；原入口地刺移到84，留出左右巡行空间
                new[] { 84, 89, 3 });

            l.platforms = new[]
            {
                new Vector3Int(12, 7, 2), new Vector3Int(26, 8, 2),
                new Vector3Int(40, 9, 2), new Vector3Int(54, 8, 2),
                new Vector3Int(68, 10, 2), new Vector3Int(82, 9, 2)
            };

            l.thinPlatforms = new[]
            {
                new Vector3Int(16, 11, 2), new Vector3Int(44, 12, 2), new Vector3Int(72, 12, 2)
            };

            l.beetles = new[]
            {
                new Vector3(14f, 4f, 0.9f), new Vector3(20f, 3f, 2f),
                new Vector3(34f, 1f, 1.5f), new Vector3(48f, 4f, 1.8f),
                new Vector3(62f, 2f, 2f), new Vector3(76f, 5f, 1.5f), new Vector3(83.5f, 1f, 1.2f)
            };

            l.moths = new[]
            {
                new Vector3(8f, 8f, 0f), new Vector3(21f, 10f, 0f), new Vector3(28f, 10f, 0f),
                new Vector3(42f, 11f, 0f), new Vector3(56f, 10f, 0f),
                new Vector3(70f, 12f, 0f), new Vector3(84f, 11f, 0f)
            };

            l.spikes = new[]
            {
                new Vector3(3f, 0f, 0f), new Vector3(16f, 2f, 0f), new Vector3(30f, 3f, 0f),
                new Vector3(44f, 1f, 0f), new Vector3(58f, 4f, 0f), new Vector3(72f, 2f, 0f),
                new Vector3(84f, 4f, 0f)
            };

            l.dust = new[]
            {
                new Vector2(13f, 8.2f), new Vector2(16f, 12.2f), new Vector2(27f, 9.2f),
                new Vector2(41f, 10.2f), new Vector2(44f, 13.2f), new Vector2(55f, 9.2f),
                new Vector2(69f, 11.2f), new Vector2(72f, 13.2f), new Vector2(83f, 10.2f),
                new Vector2(90f, 4.2f)
            };

            l.wicks = new[]
            {
                new Vector2(17f, 12.5f), new Vector2(45f, 13.5f), new Vector2(73f, 13.5f)
            };

            l.checkpoints = new[] { new Vector2(0f, 0f), new Vector2(35f, 0f), new Vector2(64f, 0f) };
            l.springs = new[] { new Vector2(16f, 0f), new Vector2(58f, 0f) };

            // 宽沟靠冲刺飞越，不提供载人台阶
            l.movingPlatformA = new Vector2[0];
            l.movingTravel = new Vector2[0];
            l.carriers = new[]
            {
                new CarrierDef
                {
                    start = new Vector2(24f, 5f),
                    path = new[] { Vector2.zero, new Vector2(0f, 4f) },
                    speed = 2.0f, stopTime = 0.8f
                }
            };

            l.crates = new Vector2[0];
            l.ironBalls = new Vector2[0];
            l.plates = new Vector2[0];
            l.hasKeyDoor = true;
            l.keyPos = new Vector2(80f, 10.2f);
            l.doorPos = new Vector2(89f, 3f);
            l.goal = new Vector2(90f, 0f);
            // 守塔首领站在门前高台（86~89 格），守住钥匙门与下方灯塔
            l.bossPos = new Vector2(87.5f, 3.5f);
            l.camMinX = 10f; l.camMaxX = 78f;
            l.coopPlates = new Vector2[0];
            l.camMinY = 3f; l.camMaxY = 16f;
            l.crouchTrial = new CrouchTrialDef
            {
                kind = CrouchTrialKind.ShadowBridge, name = "眠月影桥",
                hint = "裂隙上的桥只在压低身形时凝实：必须按住 S 蹲行过桥",
                x = 39.5f, floorY = 0.5f, width = 4f
            };
            l.slideTrial = new SlideTrialDef
            {
                kind = SlideTrialKind.Launch, name = "裂隙滑索",
                hint = "在发光滑檐上按住 C 滑铲触发弹射，飞越前方八格裂隙",
                x = 68.5f, floorY = 0.5f, width = 8f, padX = 64f
            };
            return l;
        }

        // ==================================================== 第五关：熔心

        static LevelDef Level5()
        {
            var l = new LevelDef
            {
                id = "level5",
                displayName = "第五关 · 熔心",
                subtitle = "终章 · 熔岩地带",
                hint = "余烬低语廊必须按住 S 持续下蹲降温，站起来会被热浪灼伤",
                length = 100,
                unlockCharacter = -1
            };

            l.heights = H(100,
                // 熔心开场：从高台边缘下望，断续的焦岩台阶通向熔心（3-2-1-0-3-4 断崖地形）
                new[] { 0, 2, 3 }, new[] { 4, 5, 2 }, new[] { 6, 7, 1 }, new[] { 11, 12, 3 }, new[] { 14, 17, 4 },
                new[] { 24, 27, 1 },
                new[] { 34, 37, 5 }, new[] { 44, 47, 2 }, new[] { 54, 57, 6 },
                new[] { 64, 67, 3 }, new[] { 74, 77, 7 }, new[] { 84, 87, 4 },
                new[] { 94, 97, 6 });

            l.platforms = new[]
            {
                new Vector3Int(11, 9, 2), new Vector3Int(20, 11, 3),
                new Vector3Int(30, 8, 2), new Vector3Int(40, 12, 3),
                new Vector3Int(50, 9, 2), new Vector3Int(60, 13, 3),
                new Vector3Int(70, 10, 2), new Vector3Int(80, 14, 3),
                new Vector3Int(90, 11, 2)
            };

            l.thinPlatforms = new[]
            {
                new Vector3Int(23, 13, 2), new Vector3Int(47, 14, 2),
                new Vector3Int(67, 15, 2), new Vector3Int(91, 15, 2)
            };

            l.beetles = new[]
            {
                new Vector3(4f, 2f, 1f), new Vector3(7f, 1f, 0.9f), new Vector3(15f, 4f, 1.5f), new Vector3(25f, 1f, 1.5f),
                // (35,5) 原本巡逻 33.1~36.9，与 (36,5) 上升的载人台阶重叠，会被托上天；
                // 收到 34.4~35.0，避开台阶左缘 35.05
                new Vector3(34.5f, 5f, 0.3f),
                new Vector3(45f, 2f, 1.5f), new Vector3(55f, 6f, 1.2f),
                new Vector3(65f, 3f, 1.5f),
                // (75,7) 原本巡逻 73.4~76.6，与 (76,6) 上升的载人台阶重叠，同样会被托上天；
                // 收到 73.6~74.6，避开台阶左缘 75.05
                new Vector3(74f, 7f, 0.5f),
                new Vector3(85f, 4f, 1.5f), new Vector3(92.5f, 1f, 1.2f)
            };

            l.moths = new[]
            {
                new Vector3(8f, 8f, 0f), new Vector3(12f, 11f, 0f), new Vector3(22f, 13f, 0f), new Vector3(32f, 10f, 0f),
                new Vector3(42f, 14f, 0f), new Vector3(52f, 11f, 0f), new Vector3(62f, 15f, 0f),
                new Vector3(72f, 12f, 0f), new Vector3(82f, 16f, 0f), new Vector3(92f, 13f, 0f)
            };

            l.spikes = new[]
            {
                new Vector3(9f, 0f, 0f), new Vector3(10f, 2f, 0f), new Vector3(15f, 4f, 0f),
                new Vector3(21f, 4f, 0f), new Vector3(26f, 1f, 0f), new Vector3(31f, 2f, 0f),
                new Vector3(38f, 5f, 0f), new Vector3(41f, 2f, 0f), new Vector3(48f, 2f, 0f),
                new Vector3(53f, 6f, 0f), new Vector3(58f, 3f, 0f), new Vector3(63f, 3f, 0f),
                new Vector3(70f, 7f, 0f), new Vector3(76f, 4f, 0f), new Vector3(83f, 4f, 0f),
                new Vector3(88f, 6f, 0f), new Vector3(80f, 0f, 0f)
            };

            l.dust = new[]
            {
                new Vector2(12f, 10.2f), new Vector2(21f, 12.2f), new Vector2(24f, 14.2f),
                new Vector2(31f, 9.2f), new Vector2(41f, 13.2f), new Vector2(48f, 15.2f),
                new Vector2(51f, 10.2f), new Vector2(61f, 14.2f), new Vector2(68f, 16.2f),
                new Vector2(71f, 11.2f), new Vector2(81f, 15.2f), new Vector2(91f, 12.2f),
                new Vector2(92f, 16.2f)
            };

            l.wicks = new[]
            {
                new Vector2(24f, 15.5f), new Vector2(48f, 16.5f), new Vector2(82f, 18.5f)
            };

            l.checkpoints = new[] { new Vector2(0f, 0f), new Vector2(38f, 0f), new Vector2(72f, 0f) };
            l.springs = new[] { new Vector2(19f, 0f), new Vector2(59f, 0f), new Vector2(89f, 0f) };

            l.movingPlatformA = new Vector2[0];
            l.movingTravel = new Vector2[0];
            l.carriers = new[]
            {
                new CarrierDef
                {
                    start = new Vector2(36f, 5f),
                    path = new[] { Vector2.zero, new Vector2(0f, 7f), new Vector2(6f, 0f) },
                    speed = 2.3f, stopTime = 0.9f
                },
                new CarrierDef
                {
                    start = new Vector2(76f, 6f),
                    path = new[] { Vector2.zero, new Vector2(0f, 8f) },
                    speed = 2.1f, stopTime = 1.0f
                }
            };

            l.crates = new[] { new Vector2(28f, 2f) };
            l.ironBalls = new[] { new Vector2(44f, 7.5f), new Vector2(86f, 5.5f) };
            l.plates = new[] { new Vector2(90f, 5.05f) };
            l.hasKeyDoor = true;
            l.keyPos = new Vector2(94f, 11.2f);
            l.doorPos = new Vector2(98f, 5f);
            l.goal = new Vector2(99f, 0f);
            // 守塔首领站在最终熔岩高台（94~97 格），守住通往下方灯塔的断崖
            l.bossPos = new Vector2(95.5f, 6.5f);
            l.camMinX = 10f; l.camMaxX = 86f;
            l.coopPlates = new Vector2[0];
            l.camMinY = 3f; l.camMaxY = 22f;
            l.crouchTrial = new CrouchTrialDef
            {
                kind = CrouchTrialKind.EmberHaze, name = "余烬低语",
                hint = "热浪会灼伤站立者：全程按住 S 下蹲通过，别起身",
                x = 50.5f, floorY = 0.5f, width = 4.8f
            };
            l.slideTrial = new SlideTrialDef
            {
                kind = SlideTrialKind.LavaChase, name = "追焰滑道",
                hint = "踏入后熔潮会从身后追来：站立和蹲行都跑不过，按住 C 滑铲冲出去",
                x = 40.5f, floorY = 0.5f, width = 4.8f
            };
            return l;
        }
    }
}
