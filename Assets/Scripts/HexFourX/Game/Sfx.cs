using System.Collections.Generic;
using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 효과음: 외부 파일 없이 코드로 파형을 합성해 AudioClip을 만든다.
    /// 부드러운 사인파 + 감쇠 엔벨로프 위주라 귀에 거슬리지 않게 했다.
    /// </summary>
    public static class Sfx
    {
        public enum Kind { Click, Select, Move, Attack, Hit, Death, Build, Found, Train, Turn, Season, Victory, Defeat, Error, Capture }

        const int Rate = 44100;
        static AudioSource source;
        static readonly Dictionary<Kind, AudioClip> clips = new Dictionary<Kind, AudioClip>();
        static readonly Dictionary<Kind, float> lastPlayed = new Dictionary<Kind, float>();
        public static float Volume = 0.55f;

        public static void Init(GameObject host)
        {
            if (source != null) return;
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;

            clips[Kind.Click] = Make("click", 0.06f, (t, d) => Tone(t, 1250f) * Env(t, 0.002f, 0.05f) * 0.35f);
            clips[Kind.Select] = Make("select", 0.12f, (t, d) => (Tone(t, 880f) + 0.5f * Tone(t, 1320f)) * Env(t, 0.003f, 0.10f) * 0.3f);
            clips[Kind.Move] = Make("move", 0.22f, (t, d) => Noise(t) * Env(t, 0.03f, 0.18f) * 0.12f + Tone(t, 220f + 180f * t) * Env(t, 0.01f, 0.18f) * 0.15f);
            clips[Kind.Attack] = Make("attack", 0.30f, (t, d) => Noise(t) * Env(t, 0.005f, 0.12f) * 0.45f + Tone(t, 140f - 60f * t) * Env(t, 0.002f, 0.25f) * 0.5f);
            clips[Kind.Hit] = Make("hit", 0.22f, (t, d) => Noise(t) * Env(t, 0.002f, 0.08f) * 0.35f + Tone(t, 95f) * Env(t, 0.002f, 0.2f) * 0.55f);
            clips[Kind.Death] = Make("death", 0.6f, (t, d) => Tone(t, 330f - 220f * t) * Env(t, 0.01f, 0.55f) * 0.35f);
            clips[Kind.Build] = Make("build", 0.45f, (t, d) => Notes(t, new[] { 523.3f, 784f }, 0.12f) * 0.32f + Noise(t) * Env(t, 0.001f, 0.04f) * 0.25f);
            clips[Kind.Found] = Make("found", 0.75f, (t, d) => Notes(t, new[] { 523.3f, 659.3f, 784f, 1046.5f }, 0.12f) * 0.3f);
            clips[Kind.Train] = Make("train", 0.35f, (t, d) => Notes(t, new[] { 392f, 587.3f }, 0.1f) * 0.3f);
            clips[Kind.Turn] = Make("turn", 0.7f, (t, d) => (Tone(t, 659.3f) + 0.6f * Tone(t, 988f) + 0.3f * Tone(t, 1318.5f)) * Env(t, 0.005f, 0.65f) * 0.18f);
            clips[Kind.Season] = Make("season", 1.2f, (t, d) => (Tone(t, 392f) + Tone(t, 493.9f) + Tone(t, 587.3f) + 0.5f * Tone(t, 784f)) * Env(t, 0.08f, 1.05f) * 0.12f);
            clips[Kind.Victory] = Make("victory", 1.6f, (t, d) => Notes(t, new[] { 523.3f, 659.3f, 784f, 1046.5f, 1046.5f }, 0.16f) * 0.3f);
            clips[Kind.Defeat] = Make("defeat", 1.4f, (t, d) => Notes(t, new[] { 392f, 349.2f, 311.1f, 261.6f }, 0.28f) * 0.3f);
            clips[Kind.Error] = Make("error", 0.18f, (t, d) => (Tone(t, 196f) + Tone(t, 207.7f)) * Env(t, 0.005f, 0.15f) * 0.22f);
            clips[Kind.Capture] = Make("capture", 0.9f, (t, d) => Notes(t, new[] { 392f, 523.3f, 659.3f, 784f }, 0.1f) * 0.3f + Noise(t) * Env(t, 0.001f, 0.06f) * 0.2f);
        }

        public static void Play(Kind kind)
        {
            Play(kind, 1f);
        }

        public static void Play(Kind kind, float volume)
        {
            if (source == null) return;
            AudioClip clip;
            if (!clips.TryGetValue(kind, out clip)) return;

            // 같은 소리가 한 프레임에 여러 번 겹치지 않게
            float now = Time.unscaledTime;
            float last;
            if (lastPlayed.TryGetValue(kind, out last) && now - last < 0.06f) return;
            lastPlayed[kind] = now;

            source.PlayOneShot(clip, Volume * volume);
        }

        // ───────────────────────── 합성 ─────────────────────────

        delegate float Wave(float t, float duration);

        static AudioClip Make(string name, float duration, Wave wave)
        {
            int n = Mathf.CeilToInt(duration * Rate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float fadeOut = Mathf.Clamp01((duration - t) / 0.01f); // 끝 클릭 노이즈 방지
                data[i] = Mathf.Clamp(wave(t, duration) * fadeOut, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("sfx_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Tone(float t, float freq)
        {
            return Mathf.Sin(2f * Mathf.PI * freq * t);
        }

        /// <summary>짧은 어택 + 지수 감쇠.</summary>
        static float Env(float t, float attack, float decay)
        {
            if (t < attack) return t / attack;
            return Mathf.Exp(-(t - attack) / (decay * 0.35f));
        }

        static uint noiseState = 22222u;

        static float Noise(float t)
        {
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            return (noiseState / (float)uint.MaxValue) * 2f - 1f;
        }

        /// <summary>음을 차례로 (아르페지오) — 각 음은 종소리처럼 감쇠.</summary>
        static float Notes(float t, float[] freqs, float step)
        {
            float sum = 0f;
            for (int i = 0; i < freqs.Length; i++)
            {
                float start = i * step;
                if (t < start) break;
                float lt = t - start;
                sum += (Tone(lt, freqs[i]) + 0.35f * Tone(lt, freqs[i] * 2f)) * Env(lt, 0.004f, 0.45f);
            }
            return sum;
        }
    }
}
