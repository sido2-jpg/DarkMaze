using System.Collections.Generic;
using UnityEngine;

namespace DarkMaze
{
    public enum Sound
    {
        Footstep, Ambient, EnemyBreath, Heartbeat,
        VisionItem, LightItem, CursedItem,
        Clear, TimeUp, Caught,
    }

    /// <summary>
    /// 音の設定（使う音のファイルと音量）。
    /// Assets/Resources/SoundSettings.asset があればそれを使い、なければ初期値を使う。
    /// 音のファイルの欄が空のときは、プログラムで作った音（ProceduralSounds）が鳴る。
    /// asset はメニュー「DarkMaze › 音の設定ファイルを作る」で作れる。
    /// </summary>
    [CreateAssetMenu(menuName = "DarkMaze/Sound Settings", fileName = "SoundSettings")]
    public class SoundSettings : ScriptableObject
    {
        [Header("音のファイル（空ならプログラムで作った音）")]
        [Tooltip("足音。複数入れると順番にランダムで鳴る")]
        public AudioClip[] footsteps;
        [Tooltip("背景でずっと鳴るうなり（ループ）")]
        public AudioClip ambient;
        [Tooltip("敵の息づかい（ループ。敵の位置から聞こえる）")]
        public AudioClip enemyBreath;
        [Tooltip("心臓の音（ドクン 1回分）")]
        public AudioClip heartbeat;
        public AudioClip visionItem;
        public AudioClip lightItem;
        public AudioClip cursedItem;
        public AudioClip clear;
        public AudioClip timeUp;
        public AudioClip caught;

        [Header("音量")]
        [Range(0f, 1f)] public float master = 1f;
        [Range(0f, 1f)] public float ambientVolume = 0.35f;
        [Range(0f, 1f)] public float footstepVolume = 0.45f;
        [Range(0f, 1f)] public float enemyVolume = 0.9f;
        [Range(0f, 1f)] public float heartbeatVolume = 0.8f;
        [Range(0f, 1f)] public float effectVolume = 0.8f;

        static SoundSettings cached;
        static readonly Dictionary<(Sound, int), AudioClip> generated = new();

        public static SoundSettings Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<SoundSettings>("SoundSettings");
            if (cached == null) cached = CreateInstance<SoundSettings>();
            return cached;
        }

        /// <summary>鳴らす音（設定にファイルがあればそれ、なければプログラムで作った音）</summary>
        public static AudioClip Get(Sound sound, int variant = 0)
        {
            var s = Load();
            var fromFile = sound switch
            {
                Sound.Footstep => s.footsteps != null && s.footsteps.Length > 0 ? s.footsteps[variant % s.footsteps.Length] : null,
                Sound.Ambient => s.ambient,
                Sound.EnemyBreath => s.enemyBreath,
                Sound.Heartbeat => s.heartbeat,
                Sound.VisionItem => s.visionItem,
                Sound.LightItem => s.lightItem,
                Sound.CursedItem => s.cursedItem,
                Sound.Clear => s.clear,
                Sound.TimeUp => s.timeUp,
                Sound.Caught => s.caught,
                _ => null,
            };
            if (fromFile != null) return fromFile;

            if (sound == Sound.Footstep) variant %= 3;
            else variant = 0;

            // 作った音はとっておいて使い回す（シーン切り替えで消えていたら作り直す）
            if (generated.TryGetValue((sound, variant), out var clip) && clip != null) return clip;
            clip = sound switch
            {
                Sound.Footstep => ProceduralSounds.Footstep(variant),
                Sound.Ambient => ProceduralSounds.Ambient(),
                Sound.EnemyBreath => ProceduralSounds.EnemyBreath(),
                Sound.Heartbeat => ProceduralSounds.Heartbeat(),
                Sound.VisionItem => ProceduralSounds.VisionItem(),
                Sound.LightItem => ProceduralSounds.LightItem(),
                Sound.CursedItem => ProceduralSounds.CursedItem(),
                Sound.Clear => ProceduralSounds.Clear(),
                Sound.TimeUp => ProceduralSounds.TimeUp(),
                _ => ProceduralSounds.Caught(),
            };
            generated[(sound, variant)] = clip;
            return clip;
        }

        /// <summary>その音の音量（全体の音量をかけたもの）</summary>
        public static float Volume(Sound sound)
        {
            var s = Load();
            var v = sound switch
            {
                Sound.Footstep => s.footstepVolume,
                Sound.Ambient => s.ambientVolume,
                Sound.EnemyBreath => s.enemyVolume,
                Sound.Heartbeat => s.heartbeatVolume,
                _ => s.effectVolume,
            };
            return v * s.master;
        }
    }
}
