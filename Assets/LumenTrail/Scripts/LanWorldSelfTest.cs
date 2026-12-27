using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumenTrail
{
    /// <summary>
    /// 仅环境变量 LT_WORLD_SELFTEST=1 启用的真实成品验收脚本；正常启动不会创建。
    /// host/client：由 LanSelfTest 建立真实连接并进入关卡，两边分别读取自己的角色/血量/可见对象，通过真实网络事件推动共享收集与击败。
    /// solo：单独进入第一关验证单人也获得最近光点指引，且拾取一枚后读数/目标更新。
    /// </summary>
    public class LanWorldSelfTest : MonoBehaviour
    {
        string role, outDir;
        LanNetwork net;
        readonly List<string> inbox = new List<string>();
        readonly HashSet<string> acks = new HashSet<string>();
        readonly StringBuilder report = new StringBuilder();
        bool ready, failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_WORLD_SELFTEST") != "1") return;
            var go = new GameObject("LanWorldSelfTest"); DontDestroyOnLoad(go); go.AddComponent<LanWorldSelfTest>();
        }

        void OnRemoteEvent(string evt)
        {
            if (string.IsNullOrEmpty(evt) || !evt.StartsWith("wtest:")) return;
            var p = evt.Split(':');
            if (p.Length >= 2 && p[1] == "ready") acks.Add("ready");
            if (p.Length >= 3 && p[1] == "ack") acks.Add(p[2]);
            inbox.Add(evt);
        }

        void OnDestroy() { if (net != null) net.OnRemoteEvent -= OnRemoteEvent; }

        void Note(string text)
        {
            Debug.Log("[WORLD] " + text);
            report.AppendLine(text);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, role + "_result.txt"), report.ToString(), Encoding.UTF8); } catch { }
            }
        }

        static int Alive<T>() where T : Component
        {
            int n = 0;
            foreach (var c in FindObjectsOfType<T>(true)) if (c != null && c.gameObject.activeInHierarchy) n++;
            return n;
        }

        void Shot(string name)
        {
            if (string.IsNullOrEmpty(outDir)) return;
            Directory.CreateDirectory(outDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"), 1);
        }

        string State(string tag)
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.hero == null) return tag + " role=" + role + " gm/hero missing";
            var sync = LanWorldSync.Instance;
            var rh = FindObjectOfType<RemoteHero>();
            var guide = NearestDustGuide.Instance;
            var heroSr = gm.hero.GetComponent<SpriteRenderer>();
            string remoteSprite = "none";
            if (rh != null) { var rsr = rh.GetComponent<SpriteRenderer>(); if (rsr != null && rsr.sprite != null) remoteSprite = rsr.sprite.name; }
            string g = "guide=none";
            if (guide != null) g = "guideTarget=" + (guide.CurrentTarget != null) + " guideDist=" + guide.CurrentDistance.ToString("F2") + " guideAlpha=" + guide.VisibleAmount.ToString("F2");
            string b = "boss=none";
            if (sync != null && sync.AuthorityBoss != null) b = "bossRem=" + sync.AuthorityBoss.RemainingStomps + " bossDefeated=" + sync.AuthorityBoss.IsDefeated + " bossCanStomp=" + sync.AuthorityBoss.CanBeStomped;
            return string.Format("{0} role={1} localHero={2} localSprite={3} netHostChar={4} netGuestChar={5} remoteObj={6} remoteIdx={7} remoteSprite={8} maxHearts={9} hearts={10} dust={11} dustAlive={12} collectedDust={13} wick={14} wickAlive={15} collectedWick={16} enemiesKilled={17} beetlesAlive={18} mothsAlive={19} {20} {21}",
                tag, role, gm.hero.Character.id, heroSr != null && heroSr.sprite != null ? heroSr.sprite.name : "none",
                net != null ? net.HostCharacterIndex : -9, net != null ? net.GuestCharacterIndex : -9,
                rh != null, rh != null ? rh.characterIndex : -1, remoteSprite, gm.MaxHearts, gm.Hearts, gm.Dust, Alive<LumenDust>(), sync != null ? sync.CollectedDustCount : -1,
                gm.Wicks, Alive<Wick>(), sync != null ? sync.CollectedWickCount : -1, gm.EnemiesKilled, Alive<BeetleEnemy>(), Alive<MothEnemy>(), b, g);
        }

        IEnumerator Start()
        {
            role = Environment.GetEnvironmentVariable("LT_LAN_PROBE");
            if (string.IsNullOrEmpty(role)) role = "solo";
            outDir = Environment.GetEnvironmentVariable("LT_WORLD_OUT");
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);
            net = LanNetwork.Instance;
            if (net != null) net.OnRemoteEvent += OnRemoteEvent;

            if (role == "solo")
            {
                yield return new WaitForSecondsRealtime(1.2f);
                foreach (var lp in FindObjectsOfType<LoginPanel>(true)) lp.gameObject.SetActive(false);
                SceneFlow.Load("LumenTrail_Level01");
                float until = Time.realtimeSinceStartup + 8f;
                while (GameManager.Instance == null && Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForSecondsRealtime(2.1f);
                var gm0 = GameManager.Instance;
                if (gm0 == null || gm0.hero == null) { Note("SOLO_FAIL no GameManager/hero"); failed = true; yield break; }
                gm0.SetInvulnerableForever(true);
                var guide = NearestDustGuide.Instance;
                Note("SOLO_BEFORE tscale=" + Time.timeScale + " " + State("SOLO_INIT"));
                if (guide == null || guide.CurrentTarget == null || guide.VisibleAmount < .5f) failed = true;
                int dustBefore = gm0.Dust, aliveBefore = Alive<LumenDust>();
                float expectedDist = -1f, expectedAngle = 0f; LumenDust nearest = null; float best = float.MaxValue;
                foreach (var d in FindObjectsOfType<LumenDust>())
                {
                    if (d == null || !d.IsAvailable) continue;
                    float ds = ((Vector2)d.transform.position - (Vector2)gm0.hero.transform.position).sqrMagnitude;
                    if (ds < best) { best = ds; nearest = d; }
                }
                if (nearest != null)
                {
                    Vector2 v = (Vector2)nearest.transform.position - (Vector2)gm0.hero.transform.position;
                    expectedDist = v.magnitude; expectedAngle = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                }
                bool matchGuide = guide != null && guide.CurrentTarget == nearest && Mathf.Abs(Mathf.DeltaAngle(guide.TargetAngle, expectedAngle)) < .1f;
                Note("SOLO_GUIDE_MATCH nearestExact=" + matchGuide + " expectedDist=" + expectedDist.ToString("F2") + " expectedAngle=" + expectedAngle.ToString("F1") + " targetAlive=" + (guide != null && guide.CurrentTarget != null));
                if (!matchGuide) failed = true;
                Shot("solo_01_dust_beacon_and_guide");
                yield return new WaitForEndOfFrame(); yield return new WaitForSecondsRealtime(.25f);
                bool picked = nearest != null && nearest.CollectBySkill();
                yield return new WaitForSecondsRealtime(.35f);
                Note("SOLO_AFTER_PICK picked=" + picked + " dustDelta=" + (gm0.Dust - dustBefore) + " aliveDelta=" + (Alive<LumenDust>() - aliveBefore) + " " + State("SOLO_AFTER"));
                if (!picked || gm0.Dust != dustBefore + 1 || Alive<LumenDust>() != aliveBefore - 1 || guide == null || guide.CurrentTarget == nearest || guide.CurrentTarget == null) failed = true;
                Shot("solo_02_after_pick_guide_retarget"); yield return new WaitForSecondsRealtime(.45f);
                Note("SOLO_RESULT " + (failed ? "FAIL" : "PASS"));
                Application.Quit(failed ? 2 : 0);
                yield break;
            }

            // host / client：等待 LanSelfTest 的真实开局事件进入关卡并完成 GameManager.Start。
            float limit = Time.realtimeSinceStartup + 16f;
            while ((GameManager.Instance == null || LanWorldSync.Instance == null || !LanWorldSync.Instance.IsReady) && Time.realtimeSinceStartup < limit) yield return null;
            yield return new WaitForSecondsRealtime(2.2f);
            var gm = GameManager.Instance;
            if (gm == null || gm.hero == null || LanWorldSync.Instance == null || !LanWorldSync.Instance.IsReady || !gm.gameObject.scene.name.Contains("Level01"))
            {
                Note("LAN_FAIL no level/world sync " + State("LAN_FAIL"));
                Application.Quit(3); yield break;
            }
            gm.SetInvulnerableForever(true);
            WaitForSecondsRealtime shortWait = new WaitForSecondsRealtime(.55f);
            Note("LAN_INITIAL " + State("INIT_" + role));
            Shot(role + "_01_initial_dust_guide");
            yield return new WaitForEndOfFrame();
            if (role == "client")
            {
                net.SendEvent("wtest:ready");
                yield return GuestLoop();
            }
            else yield return HostLoop();
            yield return new WaitForSecondsRealtime(.8f);
            Application.Quit(failed ? 2 : 0);
        }

        IEnumerator WaitAck(string tag, float seconds = 5f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!acks.Contains(tag) && Time.realtimeSinceStartup < until) yield return null;
            if (!acks.Contains(tag)) { failed = true; Note("TIMEOUT wait ack=" + tag); }
        }

        IEnumerator HostLoop()
        {
            float until = Time.realtimeSinceStartup + 9f;
            while (!acks.Contains("ready") && Time.realtimeSinceStartup < until) yield return null;
            if (!acks.Contains("ready")) { failed = true; Note("HOST_FAIL guest never ready"); yield break; }
            var sync = LanWorldSync.Instance; var gm = GameManager.Instance;
            net.SendEvent("wtest:report:INIT_GUEST");
            yield return WaitAck("INIT_GUEST");

            // 房主拿一枚光屑：预期两端 Dust +1、活动对象 -1。
            var d0 = sync.DustAt(0);
            bool hostTook = d0 != null && d0.CollectBySkill();
            yield return new WaitForSecondsRealtime(.65f);
            Note("HOST_PICK_D0 accepted=" + hostTook + " " + State("AFTER_HOST_D0"));
            net.SendEvent("wtest:report:AFTER_HOST_D0"); yield return WaitAck("AFTER_HOST_D0");
            if (!hostTook || gm.Dust != 1) failed = true;

            // 客人拿另一枚：只有房主确认后两端才各加1；客人先请求期间不能重复计分。
            net.SendEvent("wtest:collect:dust:1:CLIENT_D1");
            yield return WaitAck("CLIENT_D1", 6f);
            yield return new WaitForSecondsRealtime(.35f);
            Note("HOST_AFTER_CLIENT_D1 " + State("AFTER_CLIENT_D1"));
            net.SendEvent("wtest:report:AFTER_CLIENT_D1"); yield return WaitAck("AFTER_CLIENT_D1");
            if (gm.Dust != 2) failed = true;

            // 客人重复提交已确认的 d0：两端计数绝不能从2变3或4。
            net.SendEvent("wtest:dup:d0"); yield return WaitAck("DUP_D0", 4f);
            yield return new WaitForSecondsRealtime(.35f);
            Note("HOST_AFTER_DUP " + State("AFTER_DUP"));
            net.SendEvent("wtest:report:AFTER_DUP"); yield return WaitAck("AFTER_DUP");
            if (gm.Dust != 2 || sync.CollectedDustCount != 2) failed = true;

            // 把余下十枚全部收完：两端最终都必须恰好是 12 / 12，而不是各自累加或重复计分。
            for (int i = 2; i < sync.KnownDustCount; i++)
            {
                if (i % 2 == 0)
                {
                    var di = sync.DustAt(i);
                    bool okLocal = di != null && di.CollectBySkill();
                    if (!okLocal) { failed = true; Note("HOST_FAIL dust" + i + " missing"); }
                    yield return new WaitForSecondsRealtime(.22f);
                }
                else
                {
                    string tag = "ALL_DUST_" + i;
                    net.SendEvent("wtest:collect:dust:" + i + ":" + tag);
                    yield return WaitAck(tag, 4f);
                }
            }
            yield return new WaitForSecondsRealtime(.8f);
            Note("HOST_ALL_DUST " + State("AFTER_ALL_12_DUST"));
            net.SendEvent("wtest:report:AFTER_ALL_12_DUST"); yield return WaitAck("AFTER_ALL_12_DUST");
            if (gm.Dust != 12 || sync.KnownDustCount != 12 || sync.CollectedDustCount != 12 || Alive<LumenDust>() != 0) failed = true;

            // 灯芯也逐枚共享。
            var w0 = sync.WickAt(0); bool hostWick = w0 != null && w0.CollectBySkill();
            yield return new WaitForSecondsRealtime(.55f);
            Note("HOST_PICK_W0 accepted=" + hostWick + " " + State("AFTER_HOST_W0"));
            net.SendEvent("wtest:report:AFTER_HOST_W0"); yield return WaitAck("AFTER_HOST_W0");
            if (!hostWick || gm.Wicks != 1) failed = true;

            // 房主击败一只甲虫，客人端必须真的消失且双方统计各只加一次。
            var b0 = sync.BeetleAt(0);
            if (b0 != null && !b0.IsDefeated) b0.TakeDamage(999, 0);
            yield return new WaitForSecondsRealtime(.65f);
            Note("HOST_KILL_BEETLE0 " + State("AFTER_HOST_KILL_B0"));
            net.SendEvent("wtest:report:AFTER_HOST_KILL_B0"); yield return WaitAck("AFTER_HOST_KILL_B0");
            if (b0 == null || !b0.IsDefeated) { failed = true; Note("HOST_FAIL missing beetle0"); }

            // 客人击败一只灯蛾（没有则第二只甲虫），房主端必须消失。
            string targetKind = Alive<MothEnemy>() > 0 ? "moth" : "beetle";
            int targetIdx = targetKind == "moth" ? 0 : 1;
            net.SendEvent("wtest:collect:enemy:" + targetKind + ":" + targetIdx + ":CLIENT_KILL");
            yield return WaitAck("CLIENT_KILL", 5f);
            yield return new WaitForSecondsRealtime(.5f);
            Note("HOST_AFTER_CLIENT_KILL " + State("AFTER_CLIENT_KILL"));
            net.SendEvent("wtest:report:AFTER_CLIENT_KILL"); yield return WaitAck("AFTER_CLIENT_KILL");

            // 客人先踩首领一下：客人只是发请求；房主权威扣到4并回传，两端必须一致。
            var boss = sync.AuthorityBoss;
            if (boss != null)
            {
                yield return new WaitForSecondsRealtime(.4f);
                net.SendEvent("wtest:boss:gueststomp");
                yield return WaitAck("BOSS_GUEST_REQ", 4f);
                yield return new WaitForSecondsRealtime(.65f);
                Note("HOST_AFTER_GUEST_STOMP " + State("AFTER_GUEST_BOSS_HIT"));
                net.SendEvent("wtest:report:AFTER_GUEST_BOSS_HIT"); yield return WaitAck("AFTER_GUEST_BOSS_HIT");
                if (boss.RemainingStomps != 4) { failed = true; Note("HOST_FAIL after guest stomp expected4"); }

                float end = Time.realtimeSinceStartup + 10f;
                int hostHits = 0;
                while (!boss.IsDefeated && Time.realtimeSinceStartup < end)
                {
                    if (boss.CanBeStomped)
                    {
                        bool ok = boss.TakeStomp(gm.hero);
                        if (ok) hostHits++;
                        Note("HOST_BOSS_HIT ok=" + ok + " remaining=" + boss.RemainingStomps);
                    }
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.9f);
                Note("HOST_BOSS_FINAL hostHits=" + hostHits + " " + State("AFTER_BOSS_DEFEATED"));
                net.SendEvent("wtest:report:AFTER_BOSS_DEFEATED"); yield return WaitAck("AFTER_BOSS_DEFEATED");
                if (!boss.IsDefeated || gm.Dust != 12 || gm.Wicks != 1) failed = true;
                Shot("host_04_after_boss_defeated"); yield return new WaitForEndOfFrame(); yield return new WaitForSecondsRealtime(.25f);
            }
            else Note("HOST_SKIP no boss in level01");
            Note("HOST_RESULT " + (failed ? "FAIL" : "PASS"));
            net.SendEvent("wtest:finish"); yield return WaitAck("finish", 6f);
        }

        IEnumerator GuestLoop()
        {
            while (true)
            {
                if (inbox.Count == 0) { yield return null; continue; }
                string evt = inbox[0]; inbox.RemoveAt(0);
                var p = evt.Split(':');
                if (p.Length < 2) continue;
                string action = p[1];
                if (action == "report")
                {
                    string tag = p[2];
                    var gcheck = GameManager.Instance;
                    if (tag == "AFTER_ALL_12_DUST" && (gcheck.Dust != 12 || LanWorldSync.Instance.CollectedDustCount != 12 || Alive<LumenDust>() != 0)) failed = true;
                    if (tag == "AFTER_HOST_KILL_B0" && (gcheck.EnemiesKilled != 1 || !LanWorldSync.Instance.BeetleAt(0).IsDefeated)) failed = true;
                    if (tag == "AFTER_CLIENT_KILL" && gcheck.EnemiesKilled != 2) failed = true;
                    if (tag == "AFTER_GUEST_BOSS_HIT" && (LanWorldSync.Instance.AuthorityBoss == null || LanWorldSync.Instance.AuthorityBoss.RemainingStomps != 4)) failed = true;
                    if (tag == "AFTER_BOSS_DEFEATED" && (LanWorldSync.Instance.AuthorityBoss == null || !LanWorldSync.Instance.AuthorityBoss.IsDefeated || gcheck.EnemiesKilled != 3 || gcheck.Wicks != 1 || gcheck.Dust != 12)) failed = true;
                    Note("GUEST_REPORT " + State(tag));
                    net.SendEvent("wtest:ack:" + tag);
                }
                else if (action == "dup")
                {
                    // 模拟同一物件确认被重复投递：真实协议中旧请求/重复请求都会落到房主已去重的集合并再次确认。
                    net.SendEvent("w:dr:" + p[2]);
                    yield return new WaitForSecondsRealtime(.5f);
                    Note("GUEST_REPORT DUP_RECHECK " + State("AFTER_DUP"));
                    net.SendEvent("wtest:ack:DUP_D0");
                }
                else if (action == "collect" && p[2] == "dust")
                {
                    int idx = int.Parse(p[3]); string tag = p[4]; int before = GameManager.Instance.Dust;
                    var d = LanWorldSync.Instance.DustAt(idx); bool requested = d != null && d.CollectBySkill();
                    float until2 = Time.realtimeSinceStartup + 2.5f;
                    while (GameManager.Instance.Dust == before && Time.realtimeSinceStartup < until2) yield return null;
                    yield return new WaitForSecondsRealtime(.25f);
                    Note("GUEST_PICK_D" + idx + " requested=" + requested + " dustDelta=" + (GameManager.Instance.Dust - before) + " " + State("AFTER_CLIENT_D" + idx));
                    net.SendEvent("wtest:ack:" + tag);
                }
                else if (action == "collect" && p[2] == "enemy")
                {
                    string kind = p[3]; int idx = int.Parse(p[4]); string tag = p[5];
                    if (kind == "moth") { var m = LanWorldSync.Instance.MothAt(idx); if (m != null) m.TakeDamage(999, 0); }
                    else { var b = LanWorldSync.Instance.BeetleAt(idx); if (b != null) b.TakeDamage(999, 0); }
                    yield return new WaitForSecondsRealtime(.35f);
                    Note("GUEST_KILLED_" + kind + idx + " " + State("AFTER_CLIENT_KILL"));
                    net.SendEvent("wtest:ack:" + tag);
                }
                else if (action == "boss" && p[2] == "gueststomp")
                {
                    var boss = LanWorldSync.Instance.AuthorityBoss;
                    bool requested = boss != null && boss.TakeStomp(GameManager.Instance.hero);
                    yield return new WaitForSecondsRealtime(.7f);
                    Note("GUEST_BOSS_REQUEST acceptedToSend=" + requested + " " + State("AFTER_GUEST_BOSS_HIT"));
                    net.SendEvent("wtest:ack:BOSS_GUEST_REQ");
                }
                else if (action == "finish")
                {
                    Note("GUEST_FINAL " + State("FINAL_CLIENT"));
                    Shot("client_04_after_boss_defeated"); yield return new WaitForEndOfFrame();
                    Note("GUEST_RESULT " + (failed ? "FAIL" : "PASS"));
                    net.SendEvent("wtest:ack:finish");
                    yield return new WaitForSecondsRealtime(.8f);
                    yield break;
                }
            }
        }
    }
}
