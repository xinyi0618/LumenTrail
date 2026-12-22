using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>可重绑定的游戏动作。</summary>
    public enum GameAction
    {
        MoveLeft = 0,
        MoveRight = 1,
        Jump = 2,
        Dash = 3,
        Pause = 4,
        Restart = 5,
        Menu = 6,
        Crouch = 7,
        Slide = 8,
        Signature = 9
    }

    /// <summary>
    /// 键位绑定：每个动作 3 个键位（主 / 副 / 备用），持久化到 JSON 存档的全局键。
    /// 运行时所有玩法按键都从这里读取，不再硬编码 KeyCode；主菜单「设置 → 按键设置」可改。
    /// </summary>
    public static class KeyBindings
    {
        public const int SlotCount = 3;
        public const string KeyPrefix = "Key.";

        public static readonly GameAction[] AllActions =
        {
            GameAction.MoveLeft, GameAction.MoveRight, GameAction.Jump, GameAction.Dash,
            GameAction.Crouch, GameAction.Slide, GameAction.Signature,
            GameAction.Pause, GameAction.Restart, GameAction.Menu
        };

        static readonly Dictionary<GameAction, KeyCode[]> Defaults = new Dictionary<GameAction, KeyCode[]>
        {
            { GameAction.MoveLeft,  new[] { KeyCode.A,          KeyCode.LeftArrow, KeyCode.None } },
            { GameAction.MoveRight, new[] { KeyCode.D,          KeyCode.RightArrow, KeyCode.None } },
            { GameAction.Jump,      new[] { KeyCode.Space,      KeyCode.W,          KeyCode.UpArrow } },
            { GameAction.Dash,      new[] { KeyCode.LeftShift,  KeyCode.L,          KeyCode.None } },
            { GameAction.Crouch,    new[] { KeyCode.S,          KeyCode.DownArrow,  KeyCode.None } },
            { GameAction.Slide,     new[] { KeyCode.C,          KeyCode.LeftControl,KeyCode.None } },
            { GameAction.Signature, new[] { KeyCode.E,          KeyCode.F,          KeyCode.None } },
            { GameAction.Pause,     new[] { KeyCode.Escape,     KeyCode.None,       KeyCode.None } },
            { GameAction.Restart,   new[] { KeyCode.R,          KeyCode.None,       KeyCode.None } },
            { GameAction.Menu,      new[] { KeyCode.Q,          KeyCode.Home,       KeyCode.None } }
        };

        static readonly Dictionary<GameAction, KeyCode[]> Map = new Dictionary<GameAction, KeyCode[]>();
        static bool loaded;

        /// <summary>绑定发生变化（供 UI 刷新）。</summary>
        public static event Action Changed;

        // ------------------------------------------------------------ 读取

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;

            Map.Clear();
            foreach (var a in AllActions)
            {
                var def = Defaults[a];
                var arr = new KeyCode[SlotCount];
                for (var s = 0; s < SlotCount; s++)
                {
                    var raw = SaveStore.GetGlobalString(KeyPrefix + a + "." + s, "");
                    var k = def[s];
                    if (!string.IsNullOrEmpty(raw))
                    {
                        if (raw == "None") k = KeyCode.None;
                        else
                        {
                            KeyCode parsed;
                            if (Enum.TryParse(raw, out parsed) && IsBindable(parsed) && EscapeAllowed(a, parsed)) k = parsed;
                            else k = def[s];   // 存档里是非法值 → 回退默认
                        }
                    }
                    arr[s] = k;
                }
                Map[a] = arr;
            }

            Sanitize();
        }

        /// <summary>丢弃内存中的绑定并重新从存档读取（测试 / 切账号后使用）。</summary>
        public static void Reload()
        {
            loaded = false;
            EnsureLoaded();
            if (Changed != null) Changed();
        }

        public static KeyCode Get(GameAction a, int slot)
        {
            EnsureLoaded();
            KeyCode[] arr;
            if (!Map.TryGetValue(a, out arr) || slot < 0 || slot >= arr.Length) return KeyCode.None;
            return arr[slot];
        }

        /// <summary>该动作当前生效的主键（第一个非空键位）。</summary>
        public static KeyCode Primary(GameAction a)
        {
            EnsureLoaded();
            for (var s = 0; s < SlotCount; s++)
            {
                var k = Get(a, s);
                if (k != KeyCode.None) return k;
            }
            return KeyCode.None;
        }

        public static bool Down(GameAction a)
        {
            EnsureLoaded();
            for (var s = 0; s < SlotCount; s++)
            {
                var k = Get(a, s);
                if (k != KeyCode.None && Input.GetKey(k)) return true;
            }
            return false;
        }

        public static bool Pressed(GameAction a)
        {
            EnsureLoaded();
            for (var s = 0; s < SlotCount; s++)
            {
                var k = Get(a, s);
                if (k != KeyCode.None && Input.GetKeyDown(k)) return true;
            }
            return false;
        }

        public static int BoundCount(GameAction a)
        {
            EnsureLoaded();
            var n = 0;
            for (var s = 0; s < SlotCount; s++) if (Get(a, s) != KeyCode.None) n++;
            return n;
        }

        // ------------------------------------------------------------ 校验

        /// <summary>系统保留键：F1~F12（开发者面板）、Tab（切换页签）、回车（登录确认）、退格 / Delete（改键时的取消 / 清除）。</summary>
        public static bool IsReserved(KeyCode k)
        {
            if (k >= KeyCode.F1 && k <= KeyCode.F12) return true;
            if (k == KeyCode.Tab || k == KeyCode.Return || k == KeyCode.KeypadEnter) return true;
            if (k == KeyCode.Backspace || k == KeyCode.Delete) return true;
            return false;
        }

        /// <summary>只接受键盘按键（鼠标 / 手柄按键不参与绑定，本项目未接入手柄）。</summary>
        public static bool IsKeyboard(KeyCode k)
        {
            var s = k.ToString();
            return !s.StartsWith("Mouse") && !s.StartsWith("Joystick");
        }

        public static bool IsBindable(KeyCode k)
        {
            return k != KeyCode.None && IsKeyboard(k) && !IsReserved(k);
        }

        /// <summary>ESC 在主菜单里固定是「退出游戏」，所以只允许绑定给「暂停」。</summary>
        public static bool EscapeAllowed(GameAction a, KeyCode k)
        {
            return k != KeyCode.Escape || a == GameAction.Pause;
        }

        /// <summary>找出某个按键当前归属的动作与键位。</summary>
        public static bool FindOwner(KeyCode k, out GameAction action, out int slot)
        {
            EnsureLoaded();
            foreach (var a in AllActions)
                for (var s = 0; s < SlotCount; s++)
                    if (Get(a, s) == k) { action = a; slot = s; return true; }

            action = GameAction.MoveLeft;
            slot = -1;
            return false;
        }

        // ------------------------------------------------------------ 修改

        public static bool TryBind(GameAction a, int slot, KeyCode k, out string error)
        {
            EnsureLoaded();
            error = "";

            if (slot < 0 || slot >= SlotCount) { error = "键位序号无效"; return false; }
            if (k == KeyCode.None) { error = "无效按键"; return false; }
            if (!IsKeyboard(k)) { error = "只支持键盘按键"; return false; }
            if (IsReserved(k)) { error = KeyName(k) + " 是系统保留键，不能绑定"; return false; }
            if (!EscapeAllowed(a, k)) { error = "ESC 只能绑定给「暂停」（主菜单里 ESC 固定为退出）"; return false; }

            GameAction owner;
            int ownerSlot;
            if (FindOwner(k, out owner, out ownerSlot))
            {
                if (owner == a && ownerSlot == slot) return true;   // 重复绑定同一格：视为成功
                if (owner == a) { error = "「" + ActionName(a) + "」已经用了 " + KeyName(k); return false; }
                error = KeyName(k) + " 已被「" + ActionName(owner) + "」占用";
                return false;
            }

            Map[a][slot] = k;
            Persist(a);
            if (Changed != null) Changed();
            return true;
        }

        public static bool TryClear(GameAction a, int slot, out string error)
        {
            EnsureLoaded();
            error = "";

            if (slot < 0 || slot >= SlotCount) { error = "键位序号无效"; return false; }
            if (Get(a, slot) == KeyCode.None) return true;
            if (BoundCount(a) <= 1) { error = "「" + ActionName(a) + "」至少要保留一个按键"; return false; }

            Map[a][slot] = KeyCode.None;
            Persist(a);
            if (Changed != null) Changed();
            return true;
        }

        public static void ResetToDefaults()
        {
            EnsureLoaded();
            foreach (var a in AllActions)
            {
                var def = Defaults[a];
                for (var s = 0; s < SlotCount; s++) Map[a][s] = def[s];
                Persist(a);
            }
            if (Changed != null) Changed();
        }

        static void Persist(GameAction a)
        {
            for (var s = 0; s < SlotCount; s++)
                SaveStore.SetGlobalString(KeyPrefix + a + "." + s, Get(a, s).ToString());
        }

        /// <summary>清理异常数据：去掉重复绑定；某个动作一个键都没有时恢复默认。</summary>
        static void Sanitize()
        {
            var seen = new HashSet<KeyCode>();
            foreach (var a in AllActions)
            {
                for (var s = 0; s < SlotCount; s++)
                {
                    var k = Map[a][s];
                    if (k == KeyCode.None) continue;
                    if (!seen.Add(k)) Map[a][s] = KeyCode.None;
                }
            }

            foreach (var a in AllActions)
            {
                var any = false;
                for (var s = 0; s < SlotCount; s++) if (Map[a][s] != KeyCode.None) { any = true; break; }
                if (any) continue;

                var def = Defaults[a];
                for (var s = 0; s < SlotCount; s++) Map[a][s] = def[s];
            }
        }

        // ------------------------------------------------------------ 文案

        public static string ActionName(GameAction a)
        {
            switch (a)
            {
                case GameAction.MoveLeft: return "向左移动";
                case GameAction.MoveRight: return "向右移动";
                case GameAction.Jump: return "跳跃";
                case GameAction.Dash: return "冲刺";
                case GameAction.Crouch: return "蹲伏 / 蹲行";
                case GameAction.Slide: return "滑铲";
                case GameAction.Signature: return "招牌动作";
                case GameAction.Pause: return "暂停";
                case GameAction.Restart: return "重开本局";
                case GameAction.Menu: return "返回主菜单";
                default: return a.ToString();
            }
        }

        public static string KeyName(KeyCode k)
        {
            if (k == KeyCode.None) return "—";

            switch (k)
            {
                case KeyCode.Space: return "空格";
                case KeyCode.Escape: return "ESC";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftShift: return "左Shift";
                case KeyCode.RightShift: return "右Shift";
                case KeyCode.LeftControl: return "左Ctrl";
                case KeyCode.RightControl: return "右Ctrl";
                case KeyCode.LeftAlt: return "左Alt";
                case KeyCode.RightAlt: return "右Alt";
                case KeyCode.Backspace: return "退格";
                case KeyCode.Delete: return "Delete";
                case KeyCode.Return:
                case KeyCode.KeypadEnter: return "回车";
                case KeyCode.Tab: return "Tab";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
                case KeyCode.Slash: return "/";
                case KeyCode.Semicolon: return ";";
                case KeyCode.Quote: return "'";
                case KeyCode.LeftBracket: return "[";
                case KeyCode.RightBracket: return "]";
                case KeyCode.Backslash: return "\\";
                case KeyCode.Minus: return "-";
                case KeyCode.Equals: return "=";
                case KeyCode.BackQuote: return "`";
                case KeyCode.CapsLock: return "Caps";
            }

            var s = k.ToString();
            if (s.StartsWith("Alpha")) return s.Substring(5);
            if (s.StartsWith("Keypad")) return "小键盘" + s.Substring(6);
            return s;
        }

        /// <summary>动作的按键提示，例如「A / D」「空格」。</summary>
        public static string Label(GameAction a)
        {
            var parts = new List<string>();
            for (var s = 0; s < SlotCount; s++)
            {
                var k = Get(a, s);
                if (k != KeyCode.None) parts.Add(KeyName(k));
            }
            return parts.Count > 0 ? string.Join(" / ", parts.ToArray()) : "—";
        }

        /// <summary>动作的主键名（用于教学提示、HUD 提示）。</summary>
        public static string PrimaryName(GameAction a)
        {
            var k = Primary(a);
            return k == KeyCode.None ? "—" : KeyName(k);
        }
    }
}
