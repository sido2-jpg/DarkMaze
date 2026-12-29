using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// ステージごとの設定の一覧（迷路の大きさ・敵やアイテムの数・制限時間・敵の速さ）。
    /// Assets/Resources/StageTable.asset があればそれを使い、なければ下の初期値を使う。
    /// asset はメニュー「DarkMaze › ステージ設定ファイルを作る」で作れて、Inspector で数値を変えられる。
    /// </summary>
    [CreateAssetMenu(menuName = "DarkMaze/Stage Table", fileName = "StageTable")]
    public class StageTable : ScriptableObject
    {
        [System.Serializable]
        public class Stage
        {
            [Tooltip("迷路の番号。同じ番号なら同じ迷路になる")]
            public int seed;

            [Tooltip("迷路の幅と奥行き（マス、外周の壁をふくむ。奇数にそろえられる）")]
            [Range(7, 41)] public int size = 15;

            [Min(0)] public int enemyCount = 3;
            [Min(0)] public int visionItemCount = 2;
            [Min(0)] public int lightItemCount = 2;
            [Min(0)] public int cursedItemCount = 3;

            [Tooltip("制限時間（秒）。0 なら制限なし")]
            [Min(0f)] public float timeLimitSeconds = 60f;

            [Tooltip("敵の速さの倍率。1 が基本。プレイヤーより速くならないよう 1.5 くらいまでがおすすめ")]
            [Range(0.3f, 2f)] public float enemySpeedMultiplier = 1f;
        }

        public Stage[] stages = DefaultStages();

        public int Count => stages != null ? stages.Length : 0;

        /// <summary>ステージ番号（1から）の設定。なければ null</summary>
        public Stage Get(int number) => number >= 1 && number <= Count ? stages[number - 1] : null;

        public static Stage[] DefaultStages() => new[]
        {
            new Stage { seed = 101, size = 11, enemyCount = 1, visionItemCount = 2, lightItemCount = 1, cursedItemCount = 1, timeLimitSeconds = 60f, enemySpeedMultiplier = 1f },
            new Stage { seed = 202, size = 13, enemyCount = 2, visionItemCount = 2, lightItemCount = 1, cursedItemCount = 2, timeLimitSeconds = 60f, enemySpeedMultiplier = 1f },
            new Stage { seed = 303, size = 15, enemyCount = 3, visionItemCount = 2, lightItemCount = 2, cursedItemCount = 3, timeLimitSeconds = 70f, enemySpeedMultiplier = 1.1f },
            new Stage { seed = 404, size = 17, enemyCount = 4, visionItemCount = 2, lightItemCount = 2, cursedItemCount = 4, timeLimitSeconds = 80f, enemySpeedMultiplier = 1.2f },
            new Stage { seed = 505, size = 19, enemyCount = 5, visionItemCount = 2, lightItemCount = 2, cursedItemCount = 5, timeLimitSeconds = 90f, enemySpeedMultiplier = 1.3f },
        };

        static StageTable cached;

        /// <summary>ステージ設定を読み込む（Resources/StageTable.asset、なければ初期値）</summary>
        public static StageTable Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<StageTable>("StageTable");
            if (cached == null) cached = CreateInstance<StageTable>();
            return cached;
        }
    }
}
