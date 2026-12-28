using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 《跃光小径》程序化像素美术。
    /// 32px 高分辨率，暮色森林/灯塔主题调色板，全部贴图 Point 过滤。
    /// </summary>
    public static partial class PixelArt
    {
        public const int PPU = 32;

        // ---------- 暮色森林调色板 ----------
        public static readonly Color32 Ink = new Color32(0x14, 0x10, 0x1E, 0xFF);
        public static readonly Color32 InkSoft = new Color32(0x25, 0x20, 0x36, 0xFF);

        static readonly Color32 Moss1 = new Color32(0x7C, 0xC8, 0x62, 0xFF);
        static readonly Color32 Moss2 = new Color32(0x4E, 0x96, 0x40, 0xFF);
        static readonly Color32 Moss3 = new Color32(0x2E, 0x62, 0x2E, 0xFF);
        static readonly Color32 Soil1 = new Color32(0x5A, 0x42, 0x34, 0xFF);
        static readonly Color32 Soil2 = new Color32(0x40, 0x2E, 0x24, 0xFF);
        static readonly Color32 Soil3 = new Color32(0x2A, 0x1E, 0x18, 0xFF);
        static readonly Color32 Stone1 = new Color32(0x8A, 0x8E, 0xA8, 0xFF);
        static readonly Color32 Stone2 = new Color32(0x5E, 0x62, 0x7E, 0xFF);
        static readonly Color32 Stone3 = new Color32(0x3A, 0x3E, 0x56, 0xFF);
        static readonly Color32 Wood1 = new Color32(0x9A, 0x70, 0x48, 0xFF);
        static readonly Color32 Wood2 = new Color32(0x6A, 0x48, 0x2C, 0xFF);
        static readonly Color32 Lumen1 = new Color32(0xFF, 0xF0, 0xA0, 0xFF);
        static readonly Color32 Lumen2 = new Color32(0xFF, 0xD0, 0x50, 0xFF);
        static readonly Color32 Lumen3 = new Color32(0xFF, 0xA8, 0x30, 0xFF);

        static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();

        public static string[] Keys
        {
            get
            {
                var list = new List<string>
                {
                    // 地形（32x32）
                    "ground_top", "ground_top_b", "ground_fill", "ground_fill_b",
                    "stone", "stone_b", "platform_l", "platform_m", "platform_r",
                    "platform_thin_l", "platform_thin_m", "platform_thin_r",

                    // 机关
                    "spike", "spike_b", "spring_0", "spring_1", "spring_2",
                    "crate", "door_closed", "door_open", "key",
                    "moving_platform_l", "moving_platform_m", "moving_platform_r",

                    // 收集与目标
                    "dust_0", "dust_1", "dust_2", "dust_3",
                    "wick_0", "wick_1", "heart_on", "heart_off",
                    "lantern_0", "lantern_1", "lantern_2",
                    "beacon_off", "beacon_on",

                    // 敌人
                    "beetle_0", "beetle_1", "beetle_2", "beetle_3",
                    "moth_0", "moth_1", "moth_2", "moth_3",
                    "boss_moss", "boss_wind", "boss_star", "boss_rift", "boss_magma",
                    // 守塔首领的专属攻击特效（五关各一种，互不重复）
                    "bossfx_spore", "bossfx_wind", "bossfx_star", "bossfx_crystal", "bossfx_magma",

                    // 场景装饰
                    "cloud_0", "cloud_1", "tree_0", "tree_1", "bush",
                    "grass", "mushroom", "glowflower", "sign",
                    "rock_0", "rock_1",

                    // 特效
                    "particle", "sparkle", "ring", "dustcloud",
                    // 四位月相角色招牌动作的专属特效形状（每人一套，互不共用）
                    "sigfx_beam", "sigfx_paint", "sigfx_fox", "sigfx_bolt", "sigfx_moon",
                    "sigfx_sword", "sigfx_string", "sigfx_heart", "sigfx_butterfly", "sigfx_frost", "sigfx_snow",

                    // 道具（32x32）
                    "pickup_heart", "pickup_boots", "pickup_shield",
                    "pickup_magnet", "pickup_feather", "pickup_hourglass", "pickup_lucky",
                    "pickup_liflamp", "pickup_dashcrystal"
                    , "companion_bunny", "ui_moon_coin"
                };

                foreach (var c in CharacterCatalog.All())
                {
                    // 原 8 组：待机2 奔跑6 起跳 下落 蹬墙 冲刺 受伤 死亡；再加 5 组动作模组
                    list.Add(c.SpritePrefix + "idle_0");
                    list.Add(c.SpritePrefix + "idle_1");
                    for (var i = 0; i < 6; i++) list.Add(c.SpritePrefix + "run_" + i);
                    list.Add(c.SpritePrefix + "jump");
                    list.Add(c.SpritePrefix + "fall");
                    list.Add(c.SpritePrefix + "wall");
                    list.Add(c.SpritePrefix + "dash");
                    list.Add(c.SpritePrefix + "hurt");
                    list.Add(c.SpritePrefix + "dead");
                    // 每个角色新增 5 组动作：蹲伏/蹲行/滑铲/落地/招牌动作
                    list.Add(c.SpritePrefix + "crouch_0");
                    list.Add(c.SpritePrefix + "crouch_1");
                    for (var i = 0; i < 4; i++) list.Add(c.SpritePrefix + "crouchwalk_" + i);
                    list.Add(c.SpritePrefix + "slide_0");
                    list.Add(c.SpritePrefix + "slide_1");
                    list.Add(c.SpritePrefix + "landing_0");
                    list.Add(c.SpritePrefix + "landing_1");
                    for (var i = 0; i < 4; i++) list.Add(c.SpritePrefix + "signature_" + i);
                    // 姿态过渡帧（蹲入/滑入/起身）+ 两个通用动作：空中抱膝(2帧) / 急停转身(3帧)
                    list.Add(c.SpritePrefix + "crouchin");
                    list.Add(c.SpritePrefix + "slidein");
                    list.Add(c.SpritePrefix + "standup");
                    list.Add(c.SpritePrefix + "airtuck_0");
                    list.Add(c.SpritePrefix + "airtuck_1");
                    for (var i = 0; i < 3; i++) list.Add(c.SpritePrefix + "skid_" + i);
                }

                return list.ToArray();
            }
        }

        public static void ClearCache()
        {
            SpriteCache.Clear();
            TextureCache.Clear();
        }

        public static Sprite GetSprite(string key)
        {
            Sprite cached;
            if (SpriteCache.TryGetValue(key, out cached) && cached != null) return cached;

            var tex = BuildTexture(key);
            if (tex == null) return null;

            var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), PPUForKey(key), 0, SpriteMeshType.FullRect);
            sprite.name = key;
            SpriteCache[key] = sprite;
            return sprite;
        }

        // ============================================================ 分发

        static Texture2D BuildTexture(string key)
        {
            Texture2D cached;
            if (TextureCache.TryGetValue(key, out cached) && cached != null) return cached;

            Color32[] px;
            int w, h;

            // --- 角色键优先
            CharacterDef cdef;
            string pose;
            int frame;
            if (TryParseHero(key, out cdef, out pose, out frame))
            {
                // 全部付费角色：96x120 / PPU96（与霜绯同一套手绘像素体系，物理大小 1.0x1.25）。
                w = cdef.premium ? 96 : 32;
                h = cdef.premium ? 120 : 40;
                px = HeroPixels(cdef, pose, frame);
            }
            else
            {
                switch (key)
                {
                    // ---------- 地形
                    case "ground_top": w = h = 32; px = GroundTop(0); break;
                    case "ground_top_b": w = h = 32; px = GroundTop(1); break;
                    case "ground_fill": w = h = 32; px = GroundFill(0); break;
                    case "ground_fill_b": w = h = 32; px = GroundFill(1); break;
                    case "stone": w = h = 32; px = Stone(0); break;
                    case "stone_b": w = h = 32; px = Stone(1); break;
                    case "platform_l": w = h = 32; px = PlatformBlock(true, false); break;
                    case "platform_m": w = h = 32; px = PlatformBlock(false, false); break;
                    case "platform_r": w = h = 32; px = PlatformBlock(true, false, true); break;
                    case "platform_thin_l": w = h = 32; px = PlatformBlock(true, true); break;
                    case "platform_thin_m": w = h = 32; px = PlatformBlock(false, true); break;
                    case "platform_thin_r": w = h = 32; px = PlatformBlock(true, true, true); break;

                    // ---------- 机关
                    case "spike": w = 32; h = 24; px = Spike(0); break;
                    case "spike_b": w = 32; h = 24; px = Spike(1); break;
                    case "spring_0": w = 32; h = 20; px = Spring(0); break;
                    case "spring_1": w = 32; h = 20; px = Spring(1); break;
                    case "spring_2": w = 32; h = 20; px = Spring(2); break;
                    case "crate": w = h = 32; px = Crate(); break;
                    case "door_closed": w = 32; h = 48; px = Door(false); break;
                    case "door_open": w = 32; h = 48; px = Door(true); break;
                    case "key": w = h = 20; px = Key(); break;
                    case "pickup_heart": w = h = 32; px = CenterPad(PickupHeart(), 28, 28, 32, 32); break;
                    case "pickup_boots": w = h = 32; px = CenterPad(PickupBoots(), 28, 28, 32, 32); break;
                    case "pickup_shield": w = h = 32; px = CenterPad(PickupShield(), 28, 28, 32, 32); break;
                    case "pickup_magnet": w = h = 32; px = PickupMagnet(); break;
                    case "pickup_feather": w = h = 32; px = PickupFeather(); break;
                    case "pickup_hourglass": w = h = 32; px = PickupHourglass(); break;
                    case "pickup_lucky": w = h = 32; px = PickupLucky(); break;
                    case "pickup_liflamp": w = h = 32; px = PickupLifeLamp(); break;
                    case "pickup_dashcrystal": w = h = 32; px = PickupDashCrystal(); break;
                    case "companion_bunny": w = h = 16; px = CompanionBunnyPixels(); break;
                    case "ui_moon_coin": w = h = 32; px = UiMoonCoinPixels(); break;
                    case "moving_platform_l": w = h = 32; px = PlatformBlock(true, true); break;
                    case "moving_platform_m": w = h = 32; px = PlatformBlock(false, true); break;
                    case "moving_platform_r": w = h = 32; px = PlatformBlock(true, true, true); break;

                    // ---------- 收集
                    case "dust_0": w = h = 16; px = Dust(0); break;
                    case "dust_1": w = h = 16; px = Dust(1); break;
            case "dust_2": w = h = 16; px = Dust(2); break;
            case "dust_3": w = h = 16; px = Dust(3); break;
            // 无尽模式专用高精度拾取物：24px 棱面星屑晶片 / 40px 曜光星核 / 独立柔光晕。
            case "endless_dust_0": w = h = 24; px = EndlessDustShard(0); break;
            case "endless_dust_1": w = h = 24; px = EndlessDustShard(1); break;
            case "endless_dust_2": w = h = 24; px = EndlessDustShard(2); break;
            case "endless_light_0": w = h = 40; px = EndlessLightCore(0); break;
            case "endless_light_1": w = h = 40; px = EndlessLightCore(1); break;
            case "endless_light_2": w = h = 40; px = EndlessLightCore(2); break;
            case "endless_halo_32": w = h = 32; px = EndlessHalo(32); break;
            case "endless_halo_64": w = h = 64; px = EndlessHalo(64); break;
            // 五关各自独立的天空/远景主题素材（不再是同一套云反复染色）。
            case "sky_mist_band": w = 96; h = 20; px = SkyMistBand(); break;
            case "sky_canopy_0": w = 192; h = 64; px = SkyCanopy(0); break;
            case "sky_canopy_1": w = 192; h = 64; px = SkyCanopy(1); break;
            case "sky_sun_disc": w = h = 64; px = SkySunDisc(); break;
            case "sky_windcloud_0": w = 96; h = 24; px = SkyWindCloud(0); break;
            case "sky_windcloud_1": w = 96; h = 24; px = SkyWindCloud(1); break;
            case "sky_windstreak": w = 96; h = 10; px = SkyWindStreak(); break;
            case "sky_kite_0": w = 24; h = 32; px = SkyKite(); break;
            case "sky_windmill": w = 40; h = 56; px = SkyWindmill(); break;
            case "sky_bird": w = 16; h = 8; px = SkyBird(); break;
            case "sky_moon": w = h = 64; px = SkyMoon(); break;
            case "sky_constellation_0": w = 80; h = 48; px = SkyConstellation(0); break;
            case "sky_constellation_1": w = 64; h = 40; px = SkyConstellation(1); break;
            case "sky_tower_0": w = 32; h = 96; px = SkyTower(0); break;
            case "sky_tower_1": w = 40; h = 128; px = SkyTower(1); break;
            case "sky_wisp": w = 80; h = 16; px = SkyWisp(); break;
            case "sky_shootingstar": w = 48; h = 12; px = SkyShootingStar(); break;
            case "sky_aurora_0": w = 160; h = 56; px = SkyAurora(0); break;
            case "sky_aurora_1": w = 160; h = 56; px = SkyAurora(1); break;
            case "sky_crystal_0": w = 24; h = 40; px = SkyCrystal(0); break;
            case "sky_crystal_1": w = 24; h = 40; px = SkyCrystal(1); break;
            case "sky_icepeak_0": w = 160; h = 64; px = SkyIcePeak(0); break;
            case "sky_icepeak_1": w = 128; h = 48; px = SkyIcePeak(1); break;
            case "sky_rift": w = 128; h = 32; px = SkyRift(); break;
            case "sky_volcano": w = 160; h = 80; px = SkyVolcano(); break;
            case "sky_ashcloud_0": w = 72; h = 32; px = SkyAshCloud(0); break;
            case "sky_ashcloud_1": w = 72; h = 32; px = SkyAshCloud(1); break;
            case "sky_ember": w = h = 10; px = SkyEmber(); break;
            case "sky_snow": w = h = 7; px = SkySnow(); break;
            // ---------- 合作机关新视觉：协作星印（脚下星盘 / 悬浮双环星徽 / 光柱）
            case "coop_sigil_pad": w = 64; h = 32; px = CoopSigilPad(); break;
            case "coop_sigil_crest": w = 64; h = 72; px = CoopSigilCrest(); break;
            case "coop_light_pillar": w = 16; h = 64; px = CoopLightPillar(); break;
            case "wick_0": w = h = 24; px = Wick(0); break;
                    case "wick_1": w = h = 24; px = Wick(1); break;
                    case "heart_on": w = h = 20; px = Heart(true); break;
                    case "heart_off": w = h = 20; px = Heart(false); break;
                    case "lantern_0": w = h = 32; px = Lantern(0); break;
                    case "lantern_1": w = h = 32; px = Lantern(1); break;
                    case "lantern_2": w = h = 32; px = Lantern(2); break;
                    case "beacon_off": w = 40; h = 64; px = Beacon(false); break;
                    case "beacon_on": w = 40; h = 64; px = Beacon(true); break;

                    // ---------- 敌人
                    case "beetle_0": w = 32; h = 24; px = Beetle(0); break;
                    case "beetle_1": w = 32; h = 24; px = Beetle(1); break;
                    case "beetle_2": w = 32; h = 24; px = Beetle(2); break;
                    case "beetle_3": w = 32; h = 24; px = Beetle(3); break;
                    case "moth_0": w = 32; h = 24; px = Moth(0); break;
                    case "moth_1": w = 32; h = 24; px = Moth(1); break;
                    case "moth_2": w = 32; h = 24; px = Moth(2); break;
                    case "moth_3": w = 32; h = 24; px = Moth(3); break;

                    // ---------- 装饰
                    case "cloud_0": w = 48; h = 24; px = Cloud(0); break;
                    case "cloud_1": w = 48; h = 24; px = Cloud(1); break;
                    case "tree_0": w = 48; h = 80; px = Tree(0); break;
                    case "tree_1": w = 48; h = 80; px = Tree(1); break;
                    case "bush": w = 32; h = 20; px = Bush(); break;
                    case "grass": w = 20; h = 16; px = Grass(); break;
                    case "mushroom": w = 20; h = 20; px = Mushroom(); break;
                    case "glowflower": w = 20; h = 24; px = GlowFlower(); break;
                    case "sign": w = 28; h = 32; px = Sign(); break;
                    case "rock_0": w = 24; h = 16; px = Rock(0); break;
                    case "rock_1": w = 24; h = 16; px = Rock(1); break;

                    // ---------- 特效
                    case "particle": w = h = 12; px = Particle(); break;
                    case "sparkle": w = h = 12; px = Sparkle(); break;
                    case "ring": w = h = 32; px = Ring(); break;
                    case "dustcloud": w = h = 16; px = DustCloud(); break;
                    case "sigfx_beam": w = 48; h = 8; px = SigFxBeam(); break;
                    case "sigfx_paint": w = h = 16; px = SigFxPaint(); break;
                    case "sigfx_fox": w = 40; h = 28; px = SigFxFox(); break;
                    case "sigfx_bolt": w = 12; h = 48; px = SigFxBolt(); break;
                    case "sigfx_moon": w = h = 48; px = SigFxMoon(); break;
                    case "sigfx_sword": w = 8; h = 40; px = SigFxSword(); break;
                    case "sigfx_string": w = 48; h = 2; px = SigFxString(); break;
                    case "sigfx_heart": w = 18; h = 16; px = SigFxHeart(); break;
                    case "sigfx_butterfly": w = 22; h = 20; px = SigFxButterfly(); break;
                    case "sigfx_frost": w = 56; h = 12; px = SigFxFrost(); break;
                    case "sigfx_snow": w = h = 17; px = SigFxSnow(); break;

                    default:
                        if (TryBossPixels(key, out w, out h, out px)) break;
                        Debug.LogWarning("[LumenTrail] 未定义贴图：" + key);
                        return null;
                }
            }

            if (px == null || px.Length != w * h)
            {
                Debug.LogError("[LumenTrail] 贴图尺寸不一致：" + key + " 期望 " + w + "x" + h +
                               "，实际像素数 " + (px == null ? 0 : px.Length));
                return null;
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(px);
            texture.Apply();
            texture.name = key;

            TextureCache[key] = texture;
            return texture;
        }

        static bool TryParseHero(string key, out CharacterDef def, out string pose, out int frame)
        {
            def = null; pose = null; frame = 0;
            if (!key.StartsWith("hero_")) return false;

            var rest = key.Substring(5);
            var sep = rest.IndexOf('_');
            if (sep <= 0) return false;

            var id = rest.Substring(0, sep);
            var tail = rest.Substring(sep + 1);

            var lastUs = tail.LastIndexOf('_');
            if (lastUs > 0)
            {
                int parsed;
                if (int.TryParse(tail.Substring(lastUs + 1), out parsed))
                {
                    pose = tail.Substring(0, lastUs);
                    frame = parsed;
                    def = CharacterCatalog.Get(id);
                    return true;
                }
            }

            pose = tail; frame = 0;
            def = CharacterCatalog.Get(id);
            return true;
        }

        static Color32[] HeroPixels(CharacterDef d, string pose, int frame)
        {
            if (d.premium) return PremiumHeroPixels(d, pose, frame);
            switch (pose)
            {
                case "idle": return HeroIdle(d, frame);
                case "run": return HeroRun(d, frame);
                case "jump": return HeroAir(d, true, false);
                case "fall": return HeroAir(d, false, false);
                case "wall": return HeroWall(d);
                case "dash": return HeroAir(d, false, true);
                case "hurt": return HeroHurt(d, false);
                case "dead": return HeroHurt(d, true);
                case "crouch": return HeroCrouchPose(d, frame);
                case "crouchwalk": return HeroCrouchWalkPose(d, frame);
                case "slide": return HeroSlidePose(d, frame);
                case "landing": return HeroLandingPose(d, frame);
                case "signature": return HeroSignaturePose(d, frame);
                case "crouchin":
                case "slidein":
                case "standup":
                case "airtuck":
                case "skid":
                    return HeroExtraPose(d, pose, frame);
                default: return HeroIdle(d, 0);
            }
        }

        // ============================================================ 地形

        static Color32[] GroundTop(int variant)
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, Soil2);
            var rnd = new System.Random(777 + variant * 31);

            // 土壤杂质
            for (var i = 0; i < 60; i++)
            {
                var x = rnd.Next(w);
                var y = rnd.Next(h);
                px[y * w + x] = rnd.Next(2) == 0 ? Soil1 : Soil3;
            }

            // 苔藓层（顶部 8px，带起伏）
            for (var x = 0; x < w; x++)
            {
                var bump = ((x * 7 + variant * 11) % 6 == 0) ? 1 : 0;
                var depth = 7 + bump;

                for (var y = 0; y < depth; y++)
                {
                    var row = h - 1 - y;
                    var c = y == 0 ? Moss1 : (y < 3 ? Moss1 : (y < 5 ? Moss2 : Moss3));
                    px[row * w + x] = c;
                }

                // 苔藓垂丝
                if (x % 5 == 0 && depth + 2 < h)
                {
                    px[(h - 1 - depth - 1) * w + x] = Moss3;
                }
            }

            Border(px, w, h, Soil3);
            return px;
        }

        static Color32[] GroundFill(int variant)
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, Soil2);
            var rnd = new System.Random(999 + variant * 17);

            for (var i = 0; i < 70; i++)
            {
                var x = rnd.Next(w);
                var y = rnd.Next(h);
                px[y * w + x] = rnd.Next(2) == 0 ? Soil1 : Soil3;
            }

            // 小石块
            for (var i = 0; i < 5; i++)
            {
                var cx = rnd.Next(3, w - 4);
                var cy = rnd.Next(3, h - 4);
                px[cy * w + cx] = Stone2;
                px[cy * w + cx + 1] = Stone2;
                px[(cy + 1) * w + cx] = Stone3;
                px[(cy + 1) * w + cx + 1] = Stone3;
            }

            Border(px, w, h, Soil3);
            return px;
        }

        static Color32[] Stone(int variant)
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, Stone3);

            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var row = y / 8;
                    var off = (row % 2 == 0) ? 0 : 8;
                    var mortar = (y % 8 == 0) || ((x + off) % 16 == 0);
                    px[y * w + x] = mortar ? InkSoft : Stone2;
                }
            }

            // 顶部高光
            for (var x = 0; x < w; x++)
            {
                px[(h - 1) * w + x] = Stone1;
                px[(h - 2) * w + x] = Stone1;
            }

            if (variant == 1)
            {
                var rnd = new System.Random(55);
                for (var i = 0; i < 12; i++)
                    px[rnd.Next(h) * w + rnd.Next(w)] = Stone1;
            }

            Border(px, w, h, Ink);
            return px;
        }

        static Color32[] PlatformBlock(bool edge, bool thin, bool rightSide = false)
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var top = h - 1;
            var thickness = thin ? 8 : 12;

            for (var x = 0; x < w; x++)
            {
                px[top * w + x] = Wood1;
                px[(top - 1) * w + x] = Wood1;

                for (var y = top - thickness; y < top - 1; y++)
                {
                    px[y * w + x] = (y % 4 == 0) ? Wood2 : Wood1;
                }

                // 底面阴影
                px[(top - thickness) * w + x] = Ink;
            }

            // 边缘收口
            if (edge)
            {
                var col = rightSide ? w - 1 : 0;
                var inner = rightSide ? w - 2 : 1;
                for (var y = 0; y < h; y++)
                {
                    px[y * w + col] = new Color32(0, 0, 0, 0);
                    if (y > top - thickness - 1) px[y * w + inner] = Wood2;
                }
            }

            return px;
        }

        static Color32[] Spike(int variant)
        {
            const int w = 32, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var tip = new Color32(0xE8, 0xEE, 0xFC, 0xFF);
            var mid = new Color32(0xA8, 0xB2, 0xC8, 0xFF);
            var dark = new Color32(0x62, 0x6C, 0x86, 0xFF);

            for (var s = 0; s < 4; s++)
            {
                var baseX = 2 + s * 8;
                for (var y = 0; y < h - 3; y++)
                {
                    var t = y / (float)(h - 4);
                    var half = Mathf.RoundToInt(Mathf.Lerp(3.4f, 0f, t));
                    for (var dx = -half; dx <= half; dx++)
                    {
                        var x = baseX + 4 + dx;
                        if (x < 0 || x >= w) continue;
                        px[y * w + x] = dx < 0 ? tip : (dx == 0 ? mid : dark);
                    }
                }
            }

            for (var x = 0; x < w; x++)
            {
                px[x] = dark;
                px[w + x] = mid;
            }

            var shift = variant == 1 ? 1 : 0;
            if (shift > 0) px = px;
            return px;
        }

        static Color32[] Spring(int frame)
        {
            const int w = 32, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var coil = new Color32(0xC0, 0xC8, 0xDA, 0xFF);
            var coilDark = new Color32(0x7A, 0x84, 0x9E, 0xFF);
            var cap = new Color32(0xE0, 0x50, 0x50, 0xFF);
            var capDark = new Color32(0xA0, 0x2A, 0x2A, 0xFF);

            // 压缩程度：0=伸长 1=压缩 2=正常
            var compress = frame == 1 ? 6 : (frame == 0 ? 2 : 0);
            var capY = h - 6 - compress;

            // 底座
            Rect(px, w, h, 4, 0, 24, 3, coilDark);

            // 弹簧圈
            for (var y = 3; y < capY; y++)
            {
                var left = (y % 2 == 0) ? 7 : 9;
                var right = (y % 2 == 0) ? 24 : 22;
                for (var x = left; x <= right; x++)
                {
                    px[y * w + x] = (y % 2 == 0) ? coil : coilDark;
                }
            }

            // 顶盖
            Rect(px, w, h, 4, capY, 24, 5, cap);
            Rect(px, w, h, 4, capY, 24, 1, capDark);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Crate()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, Wood2);

            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var plank = (y % 8 == 0);
                    px[y * w + x] = plank ? Wood2 : Wood1;
                }
            }

            // 对角加固
            for (var i = 0; i < w; i++)
            {
                if (i < h)
                {
                    px[i * w + i] = Wood2;
                    px[i * w + (w - 1 - i)] = Wood2;
                }
            }

            Border(px, w, h, Ink);
            Border(px, w, h, Ink);
            return px;
        }

        static Color32[] Door(bool open)
        {
            const int w = 32, h = 48;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var frame = new Color32(0x50, 0x38, 0x24, 0xFF);
            var frameL = new Color32(0x74, 0x54, 0x34, 0xFF);
            var gate = new Color32(0x2A, 0x2E, 0x40, 0xFF);
            var bar = new Color32(0x9A, 0xA2, 0xB8, 0xFF);

            // 门框
            Rect(px, w, h, 0, 0, 32, 48, frame);
            Rect(px, w, h, 0, 46, 32, 2, frameL);

            if (open)
            {
                // 打开：只剩框架 + 光
                Rect(px, w, h, 4, 4, 24, 42, new Color32(0xFF, 0xF0, 0xB0, 0x33));
            }
            else
            {
                // 关闭：栅栏
                Rect(px, w, h, 4, 4, 24, 42, gate);
                for (var x = 6; x < 28; x += 6)
                    Rect(px, w, h, x, 4, 3, 42, bar);
                Rect(px, w, h, 4, 24, 24, 3, bar);
            }

            Outline(px, w, h, Ink);
            return px;
        }

        // ------------------------------------------------------------ 道具（PICKUP）

        /// <summary>回血道具：红心 + 光晕。</summary>
        static Color32[] PickupHeart()
        {
            const int w = 28, h = 28;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var glow = new Color32(1f > 0 ? (byte)255 : (byte)0, 80, 100, 0x50);
            var red = new Color32(0xFF, 0x4A, 0x5E, 0xFF);
            var redLight = new Color32(0xFF, 0x96, 0xA4, 0xFF);
            var dark = new Color32(0x8A, 0x1E, 0x2E, 0xFF);

            // 光晕
            Circle(px, w, h, 14, 14, 13, glow);

            // 心形
            Circle(px, w, h, 10, 17, 5, red);
            Circle(px, w, h, 18, 17, 5, red);
            for (var y = 4; y < 15; y++)
            {
                var t = (15 - y) / 11f;
                var half = Mathf.RoundToInt(Mathf.Lerp(10f, 1f, t));
                for (var x = 14 - half; x < 14 + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = red;
                }
            }

            // 高光与暗部
            Circle(px, w, h, 9, 19, 2, redLight);
            px[9 * w + 10] = redLight;
            px[8 * w + 11] = redLight;
            for (var x = 6; x < 22; x++) px[7 * w + x] = dark;

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>跳跃鞋：绿色靴子 + 向上箭头。</summary>
        static Color32[] PickupBoots()
        {
            const int w = 28, h = 28;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var glow = new Color32(80, 255, 140, 0x50);
            var boot = new Color32(0x3E, 0xC8, 0x6E, 0xFF);
            var bootDark = new Color32(0x1E, 0x7A, 0x40, 0xFF);
            var sole = new Color32(0x2A, 0x32, 0x3C, 0xFF);
            var arrow = new Color32(0xFF, 0xFF, 0xB0, 0xFF);

            Circle(px, w, h, 14, 14, 13, glow);

            // 靴身
            Rect(px, w, h, 8, 6, 8, 13, boot);
            Rect(px, w, h, 8, 6, 2, 13, bootDark);
            Rect(px, w, h, 14, 6, 6, 5, boot);      // 鞋头
            Rect(px, w, h, 6, 3, 16, 3, sole);      // 鞋底

            // 向上箭头
            for (var i = 0; i < 5; i++)
            {
                px[(20 + i) * w + (14 - i)] = arrow;
                px[(20 + i) * w + (14 + i)] = arrow;
            }
            for (var y = 20; y < 25; y++) px[y * w + 14] = arrow;

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>护盾：蓝色六边形。</summary>
        static Color32[] PickupShield()
        {
            const int w = 28, h = 28;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var glow = new Color32(100, 180, 255, 0x50);
            var light = new Color32(0x7A, 0xD8, 0xFF, 0xFF);
            var mid = new Color32(0x3E, 0x9E, 0xE8, 0xFF);
            var dark = new Color32(0x1A, 0x5A, 0xA0, 0xFF);

            Circle(px, w, h, 14, 14, 13, glow);

            // 六边形
            for (var y = 3; y < 25; y++)
            {
                var t = Mathf.Abs(y - 14) / 11f;
                var half = Mathf.RoundToInt(Mathf.Lerp(11f, 5f, t));
                for (var x = 14 - half; x < 14 + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = mid;
                }
            }

            // 高光
            for (var y = 8; y < 20; y++)
            {
                px[y * w + 10] = light;
                px[y * w + 11] = light;
            }

            // 边缘加深
            for (var y = 4; y < 24; y++)
            {
                var t = Mathf.Abs(y - 14) / 11f;
                var half = Mathf.RoundToInt(Mathf.Lerp(11f, 5f, t));
                if (14 + half - 1 < w) px[y * w + (14 + half - 1)] = dark;
            }

            Outline(px, w, h, Ink);
            return px;
        }

        // ------------------------------------------------------------ 新增道具（PICKUP 2）

        /// <summary>光之磁铁：U 形磁铁 + 上方吸附光点。</summary>
        static Color32[] PickupMagnet()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var gold = new Color32(255, 202, 58, 255);
            var light = new Color32(255, 244, 168, 255);
            var dark = new Color32(188, 128, 12, 255);
            var pole = new Color32(245, 250, 255, 255);
            var spark = new Color32(255, 255, 220, 255);

            // U 形：左右两腿 + 底部圆弧
            Rect(px, w, h, 8, 8, 6, 13, gold);      // 左腿
            Rect(px, w, h, 19, 8, 6, 13, gold);     // 右腿
            Circle(px, w, h, 16, 20, 8, gold);      // 底部
            // 挖空中间
            Rect(px, w, h, 14, 8, 5, 12, new Color32(0, 0, 0, 0));
            Circle(px, w, h, 16, 18, 4, new Color32(0, 0, 0, 0));

            // 磁极
            Rect(px, w, h, 8, 8, 6, 4, pole);
            Rect(px, w, h, 19, 8, 6, 4, pole);

            // 高光与暗部
            Rect(px, w, h, 9, 13, 2, 8, light);
            Rect(px, w, h, 20, 13, 2, 8, light);
            Rect(px, w, h, 23, 13, 2, 8, dark);

            // 吸附光点
            px[6 * w + 16] = spark;
            px[5 * w + 15] = spark;
            px[5 * w + 17] = spark;
            px[4 * w + 12] = new Color32(255, 255, 200, 160);
            px[4 * w + 20] = new Color32(255, 255, 200, 160);

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>缓冲护符：竖直羽片 + 两侧气流线。</summary>
        static Color32[] PickupFeather()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var white = new Color32(244, 248, 255, 255);
            var light = new Color32(255, 255, 255, 255);
            var cyan = new Color32(130, 200, 246, 255);
            var stem = new Color32(120, 150, 196, 255);

            // 羽片（逐行宽度）
            var rows = new[]
            {
                (5, 15, 17), (6, 14, 18), (7, 13, 19), (8, 12, 20),
                (9, 12, 20), (10, 11, 21), (11, 11, 21), (12, 11, 21),
                (13, 11, 21), (14, 12, 20), (15, 12, 20), (16, 13, 19),
                (17, 13, 19), (18, 14, 18), (19, 14, 18)
            };

            foreach (var (y, xl, xr) in rows)
            {
                if (y < 0 || y >= h) continue;
                for (var x = xl; x <= xr; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = white;
                }
            }

            // 羽轴
            for (var y = 4; y < 26; y++)
                if (y < h) px[y * w + 16] = stem;

            // 羽枝纹路
            for (var i = 0; i < rows.Length; i += 2)
            {
                var (y, xl, xr) = rows[i];
                if (y < 0 || y >= h) continue;
                for (var x = xl; x < 16; x++)
                    if (x >= 0 && x < w) px[y * w + x] = new Color32(216, 230, 248, 255);
                for (var x = 17; x <= xr; x++)
                    if (x >= 0 && x < w) px[y * w + x] = new Color32(216, 230, 248, 255);
            }

            // 高光
            foreach (var (y, xl, xr) in rows)
            {
                if (y < 0 || y >= h) continue;
                if (xl + 1 >= 0 && xl + 1 < w) px[y * w + xl + 1] = light;
                if (xr >= 0 && xr < w) px[y * w + xr] = cyan;
            }

            // 气流线
            Rect(px, w, h, 5, 22, 5, 1, new Color32(150, 212, 250, 200));
            Rect(px, w, h, 23, 22, 5, 1, new Color32(150, 212, 250, 200));
            Rect(px, w, h, 4, 26, 5, 1, new Color32(150, 212, 250, 140));
            Rect(px, w, h, 24, 26, 5, 1, new Color32(150, 212, 250, 140));

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>时光沙漏：上下木框 + 玻璃腔 + 沙流。</summary>
        static Color32[] PickupHourglass()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var gold = new Color32(255, 196, 48, 255);
            var light = new Color32(255, 240, 158, 255);
            var dark = new Color32(180, 118, 8, 255);
            var glass = new Color32(186, 222, 250, 150);
            var sand = new Color32(255, 150, 58, 255);

            // 上下木框
            Rect(px, w, h, 5, 4, 22, 4, gold);
            Rect(px, w, h, 5, 24, 22, 4, gold);
            Rect(px, w, h, 6, 4, 14, 1, light);
            Rect(px, w, h, 5, 7, 22, 1, dark);
            Rect(px, w, h, 5, 27, 22, 1, dark);

            // 上玻璃腔（倒三角）
            for (var i = 0; i < 8; i++)
            {
                var y = 8 + i;
                var half = (int)System.Math.Round(9 * (1 - i / 8.0));
                for (var x = 16 - half; x < 16 + half; x++)
                    if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = glass;
            }

            // 下玻璃腔（正三角）
            for (var i = 0; i < 8; i++)
            {
                var y = 16 + i;
                var half = (int)System.Math.Round(1 + i * 0.95);
                for (var x = 16 - half; x < 16 + half; x++)
                    if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = glass;
            }

            // 上方残沙
            for (var y = 13; y < 16; y++)
            {
                var half = (int)System.Math.Round((16 - y) * 0.9);
                for (var x = 16 - half; x < 16 + half; x++)
                    if (x >= 0 && x < w) px[y * w + x] = sand;
            }

            // 落沙
            for (var y = 16; y < 21; y++)
                if (y < h) px[y * w + 16] = sand;

            // 下方沙堆
            for (var y = 19; y < 24; y++)
            {
                var half = (int)System.Math.Round((y - 18) * 1.4);
                for (var x = 16 - half; x < 16 + half; x++)
                    if (x >= 0 && x < w) px[y * w + x] = sand;
            }

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>生命灯：暖光提灯 + 灯罩里的小红心（回满生命并提升上限）。</summary>
        static Color32[] PickupLifeLamp()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var glow = new Color32(255, 200, 90, 0x50);
            var cap = new Color32(0x6B, 0x4A, 0x2A, 0xFF);
            var glass = new Color32(0xFF, 0xE2, 0x8A, 0xFF);
            var glassDark = new Color32(0xE0, 0xA8, 0x40, 0xFF);
            var baseC = new Color32(0x8A, 0x63, 0x33, 0xFF);
            var heart = new Color32(0xFF, 0x4A, 0x5E, 0xFF);
            var heartHi = new Color32(0xFF, 0x96, 0xA4, 0xFF);

            Circle(px, w, h, 16, 16, 14, glow);

            // 灯座（底部，y 轴向上）
            Rect(px, w, h, 11, 4, 10, 2, baseC);
            Rect(px, w, h, 9, 6, 14, 3, baseC);

            // 灯罩
            Rect(px, w, h, 10, 9, 12, 15, glass);
            Rect(px, w, h, 10, 9, 2, 15, glassDark);
            Rect(px, w, h, 20, 9, 2, 15, glassDark);

            // 灯盖（顶部）
            Rect(px, w, h, 11, 24, 10, 3, cap);
            Rect(px, w, h, 13, 27, 6, 2, cap);

            // 灯罩里的小红心
            Circle(px, w, h, 14, 17, 2, heart);
            Circle(px, w, h, 18, 17, 2, heart);
            for (var y = 11; y <= 16; y++)
            {
                var t = (y - 11) / 5f;
                var half = Mathf.RoundToInt(Mathf.Lerp(1f, 4f, t));
                for (var x = 16 - half; x < 16 + half; x++)
                    if (x >= 0 && x < w) px[y * w + x] = heart;
            }
            px[18 * w + 13] = heartHi;

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>冲刺水晶：青色菱形水晶 + 三道速度线（本关空中冲刺 +1）。</summary>
        static Color32[] PickupDashCrystal()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var glow = new Color32(90, 220, 255, 0x50);
            var body = new Color32(0x5A, 0xD8, 0xFF, 0xFF);
            var bodyDark = new Color32(0x1E, 0x7A, 0xC0, 0xFF);
            var bodyHi = new Color32(0xD8, 0xF6, 0xFF, 0xFF);
            var streak = new Color32(0xFF, 0xFF, 0xFF, 0xC0);

            Circle(px, w, h, 16, 16, 14, glow);

            // 菱形水晶：左半亮、右半暗
            for (var y = 5; y <= 27; y++)
            {
                var d = Mathf.Abs(y - 16);
                var half = Mathf.Max(0, 8 - d);
                for (var x = 16 - half; x <= 16 + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = x < 16 ? bodyHi : body;
                }
                if (half > 2) px[y * w + 16 + half - 1] = bodyDark;
            }

            // 速度线
            for (var i = 0; i < 5; i++) px[12 * w + 2 + i] = streak;
            for (var i = 0; i < 7; i++) px[16 * w + 1 + i] = streak;
            for (var i = 0; i < 5; i++) px[20 * w + 2 + i] = streak;

            Outline(px, w, h, Ink);
            return px;
        }

        /// <summary>幸运方块：等距立方体 + 粗问号。</summary>
        static Color32[] PickupLucky()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var topC = new Color32(255, 228, 116, 255);
            var leftC = new Color32(240, 184, 60, 255);
            var rightC = new Color32(196, 132, 28, 255);
            var edgeHi = new Color32(255, 250, 200, 255);
            var q = new Color32(52, 26, 140, 255);
            var qHi = new Color32(140, 116, 235, 255);

            const int cx = 16, topY = 5, midY = 15, botY = 26, hw = 9;

            // 顶面菱形
            for (var y = topY; y <= midY + 3; y++)
            {
                var half = (int)System.Math.Round(hw * (1 - System.Math.Abs(y - (topY + midY - 4) / 2.0)
                              / ((midY + 3 - topY) / 2.0)));
                for (var x = cx - half; x <= cx + half; x++)
                    if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = topC;
            }

            // 左面
            for (var y = midY - 4; y <= botY; y++)
            {
                for (var x = cx - hw; x <= cx; x++)
                {
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    var inside = (x - (cx - hw)) <= (cx - x) + (botY - y) ;
                    if (inside) px[y * w + x] = leftC;
                }
            }

            // 右面
            for (var y = midY - 4; y <= botY; y++)
            {
                for (var x = cx; x <= cx + hw; x++)
                {
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    var inside = (cx + hw - x) <= (x - cx) + (botY - y);
                    if (inside) px[y * w + x] = rightC;
                }
            }

            // 边缘高光
            for (var i = 0; i < hw; i++)
            {
                var x = cx - hw + i;
                var y = topY + (hw - i) * (midY - 4 - topY) / hw;
                if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = edgeHi;

                var x2 = cx + i;
                var y2 = topY + i * (midY - 4 - topY) / hw;
                if (x2 >= 0 && x2 < w && y2 >= 0 && y2 < h) px[y2 * w + x2] = edgeHi;
            }

            // 问号（粗 3px）
            Rect(px, w, h, 12, 11, 8, 3, q);     // 顶横
            Rect(px, w, h, 11, 14, 2, 2, q);     // 左竖
            Rect(px, w, h, 19, 14, 2, 4, q);     // 右竖
            Rect(px, w, h, 17, 18, 3, 1, q);     // 底钩
            Rect(px, w, h, 15, 19, 2, 3, q);     // 竖杆
            Rect(px, w, h, 15, 23, 2, 2, q);     // 点

            // 问号高光
            Rect(px, w, h, 12, 11, 7, 1, qHi);
            Rect(px, w, h, 11, 14, 1, 2, qHi);
            Rect(px, w, h, 15, 23, 1, 2, qHi);

            // 闪光
            var sp = new Color32(255, 255, 235, 255);
            px[6 * w + 25] = sp;
            px[6 * w + 24] = sp;
            px[6 * w + 26] = sp;
            px[5 * w + 25] = sp;
            px[7 * w + 25] = sp;

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Key()
        {
            const int w = 20, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var gold = new Color32(0xFF, 0xD8, 0x5A, 0xFF);
            var goldD = new Color32(0xC8, 0x9A, 0x1E, 0xFF);

            // 环
            Circle(px, w, h, 6, 13, 5, gold);
            Circle(px, w, h, 6, 13, 3, new Color32(0, 0, 0, 0));

            // 柄
            Rect(px, w, h, 10, 12, 8, 3, gold);
            Rect(px, w, h, 15, 9, 2, 3, gold);
            Rect(px, w, h, 12, 9, 2, 3, gold);

            Outline(px, w, h, Ink);
            return px;
        }

        // ============================================================ 收集与目标

        static void PickSet(Color32[] px, int w, int h, int x, int yFromTop, Color32 c)
        {
            if (x < 0 || x >= w || yFromTop < 0 || yFromTop >= h) return;
            px[(h - 1 - yFromTop) * w + x] = c;
        }

        static Color32 PickMix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t));
        }

        /// <summary>独立的柔光晕贴图（白底+径向alpha），运行时按尘/点分别染色，避免把所有东西都画成生硬的十字。</summary>
        static Color32[] EndlessHalo(int n)
        {
            var px = Fill(n, n, new Color32(255, 255, 255, 0));
            float c = (n - 1) * 0.5f, rad = n * 0.5f;
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    float dx = x - c, dy = y - c, d = Mathf.Sqrt(dx * dx + dy * dy) / rad;
                    if (d >= 1f) continue;
                    float t = 1f - d;
                    byte a = (byte)Mathf.Clamp(Mathf.Pow(t, 2.15f) * 235f, 0f, 235f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            return px;
        }

        /// <summary>
        /// 光屑：24×24 手绘像素晶片。深靛描边、四象限不同明度的琥珀切面、中心脊线、左上高光与右下青蓝返光，
        /// 三帧只改变高光/小星芒的位置和亮度，不再是旧版一团棕黄圆点。
        /// </summary>
        static Color32[] EndlessDustShard(int frame)
        {
            const int w = 24, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            // 低透明暖色光晕（自带柔和外圈）
            float glowStrength = frame == 1 ? 1.22f : frame == 2 ? 0.82f : 1f;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    float dx = x - 11.5f, dy = y - 11.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 11.5f) continue;
                    float t = 1f - d / 11.5f;
                    px[(h - 1 - y) * w + x] = new Color32(255, 176, 66, (byte)Mathf.Clamp(Mathf.Pow(t, 2.3f) * 92f * glowStrength, 0f, 110f));
                }

            var inside = new bool[w, h];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    float half;
                    if (y < 8) half = 0.75f + (y - 2) * (6.25f / 6f);
                    else if (y <= 13) half = 7.0f;
                    else half = Mathf.Max(0.75f, 7.0f - (y - 13) * (6.25f / 9f));
                    inside[x, y] = y >= 2 && y <= 22 && Mathf.Abs(x - 11.5f) <= half;
                }
            for (var y = 2; y <= 22; y++)
                for (var x = 3; x <= 20; x++)
                {
                    if (!inside[x, y]) continue;
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1 || !inside[x - 1, y] || !inside[x + 1, y] || !inside[x, y - 1] || !inside[x, y + 1];
                    if (edge) { PickSet(px, w, h, x, y, new Color32(78, 43, 61, 255)); continue; }
                    bool left = x <= 11;
                    Color32 c;
                    if (y < 8) c = left ? new Color32(255, 247, 201, 255) : new Color32(255, 222, 107, 255);
                    else if (y <= 13) c = left ? new Color32(255, 227, 113, 255) : new Color32(246, 176, 53, 255);
                    else c = left ? new Color32(246, 168, 52, 255) : new Color32(201, 111, 37, 255);
                    // 内切面的明暗线：让晶片不是一块平涂菱形。
                    float dx = x - 11.5f, dy = y - 11.5f;
                    if (y < 12 && Mathf.Abs(dy - dx * 0.68f) < 0.55f) c = PickMix(c, new Color32(255, 246, 175, 255), 0.56f);
                    if (y > 12 && Mathf.Abs(dy + dx * 0.62f) < 0.55f) c = PickMix(c, new Color32(173, 88, 43, 255), 0.48f);
                    if (x == 11 || x == 12) c = PickMix(c, new Color32(255, 252, 223, 255), 0.46f);
                    if (x == 5 || x == 18) c = PickMix(c, new Color32(255, 243, 188, 255), 0.35f);
                    PickSet(px, w, h, x, y, c);
                }
            // 切面高光/青蓝折射（随帧换位，形成流动星芒）
            if (frame == 1) { PickSet(px, w, h, 9, 9, new Color32(255, 255, 248, 255)); PickSet(px, w, h, 10, 9, new Color32(255, 255, 238, 255)); PickSet(px, w, h, 9, 10, new Color32(255, 251, 210, 255)); }
            else { PickSet(px, w, h, 8, 9, new Color32(255, 255, 240, 255)); PickSet(px, w, h, 9, 8, new Color32(255, 252, 216, 255)); PickSet(px, w, h, 9, 9, new Color32(255, 242, 165, 255)); }
            PickSet(px, w, h, 13, 15, new Color32(188, 251, 241, 255)); PickSet(px, w, h, 14, 16, new Color32(157, 231, 221, 255));
            // 晶片外的小星点（三帧不同）
            Color32 spark = new Color32(255, 243, 182, (byte)(frame == 2 ? 210 : 255));
            int sx = frame == 0 ? 20 : frame == 1 ? 21 : 3, sy = frame == 0 ? 4 : frame == 1 ? 6 : 6;
            PickSet(px, w, h, sx, sy, new Color32(255, 252, 232, 255));
            PickSet(px, w, h, sx - 1, sy, spark); PickSet(px, w, h, sx + 1, sy, spark); PickSet(px, w, h, sx, sy - 1, spark); PickSet(px, w, h, sx, sy + 1, spark);
            return px;
        }

        /// <summary>
        /// 光点：40×40 手绘像素「曜光星核」。层叠暖金光晕→四向柔芒→深色描边圆核→由橙到乳白的同心切面，
        /// 右下青蓝折射、左上白热高光、外圈旋转的小星子；三帧轻微呼吸+相位轮转。与细碎晶片的光屑明显区分。
        /// </summary>
        static Color32[] EndlessLightCore(int frame)
        {
            const int w = 40, h = 40;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            float cx = 19.5f, cy = 19.5f;
            // 大范围暖光晕；外圈偏金橙、内圈渐亮。
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 19.3f) continue;
                    float t = 1f - d / 19.3f;
                    byte a = (byte)Mathf.Clamp(Mathf.Pow(t, 2.05f) * 124f * (frame == 1 ? 1.12f : 1f), 0f, 140f);
                    Color32 gc = PickMix(new Color32(255, 152, 57, 255), new Color32(255, 223, 112, 255), Mathf.Clamp01((14f - d) / 8f));
                    px[(h - 1 - y) * w + x] = new Color32(gc.r, gc.g, gc.b, a);
                }
            // 四向柔金长芒（很细、外侧渐隐；是星核的“光”而非生硬大十字）
            for (var y = 6; y <= 33; y++)
                for (var x = 6; x <= 33; x++)
                {
                    float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 11.6f || d > 18.5f) continue;
                    float along = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)), cross = Mathf.Min(Mathf.Abs(dx), Mathf.Abs(dy));
                    float width = Mathf.Max(0.35f, 1.75f * (1f - along / 19f));
                    if (cross <= width)
                    {
                        byte a = (byte)Mathf.Lerp(95f, 230f, Mathf.Clamp01((along - 11f) / 6f));
                        var rc = PickMix(new Color32(255, 171, 66, 255), new Color32(255, 244, 190, 255), Mathf.Clamp01((17.5f - d) / 5f));
                        px[(h - 1 - y) * w + x] = new Color32(rc.r, rc.g, rc.b, a);
                    }
                }
            // 主星核：深梅色1px描边 + 从外橙到内白的同心切面
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 12.35f) continue;
                    if (d > 11.25f) { PickSet(px, w, h, x, y, new Color32(76, 41, 58, 255)); continue; }
                    Color32 c;
                    if (d > 10.1f) c = new Color32(227, 133, 43, 255);
                    else if (d > 8.5f) c = new Color32(255, 183, 55, 255);
                    else if (d > 6.6f) c = new Color32(255, 212, 77, 255);
                    else if (d > 4.2f) c = new Color32(255, 236, 133, 255);
                    else if (d > 2.1f) c = new Color32(255, 249, 199, 255);
                    else c = new Color32(255, 255, 244, 255);
                    // 右下青蓝折射弧（与左下暖金形成冷暖对比）
                    if (dx > 1.3f && dy > 1.0f && d > 4.6f && d < 8.0f) c = PickMix(c, new Color32(142, 234, 228, 255), 0.48f);
                    // 左下淡紫暖反光
                    if (dx < -3.5f && dy > 2.0f && d > 6.3f && d < 9.2f) c = PickMix(c, new Color32(255, 194, 142, 255), 0.38f);
                    PickSet(px, w, h, x, y, c);
                }
            // 主高光（左上乳白弧形）和内核最亮处
            for (var k = 0; k < 6; k++) { PickSet(px, w, h, 14 - (k > 3 ? 1 : 0), 14 - k + 1, new Color32(255, 255, 247, 255)); PickSet(px, w, h, 15, 13 - k + 1, PickMix(new Color32(255, 254, 234, 255), new Color32(255, 255, 255, 255), 0.45f)); }
            PickSet(px, w, h, 19, 19, new Color32(255, 255, 255, 255)); PickSet(px, w, h, 20, 19, new Color32(255, 255, 249, 255)); PickSet(px, w, h, 19, 20, new Color32(255, 255, 237, 255));
            // 环绕的小星子：随帧转动12°，亮度呼吸
            float off = frame * 12f * Mathf.Deg2Rad;
            for (var k = 0; k < 8; k++)
            {
                float ang = k * 45f * Mathf.Deg2Rad + off;
                float rr = (k % 2 == 0) ? 14.3f : 13.6f;
                int sx = Mathf.RoundToInt(cx + Mathf.Cos(ang) * rr), sy = Mathf.RoundToInt(cy + Mathf.Sin(ang) * rr);
                byte a = (byte)((k % 2 == 0) ? 225 : 160);
                Color32 cc = k % 2 == 0 ? new Color32(255, 247, 186, a) : new Color32(255, 215, 122, a);
                PickSet(px, w, h, sx, sy, new Color32(255, 253, 232, a));
                if (k % 2 == 0) { PickSet(px, w, h, sx - 1, sy, cc); PickSet(px, w, h, sx + 1, sy, cc); PickSet(px, w, h, sx, sy - 1, cc); PickSet(px, w, h, sx, sy + 1, cc); }
            }
            return px;
        }

        static Color32[] Dust(int frame)
        {
            const int w = 16, h = 16;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var sizes = new[] { 5, 4, 3, 4 };
            var r = sizes[frame % 4];

            Circle(px, w, h, 8, 8, r, Lumen2);
            Circle(px, w, h, 8, 8, r - 1, Lumen1);
            px[9 * w + 8] = new Color32(0xFF, 0xFF, 0xFF, 0xFF);

            // 光晕
            Circle(px, w, h, 8, 8, r + 2, new Color32(0xFF, 0xD0, 0x60, 0x44));

            return px;
        }

        static Color32[] Wick(int frame)
        {
            const int w = 24, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            // 外焰
            var flick = frame == 0 ? 0 : 1;
            Circle(px, w, h, 12, 11 + flick, 8, new Color32(0xFF, 0xC0, 0x40, 0x66));
            Circle(px, w, h, 12, 11 + flick, 6, Lumen3);
            Circle(px, w, h, 12, 12 + flick, 4, Lumen2);
            Circle(px, w, h, 12, 13 + flick, 2, Lumen1);

            // 灯芯底座
            Rect(px, w, h, 10, 3, 4, 3, new Color32(0x50, 0x38, 0x24, 0xFF));

            return px;
        }

        static Color32[] Heart(bool on)
        {
            const int w = 20, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var main = on ? new Color32(0xFF, 0x5A, 0x6A, 0xFF) : new Color32(0x3E, 0x34, 0x48, 0xFF);
            var light = on ? new Color32(0xFF, 0x94, 0xA0, 0xFF) : new Color32(0x4E, 0x44, 0x58, 0xFF);

            string[] shape =
            {
                "00000000000000000000",
                "00000000000000000000",
                "00011100000111000000",
                "00111110001111100000",
                "01111111011111110000",
                "11111111111111111000",
                "11111111111111111000",
                "11111111111111111000",
                "11111111111111111000",
                "01111111111111110000",
                "00111111111111100000",
                "00011111111111000000",
                "00001111111110000000",
                "00000111111100000000",
                "00000011111000000000",
                "00000001110000000000",
                "00000000100000000000",
                "00000000000000000000",
                "00000000000000000000",
                "00000000000000000000"
            };

            for (var y = 0; y < h; y++)
            {
                var row = shape[h - 1 - y];
                for (var x = 0; x < w; x++)
                {
                    if (row[x] != '1') continue;
                    px[y * w + x] = main;
                }
            }

            if (on)
            {
                px[14 * w + 5] = light;
                px[15 * w + 5] = light;
                px[14 * w + 6] = light;
            }

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Lantern(int frame)
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var metal = new Color32(0xC8, 0xA8, 0x50, 0xFF);
            var metalD = new Color32(0x8A, 0x70, 0x2A, 0xFF);
            var glass = new Color32(0xFF, 0xE8, 0x90, 0xFF);

            // 提环
            Rect(px, w, h, 14, 26, 4, 5, metalD);

            // 灯体
            Rect(px, w, h, 8, 8, 16, 18, metalD);
            Rect(px, w, h, 10, 10, 12, 14, glass);

            // 光
            var flick = frame == 1 ? 2 : 0;
            Circle(px, w, h, 16, 17 - flick, 4, new Color32(0xFF, 0xF8, 0xC0, 0xFF));

            // 顶盖与底
            Rect(px, w, h, 6, 24, 20, 3, metal);
            Rect(px, w, h, 9, 6, 14, 3, metal);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Beacon(bool on)
        {
            const int w = 40, h = 64;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var stone = Stone2;
            var stoneL = Stone1;
            var dark = Stone3;

            // 塔身（梯形）
            for (var y = 0; y < 44; y++)
            {
                var t = y / 43f;
                var half = Mathf.RoundToInt(Mathf.Lerp(15f, 9f, t));
                for (var x = 20 - half; x < 20 + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = (x < 20 - half + 3) ? stoneL : stone;
                }
            }

            // 底座
            Rect(px, w, h, 2, 0, 36, 5, dark);
            Rect(px, w, h, 5, 44, 30, 4, dark);

            // 灯室
            Rect(px, w, h, 8, 48, 24, 12, dark);
            var lightColor = on ? new Color32(0xFF, 0xF4, 0xA0, 0xFF) : new Color32(0x3E, 0x38, 0x50, 0xFF);
            Rect(px, w, h, 10, 50, 20, 8, lightColor);

            // 塔顶
            Rect(px, w, h, 12, 60, 16, 3, stoneL);

            if (on)
            {
                // 光柱
                for (var y = 52; y < h; y++)
                {
                    for (var x = 0; x < w; x++)
                    {
                        if (px[y * w + x].a == 0 || px[y * w + x].Equals(dark))
                        {
                            if (Mathf.Abs(x - 20) < 16)
                                px[y * w + x] = new Color32(0xFF, 0xF4, 0xA0, 0x55);
                        }
                    }
                }
            }

            Outline(px, w, h, Ink);
            return px;
        }

        // ============================================================ 敌人

        static Color32[] Beetle(int frame)
        {
            const int w = 32, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var shell = new Color32(0x4E, 0x7A, 0x3E, 0xFF);
            var shellL = new Color32(0x76, 0xA8, 0x5A, 0xFF);
            var shellD = new Color32(0x2E, 0x4E, 0x28, 0xFF);
            var leg = new Color32(0x33, 0x2A, 0x22, 0xFF);
            var eye = new Color32(0xFF, 0xD8, 0x40, 0xFF);

            // 腿（4 帧交替）
            var legPhase = frame % 4;
            for (var i = 0; i < 3; i++)
            {
                var lx = 8 + i * 7;
                var up = (legPhase + i) % 2 == 0;
                Rect(px, w, h, lx, 0, 2, up ? 4 : 2, leg);
                Rect(px, w, h, lx + 1, 0, 3, 1, leg);
            }

            // 甲壳
            for (var y = 4; y < 20; y++)
            {
                var t = (y - 4) / 15f;
                var half = Mathf.RoundToInt(Mathf.Lerp(12f, 6f, Mathf.Abs(t - 0.45f) * 1.6f));
                for (var x = 16 - half; x < 16 + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    px[y * w + x] = (x < 16) ? shellL : shell;
                }
            }

            // 甲壳分缝
            for (var y = 6; y < 19; y++) px[y * w + 16] = shellD;

            // 头
            Rect(px, w, h, 11, 19, 10, 5, shellD);
            Rect(px, w, h, 12, 21, 3, 2, eye);
            Rect(px, w, h, 17, 21, 3, 2, eye);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Moth(int frame)
        {
            const int w = 32, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var wing = new Color32(0xD8, 0xE0, 0xF8, 0xDD);
            var wingD = new Color32(0x8A, 0x96, 0xC0, 0xFF);
            var body = new Color32(0x50, 0x46, 0x6A, 0xFF);
            var glow = new Color32(0xFF, 0xF0, 0x90, 0xFF);

            // 翅膀扇动：4 帧
            var spread = new[] { 12, 9, 4, 9 }[frame % 4];
            var lift = new[] { 2, 5, 7, 5 }[frame % 4];

            for (var i = 1; i <= spread; i++)
            {
                var y = 12 + (lift * i) / spread;
                var lx = 16 - i;
                var rx = 15 + i;
                if (lx >= 0 && y < h) px[y * w + lx] = wing;
                if (lx >= 0 && y + 1 < h) px[(y + 1) * w + lx] = wingD;
                if (rx < w && y < h) px[y * w + rx] = wing;
                if (rx < w && y + 1 < h) px[(y + 1) * w + rx] = wingD;
            }

            // 身体
            Rect(px, w, h, 14, 6, 4, 12, body);
            // 触角
            Rect(px, w, h, 13, 18, 1, 4, body);
            Rect(px, w, h, 18, 18, 1, 4, body);
            // 发光
            Rect(px, w, h, 15, 8, 2, 2, glow);

            Outline(px, w, h, Ink);
            return px;
        }

        // ============================================================ 装饰

        static Color32[] Cloud(int variant)
        {
            const int w = 48, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var white = new Color32(0xE8, 0xF0, 0xFF, 0xFF);
            var shade = new Color32(0xB8, 0xC8, 0xE8, 0xFF);

            var o = variant * 5;
            Circle(px, w, h, 14 + o / 2, 13, 8, white);
            Circle(px, w, h, 24, 16, 9, white);
            Circle(px, w, h, 34 - o / 2, 12, 7, white);

            for (var x = 0; x < w; x++)
            {
                for (var y = 0; y < h; y++)
                {
                    if (px[y * w + x].a == 0) continue;
                    if (y < 10 && px[(y + 1) * w + x].a == 0) px[y * w + x] = shade;
                }
            }

            return px;
        }

        static Color32[] Tree(int variant)
        {
            const int w = 48, h = 80;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var trunk = Wood2;
            var trunkD = new Color32(0x4A, 0x32, 0x1E, 0xFF);
            var leafA = Moss2;
            var leafB = Moss3;
            var leafC = new Color32(0x62, 0xA8, 0x48, 0xFF);

            // 树干
            Rect(px, w, h, 21, 0, 7, 34, trunk);
            Rect(px, w, h, 21, 0, 3, 34, trunkD);

            // 枝干
            Rect(px, w, h, 14, 26, 8, 3, trunk);
            Rect(px, w, h, 27, 30, 8, 3, trunk);

            // 树冠（多层圆形）
            var off = variant * 3;
            Circle(px, w, h, 24, 52, 18, leafB);
            Circle(px, w, h, 16 + off, 60, 12, leafA);
            Circle(px, w, h, 33 - off, 58, 12, leafA);
            Circle(px, w, h, 24, 66, 11, leafC);
            Circle(px, w, h, 18, 55, 8, leafC);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Bush()
        {
            const int w = 32, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            Circle(px, w, h, 10, 8, 8, Moss3);
            Circle(px, w, h, 22, 8, 8, Moss3);
            Circle(px, w, h, 16, 12, 9, Moss2);
            Circle(px, w, h, 9, 12, 5, Moss1);
            Circle(px, w, h, 23, 11, 4, Moss1);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Grass()
        {
            const int w = 20, h = 16;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var xs = new[] { 2, 5, 9, 13, 16 };
            foreach (var x in xs)
            {
                var height = 6 + (x * 5) % 7;
                for (var i = 0; i < height; i++)
                {
                    var yy = i;
                    var xx = x + (i / 4);
                    if (xx < w && yy < h)
                        px[yy * w + xx] = i < 3 ? Moss3 : Moss1;
                }
            }

            return px;
        }

        static Color32[] Mushroom()
        {
            const int w = 20, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var cap = new Color32(0xD8, 0x5A, 0x6A, 0xFF);
            var capL = new Color32(0xF0, 0x88, 0x94, 0xFF);
            var stem = new Color32(0xE8, 0xDC, 0xC8, 0xFF);
            var dot = new Color32(0xFF, 0xF0, 0xE0, 0xFF);

            Rect(px, w, h, 8, 2, 4, 8, stem);
            Circle(px, w, h, 10, 12, 7, cap);
            Circle(px, w, h, 8, 14, 5, capL);
            px[14 * w + 8] = dot;
            px[13 * w + 13] = dot;
            px[16 * w + 11] = dot;

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] GlowFlower()
        {
            const int w = 20, h = 24;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var stem = Moss3;
            Rect(px, w, h, 9, 0, 2, 12, stem);

            // 光花
            Circle(px, w, h, 10, 17, 6, new Color32(0xFF, 0xE8, 0x80, 0x66));
            Circle(px, w, h, 10, 17, 4, Lumen2);
            Circle(px, w, h, 10, 17, 2, Lumen1);

            // 花瓣
            Rect(px, w, h, 10, 22, 1, 2, Lumen2);
            Rect(px, w, h, 10, 12, 1, 2, Lumen2);
            Rect(px, w, h, 5, 17, 2, 1, Lumen2);
            Rect(px, w, h, 14, 17, 2, 1, Lumen2);

            return px;
        }

        static Color32[] Sign()
        {
            const int w = 28, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            Rect(px, w, h, 12, 0, 4, 16, Wood2);
            Rect(px, w, h, 3, 14, 22, 14, Wood1);
            Rect(px, w, h, 3, 14, 22, 2, Wood2);

            for (var x = 6; x < 22; x += 4) px[20 * w + x] = Wood2;

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] Rock(int variant)
        {
            const int w = 24, h = 16;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            Circle(px, w, h, 12, 6, 7, Stone3);
            Circle(px, w, h, 10 - variant * 2, 8, 5, Stone2);
            Circle(px, w, h, 9, 9, 3, Stone1);

            Outline(px, w, h, Ink);
            return px;
        }

        // ============================================================ 特效

        static Color32[] Particle()
        {
            const int w = 12, h = 12;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            Circle(px, w, h, 6, 6, 5, new Color32(0xFF, 0xFF, 0xFF, 0xCC));
            return px;
        }

        static Color32[] Sparkle()
        {
            const int w = 12, h = 12;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var c = new Color32(0xFF, 0xFF, 0xD0, 0xFF);
            var d = new Color32(0xFF, 0xE8, 0x80, 0x99);

            for (var i = 0; i < 6; i++)
            {
                px[6 * w + i] = d;
                px[6 * w + (11 - i)] = d;
                px[i * w + 6] = d;
                px[(11 - i) * w + 6] = d;
            }
            px[6 * w + 6] = c;
            px[5 * w + 6] = c;
            px[7 * w + 6] = c;
            px[6 * w + 5] = c;
            px[6 * w + 7] = c;

            return px;
        }

        static Color32[] Ring()
        {
            const int w = 32, h = 32;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var dx = x - 16;
                    var dy = y - 16;
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > 12 && dist < 15)
                        px[y * w + x] = new Color32(0xFF, 0xF0, 0xA0, 0xBB);
                }
            }

            return px;
        }

        static Color32[] DustCloud()
        {
            const int w = 16, h = 16;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            Circle(px, w, h, 8, 8, 6, new Color32(0xC8, 0xC0, 0xB0, 0x99));
            Circle(px, w, h, 8, 8, 4, new Color32(0xE8, 0xE0, 0xD0, 0xBB));
            return px;
        }

        // ============================================================ 角色绘制

        static Color32[] HeroIdle(CharacterDef d, int frame)
        {
            var px = HeroBase(d);
            if (frame == 1) ShiftBody(px, 32, 40, 1);
            return px;
        }

        static Color32[] HeroRun(CharacterDef d, int phase)
        {
            var px = HeroBase(d);
            HeroLegs(px, phase, d);
            return px;
        }

        static Color32[] HeroAir(CharacterDef d, bool rising, bool dashing)
        {
            var px = HeroBase(d);
            const int w = 32, h = 40;
            var boot = new Color32(0x4A, 0x32, 0x1E, 0xFF);
            var pantsD = new Color32(
                (byte)(d.pants.r * 0.8f), (byte)(d.pants.g * 0.8f), (byte)(d.pants.b * 0.8f), 255);

            if (dashing)
            {
                Rect(px, w, h, 10, 8, 4, 8, d.pants);
                Rect(px, w, h, 18, 9, 4, 7, d.pants);
                Rect(px, w, h, 9, 6, 5, 3, boot);
                Rect(px, w, h, 18, 7, 5, 3, boot);
            }
            else if (rising)
            {
                Rect(px, w, h, 11, 9, 4, 6, d.pants);
                Rect(px, w, h, 18, 11, 4, 5, d.pants);
                Rect(px, w, h, 10, 7, 5, 3, boot);
                Rect(px, w, h, 18, 9, 5, 3, boot);
            }
            else
            {
                Rect(px, w, h, 10, 7, 4, 8, d.pants);
                Rect(px, w, h, 19, 6, 4, 8, d.pants);
                Rect(px, w, h, 9, 5, 5, 3, boot);
                Rect(px, w, h, 19, 4, 5, 3, boot);
            }

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] HeroWall(CharacterDef d)
        {
            var px = HeroBase(d);
            const int w = 32, h = 40;
            var boot = new Color32(0x4A, 0x32, 0x1E, 0xFF);

            // 蹬墙姿态：一腿屈起，身体前倾
            Rect(px, w, h, 12, 8, 4, 8, d.pants);
            Rect(px, w, h, 20, 14, 5, 4, d.pants);
            Rect(px, w, h, 11, 6, 5, 3, boot);
            Rect(px, w, h, 21, 12, 5, 3, boot);

            Outline(px, w, h, Ink);
            return px;
        }

        static Color32[] HeroHurt(CharacterDef d, bool dead)
        {
            var px = HeroBase(d);
            const int w = 32, h = 40;

            for (var i = 0; i < px.Length; i++)
            {
                if (px[i].a == 0) continue;
                px[i] = dead
                    ? new Color32(0x60, 0x58, 0x70, 0xFF)
                    : new Color32(0xFF, 0x6A, 0x6A, 0xFF);
            }

            if (dead)
            {
                // X 眼
                px[28 * w + 13] = Ink; px[29 * w + 14] = Ink;
                px[29 * w + 13] = Ink; px[28 * w + 14] = Ink;
            }

            return px;
        }

        /// <summary>角色上半身：32x40 画布，含提灯。</summary>
        static Color32[] HeroBase(CharacterDef d)
        {
            const int w = 32, h = 40;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));

            var belt = new Color32(0x6A, 0x48, 0x2C, 0xFF);

            // ---- 头（12 行高）
            Rect(px, w, h, 11, 26, 10, 10, d.skin);
            Rect(px, w, h, 11, 26, 2, 10, d.skinShade);

            // 头发
            Rect(px, w, h, 10, 33, 12, 5, d.hair);
            Rect(px, w, h, 10, 33, 12, 2, d.hairLight);
            Rect(px, w, h, 10, 29, 2, 4, d.hair);
            Rect(px, w, h, 20, 29, 2, 4, d.hair);

            // 眼睛
            Rect(px, w, h, 13, 29, 2, 2, Ink);
            Rect(px, w, h, 18, 29, 2, 2, Ink);
            px[30 * w + 13] = d.accent;
            px[30 * w + 18] = d.accent;

            // ---- 躯干（斗篷）
            Rect(px, w, h, 10, 14, 12, 12, d.cloak);
            Rect(px, w, h, 10, 14, 3, 12, d.cloakShade);
            Rect(px, w, h, 10, 13, 12, 2, belt);

            // 斗篷飘动边
            for (var x = 10; x < 22; x += 3)
                Rect(px, w, h, x, 12, 2, 2, d.cloakShade);

            // 手臂
            Rect(px, w, h, 8, 15, 3, 8, d.skin);
            Rect(px, w, h, 21, 15, 3, 8, d.skin);
            Rect(px, w, h, 8, 15, 1, 8, d.skinShade);

            // ---- 腿（默认站姿）
            Rect(px, w, h, 11, 4, 4, 9, d.pants);
            Rect(px, w, h, 18, 4, 4, 9, d.pants);
            var boot = new Color32(0x4A, 0x32, 0x1E, 0xFF);
            Rect(px, w, h, 10, 2, 5, 3, boot);
            Rect(px, w, h, 18, 2, 5, 3, boot);

            // ---- 提灯（左手，带光晕）
            var lampX = 24;
            var lampY = 12;
            var light = d.lampLight;
            Circle(px, w, h, lampX + 2, lampY + 3, 7, new Color32(light.r, light.g, light.b, 0x44));
            Circle(px, w, h, lampX + 2, lampY + 3, 3, light);
            Rect(px, w, h, lampX + 1, lampY + 5, 3, 2, new Color32(0xC8, 0xA8, 0x50, 0xFF));
            Rect(px, w, h, lampX + 1, lampY + 1, 3, 1, new Color32(0x8A, 0x70, 0x2A, 0xFF));

            Outline(px, w, h, Ink);
            return px;
        }

        static void HeroLegs(Color32[] px, int phase, CharacterDef d)
        {
            const int w = 32, h = 40;
            var boot = new Color32(0x4A, 0x32, 0x1E, 0xFF);
            var pantsD = new Color32(
                (byte)(d.pants.r * 0.78f), (byte)(d.pants.g * 0.78f), (byte)(d.pants.b * 0.78f), 255);

            // 清除原腿
            for (var y = 0; y < 14; y++)
                for (var x = 8; x < 24; x++)
                    px[y * w + x] = new Color32(0, 0, 0, 0);

            var offsets = new[]
            {
                new[] { 0, 0 }, new[] { 2, -2 }, new[] { 3, -3 },
                new[] { 1, 1 }, new[] { -2, 3 }, new[] { -3, 2 }
            };
            var o = offsets[Mathf.Clamp(phase, 0, 5)];

            // 左腿
            var lx = 11 + Mathf.Max(0, o[0]);
            Rect(px, w, h, lx, 4, 4, 9, d.pants);
            Rect(px, w, h, lx, 4, 1, 9, pantsD);
            Rect(px, w, h, lx - 1, 2, 5, 3, boot);

            // 右腿
            var rx = 18 + Mathf.Min(0, o[1]);
            Rect(px, w, h, rx, 4, 4, 9, d.pants);
            Rect(px, w, h, rx - 1, 2, 5, 3, boot);

            Outline(px, w, h, Ink);
        }

        // ============================================================ 绘制工具

        static Color32[] Fill(int w, int h, Color32 c)
        {
            var px = new Color32[w * h];
            for (var i = 0; i < px.Length; i++) px[i] = c;
            return px;
        }

        /// <summary>
        /// 把较小的像素画居中垫到 w×h 画布。
        /// 用于「绘制函数尺寸」与「注册表声明尺寸」不一致的情况，避免 SetPixels32 因像素数不匹配而抛异常。
        /// </summary>
        static Color32[] CenterPad(Color32[] src, int sw, int sh, int w, int h)
        {
            if (src == null || src.Length == w * h) return src;

            var dst = Fill(w, h, new Color32(0, 0, 0, 0));
            var ox = (w - sw) / 2;
            var oy = (h - sh) / 2;

            for (var y = 0; y < sh; y++)
                for (var x = 0; x < sw; x++)
                {
                    var dx = x + ox;
                    var dy = y + oy;
                    if (dx < 0 || dx >= w || dy < 0 || dy >= h) continue;
                    dst[dy * w + dx] = src[y * sw + x];
                }

            return dst;
        }

        static void Rect(Color32[] px, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            for (var y = y0; y < y0 + rh; y++)
            {
                if (y < 0 || y >= h) continue;
                for (var x = x0; x < x0 + rw; x++)
                {
                    if (x < 0 || x >= w) continue;
                    if (c.a == 0) continue;
                    px[y * w + x] = c;
                }
            }
        }

        static void Circle(Color32[] px, int w, int h, int cx, int cy, int r, Color32 c)
        {
            for (var y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= h) continue;
                for (var x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= w) continue;
                    var dx = x - cx;
                    var dy = y - cy;
                    if (dx * dx + dy * dy <= r * r + r * 0.6f) px[y * w + x] = c;
                }
            }
        }

        static void Border(Color32[] px, int w, int h, Color32 c)
        {
            for (var x = 0; x < w; x++) { px[x] = c; px[(h - 1) * w + x] = c; }
            for (var y = 0; y < h; y++) { px[y * w] = c; px[y * w + (w - 1)] = c; }
        }

        static void Outline(Color32[] px, int w, int h, Color32 c)
        {
            var copy = (Color32[])px.Clone();
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a != 0) continue;
                    var has =
                        (x > 0 && copy[y * w + x - 1].a != 0) ||
                        (x < w - 1 && copy[y * w + x + 1].a != 0) ||
                        (y > 0 && copy[(y - 1) * w + x].a != 0) ||
                        (y < h - 1 && copy[(y + 1) * w + x].a != 0);
                    if (has) px[y * w + x] = c;
                }
            }
        }

        static void ShiftBody(Color32[] px, int w, int h, int dy)
        {
            var copy = (Color32[])px.Clone();
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var sy = y - dy;
                    px[y * w + x] = (sy < 0 || sy >= h) ? new Color32(0, 0, 0, 0) : copy[sy * w + x];
                }
            }
        }
    }
}
