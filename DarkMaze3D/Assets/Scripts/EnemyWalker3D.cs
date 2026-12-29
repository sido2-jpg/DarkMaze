using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// 迷路を歩き回る敵。マスからマスへ移動する。
    /// ・ふだんはゆっくり歩き回る（来た道にはなるべく戻らない）
    /// ・プレイヤーが近く（通路の道のりで chaseRangeCells マス以内）にいると追いかける
    /// ・プレイヤーに触れたら Caught を知らせる
    /// プレイヤーより遅いので、気づけば逃げられる。
    /// </summary>
    public class EnemyWalker3D : MonoBehaviour
    {
        [Tooltip("歩き回るときの速さ（メートル/秒）")]
        [SerializeField, Min(0.1f)] float wanderSpeed = 1.2f;

        [Tooltip("追いかけるときの速さ（メートル/秒）。プレイヤーは 3.5")]
        [SerializeField, Min(0.1f)] float chaseSpeed = 2.2f;

        [Tooltip("この道のり（マス）以内にプレイヤーがいると追いかける")]
        [SerializeField, Min(0)] int chaseRangeCells = 4;

        [Tooltip("この距離（メートル）まで近づかれたら捕まる。通路の幅は2メートルなので、端に寄ればすれ違える")]
        [SerializeField, Min(0.1f)] float catchDistance = 0.45f;

        [Tooltip("ゲーム開始からこの秒数は動かない")]
        [SerializeField, Min(0f)] float startDelaySeconds = 3f;

        /// <summary>プレイヤーを捕まえたときに呼ばれる</summary>
        public event Action Caught;

        /// <summary>true の間は止まる（ゲーム終了後など）</summary>
        public bool Frozen { get; set; }

        public bool IsChasing { get; private set; }

        MazeBuilder3D maze;
        Transform target;
        Vector2Int cell, previousCell, nextCell;
        bool moving;
        readonly System.Random random = new();

        /// <summary>速さの倍率（ステージで変わる）</summary>
        public float SpeedMultiplier { get; set; } = 1f;

        public void Setup(MazeBuilder3D owner, Vector2Int startCell, float speedMultiplier = 1f)
        {
            maze = owner;
            SpeedMultiplier = speedMultiplier;
            cell = previousCell = nextCell = startCell;
            transform.position = maze.CellToWorld(startCell);
        }

        public void SetTarget(Transform player) => target = player;

        // ---------- 声（息づかい） ----------

        AudioSource voice;
        float basePitch;

        void Start()
        {
            // 敵の位置から聞こえる音（3D）。壁があっても聞こえるので「気配」になる
            voice = gameObject.AddComponent<AudioSource>();
            voice.clip = SoundSettings.Get(Sound.EnemyBreath);
            voice.loop = true;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 1f;
            voice.maxDistance = Mathf.Max(6f, chaseRangeCells * (maze != null ? maze.CellSize : 2f) * 1.4f);
            voice.dopplerLevel = 0f;
            basePitch = UnityEngine.Random.Range(0.85f, 1.1f);
            voice.pitch = basePitch;
            voice.volume = 0f;
            voice.time = UnityEngine.Random.Range(0f, voice.clip.length); // 敵ごとに息のタイミングをずらす
            voice.Play();
        }

        void UpdateVoice()
        {
            if (voice == null) return;
            var full = SoundSettings.Volume(Sound.EnemyBreath);
            var targetVolume = Frozen ? 0f : IsChasing ? full : full * 0.55f;
            voice.volume = Mathf.MoveTowards(voice.volume, targetVolume, Time.deltaTime * 1.5f);
            voice.pitch = Mathf.MoveTowards(voice.pitch, basePitch * (IsChasing ? 1.2f : 1f), Time.deltaTime);
        }

        void Update()
        {
            UpdateVoice();
            if (Frozen || maze == null || target == null) return;

            var toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude < catchDistance)
            {
                Frozen = true;
                Caught?.Invoke();
                return;
            }

            if (Time.timeSinceLevelLoad < startDelaySeconds) return;

            if (!moving)
            {
                nextCell = ChooseNextCell();
                moving = nextCell != cell;
                if (!moving) return;
            }

            var speed = (IsChasing ? chaseSpeed : wanderSpeed) * SpeedMultiplier;
            var goal = maze.CellToWorld(nextCell);
            transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
            if ((transform.position - goal).sqrMagnitude > 0.0001f) return;

            transform.position = goal;
            previousCell = cell;
            cell = nextCell;
            moving = false;
        }

        Vector2Int ChooseNextCell()
        {
            // 近くにいれば追いかける
            var playerCell = maze.WorldToCell(target.position);
            if (TryFindFirstStep(cell, playerCell, chaseRangeCells, out var step))
            {
                IsChasing = true;
                return step;
            }

            IsChasing = false;

            // 歩き回る：来た道以外の通れる方向からランダムに選ぶ。行き止まりなら引き返す
            var options = new List<Vector2Int>(4);
            foreach (var d in MazeBuilder3D.Directions)
            {
                var n = cell + d;
                if (maze.IsWalkableForEnemy(n) && n != previousCell) options.Add(n);
            }

            if (options.Count > 0) return options[random.Next(options.Count)];
            return maze.IsWalkableForEnemy(previousCell) ? previousCell : cell;
        }

        /// <summary>
        /// 通路をたどって from から to まで maxSteps マス以内で行けるなら、最初の1歩を返す（幅優先探索）
        /// </summary>
        bool TryFindFirstStep(Vector2Int from, Vector2Int to, int maxSteps, out Vector2Int firstStep)
        {
            firstStep = from;
            if (from == to || maxSteps <= 0) return false;

            var cameFrom = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            var depth = new Dictionary<Vector2Int, int> { [from] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (depth[current] >= maxSteps) continue;

                foreach (var d in MazeBuilder3D.Directions)
                {
                    var n = current + d;
                    if (cameFrom.ContainsKey(n)) continue;
                    // プレイヤーがスタート地点にいても追えるように、目的地だけは例外
                    if (n != to && !maze.IsWalkableForEnemy(n)) continue;
                    if (n == to && !maze.IsWalkable(n)) continue;

                    cameFrom[n] = current;
                    depth[n] = depth[current] + 1;
                    if (n == to)
                    {
                        // 目的地から逆にたどって、最初の1歩を見つける
                        var c = n;
                        while (cameFrom[c] != from) c = cameFrom[c];
                        firstStep = c;
                        // スタート地点には入らない（入口で待ち構える）
                        return maze.IsWalkableForEnemy(firstStep);
                    }

                    queue.Enqueue(n);
                }
            }

            return false;
        }
    }
}
