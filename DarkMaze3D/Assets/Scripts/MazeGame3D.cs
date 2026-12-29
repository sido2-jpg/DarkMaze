using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DarkMaze
{
    /// <summary>
    /// 3D試作のゲーム進行：暗さ、制限時間、アイテム、敵、ゴール、画面の文字表示、リスタート（R キー）。
    /// </summary>
    [DisallowMultipleComponent]
    public class MazeGame3D : MonoBehaviour
    {
        enum State { Playing, Cleared, TimeUp, Caught }

        [SerializeField] MazeBuilder3D maze;
        [SerializeField] FirstPersonController player;
        [SerializeField] Vision3D vision;

        [Header("制限時間")]
        [Tooltip("制限時間（秒）。0 にすると制限なし")]
        [SerializeField, Min(0f)] float timeLimitSeconds = 60f;

        [Tooltip("残りがこの秒数を切ったら、残り時間を赤く表示する")]
        [SerializeField, Min(0f)] float warningSeconds = 10f;

        [Header("視界アイテム（V）")]
        [SerializeField, Min(1f)] float boostRadiusCells = 7f;
        [SerializeField, Min(0.1f)] float boostSeconds = 5f;

        [Header("光るアイテム（L）")]
        [Tooltip("ぱっと広がる視界（マス）")]
        [SerializeField, Min(1f)] float lightRadiusCells = 12f;
        [SerializeField, Min(0.1f)] float lightSeconds = 3f;

        [Tooltip("光っている間、周りの明るさを何倍にするか")]
        [SerializeField, Min(1f)] float lightBrightness = 3f;

        [Header("取ってはいけないアイテム（X）")]
        [Tooltip("取ると残り時間がこの秒数だけ減る")]
        [SerializeField, Min(0f)] float penaltySeconds = 5f;

        [Header("暗さ")]
        [Tooltip("ライトが当たらない場所の明るさ。0 に近いほど真っ暗。見える距離の限界は霧（Vision3D）で決まる")]
        [SerializeField] Color ambientColor = new Color(0.32f, 0.32f, 0.36f);

        State state = State.Playing;
        float startTime;
        float penaltyTotal;
        float finishSeconds;
        bool newBest;
        float lightEndTime = -1f;
        float messageEndTime = -1f;
        string message;
        Color messageColor;
        GUIStyle bigStyle, smallStyle, centerStyle, timerStyle, messageStyle;

        bool HasTimeLimit => timeLimitSeconds > 0f;
        float Elapsed => Time.time - startTime;
        float Remaining => Mathf.Max(0f, timeLimitSeconds - Elapsed - penaltyTotal);

        void Awake()
        {
            // 空・映り込みを消して暗くする
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.reflectionIntensity = 0f;
        }

        void OnEnable()
        {
            if (player != null) player.ArrivedAtCell += OnArrived;
        }

        void OnDisable()
        {
            if (player != null) player.ArrivedAtCell -= OnArrived;
            if (maze != null)
                foreach (var enemy in maze.Enemies)
                    if (enemy != null) enemy.Caught -= OnCaught;
        }

        void Start()
        {
            // ステージで遊んでいるときは、ステージの制限時間を使う
            if (maze.ActiveStage != null) timeLimitSeconds = maze.ActiveStage.timeLimitSeconds;

            startTime = Time.time;
            foreach (var enemy in maze.Enemies)
            {
                enemy.SetTarget(player.transform);
                enemy.Caught += OnCaught;
            }

            audioPlayer = GameAudio.AddTo(gameObject);
            audioPlayer.StartAmbient();

            // 始まったときに目的を知らせる
            ShowMessage("緑に光る出口をさがせ！", new Color(0.5f, 1f, 0.6f), 4f);
        }

        GameAudio audioPlayer;

        // 心臓の音：敵が近いほど・残り時間が少ないほど、速く大きく
        void UpdateHeartbeat()
        {
            if (audioPlayer == null) return;
            if (state != State.Playing)
            {
                audioPlayer.SetHeartbeat(0f);
                return;
            }

            var nearest = float.MaxValue;
            foreach (var enemy in maze.Enemies)
                if (enemy != null)
                    nearest = Mathf.Min(nearest, Vector3.Distance(enemy.transform.position, player.transform.position));
            var cell = maze.CellSize;
            var fromEnemy = Mathf.InverseLerp(3.5f * cell, 1f * cell, nearest);

            var fromTime = HasTimeLimit && Remaining <= warningSeconds
                ? Mathf.Lerp(0.25f, 0.9f, Mathf.InverseLerp(warningSeconds, 0f, Remaining))
                : 0f;

            audioPlayer.SetHeartbeat(Mathf.Max(fromEnemy, fromTime));
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                // R：同じ迷路でやり直す（覚えた道が役に立つ）
                MazeBuilder3D.RequestedSeed = maze.CurrentSeed != 0 ? maze.CurrentSeed : null;
                SceneManager.LoadScene(SceneManager.GetActiveScene().path);
                return;
            }
            if (kb != null && kb.nKey.wasPressedThisFrame)
            {
                // N：ランダム迷路なら新しい迷路、ステージなら次のステージ（最後のステージの次はタイトル）
                MazeBuilder3D.RequestedSeed = null;
                if (GameSession.IsStageMode && GameSession.Stage >= GameSession.StageCount)
                {
                    GoToTitle();
                    return;
                }
                if (GameSession.IsStageMode) GameSession.Stage++;
                SceneManager.LoadScene(SceneManager.GetActiveScene().path);
                return;
            }
            if (kb != null && kb.tKey.wasPressedThisFrame)
            {
                GoToTitle();
                return;
            }

            if (state == State.Playing && HasTimeLimit && Remaining <= 0f)
                End(State.TimeUp);

            UpdateLightFlash();
            UpdateHeartbeat();
        }

        // 光るアイテムの間だけ周りを明るくする（最後の0.5秒でゆっくり戻す）
        void UpdateLightFlash()
        {
            var t = Mathf.Clamp01((lightEndTime - Time.time) / 0.5f);
            RenderSettings.ambientLight = ambientColor * Mathf.Lerp(1f, lightBrightness, t);
        }

        void OnArrived(Vector2Int cell)
        {
            if (state != State.Playing) return;

            if (maze.TryCollectItem(cell, out var kind))
            {
                switch (kind)
                {
                    case 'V':
                        vision.BoostVision(boostRadiusCells, boostSeconds);
                        ShowMessage("視界アップ！", new Color(0.5f, 0.85f, 1f));
                        audioPlayer.Play(Sound.VisionItem);
                        break;
                    case 'L':
                        vision.BoostVision(lightRadiusCells, lightSeconds, instant: true);
                        lightEndTime = Time.time + lightSeconds;
                        ShowMessage("ぱっ！", new Color(1f, 0.95f, 0.6f));
                        audioPlayer.Play(Sound.LightItem);
                        break;
                    case 'X':
                        penaltyTotal += penaltySeconds;
                        ShowMessage($"－{penaltySeconds:0} 秒！", new Color(1f, 0.35f, 0.3f));
                        audioPlayer.Play(Sound.CursedItem);
                        break;
                }
            }

            if (cell == maze.GoalCell && state == State.Playing)
                End(State.Cleared);
        }

        void OnCaught()
        {
            if (state == State.Playing) End(State.Caught);
        }

        static void GoToTitle()
        {
            MazeBuilder3D.RequestedSeed = null;
            if (Application.CanStreamedLevelBeLoaded(GameSession.TitleScene))
                SceneManager.LoadScene(GameSession.TitleScene);
            else
                Debug.LogWarning("[MazeGame3D] タイトルシーンがありません。メニュー「DarkMaze › タイトルシーンを作る」を実行してください。");
        }

        void End(State result)
        {
            state = result;
            finishSeconds = Elapsed + penaltyTotal;
            if (result == State.Cleared && GameSession.IsStageMode)
                newBest = GameSession.TrySaveBestTime(GameSession.Stage, finishSeconds);
            player.InputLocked = true;
            foreach (var enemy in maze.Enemies)
                if (enemy != null) enemy.Frozen = true;

            if (audioPlayer != null)
                audioPlayer.Play(result switch
                {
                    State.Cleared => Sound.Clear,
                    State.TimeUp => Sound.TimeUp,
                    _ => Sound.Caught,
                });
        }

        void ShowMessage(string text, Color color, float seconds = 1.5f)
        {
            message = text;
            messageColor = color;
            messageEndTime = Time.time + seconds;
        }

        void OnGUI()
        {
            if (bigStyle == null)
            {
                bigStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                smallStyle = new GUIStyle(GUI.skin.label);
                centerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                timerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                messageStyle = new GUIStyle(timerStyle);
            }

            bigStyle.fontSize = Mathf.Max(24, Screen.height / 12);
            smallStyle.fontSize = centerStyle.fontSize = Mathf.Max(14, Screen.height / 40);
            timerStyle.fontSize = messageStyle.fontSize = Mathf.Max(18, Screen.height / 22);
            var pad = smallStyle.fontSize;
            var lineHeight = timerStyle.fontSize * 1.6f;

            var nextLabel = !GameSession.IsStageMode ? "N：新しい迷路"
                : GameSession.Stage < GameSession.StageCount ? "N：次のステージ" : "N：タイトルへ";

            // 操作説明
            GUI.Label(new Rect(pad, Screen.height - pad * 3f, Screen.width, pad * 2f),
                $"WASD：移動　マウス：見回す　Esc：マウス解放　R：同じ迷路でやり直し　{nextLabel}　T：タイトル　M：音のオン/オフ", smallStyle);

            // 右上：ステージ名、またはランダム迷路の番号（Maze Seed にこの番号を入れると同じ迷路で遊べる）
            var corner = GameSession.IsStageMode ? $"ステージ {GameSession.Stage}"
                : maze.CurrentSeed != 0 ? $"迷路 No.{maze.CurrentSeed}" : "";
            if (corner.Length > 0)
                GUI.Label(new Rect(0, pad, Screen.width - pad, pad * 2f), corner,
                    new GUIStyle(smallStyle) { alignment = TextAnchor.UpperRight });

            if (state == State.Playing)
            {
                // 残り時間（画面上の真ん中）
                if (HasTimeLimit)
                {
                    var remaining = Remaining;
                    timerStyle.normal.textColor = remaining <= warningSeconds ? new Color(1f, 0.3f, 0.25f) : Color.white;
                    GUI.Label(new Rect(0, pad * 0.5f, Screen.width, lineHeight), $"残り {remaining:0.0} 秒", timerStyle);
                }

                // アイテムを取ったときのひとこと（残り時間の下）
                if (Time.time < messageEndTime)
                {
                    messageStyle.normal.textColor = messageColor;
                    GUI.Label(new Rect(0, pad * 0.5f + lineHeight, Screen.width, lineHeight), message, messageStyle);
                }

                if (vision != null && vision.BoostRemaining > 0f)
                    GUI.Label(new Rect(pad, pad, Screen.width, pad * 2f),
                        $"視界アップ：残り {vision.BoostRemaining:0.0} 秒", smallStyle);

                // Esc でマウスを離しているときは、戻し方を画面の真ん中に出す
                if (Cursor.lockState != CursorLockMode.Locked)
                    GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "画面をクリックすると操作にもどります", centerStyle);
                return;
            }

            var (title, detail) = state switch
            {
                State.Cleared => ("脱出成功！", $"タイム {finishSeconds:0.0} 秒" + (penaltyTotal > 0f ? $"（ペナルティ {penaltyTotal:0} 秒をふくむ）" : "")),
                State.TimeUp => ("時間切れ…", ""),
                _ => ("捕まった…", ""),
            };
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height * 0.9f), title, bigStyle);
            if (detail.Length > 0)
                GUI.Label(new Rect(0, Screen.height * 0.55f, Screen.width, pad * 2f), detail, centerStyle);
            if (newBest)
            {
                messageStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);
                GUI.Label(new Rect(0, Screen.height * 0.55f + pad * 2f, Screen.width, lineHeight), "ベストタイム更新！", messageStyle);
            }
            GUI.Label(new Rect(0, Screen.height * 0.55f + pad * 2f + lineHeight, Screen.width, pad * 2f),
                $"R：同じ迷路でもう一度　{nextLabel}　T：タイトル", centerStyle);
        }
    }
}
