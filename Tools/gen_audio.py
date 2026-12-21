# -*- coding: utf-8 -*-
"""
生成《跃光小径》的音频资源（原创，程序合成）：
  - BGM 3 首：bgm_menu（菜单）/ bgm_level（关卡）/ bgm_chase（追逐），各 12 秒无缝循环
  - 音效 21 个：与 Sound.cs 中的 id 一一对应
输出：Assets/LumenTrail/Resources/Audio/*.wav（16-bit PCM，单声道，44100 Hz）
用法：python gen_audio.py <输出目录>
"""
import math
import os
import struct
import sys
import wave

SR = 44100


def write_wav(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        buf = bytearray()
        for s in data:
            v = int(max(-1.0, min(1.0, s)) * 32767.0)
            buf += struct.pack("<h", v)
        wf.writeframes(bytes(buf))


# ------------------------------------------------------------------ 基础波形

def sweep(f0, f1, dur, amp, square=False):
    n = max(1, int(round(SR * dur)))
    out = [0.0] * n
    phase = 0.0
    for i in range(n):
        t = i / float(n)
        f = f0 + (f1 - f0) * t
        phase += 2.0 * math.pi * f / SR
        s = (0.6 if math.sin(phase) >= 0 else -0.6) if square else math.sin(phase)
        env = pow(1.0 - t, 1.8)
        out[i] = s * env * amp
    return out


def noise(dur, amp, lp, seed=1234):
    n = max(1, int(round(SR * dur)))
    out = [0.0] * n
    state = seed
    prev = 0.0
    k = lp / SR * 6.0
    for i in range(n):
        state = (state * 1103515245 + 12345) & 0x7FFFFFFF
        white = (state / float(0x7FFFFFFF)) * 2.0 - 1.0
        prev = prev + (white - prev) * k
        out[i] = prev * pow(1.0 - i / float(n), 2.0) * amp
    return out


def arp(notes, note_dur, amp):
    per = int(round(SR * note_dur))
    out = []
    for f in notes:
        for i in range(per):
            ph = 2.0 * math.pi * f * (i / float(SR))
            s = math.sin(ph) * 0.7 + math.sin(ph * 2.0) * 0.3
            out.append(s * pow(1.0 - i / float(per), 2.0) * amp)
    return out


# ------------------------------------------------------------------ 音效

def build_sfx():
    s = {}
    s["jump"] = sweep(420, 780, 0.11, 0.30, False)
    s["doublejump"] = sweep(620, 1020, 0.13, 0.28, False)
    s["walljump"] = sweep(520, 920, 0.12, 0.28, True)
    s["land"] = noise(0.09, 0.22, 240)
    s["step"] = noise(0.035, 0.055, 200)
    s["dash"] = sweep(900, 260, 0.16, 0.30, True)
    s["dust"] = arp([1046, 1318, 1568], 0.05, 0.26)
    s["wick"] = arp([784, 1046, 1318, 1568, 2093], 0.06, 0.30)
    s["hurt"] = sweep(300, 110, 0.20, 0.34, True)
    s["die"] = sweep(400, 80, 0.42, 0.34, True)
    s["stomp"] = sweep(600, 200, 0.10, 0.30, True)
    s["spring"] = sweep(280, 880, 0.15, 0.30, False)
    s["checkpoint"] = arp([659, 880, 1046], 0.08, 0.28)
    s["goal"] = arp([523, 659, 784, 1046, 1318], 0.10, 0.34)
    s["key"] = arp([1200, 1600], 0.07, 0.28)
    s["door"] = sweep(180, 420, 0.22, 0.28, True)
    s["ui"] = sweep(700, 900, 0.05, 0.22, False)
    s["lucky_roll"] = sweep(300, 1400, 0.55, 0.26, False)
    s["lucky_burst"] = arp([1046, 1318, 1568, 2093, 2637], 0.055, 0.36)
    s["lucky_reveal"] = arp([523, 659, 784, 1046, 1318, 1568], 0.075, 0.34)
    s["lucky_hit"] = sweep(180, 60, 0.30, 0.34, True)
    return s


# ------------------------------------------------------------------ BGM

BGM = {
    # 名称: (和弦进行, BPM)
    "bgm_menu": ([[261.6, 329.6, 392.0],
                  [220.0, 261.6, 329.6],
                  [174.6, 220.0, 261.6],
                  [196.0, 246.9, 293.7]], 88.0),
    "bgm_level": ([[293.7, 370.0, 440.0],
                   [261.6, 329.6, 392.0],
                   [220.0, 277.2, 329.6],
                   [246.9, 311.1, 370.0]], 100.0),
    "bgm_chase": ([[220.0, 277.2, 329.6],
                   [196.0, 246.9, 293.7],
                   [174.6, 220.0, 261.6],
                   [164.8, 207.7, 246.9]], 112.0),
}


def build_bgm(name, prog, bpm, loop_seconds=12.0, seed=1000):
    n = int(round(SR * loop_seconds))
    data = [0.0] * n
    bar_len = n // len(prog)
    beat_len = int(round(SR * 60.0 / bpm))
    eighth = max(1, int(round(SR * 60.0 / bpm / 2.0)))
    half_beat = max(1, int(round(beat_len / 2.0)))
    state = seed

    def rnd():
        nonlocal state
        state = (state * 1103515245 + 12345) & 0x7FFFFFFF
        return (state / float(0x7FFFFFFF)) * 2.0 - 1.0

    for bar, chord in enumerate(prog):
        for i in range(bar_len):
            idx = bar * bar_len + i
            if idx >= n:
                break
            t = i / float(SR)
            sample = 0.0

            # 低音（每拍一次）
            beat_phase = (i % beat_len) / float(SR)
            bass_env = pow(max(0.0, 1.0 - beat_phase / (beat_len / float(SR))), 2.0)
            sample += math.sin(2.0 * math.pi * chord[0] * 0.5 * t) * 0.09 * bass_env

            # 和弦垫
            for f in chord:
                sample += math.sin(2.0 * math.pi * f * t) * 0.022

            # 琶音
            step = (i // eighth) % (len(chord) * 2)
            arp_idx = step % len(chord)
            octave = 2.0 if step < len(chord) else 4.0
            arp_t = (i % eighth) / float(SR)
            arp_env = pow(1.0 - (i % eighth) / float(eighth), 3.5)
            sample += math.sin(2.0 * math.pi * chord[arp_idx] * octave * arp_t) * 0.03 * arp_env

            # 鼓
            beat_index = i // beat_len
            if beat_index % 4 in (0, 2):
                kick_phase = (i % beat_len) / float(SR)
                kick_env = pow(max(0.0, 1.0 - kick_phase / (beat_len / float(SR))), 4.0)
                kick_freq = 120.0 + (45.0 - 120.0) * (kick_phase / (beat_len / float(SR)))
                sample += math.sin(2.0 * math.pi * kick_freq * t) * 0.16 * kick_env
            if beat_index % 4 in (1, 3):
                snare_phase = (i % beat_len) / float(SR)
                snare_len = beat_len / float(SR)
                snare_env = pow(max(0.0, 1.0 - snare_phase / snare_len), 6.0)
                sample += rnd() * 0.05 * snare_env
            if i % half_beat < 200:
                hat_phase = (i % half_beat) / float(SR)
                hat_env = pow(max(0.0, 1.0 - hat_phase / (half_beat / float(SR))), 8.0)
                sample += rnd() * 0.025 * hat_env

            data[idx] = max(-0.9, min(0.9, sample))

    # 首尾 50ms 淡入淡出，循环无缝
    fade = int(round(SR * 0.05))
    for i in range(min(fade, n)):
        k = i / float(fade)
        data[i] *= k
        data[n - 1 - i] *= k
    return data


def main():
    out_dir = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out_dir, exist_ok=True)

    for name, (prog, bpm) in BGM.items():
        data = build_bgm(name, prog, bpm, seed=1000 + len(name))
        write_wav(os.path.join(out_dir, name + ".wav"), data)
        print("BGM  %-12s %7d 采样  %.2f 秒" % (name, len(data), len(data) / float(SR)))

    for sid, data in build_sfx().items():
        write_wav(os.path.join(out_dir, "sfx_" + sid + ".wav"), data)
        print("SFX  %-12s %7d 采样  %.3f 秒" % (sid, len(data), len(data) / float(SR)))


if __name__ == "__main__":
    main()
