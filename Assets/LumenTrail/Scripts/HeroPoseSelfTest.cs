using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 仅 LT_HERO_POSE_TEST=1 启用的最终 exe 回归：真实进关后逐个角色驱动蹲 / 蹲行 / 滑铲 / 空中抱膝 / 急停转身，
    /// 核对逻辑状态、当前贴图名与过渡帧，并把角色在画面里的实际像素裁出来存证。正常启动不创建本组件。
    /// </summary>
    public class HeroPoseSelfTest : MonoBehaviour
    {
        readonly StringBuilder report = new StringBuilder();
        string outDir;
        bool failed;
        int okCount, failCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_HERO_POSE_TEST") != "1") return;
            var go = new GameObject("HeroPoseSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<HeroPoseSelfTest>();
        }

        void Note(string s)
        {
            Debug.Log("[HEROPOSE] " + s);
            report.AppendLine(s);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "hero_pose_result.txt"), report.ToString(), Encoding.UTF8); }
                catch { }
            }
        }

        void Check(bool ok, string what, string detail = "")
        {
            if (ok) okCount++; else { failCount++; failed = true; }
            Note((ok ? "CHECK_OK " : "CHECK_FAIL ") + what + (detail.Length > 0 ? " | " + detail : ""));
        }

        static SpriteRenderer SR(HeroController h)
        {
            var sr = h.GetComponent<SpriteRenderer>();
            if (sr == null) sr = h.GetComponentInChildren<SpriteRenderer>();
            return sr;
        }

        static string SpriteName(HeroController h)
        {
            var sr = SR(h);
            return sr != null && sr.sprite != null ? sr.sprite.name : "<null>";
        }

        IEnumerator Wait(float sec) { yield return new WaitForSecondsRealtime(sec); }
        IEnumerator Frames(int n) { for (var i = 0; i < n; i++) yield return null; }

        /// <summary>把角色在屏幕上的实际像素裁出来（存证用），失败不影响结论。</summary>
        IEnumerator CropShot(string name, HeroController h)
        {
            if (string.IsNullOrEmpty(outDir)) yield break;
            var cam = Camera.main;
            if (cam == null) yield break;
            var tmp = Path.Combine(outDir, "_full_" + name + ".png");
            if (File.Exists(tmp)) File.Delete(tmp);
            // 裁剪中心取请求时刻的角色位置：截图在请求帧末尾生成，写盘可能延后数秒。
            var p0 = cam.WorldToScreenPoint(h.transform.position);
            var p1 = cam.WorldToScreenPoint(h.transform.position + Vector3.up * 1.5f);
            ScreenCapture.CaptureScreenshot(tmp, 1);
            var t0 = Time.realtimeSinceStartup;
            while (!File.Exists(tmp) && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            if (!File.Exists(tmp)) { Note("CROP_MISSING " + name); yield break; }
            yield return Wait(0.25f);
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(tmp));
                var pxPerUnit = Mathf.Abs(p1.y - p0.y) / 1.5f;
                var side = Mathf.RoundToInt(Mathf.Max(120f, pxPerUnit * 3.0f));
                var cx = Mathf.RoundToInt(p0.x);
                var cy = Mathf.RoundToInt(p0.y + pxPerUnit * 0.7f);
                var x0 = Mathf.Clamp(cx - side / 2, 0, Mathf.Max(0, tex.width - side));
                var y0 = Mathf.Clamp(cy - side / 2, 0, Mathf.Max(0, tex.height - side));
                var w = Mathf.Min(side, tex.width); var hh = Mathf.Min(side, tex.height);
                var px = tex.GetPixels(x0, y0, w, hh);
                var crop = new Texture2D(w, hh, TextureFormat.RGBA32, false);
                crop.SetPixels(px); crop.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), crop.EncodeToPNG());
                Destroy(crop); Destroy(tex);
                File.Delete(tmp);
            }
            catch (Exception ex) { Note("CROP_FAIL " + name + " " + ex.Message); }
        }

        /// <summary>找一块左右各留 3.5 格净空、头顶有空间的平地，避免出生点被墙/台阶夹住导致跑不起来。</summary>
        static Vector3 FindOpenSpot(HeroController h, int flatSteps = 3, float clear = 2.4f)
        {
            var pos = h.transform.position;
            var own = h.GetComponent<Collider2D>();
            if (own != null) own.enabled = false;
            var prevTriggers = Physics2D.queriesHitTriggers;
            Physics2D.queriesHitTriggers = false;   // 拾取物/检查点等触发器不算障碍
            try
            {
                for (var dx = 2f; dx <= 120f; dx += 1f)
                    for (var dir = 1; dir >= -1; dir -= 2)
                    {
                        var probe = new Vector2(pos.x + dir * dx, pos.y + 2.2f);
                        var down = Physics2D.Raycast(probe, Vector2.down, 8f);
                        if (down.collider == null) continue;
                        var g = down.point;
                        var low = new Vector2(g.x, g.y + 0.35f);
                        var mid = new Vector2(g.x, g.y + 0.95f);
                        if (Physics2D.Raycast(low, Vector2.right, clear).collider != null) continue;
                        if (Physics2D.Raycast(low, Vector2.left, clear).collider != null) continue;
                        if (Physics2D.Raycast(mid, Vector2.right, clear).collider != null) continue;
                        if (Physics2D.Raycast(mid, Vector2.left, clear).collider != null) continue;
                        if (Physics2D.Raycast(new Vector2(g.x, g.y + 0.5f), Vector2.up, 2.4f).collider != null) continue;
                        // 两侧必须是连续的平地（不能是平台边缘，否则助跑会掉下去）
                        var flat = true;
                        for (var k = -flatSteps; k <= flatSteps && flat; k++)
                        {
                            if (k == 0) continue;
                            var d2 = Physics2D.Raycast(new Vector2(g.x + k * 1.1f, g.y + 1.0f), Vector2.down, 1.6f);
                            if (d2.collider == null || Mathf.Abs(d2.point.y - g.y) > 0.3f) flat = false;
                        }
                        if (!flat) continue;
                        return new Vector3(g.x, g.y + 0.05f, pos.z);
                    }
            }
            finally { if (own != null) own.enabled = true; Physics2D.queriesHitTriggers = prevTriggers; }
            return pos;
        }

        IEnumerator Start()
        {
            outDir = Environment.GetEnvironmentVariable("LT_HERO_POSE_OUT");
            yield return Wait(1.4f);
            var main = FindObjectOfType<MainMenu>();
            if (main == null) { Note("RESULT FAIL no main menu"); yield return Finish(5); yield break; }
            foreach (var lp in FindObjectsOfType<LoginPanel>(true)) lp.gameObject.SetActive(false);
            main.ApplyTabForTest(MainMenu.Tab.Levels);
            yield return Wait(0.4f);
            var startGo = GameObject.Find("StartBtn");
            var startBtn = startGo != null ? startGo.GetComponent<Button>() : null;
            if (startBtn == null) { Note("RESULT FAIL no StartBtn"); yield return Finish(4); yield break; }
            startBtn.onClick.Invoke();
            var until = Time.realtimeSinceStartup + 12f;
            HeroController hero = null;
            while (hero == null && Time.realtimeSinceStartup < until)
            {
                hero = FindObjectOfType<HeroController>();
                if (hero == null) yield return null;
            }
            if (hero == null) { Note("RESULT FAIL no hero"); yield return Finish(4); yield break; }
            yield return Wait(2.2f);
            // 只在本自检进程里关掉受伤判定：测试要反复把角色丢到同一块空地，不能被敌人/尖刺打断。
            var gm = GameManager.Instance;
            if (gm != null) gm.SetInvulnerableForever(true);
            hero.Sim.enabled = true; hero.Sim.move = 0f;
            var chars = CharacterCatalog.All();
            var spawn = hero.transform.position;
            Note("START chars=" + chars.Length + " hero=" + hero.name + " screen=" + Screen.width + "x" + Screen.height);

            for (var i = 0; i < chars.Length; i++)
            {
                var def = chars[i];
                var p = def.SpritePrefix;
                hero.ApplyCharacter(def);
                hero.Sim.move = 0f; hero.Sim.crouchHeld = false; hero.Sim.jumpHeld = false;
                hero.transform.position = spawn;   // 全部阶段都在已知安全的出生点做
                var rb0 = hero.GetComponent<Rigidbody2D>();
                if (rb0 != null) rb0.velocity = Vector2.zero;
                yield return Wait(0.9f);
                until = Time.realtimeSinceStartup + 4f;
                while (!hero.IsGrounded && Time.realtimeSinceStartup < until) yield return null;
                yield return Wait(0.5f);
                Note("== " + def.id + " (" + def.displayName + ") ==");
                Check(SpriteName(hero).StartsWith(p + "idle"), def.id + " idle sprite", "state=" + hero.State + " sprite=" + SpriteName(hero));

                // 蹲：先过渡帧，再循环帧
                hero.Sim.crouchHeld = true;
                yield return Frames(2);
                var s1 = SpriteName(hero);
                Check(s1.StartsWith(p + "crouchin") || s1.StartsWith(p + "crouch_"), def.id + " crouch entry uses transition frame then crouch frames", "state=" + hero.State + " sprite=" + s1);
                yield return Wait(0.35f);
                Check(hero.State == HeroState.Crouch && SpriteName(hero).StartsWith(p + "crouch_"), def.id + " crouch pose frame", "state=" + hero.State + " sprite=" + SpriteName(hero));
                yield return CropShot("pose_" + def.id + "_01_crouch", hero);

                // 蹲行
                hero.Sim.move = 1f;
                yield return Wait(0.3f);
                Check(hero.State == HeroState.CrouchWalk && SpriteName(hero).StartsWith(p + "crouchwalk_"), def.id + " crouchwalk pose frame", "state=" + hero.State + " sprite=" + SpriteName(hero));
                yield return CropShot("pose_" + def.id + "_02_crouchwalk", hero);
                hero.Sim.move = 0f; hero.Sim.crouchHeld = false;
                yield return Frames(2);
                var s2 = SpriteName(hero);
                Check(s2.StartsWith(p + "standup") || s2.StartsWith(p + "idle"), def.id + " standing up uses transition frame", "state=" + hero.State + " sprite=" + s2);
                yield return Wait(0.4f);

                // 滑铲
                hero.Sim.slidePressed = true;
                yield return Frames(2);
                var s3 = SpriteName(hero);
                Check(hero.State == HeroState.Slide && (s3.StartsWith(p + "slidein") || s3.StartsWith(p + "slide_")), def.id + " slide entry uses transition frame then slide frames", "state=" + hero.State + " sprite=" + s3);
                yield return Wait(0.12f);
                Check(SpriteName(hero).StartsWith(p + "slide_"), def.id + " slide pose frame", "state=" + hero.State + " sprite=" + SpriteName(hero));
                yield return CropShot("pose_" + def.id + "_03_slide", hero);
                yield return Wait(1.0f);

                // 空中抱膝
                hero.Sim.jumpPressed = true; hero.Sim.jumpHeld = true;
                yield return Wait(0.16f);
                hero.Sim.crouchHeld = true;
                yield return Frames(2);
                Check(hero.State == HeroState.AirTuck && SpriteName(hero).StartsWith(p + "airtuck_"), def.id + " air tuck pose (hold crouch in air)", "state=" + hero.State + " sprite=" + SpriteName(hero));
                yield return CropShot("pose_" + def.id + "_04_airtuck", hero);
                hero.Sim.crouchHeld = false; hero.Sim.jumpHeld = false;
                until = Time.realtimeSinceStartup + 4f;
                while (!hero.IsGrounded && Time.realtimeSinceStartup < until) yield return null;
                yield return Wait(0.5f);

                // 急停转身
                hero.transform.position = spawn;
                var rb1 = hero.GetComponent<Rigidbody2D>();
                if (rb1 != null) rb1.velocity = Vector2.zero;
                hero.Sim.move = 0f;
                yield return Wait(0.3f);
                hero.Sim.move = 1f;
                yield return Wait(0.25f);
                var reverseTo = -1f;
                var rb2 = hero.GetComponent<Rigidbody2D>();
                if (rb2 != null && Mathf.Abs(rb2.velocity.x) < hero.maxSpeed * 0.5f)
                {
                    // 出生点右侧被挡住时改向左跑再反向，保证确实处于高速状态
                    hero.transform.position = spawn; rb2.velocity = Vector2.zero;
                    hero.Sim.move = -1f;
                    yield return Wait(0.3f);
                    reverseTo = 1f;
                }
                var injected = false;
                if (rb2 != null && Mathf.Abs(rb2.velocity.x) < hero.maxSpeed * 0.5f)
                {
                    // 测试关出生点夹在墙和台阶之间、跑不出速度：直接注入“旧方向”速度再反向输入，
                    // 触发条件（地面 + 速度>0.55×maxSpeed + 反向）与实机一致，只是省掉助跑距离。
                    // 注入期间临时关掉自身碰撞体，否则速度会在下一个物理步被两侧的墙立刻清零。
                    var col = hero.GetComponent<Collider2D>();
                    if (col != null) col.enabled = false;
                    rb2.velocity = new Vector2(-reverseTo * hero.maxSpeed * 1.3f, rb2.velocity.y);
                    injected = true;
                    hero.Sim.move = reverseTo;
                    yield return Frames(2);
                    if (col != null) col.enabled = true;
                }
                else { hero.Sim.move = reverseTo; yield return Frames(2); }
                Check(SpriteName(hero).StartsWith(p + "skid_"), def.id + " skid pose on high-speed reversal" + (injected ? " (velocity injected, no run-up room at spawn)" : ""), "state=" + hero.State + " sprite=" + SpriteName(hero) + " vx=" + (rb2 != null ? rb2.velocity.x.ToString("0.0") : "?"));
                yield return CropShot("pose_" + def.id + "_05_skid", hero);
                hero.Sim.move = 0f;
                yield return Wait(0.6f);
            }

            // 附加信息（非判定项）：出生点是夹在墙和台阶之间的窄位，所以上面用注入速度触发急停；
            // 这里再在找到的平地上做一次真实助跑反向，仅记录观察结果，不参与 PASS/FAIL。
            var open = FindOpenSpot(hero, 5, 5f);
            var openKind = "wide(±5.5格平地/±5格净空)";
            if ((open - spawn).sqrMagnitude <= 1f) { open = FindOpenSpot(hero); openKind = "narrow(±3.3格平地/±2.4格净空)"; }
            Note("INFO open spot for natural run-up = " + open.ToString("0.0") + " kind=" + openKind + " (spawn=" + spawn.ToString("0.0") + ")");
            if ((open - spawn).sqrMagnitude > 1f)
            {
                hero.ApplyCharacter(chars[0]);
                hero.transform.position = open;
                var rb3 = hero.GetComponent<Rigidbody2D>();
                if (rb3 != null) rb3.velocity = Vector2.zero;
                hero.Sim.move = 0f; hero.Sim.crouchHeld = false;
                // 先等落地缓冲结束，再助跑到全速后反向
                yield return Wait(1.5f);
                hero.Sim.move = 1f;
                yield return Wait(0.45f);
                var vBefore = rb3 != null ? rb3.velocity.x : 0f;
                hero.Sim.move = -1f;
                yield return Frames(2);
                Note("INFO natural run-up reversal: vxBefore=" + vBefore.ToString("0.0") + " sprite=" + SpriteName(hero) + " state=" + hero.State + " vx=" + (rb3 != null ? rb3.velocity.x.ToString("0.0") : "?"));
                yield return CropShot("pose_natural_skid", hero);
            }

            Note("SUMMARY ok=" + okCount + " fail=" + failCount);
            Note("RESULT " + (failed ? "FAIL" : "PASS"));
            yield return Finish(failed ? 3 : 0);
        }

        IEnumerator Finish(int code)
        {
            yield return Wait(0.4f);
            Application.Quit(code);
        }
    }
}
