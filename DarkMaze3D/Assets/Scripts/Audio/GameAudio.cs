using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkMaze
{
    /// <summary>
    /// 画面全体で鳴る音（位置のない音）：背景のうなり、効果音、心臓の音。M キーで音を消す/戻す。
    /// MazeGame3D や TitleMenu が、Play 開始時に自動で付ける（シーンに置かなくてよい）。
    /// </summary>
    public class GameAudio : MonoBehaviour
    {
        AudioSource ambient, effects, heart;
        float heartIntensity;
        float nextBeatTime;

        public static GameAudio AddTo(GameObject go)
        {
            var audio = go.GetComponent<GameAudio>();
            return audio != null ? audio : go.AddComponent<GameAudio>();
        }

        void Awake()
        {
            ambient = CreateSource();
            ambient.loop = true;
            effects = CreateSource();
            heart = CreateSource();
        }

        AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D（どこにいても同じ大きさ）
            return source;
        }

        public void StartAmbient()
        {
            ambient.clip = SoundSettings.Get(Sound.Ambient);
            ambient.volume = SoundSettings.Volume(Sound.Ambient);
            if (!ambient.isPlaying) ambient.Play();
        }

        public void Play(Sound sound)
        {
            effects.PlayOneShot(SoundSettings.Get(sound), SoundSettings.Volume(sound));
        }

        /// <summary>心臓の音の強さ（0：鳴らない 〜 1：速く大きく）</summary>
        public void SetHeartbeat(float intensity01) => heartIntensity = Mathf.Clamp01(intensity01);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame)
                AudioListener.volume = AudioListener.volume > 0f ? 0f : 1f;

            // 心臓：強いほど間隔が短く、大きい
            if (heartIntensity > 0.01f && Time.time >= nextBeatTime)
            {
                heart.PlayOneShot(SoundSettings.Get(Sound.Heartbeat),
                    SoundSettings.Volume(Sound.Heartbeat) * Mathf.Lerp(0.4f, 1f, heartIntensity));
                nextBeatTime = Time.time + Mathf.Lerp(1.1f, 0.42f, heartIntensity);
            }
        }
    }
}
