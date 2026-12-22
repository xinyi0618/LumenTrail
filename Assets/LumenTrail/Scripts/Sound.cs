using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 音频系统：优先加载 Resources/Audio 下的真实音频文件（bgm_*.wav / sfx_*.wav），
    /// 文件缺失时回退到代码合成，保证任何情况下都有声音。
    /// </summary>
    public static class Sound
    {
        static readonly Dictionary<string, AudioClip> Cache = new Dictionary<string, AudioClip>();
        static AudioSource source;
        static float volume = 0.6f;

        const string AudioFolder = "Audio/";

        /// <summary>一次并行预热的实时进度（全部 24 个音频，资源缺失时回退代码合成）。</summary>
        public sealed class AudioPreloadProgress
        {
            public int Total;
            public int CachedBefore;
            public int Started;
            public int Finished;
            public int LoadedNew;
            public int Missing;
            public bool Completed;
            public float ElapsedMs;
        }

        // 与 Resources/Audio 中真实的 sfx_*.wav / bgm_*.wav 一一对应，供过场时并行预热。
        static readonly string[] PreloadSfxIds =
        {
            "jump", "doublejump", "walljump", "land", "step", "dash", "dust", "wick",
            "hurt", "die", "stomp", "spring", "checkpoint", "goal", "key", "door", "ui",
            "lucky_roll", "lucky_burst", "lucky_reveal", "lucky_hit"
        };

        /// <summary>UniTask：把全部音频的 Resources.LoadAsync 请求同时发出，再由 UniTask.WhenAll 收束。</summary>
        public static async UniTask PreloadAllAsync(AudioPreloadProgress progress, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (progress == null) progress = new AudioPreloadProgress();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var jobs = new List<UniTask>(24);
            for (var i = 0; i < PreloadSfxIds.Length; i++)
                QueuePreload(PreloadSfxIds[i], AudioFolder + "sfx_" + PreloadSfxIds[i], progress, jobs, token);
            for (var i = 0; i < 3; i++)
            {
                var name = BgmName(i);
                QueuePreload(name, AudioFolder + name, progress, jobs, token);
            }
            if (jobs.Count > 0) await UniTask.WhenAll(jobs);
            progress.ElapsedMs = (float)watch.Elapsed.TotalMilliseconds;
            progress.Completed = true;
        }

        static void QueuePreload(string key, string path, AudioPreloadProgress progress, List<UniTask> jobs, CancellationToken token)
        {
            progress.Total++;
            AudioClip cached;
            if (Cache.TryGetValue(key, out cached) && cached != null)
            {
                progress.CachedBefore++;
                progress.Finished++;
                return;
            }
            progress.Started++;
            jobs.Add(LoadOneAsync(key, path, progress, token));
        }

        static async UniTask LoadOneAsync(string key, string path, AudioPreloadProgress progress, CancellationToken token)
        {
            var req = Resources.LoadAsync<AudioClip>(path);
            if (req == null)
            {
                progress.Missing++;
                progress.Finished++;
                return;
            }
            var obj = await req.ToUniTask(cancellationToken: token, cancelImmediately: true);
            var clip = obj as AudioClip;
            if (clip != null)
            {
                Cache[key] = clip;
                progress.LoadedNew++;
            }
            else progress.Missing++;
            progress.Finished++;
        }

        public static bool IsCached(string id)
        {
            AudioClip clip;
            return Cache.TryGetValue(id, out clip) && clip != null;
        }

        public static int CachedCount
        {
            get
            {
                var n = 0;
                foreach (var kv in Cache) if (kv.Value != null) n++;
                return n;
            }
        }

        /// <summary>统计：有多少音效 / BGM 实际来自音频文件（测试与调试用）。</summary>
        public static int LoadedFromFiles;
        public static int LoadedFromCode;

        public static void Init(AudioSource src)
        {
            source = src;
        }

        public static void SetVolume(float v) { volume = Mathf.Clamp01(v); }

        public static void Play(string id)
        {
            if (source == null) return;

            AudioClip clip;
            if (!Cache.TryGetValue(id, out clip) || clip == null)
            {
                clip = Resources.Load<AudioClip>(AudioFolder + "sfx_" + id);
                if (clip != null) LoadedFromFiles++;
                else
                {
                    clip = Build(id);
                    if (clip != null) LoadedFromCode++;
                }
                Cache[id] = clip;
            }

            if (clip != null) source.PlayOneShot(clip, volume);
        }

        static AudioClip Build(string id)
        {
            switch (id)
            {
                case "jump": return Sweep(420f, 780f, 0.11f, 0.30f, false);
                case "doublejump": return Sweep(620f, 1020f, 0.13f, 0.28f, false);
                case "walljump": return Sweep(520f, 920f, 0.12f, 0.28f, true);
                case "land": return Noise(0.09f, 0.22f, 240f);
                case "step": return Noise(0.035f, 0.055f, 200f);
                case "dash": return Sweep(900f, 260f, 0.16f, 0.30f, true);
                case "dust": return Arp(new[] { 1046f, 1318f, 1568f }, 0.05f, 0.26f);
                case "wick": return Arp(new[] { 784f, 1046f, 1318f, 1568f, 2093f }, 0.06f, 0.30f);
                case "hurt": return Sweep(300f, 110f, 0.20f, 0.34f, true);
                case "die": return Sweep(400f, 80f, 0.42f, 0.34f, true);
                case "stomp": return Sweep(600f, 200f, 0.10f, 0.30f, true);
                case "spring": return Sweep(280f, 880f, 0.15f, 0.30f, false);
                case "checkpoint": return Arp(new[] { 659f, 880f, 1046f }, 0.08f, 0.28f);
                case "goal": return Arp(new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.10f, 0.34f);
                case "key": return Arp(new[] { 1200f, 1600f }, 0.07f, 0.28f);
                case "door": return Sweep(180f, 420f, 0.22f, 0.28f, true);
                case "ui": return Sweep(700f, 900f, 0.05f, 0.22f, false);

                // ---- 幸运方块专用音效
                // 开箱前奏：上扬的期待感
                case "lucky_roll": return Sweep(300f, 1400f, 0.55f, 0.26f, false);
                // 开箱瞬间：明亮的爆发
                case "lucky_burst": return Arp(new[] { 1046f, 1318f, 1568f, 2093f, 2637f }, 0.055f, 0.36f);
                // 揭晓：大调琶音，庆祝感
                case "lucky_reveal": return Arp(new[] { 523f, 659f, 784f, 1046f, 1318f, 1568f }, 0.075f, 0.34f);
                // 低音冲击（开箱的第一下）
                case "lucky_hit": return Sweep(180f, 60f, 0.30f, 0.34f, true);

                default: return Sweep(600f, 600f, 0.06f, 0.2f, false);
            }
        }

        const int SR = 44100;

        /// <summary>扫频音（用于跳跃、冲刺等）。</summary>
        static AudioClip Sweep(float f0, float f1, float dur, float amp, bool square)
        {
            var n = Mathf.Max(1, Mathf.RoundToInt(SR * dur));
            var data = new float[n];

            for (var i = 0; i < n; i++)
            {
                var t = i / (float)n;
                var f = Mathf.Lerp(f0, f1, t);
                var phase = 2f * Mathf.PI * f * (i / (float)SR);
                var s = square ? Mathf.Sign(Mathf.Sin(phase)) * 0.6f : Mathf.Sin(phase);
                var env = Mathf.Pow(1f - t, 1.8f);
                data[i] = s * env * amp;
            }

            return Make("sweep", data);
        }

        /// <summary>噪声（落地、脚步）。</summary>
        static AudioClip Noise(float dur, float amp, float lp)
        {
            var n = Mathf.Max(1, Mathf.RoundToInt(SR * dur));
            var data = new float[n];
            var rnd = new System.Random(1234);
            var prev = 0f;

            for (var i = 0; i < n; i++)
            {
                var t = i / (float)n;
                var white = (float)(rnd.NextDouble() * 2.0 - 1.0);
                prev = Mathf.Lerp(prev, white, lp / SR * 6f);
                data[i] = prev * Mathf.Pow(1f - t, 2f) * amp;
            }

            return Make("noise", data);
        }

        /// <summary>琶音（收集、通关）。</summary>
        static AudioClip Arp(float[] notes, float noteDur, float amp)
        {
            var per = Mathf.RoundToInt(SR * noteDur);
            var n = per * notes.Length;
            var data = new float[n];

            for (var k = 0; k < notes.Length; k++)
            {
                for (var i = 0; i < per; i++)
                {
                    var t = i / (float)per;
                    var phase = 2f * Mathf.PI * notes[k] * (i / (float)SR);
                    var s = Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.3f;
                    data[k * per + i] = s * Mathf.Pow(1f - t, 2f) * amp;
                }
            }

            return Make("arp", data);
        }

        static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ============================================================ BGM

        /// <summary>BGM 名称：菜单 / 关卡 / 追逐（对应 Resources/Audio/bgm_*.wav）。</summary>
        public static string BgmName(int variant)
        {
            switch (variant)
            {
                case 0: return "bgm_menu";
                case 1: return "bgm_level";
                default: return "bgm_chase";
            }
        }

        /// <summary>按关卡取 BGM：第 1~4 关用「关卡」，第 5 关（熔岩）用「追逐」。</summary>
        public static int BgmVariantForLevel(int levelIndex)
        {
            return levelIndex >= 4 ? 2 : 1;
        }

        /// <summary>加载 BGM：优先用音频文件，缺失时用代码合成同一首曲子。</summary>
        public static AudioClip LoadBgm(int variant)
        {
            var name = BgmName(variant);
            AudioClip existing;
            if (Cache.TryGetValue(name, out existing) && existing != null) return existing;
            var clip = Resources.Load<AudioClip>(AudioFolder + name);
            if (clip != null)
            {
                Cache[name] = clip;
                LoadedFromFiles++;
                return clip;
            }

            clip = BuildBgm(variant, 12f);
            if (clip != null)
            {
                Cache[name] = clip;
                LoadedFromCode++;
            }
            return clip;
        }

        /// <summary>
        /// 生成循环 BGM：和弦垫 + 低音 + 琶音 + 简单鼓点。
        /// 每关不同调式，越后面的关卡节奏越快。
        /// </summary>
        public static AudioClip BuildBgm(int levelIndex, float loopSeconds)
        {
            var n = Mathf.RoundToInt(SR * loopSeconds);
            var data = new float[n];

            // 每关不同调式 + 速度
            float[][] prog;
            float bpm;

            if (levelIndex == 0)
            {
                prog = new[]
                {
                    new[] { 261.6f, 329.6f, 392f },
                    new[] { 220f, 261.6f, 329.6f },
                    new[] { 174.6f, 220f, 261.6f },
                    new[] { 196f, 246.9f, 293.7f }
                };
                bpm = 88f;
            }
            else if (levelIndex == 1)
            {
                prog = new[]
                {
                    new[] { 293.7f, 370f, 440f },
                    new[] { 261.6f, 329.6f, 392f },
                    new[] { 220f, 277.2f, 329.6f },
                    new[] { 246.9f, 311.1f, 370f }
                };
                bpm = 100f;
            }
            else
            {
                prog = new[]
                {
                    new[] { 220f, 277.2f, 329.6f },
                    new[] { 196f, 246.9f, 293.7f },
                    new[] { 174.6f, 220f, 261.6f },
                    new[] { 164.8f, 207.7f, 246.9f }
                };
                bpm = 112f;
            }

            var barLen = n / prog.Length;
            var beatLen = Mathf.RoundToInt(SR * 60f / bpm);   // 一拍采样数

            var rnd = new System.Random(1000 + levelIndex);

            for (var bar = 0; bar < prog.Length; bar++)
            {
                var chord = prog[bar];

                for (var i = 0; i < barLen; i++)
                {
                    var idx = bar * barLen + i;
                    if (idx >= n) break;

                    var t = i / (float)SR;
                    var sample = 0f;

                    // ---- 低音（每拍一次）
                    var beatPhase = (i % beatLen) / (float)SR;
                    var bassEnv = Mathf.Pow(1f - beatPhase / (beatLen / (float)SR), 2f);
                    sample += Mathf.Sin(2f * Mathf.PI * chord[0] * 0.5f * t) * 0.09f * bassEnv;

                    // ---- 和弦垫（持续）
                    foreach (var f in chord)
                        sample += Mathf.Sin(2f * Mathf.PI * f * t) * 0.022f;

                    // ---- 琶音（八分音符，高低八度交替）
                    var eighth = Mathf.RoundToInt(SR * 60f / bpm / 2f);
                    var step = (i / Mathf.Max(1, eighth)) % (chord.Length * 2);
                    var arpIdx = step % chord.Length;
                    var octave = step < chord.Length ? 2f : 4f;
                    var arpT = (i % Mathf.Max(1, eighth)) / (float)SR;
                    var arpEnv = Mathf.Pow(1f - (i % Mathf.Max(1, eighth)) / (float)Mathf.Max(1, eighth), 3.5f);
                    sample += Mathf.Sin(2f * Mathf.PI * chord[arpIdx] * octave * arpT) * 0.03f * arpEnv;

                    // ---- 鼓点
                    var beatIndex = i / Mathf.Max(1, beatLen);

                    // 底鼓（每小节第 1、3 拍）
                    if (beatIndex % 4 == 0 || beatIndex % 4 == 2)
                    {
                        var kickPhase = (i % beatLen) / (float)SR;
                        var kickEnv = Mathf.Pow(1f - kickPhase / (beatLen / (float)SR), 4f);
                        var kickFreq = Mathf.Lerp(120f, 45f, kickPhase / (beatLen / (float)SR));
                        sample += Mathf.Sin(2f * Mathf.PI * kickFreq * t) * 0.16f * kickEnv;
                    }

                    // 军鼓（第 2、4 拍）
                    if (beatIndex % 4 == 1 || beatIndex % 4 == 3)
                    {
                        var snarePhase = (i % beatLen) / (float)SR;
                        var snareLen = beatLen / (float)SR;
                        var snareEnv = Mathf.Pow(1f - snarePhase / snareLen, 6f);
                        var noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                        sample += noise * 0.05f * snareEnv;
                    }

                    // 踩镲（八分音符）
                    var halfBeat = Mathf.RoundToInt(beatLen / 2f);
                    if (i % Mathf.Max(1, halfBeat) < 200)
                    {
                        var hatPhase = (i % Mathf.Max(1, halfBeat)) / (float)SR;
                        var hatEnv = Mathf.Pow(1f - hatPhase / (halfBeat / (float)SR), 8f);
                        var noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                        sample += noise * 0.025f * hatEnv;
                    }

                    data[idx] = Mathf.Clamp(sample, -0.9f, 0.9f);
                }
            }

            // 首尾淡入淡出，避免循环时爆音
            var fade = Mathf.RoundToInt(SR * 0.05f);
            for (var i = 0; i < fade && i < n; i++)
            {
                var k = i / (float)fade;
                data[i] *= k;
                data[n - 1 - i] *= k;
            }

            return Make("bgm" + levelIndex, data);
        }
    }
}
