using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// シーンをまたいで覚えておく情報：選んだモード（ランダム / ステージ）とベストタイム。
    /// ステージごとの設定は StageTable にある。
    /// </summary>
    public static class GameSession
    {
        public const string TitleScene = "Title";
        public const string MazeScene = "Maze3D";

        /// <summary>ステージの数</summary>
        public static int StageCount => StageTable.Load().Count;

        /// <summary>遊んでいるステージ（1から）。0 ならランダム迷路</summary>
        public static int Stage { get; set; }

        public static bool IsStageMode => Stage >= 1 && Stage <= StageCount;

        /// <summary>今のステージの設定。ランダム迷路なら null</summary>
        public static StageTable.Stage CurrentStage => IsStageMode ? StageTable.Load().Get(Stage) : null;

        // ---------- ベストタイム（パソコンに保存される） ----------
        // v2：ステージごとに迷路の大きさを変えたので、前の記録とは別にする

        static string BestKey(int stage) => $"DarkMaze.BestTime.v2.Stage{stage}";

        public static float? GetBestTime(int stage)
        {
            var key = BestKey(stage);
            return PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : null;
        }

        /// <summary>ベストタイムを更新したら保存して true を返す</summary>
        public static bool TrySaveBestTime(int stage, float seconds)
        {
            var best = GetBestTime(stage);
            if (best.HasValue && best.Value <= seconds) return false;

            PlayerPrefs.SetFloat(BestKey(stage), seconds);
            PlayerPrefs.Save();
            return true;
        }
    }
}
