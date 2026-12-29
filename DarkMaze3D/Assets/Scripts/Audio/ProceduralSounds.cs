using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// 効果音をプログラムで作る（音のファイルがなくても鳴らせるように）。
    /// どれも 44100Hz・モノラル。くり返し鳴らす音（ループ）は、つなぎ目が目立たないように作ってある。
    /// </summary>
    public static class ProceduralSounds
    {
        const int Rate = 44100;
        const float TwoPi = Mathf.PI * 2f;

        // ---------- 足音（3種類） ----------
        public static AudioClip Footstep(int variant)
        {
            var random = new System.Random(100 + variant);
            var data = new float[Samples(0.16f)];
            float lp = 0f;
            var cutoff = 0.12f + variant * 0.03f;
            var thumpFreq = 80f + variant * 12f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                lp += cutoff * (Noise(random) - lp); // こもった「ザッ」
                var thump = Mathf.Sin(TwoPi * thumpFreq * t) * Mathf.Exp(-t * 45f); // 「トッ」
                data[i] = (lp * 1.6f + thump * 0.7f) * Mathf.Exp(-t * 30f) * Attack(t, 0.003f);
            }
            return Make($"Footstep{variant}", data, 0.7f);
        }

        // ---------- 背景のうなり（ループ 6秒） ----------
        public static AudioClip Ambient()
        {
            const float length = 6f;
            var random = new System.Random(200);
            var raw = new float[Samples(length + 0.5f)];
            float brown = 0f, lp = 0f;
            for (var i = 0; i < raw.Length; i++)
            {
                var t = i / (float)Rate;
                brown = (brown + Noise(random) * 0.02f) * 0.997f;
                lp += 0.02f * (brown - lp);
                var drone = 0.5f * Mathf.Sin(TwoPi * 55f * t + 0.4f * Mathf.Sin(TwoPi * 0.5f * t))
                            + 0.25f * Mathf.Sin(TwoPi * 82.5f * t)
                            + 0.12f * Mathf.Sin(TwoPi * 110f * t + 1.3f);
                var swell = 0.8f + 0.2f * Mathf.Sin(TwoPi * t / length);
                raw[i] = (drone * 0.6f + lp * 6f) * swell;
            }
            return Make("Ambient", Loop(raw, Samples(length), Samples(0.5f)), 0.5f);
        }

        // ---------- 敵の息づかい・うなり（ループ 2秒、2回息をする） ----------
        public static AudioClip EnemyBreath()
        {
            const float length = 2f;
            var random = new System.Random(300);
            var raw = new float[Samples(length + 0.3f)];
            float lpHigh = 0f, lpLow = 0f;
            for (var i = 0; i < raw.Length; i++)
            {
                var t = i / (float)Rate;
                var n = Noise(random);
                lpHigh += 0.25f * (n - lpHigh);
                lpLow += 0.03f * (n - lpLow);
                var breathNoise = lpHigh - lpLow; // 「ハァ…」という帯域の雑音
                var breath = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t)), 1.6f);
                var growl = Mathf.Sin(TwoPi * 65f * t + 2f * Mathf.Sin(TwoPi * 7f * t));
                raw[i] = (breathNoise * 1.4f + growl * 0.35f) * breath;
            }
            return Make("EnemyBreath", Loop(raw, Samples(length), Samples(0.3f)), 0.8f);
        }

        // ---------- 心臓の音（ドクン 1回） ----------
        public static AudioClip Heartbeat()
        {
            var data = new float[Samples(0.6f)];
            AddThump(data, 0f, 1f);
            AddThump(data, 0.17f, 0.7f);
            return Make("Heartbeat", data, 0.9f);
        }

        static void AddThump(float[] data, float start, float amp)
        {
            var phase = 0f;
            for (var i = Samples(start); i < data.Length; i++)
            {
                var t = i / (float)Rate - start;
                var f = Mathf.Lerp(62f, 38f, Mathf.Clamp01(t / 0.15f));
                phase += TwoPi * f / Rate;
                data[i] += Mathf.Sin(phase) * Mathf.Exp(-t * 16f) * Attack(t, 0.004f) * amp;
            }
        }

        // ---------- 視界アイテム：やわらかいチャイム ----------
        public static AudioClip VisionItem()
        {
            var data = new float[Samples(0.9f)];
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var env = Mathf.Exp(-t * 5f) * Attack(t, 0.005f);
                data[i] = (Mathf.Sin(TwoPi * 988f * t) + 0.6f * Mathf.Sin(TwoPi * 1480f * t)
                           + 0.25f * Mathf.Sin(TwoPi * 1976f * t)) * env;
            }
            return Make("VisionItem", data, 0.6f);
        }

        // ---------- 光るアイテム：キラッと上がる音 ----------
        public static AudioClip LightItem()
        {
            var random = new System.Random(400);
            var data = new float[Samples(1.3f)];
            float phase = 0f, hp = 0f, last = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var f = 500f * Mathf.Pow(4f, Mathf.Clamp01(t / 0.6f));
                phase += TwoPi * f / Rate;
                var n = Noise(random);
                hp = 0.9f * (hp + n - last); // 高い「シャー」
                last = n;
                var env = Attack(t, 0.05f) * Mathf.Exp(-t * 2.8f);
                var sparkle = Mathf.Sin(TwoPi * 2637f * t) * Mathf.Exp(-Mathf.Repeat(t, 0.13f) * 30f) * 0.3f;
                data[i] = (Mathf.Sin(phase) * 0.7f + hp * 0.25f + sparkle) * env;
            }
            return Make("LightItem", data, 0.65f);
        }

        // ---------- 取ってはいけないアイテム：にごった下がる音 ----------
        public static AudioClip CursedItem()
        {
            var data = new float[Samples(0.9f)];
            float p1 = 0f, p2 = 0f, lp = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var drop = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(t / 0.8f));
                p1 = Mathf.Repeat(p1 + 120f * drop / Rate, 1f);
                p2 = Mathf.Repeat(p2 + 127f * drop / Rate, 1f);
                var saw = (p1 * 2f - 1f) + (p2 * 2f - 1f);
                lp += 0.08f * (saw - lp);
                var tremolo = 0.75f + 0.25f * Mathf.Sin(TwoPi * 12f * t);
                data[i] = lp * tremolo * Mathf.Exp(-t * 2.5f) * Attack(t, 0.01f);
            }
            return Make("CursedItem", data, 0.65f);
        }

        // ---------- 脱出成功：上がっていく和音 ----------
        public static AudioClip Clear()
        {
            var data = new float[Samples(1.8f)];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (var k = 0; k < notes.Length; k++)
            {
                var start = k * 0.13f;
                for (var i = Samples(start); i < data.Length; i++)
                {
                    var t = i / (float)Rate - start;
                    var env = Attack(t, 0.01f) * Mathf.Exp(-t * 2.5f);
                    data[i] += (Mathf.Sin(TwoPi * notes[k] * t) + 0.3f * Mathf.Sin(TwoPi * notes[k] * 3f * t)) * env;
                }
            }
            return Make("Clear", data, 0.6f);
        }

        // ---------- 時間切れ：低い「ゴーン」 ----------
        public static AudioClip TimeUp()
        {
            var data = new float[Samples(2.4f)];
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var env = Attack(t, 0.01f) * Mathf.Exp(-t * 1.4f);
                data[i] = (Mathf.Sin(TwoPi * 65.4f * t) + 0.6f * Mathf.Sin(TwoPi * 98f * t)
                           + 0.4f * Mathf.Sin(TwoPi * 130.8f * t + 0.5f) + 0.2f * Mathf.Sin(TwoPi * 207f * t)) * env;
            }
            return Make("TimeUp", data, 0.75f);
        }

        // ---------- 捕まった：ザッという衝撃と、落ちていく音 ----------
        public static AudioClip Caught()
        {
            var random = new System.Random(500);
            var data = new float[Samples(1.2f)];
            float phase = 0f, lp = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var t = i / (float)Rate;
                var burst = Noise(random) * Mathf.Exp(-t * 7f);
                var f = Mathf.Lerp(500f, 45f, Mathf.Clamp01(t / 0.9f));
                phase = Mathf.Repeat(phase + f / Rate, 1f);
                lp += 0.15f * ((phase * 2f - 1f) - lp);
                data[i] = (burst * 0.8f + lp * Mathf.Exp(-t * 1.8f)) * Attack(t, 0.002f);
            }
            return Make("Caught", data, 0.85f);
        }

        // ================= 小物 =================

        static int Samples(float seconds) => Mathf.CeilToInt(seconds * Rate);

        static float Noise(System.Random random) => (float)random.NextDouble() * 2f - 1f;

        static float Attack(float t, float seconds) => Mathf.Clamp01(t / seconds);

        /// <summary>最後の fade サンプルを最初にかぶせて、つなぎ目なくくり返せる音にする</summary>
        static float[] Loop(float[] raw, int length, int fade)
        {
            fade = Mathf.Min(fade, raw.Length - length); // 端数の誤差で配列の外を読まないように
            var result = new float[length];
            for (var i = 0; i < length; i++) result[i] = raw[i];
            for (var i = 0; i < fade; i++)
            {
                var w = i / (float)fade;
                result[i] = raw[i] * w + raw[length + i] * (1f - w);
            }
            return result;
        }

        static AudioClip Make(string name, float[] data, float peak)
        {
            var max = 0.0001f;
            foreach (var s in data) max = Mathf.Max(max, Mathf.Abs(s));
            var gain = peak / max;
            for (var i = 0; i < data.Length; i++) data[i] *= gain;

            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
