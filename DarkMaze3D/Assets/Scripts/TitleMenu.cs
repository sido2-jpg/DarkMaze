using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DarkMaze
{
    /// <summary>
    /// タイトル画面。「ランダム迷路」と「ステージ1〜5」を選ぶ。
    /// マウスでボタンを押すか、キーボード（Enter / Space：ランダム、1〜5：ステージ）で選べる。
    /// </summary>
    public class TitleMenu : MonoBehaviour
    {
        [SerializeField] string title = "暗闇の迷路";
        [SerializeField] string subtitle = "記憶と勘をたよりに、出口を探せ";

        // 一度「遊び方」を閉じたら、次からは自動で出さない
        const string SeenHowToKey = "DarkMaze.SeenHowTo";

        GUIStyle titleStyle, subtitleStyle, buttonStyle, sectionStyle, hintStyle;
        GUIStyle howToHeadStyle, howToBodyStyle, howToKeyStyle;
        Texture2D buttonNormal, buttonHover, eyeTexture, panelTexture;
        float nextBlinkTime, blinkEndTime;
        bool showHowTo;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            nextBlinkTime = Time.time + 2f;
            GameAudio.AddTo(gameObject).StartAmbient(); // タイトルでも背景のうなりを鳴らす

            // はじめて遊ぶ人には、最初に遊び方を見せる
            showHowTo = PlayerPrefs.GetInt(SeenHowToKey, 0) == 0;
        }

        void CloseHowTo()
        {
            showHowTo = false;
            PlayerPrefs.SetInt(SeenHowToKey, 1);
            PlayerPrefs.Save();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            // 遊び方を開いているあいだは、閉じる操作だけ受けつける
            if (showHowTo)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame ||
                    kb.escapeKey.wasPressedThisFrame || kb.hKey.wasPressedThisFrame)
                    CloseHowTo();
                return;
            }

            if (kb.hKey.wasPressedThisFrame) showHowTo = true;

            if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) StartGame(0);
            if (kb.digit1Key.wasPressedThisFrame) StartGame(1);
            if (kb.digit2Key.wasPressedThisFrame) StartGame(2);
            if (kb.digit3Key.wasPressedThisFrame) StartGame(3);
            if (kb.digit4Key.wasPressedThisFrame) StartGame(4);
            if (kb.digit5Key.wasPressedThisFrame) StartGame(5);
            if (kb.escapeKey.wasPressedThisFrame) QuitGame();
        }

        /// <summary>ゲームを終了する（エディターでは再生を止める）。</summary>
        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        static void StartGame(int stage)
        {
            if (stage > GameSession.StageCount) return;
            GameSession.Stage = stage;
            MazeBuilder3D.RequestedSeed = null;
            SceneManager.LoadScene(GameSession.MazeScene);
        }

        void OnGUI()
        {
            SetupStyles();
            var unit = Mathf.Max(14f, Screen.height / 40f);

            // 背景の暗闇にときどき光る目
            DrawEyes(unit);

            if (showHowTo)
            {
                DrawHowTo(unit);
                return;
            }

            var width = Mathf.Min(Screen.width * 0.8f, unit * 26f);
            GUILayout.BeginArea(new Rect((Screen.width - width) * 0.5f, Screen.height * 0.06f, width, Screen.height * 0.92f));

            GUILayout.Label(title, titleStyle);
            GUILayout.Label(subtitle, subtitleStyle);
            GUILayout.Space(unit * 1.5f);

            if (GUILayout.Button("ランダム迷路（毎回ちがう迷路）", buttonStyle, GUILayout.Height(unit * 3f)))
                StartGame(0);

            GUILayout.Space(unit * 1f);
            GUILayout.Label("ステージ（いつも同じ迷路。ベストタイムに挑戦）", sectionStyle);

            var table = StageTable.Load();
            for (var stage = 1; stage <= table.Count; stage++)
            {
                var s = table.Get(stage);
                var best = GameSession.GetBestTime(stage);
                var bestText = best.HasValue ? $"ベスト {best.Value:0.0} 秒" : "まだクリアしていない";
                var timeText = s.timeLimitSeconds > 0f ? $"{s.timeLimitSeconds:0} 秒" : "時間制限なし";
                var label = $"ステージ {stage}　　{bestText}\n" +
                            $"<size={Mathf.RoundToInt(unit * 0.8f)}>{s.size}×{s.size}マス・敵 {s.enemyCount}体・{timeText}</size>";
                if (GUILayout.Button(label, buttonStyle, GUILayout.Height(unit * 2.8f)))
                    StartGame(stage);
                GUILayout.Space(unit * 0.25f);
            }

            GUILayout.Space(unit * 0.75f);
            var halfWidth = (width - unit * 0.5f - 4f) * 0.5f; // ボタンのすき間ぶんを引いて半分ずつ
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("遊び方", buttonStyle, GUILayout.Width(halfWidth), GUILayout.Height(unit * 2f)))
                showHowTo = true;
            GUILayout.Space(unit * 0.5f);
            if (GUILayout.Button("ゲームを終わる", buttonStyle, GUILayout.Width(halfWidth), GUILayout.Height(unit * 2f)))
                QuitGame();
            GUILayout.EndHorizontal();

            GUILayout.Space(unit * 0.5f);
            GUILayout.Label("Enter：ランダム　1〜5：ステージ　H：遊び方　Esc：終わる", hintStyle);
            GUILayout.EndArea();
        }

        /// <summary>はじめて遊ぶ人向けの説明。左に「目的・操作」、右に「アイテム・敵・コツ」。</summary>
        void DrawHowTo(float unit)
        {
            var width = Mathf.Min(Screen.width * 0.94f, unit * 46f);
            var height = Mathf.Min(Screen.height * 0.92f, unit * 34f);
            var rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
            GUI.DrawTexture(rect, panelTexture);

            var pad = unit * 1.2f;
            GUILayout.BeginArea(new Rect(rect.x + pad, rect.y + pad * 0.6f, rect.width - pad * 2f, rect.height - pad * 1.2f));
            GUILayout.Label("遊び方", titleStyle);
            GUILayout.Space(unit * 0.5f);

            var columnWidth = (rect.width - pad * 2f - unit) * 0.5f;
            var keyWidth = unit * 6f;
            GUILayout.BeginHorizontal();

            // 左の列：目的と操作
            GUILayout.BeginVertical(GUILayout.Width(columnWidth));
            GUILayout.Label("■ 目的", howToHeadStyle);
            GUILayout.Label("真っ暗な迷路の中から <color=#7CFF9A>緑に光る出口</color> を見つけて、" +
                            "時間内にたどり着こう。残り時間は画面の上に出ます。", howToBodyStyle);
            GUILayout.Label("まわりは少ししか見えません。曲がった道や壁の印を覚えながら進もう。", howToBodyStyle);
            GUILayout.Space(unit * 0.6f);
            GUILayout.Label("■ 操作", howToHeadStyle);
            KeyRow("W A S D", "歩く", keyWidth);
            KeyRow("マウス", "まわりを見回す", keyWidth);
            KeyRow("Esc", "マウスを自由にする（一時停止ではありません）", keyWidth);
            KeyRow("クリック", "ゲームの操作にもどる", keyWidth);
            KeyRow("R", "同じ迷路でやり直す", keyWidth);
            KeyRow("N", "新しい迷路／次のステージへ", keyWidth);
            KeyRow("T", "タイトルにもどる", keyWidth);
            KeyRow("M", "音のオン／オフ", keyWidth);
            GUILayout.EndVertical();

            GUILayout.Space(unit * 0.5f);

            // 右の列：落ちているもの、敵、コツ
            GUILayout.BeginVertical(GUILayout.Width(columnWidth));
            GUILayout.Label("■ 落ちているもの（さわると取れる）", howToHeadStyle);
            KeyRow("<color=#66CCFF>■ 青い箱</color>", "5秒間、遠くまで見える", keyWidth);
            KeyRow("<color=#FFE066>■ 黄色い箱</color>", "3秒間、まわりがぱっと明るくなる", keyWidth);
            KeyRow("<color=#D966FF>■ 紫の箱</color>", "<color=#FF8080>取ると残り時間が5秒へる！</color>", keyWidth);
            GUILayout.Space(unit * 0.6f);
            GUILayout.Label("■ 敵", howToHeadStyle);
            GUILayout.Label("暗闇に <color=#FF4D40>赤い目</color> が光ったら敵です。近づくと追いかけてきて、" +
                            "つかまるとゲームオーバー。", howToBodyStyle);
            GUILayout.Label("心臓の音が速くなったら、敵が近くにいる合図です。", howToBodyStyle);
            GUILayout.Space(unit * 0.6f);
            GUILayout.Label("■ コツ", howToHeadStyle);
            GUILayout.Label("・音を出して遊ぶのがおすすめ。敵の息づかいも聞こえます。", howToBodyStyle);
            GUILayout.Label("・ランダム迷路は毎回ちがう迷路。ステージはいつも同じ迷路なので、ベストタイムをねらえます。", howToBodyStyle);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("わかった！（Enter）", buttonStyle, GUILayout.Width(unit * 14f), GUILayout.Height(unit * 2.4f)))
                CloseHowTo();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void KeyRow(string key, string description, float keyWidth)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(key, howToKeyStyle, GUILayout.Width(keyWidth));
            GUILayout.Label(description, howToBodyStyle);
            GUILayout.EndHorizontal();
        }

        void DrawEyes(float unit)
        {
            if (Time.time >= nextBlinkTime)
            {
                blinkEndTime = Time.time + 0.15f;
                nextBlinkTime = Time.time + Random.Range(2.5f, 5f);
            }

            var glow = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f);
            var eyeW = unit * 0.9f;
            var eyeH = Time.time < blinkEndTime ? unit * 0.06f : unit * 0.45f;
            var cx = Screen.width * 0.82f;
            var cy = Screen.height * 0.78f;

            var old = GUI.color;
            GUI.color = new Color(1f, 0.15f, 0.1f, 0.25f + 0.55f * glow);
            GUI.DrawTexture(new Rect(cx - eyeW * 1.6f, cy - eyeH * 0.5f, eyeW, eyeH), eyeTexture);
            GUI.DrawTexture(new Rect(cx + eyeW * 0.6f, cy - eyeH * 0.5f, eyeW, eyeH), eyeTexture);
            GUI.color = old;
        }

        void SetupStyles()
        {
            var unit = Mathf.Max(14f, Screen.height / 40f);

            if (titleStyle == null)
            {
                buttonNormal = MakeTexture(new Color(0.12f, 0.12f, 0.14f, 0.95f));
                buttonHover = MakeTexture(new Color(0.25f, 0.24f, 0.22f, 0.95f));
                eyeTexture = MakeTexture(Color.white);
                panelTexture = MakeTexture(new Color(0.05f, 0.05f, 0.06f, 0.96f));

                howToHeadStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
                howToHeadStyle.normal.textColor = new Color(0.95f, 0.88f, 0.7f);
                howToBodyStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true };
                howToBodyStyle.normal.textColor = new Color(0.82f, 0.8f, 0.77f);
                howToKeyStyle = new GUIStyle(howToBodyStyle) { wordWrap = false, fontStyle = FontStyle.Bold };
                howToKeyStyle.normal.textColor = Color.white;

                titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                titleStyle.normal.textColor = new Color(0.9f, 0.85f, 0.75f);
                subtitleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                subtitleStyle.normal.textColor = new Color(0.6f, 0.58f, 0.55f);
                sectionStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
                sectionStyle.normal.textColor = new Color(0.75f, 0.72f, 0.68f);
                hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
                hintStyle.normal.textColor = new Color(0.45f, 0.45f, 0.45f);

                buttonStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleCenter, richText = true };
                buttonStyle.normal.background = buttonNormal;
                buttonStyle.hover.background = buttonHover;
                buttonStyle.active.background = buttonHover;
                buttonStyle.normal.textColor = new Color(0.85f, 0.83f, 0.8f);
                buttonStyle.hover.textColor = Color.white;
                buttonStyle.active.textColor = Color.white;
            }

            titleStyle.fontSize = Mathf.RoundToInt(unit * 3.2f);
            subtitleStyle.fontSize = Mathf.RoundToInt(unit * 1.1f);
            sectionStyle.fontSize = Mathf.RoundToInt(unit * 1.0f);
            buttonStyle.fontSize = Mathf.RoundToInt(unit * 1.1f);
            hintStyle.fontSize = Mathf.RoundToInt(unit * 0.9f);
            howToHeadStyle.fontSize = Mathf.RoundToInt(unit * 1.05f);
            howToBodyStyle.fontSize = howToKeyStyle.fontSize = Mathf.RoundToInt(unit * 0.85f);
        }

        static Texture2D MakeTexture(Color color)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
    }
}
