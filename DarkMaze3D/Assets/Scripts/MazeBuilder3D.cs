using System.Collections.Generic;
using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// Play 開始時に3Dの迷路を組み立てる。
    /// 迷路は自動で作る（Generate Maze オン）か、Layout に文字で書いたものを使う。
    ///   #：壁　.：通路　S：スタート　G：出口
    ///   E：敵（ここから歩き出す）
    ///   V：視界アイテム　L：光るアイテム　X：取ってはいけないアイテム
    /// 一番上の行が「北」。1文字 = 1マス。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public class MazeBuilder3D : MonoBehaviour
    {
        // 2D版で描いた迷路をそのまま文字にしたもの（敵とアイテムを足してある）
        public const string DefaultLayout =
            "##########\n" +
            "##L.E###.G\n" +
            "##.###E#.#\n" +
            "#X.....#.#\n" +
            "##.###.#.#\n" +
            "#....#.#.#\n" +
            "##.#V###.#\n" +
            "##.#...#.#\n" +
            "S..###.X.#\n" +
            "##########";

        [Header("自動で作る迷路")]
        [Tooltip("オンなら迷路を自動で作る。オフなら下の Layout の文字の迷路を使う")]
        [SerializeField] bool generateMaze = true;

        [Tooltip("迷路の幅（マス、外周の壁をふくむ）。奇数にそろえられる")]
        [SerializeField, Range(7, 41)] int mazeWidth = 15;

        [Tooltip("迷路の奥行き（マス、外周の壁をふくむ）。奇数にそろえられる")]
        [SerializeField, Range(7, 41)] int mazeHeight = 15;

        [Tooltip("迷路の番号。同じ番号なら同じ迷路になる。0 なら毎回ちがう迷路")]
        [SerializeField, Min(0)] int mazeSeed;

        [Tooltip("ぐるっと回れる道の多さ（0〜0.5）。多いほど敵から逃げやすい")]
        [SerializeField, Range(0f, 0.5f)] float loopChance = 0.12f;

        [SerializeField, Min(0)] int enemyCount = 3;
        [SerializeField, Min(0)] int visionItemCount = 2;
        [SerializeField, Min(0)] int lightItemCount = 2;
        [SerializeField, Min(0)] int cursedItemCount = 3;

        [Tooltip("敵はスタートから（道のりで）このマス数より遠くに置く")]
        [SerializeField, Min(0)] int minEnemyDistance = 10;

        [Header("文字で書く迷路（Generate Maze がオフのとき）")]
        [Tooltip("迷路の形。# 壁 / . 通路 / S スタート / G 出口 / E 敵 / V 視界アイテム / L 光るアイテム / X 取ってはいけないアイテム")]
        [TextArea(10, 40)]
        [SerializeField] string layout = DefaultLayout;

        /// <summary>
        /// 次にシーンを読み込んだときに使う迷路の番号（R キーで「同じ迷路でやり直す」ため）。
        /// null なら Maze Seed の設定に従う。
        /// </summary>
        public static int? RequestedSeed;

        /// <summary>今の迷路の番号（文字の迷路なら 0）</summary>
        public int CurrentSeed { get; private set; }

        /// <summary>今遊んでいるステージの設定（ランダム迷路・文字の迷路なら null）</summary>
        public StageTable.Stage ActiveStage { get; private set; }

        [Header("大きさ")]
        [Tooltip("1マスの幅（メートル）")]
        [SerializeField, Min(0.5f)] float cellSize = 2f;

        [Tooltip("壁の高さ（メートル）")]
        [SerializeField, Min(0.5f)] float wallHeight = 2.6f;

        [Tooltip("敵の目やアイテムの高さ（メートル）")]
        [SerializeField, Min(0.1f)] float objectHeight = 1.3f;

        [Header("見た目")]
        [SerializeField] Material wallMaterial;
        [SerializeField] Material floorMaterial;
        [SerializeField] Material ceilingMaterial;
        [Tooltip("光るもの用（Unlit）。敵の目・出口・アイテムに使う")]
        [SerializeField] Material glowMaterial;

        [Tooltip("壁の明るさをマスごとに少し変える（記憶の手がかりになる）")]
        [SerializeField, Range(0f, 0.5f)] float wallColorVariation = 0.15f;

        [SerializeField] int randomSeed = 1;

        [Header("壁の目印（丸・三角・× などの落書き）")]
        [Tooltip("目印のマテリアル。空なら Resources/MarkMaterial を使う（メニュー「DarkMaze › 見た目の素材を作る」で作られる）")]
        [SerializeField] Material markMaterial;

        [Tooltip("通路のマスのうち、壁に目印が描かれている割合。同じ迷路なら毎回同じ場所に同じ目印が出る")]
        [SerializeField, Range(0f, 0.6f)] float markChance = 0.18f;

        [SerializeField] Color[] markColors =
        {
            new Color(0.85f, 0.82f, 0.74f), // チョークの白
            new Color(0.55f, 0.09f, 0.07f), // 古い赤いペンキ
        };

        [Header("光るものの色（HDR）")]
        [SerializeField, ColorUsage(false, true)] Color eyeColor = new Color(4f, 0.15f, 0.1f);
        [SerializeField, ColorUsage(false, true)] Color goalColor = new Color(0.3f, 3f, 0.8f);
        [Tooltip("視界アイテム（V）の色")]
        [SerializeField, ColorUsage(false, true)] Color itemColor = new Color(0.4f, 1.6f, 3f);
        [Tooltip("光るアイテム（L）の色")]
        [SerializeField, ColorUsage(false, true)] Color lightItemColor = new Color(3f, 2.6f, 0.8f);
        [Tooltip("取ってはいけないアイテム（X）の色")]
        [SerializeField, ColorUsage(false, true)] Color cursedItemColor = new Color(2.2f, 0.3f, 2.6f);

        public int Width { get; private set; }
        public int Height { get; private set; }
        public float CellSize => cellSize;
        public float ObjectHeight => objectHeight;
        public Vector2Int StartCell { get; private set; }
        public Vector2Int GoalCell { get; private set; }

        /// <summary>スタート時に向く方向（0=北 1=東 2=南 3=西）</summary>
        public int StartFacing { get; private set; }

        public static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        /// <summary>迷路にいる敵</summary>
        public IReadOnlyList<EnemyWalker3D> Enemies => enemies;

        char[,] cells;
        readonly Dictionary<Vector2Int, (char kind, GameObject obj)> items = new();
        readonly List<EnemyWalker3D> enemies = new();
        Transform root;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        void Awake()
        {
            if (generateMaze) Generate();
            else Parse();
            FindStartAndGoal();
            Build();
        }

        void Update()
        {
            // アイテムをくるくる回す
            foreach (var item in items.Values)
                if (item.obj != null)
                    item.obj.transform.Rotate(20f * Time.deltaTime, 90f * Time.deltaTime, 0f, Space.World);
        }

        // ---------- 迷路の情報 ----------

        public char GetCell(Vector2Int c)
        {
            if (cells == null || c.x < 0 || c.y < 0 || c.x >= Width || c.y >= Height) return '#';
            return cells[c.x, c.y];
        }

        public bool IsWalkable(Vector2Int c) => GetCell(c) != '#';

        /// <summary>敵が入れるマス（スタート地点には入らない）</summary>
        public bool IsWalkableForEnemy(Vector2Int c) => IsWalkable(c) && c != StartCell;

        public Vector3 CellToWorld(Vector2Int c)
        {
            return transform.position + new Vector3(c.x * cellSize, 0f, c.y * cellSize);
        }

        /// <summary>ワールド座標 → いちばん近いマス</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            var p = world - transform.position;
            return new Vector2Int(Mathf.RoundToInt(p.x / cellSize), Mathf.RoundToInt(p.z / cellSize));
        }

        /// <summary>そのマスにアイテムがあれば取る</summary>
        public bool TryCollectItem(Vector2Int c, out char kind)
        {
            if (items.TryGetValue(c, out var item))
            {
                items.Remove(c);
                if (item.obj != null) Destroy(item.obj);
                kind = item.kind;
                return true;
            }

            kind = '\0';
            return false;
        }

        // ---------- 迷路を用意する ----------

        void Generate()
        {
            // ステージで遊んでいるときは、ステージの設定（StageTable）を使う
            var stage = GameSession.CurrentStage;
            ActiveStage = stage;

            // 使う迷路番号の優先順：R キーのやり直し → ステージ → Inspector の Maze Seed → ランダム
            CurrentSeed = RequestedSeed ?? stage?.seed ?? (mazeSeed != 0 ? mazeSeed : Random.Range(1, 100000));
            RequestedSeed = null;

            cells = MazeGenerator.Generate(new MazeGenerator.Settings
            {
                width = stage?.size ?? mazeWidth,
                height = stage?.size ?? mazeHeight,
                loopChance = loopChance,
                enemyCount = stage?.enemyCount ?? enemyCount,
                visionItemCount = stage?.visionItemCount ?? visionItemCount,
                lightItemCount = stage?.lightItemCount ?? lightItemCount,
                cursedItemCount = stage?.cursedItemCount ?? cursedItemCount,
                minEnemyDistance = minEnemyDistance,
            }, CurrentSeed);
            Width = cells.GetLength(0);
            Height = cells.GetLength(1);
        }

        void Parse()
        {
            CurrentSeed = 0;
            var lines = new List<string>();
            foreach (var raw in layout.Replace("\r", "").Split('\n'))
                if (raw.Trim().Length > 0) lines.Add(raw.TrimEnd());

            Height = lines.Count;
            Width = 0;
            foreach (var l in lines) Width = Mathf.Max(Width, l.Length);

            cells = new char[Width, Height];
            for (var row = 0; row < Height; row++)
            {
                var y = Height - 1 - row; // 一番上の行を北（+Z）にする
                for (var x = 0; x < Width; x++)
                {
                    var ch = x < lines[row].Length ? lines[row][x] : '#';
                    if (ch == ' ') ch = '#';
                    cells[x, y] = ch;
                }
            }
        }

        void FindStartAndGoal()
        {
            var foundStart = false;
            for (var x = 0; x < Width; x++)
            for (var y = 0; y < Height; y++)
            {
                if (cells[x, y] == 'S') { StartCell = new Vector2Int(x, y); foundStart = true; }
                if (cells[x, y] == 'G') GoalCell = new Vector2Int(x, y);
            }

            if (!foundStart)
                Debug.LogError("[MazeBuilder3D] スタート（S）がありません。", this);

            // スタート地点から通れる方向を向く
            StartFacing = 0;
            for (var d = 0; d < 4; d++)
                if (IsWalkable(StartCell + Directions[d])) { StartFacing = d; break; }
        }

        // ---------- 組み立て ----------

        void Build()
        {
            root = new GameObject("Generated").transform;
            root.SetParent(transform, false);

            var wallMat = wallMaterial != null ? wallMaterial : CreateMaterial("Universal Render Pipeline/Lit", new Color(0.55f, 0.53f, 0.5f));
            var floorMat = floorMaterial != null ? floorMaterial : CreateMaterial("Universal Render Pipeline/Lit", new Color(0.3f, 0.28f, 0.26f));
            var ceilMat = ceilingMaterial != null ? ceilingMaterial : CreateMaterial("Universal Render Pipeline/Lit", new Color(0.15f, 0.15f, 0.16f));
            var glowMat = glowMaterial != null ? glowMaterial : CreateMaterial("Universal Render Pipeline/Unlit", Color.white);

            // 床と天井（1枚の大きな板）
            var size = new Vector3(Width * cellSize, 0.1f, Height * cellSize);
            var center = new Vector3((Width - 1) * cellSize * 0.5f, 0f, (Height - 1) * cellSize * 0.5f);
            var floor = CreateBox("Floor", center + Vector3.down * 0.05f, size, floorMat);
            var ceiling = CreateBox("Ceiling", center + Vector3.up * (wallHeight + 0.05f), size, ceilMat);
            // 模様を1マスに1枚ずつ並べる（1枚の大きな板に、マスの数だけくり返して貼る）
            var tiling = new MaterialPropertyBlock();
            tiling.SetVector(BaseMapStId, new Vector4(Width, Height, 0f, 0f));
            floor.GetComponent<Renderer>().SetPropertyBlock(tiling);
            ceiling.GetComponent<Renderer>().SetPropertyBlock(tiling);

            var random = new System.Random(randomSeed);
            var block = new MaterialPropertyBlock();
            var baseWall = wallMat.HasProperty(BaseColorId) ? wallMat.GetColor(BaseColorId) : Color.gray;

            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var c = new Vector2Int(x, y);
                var pos = CellToWorld(c) - transform.position;
                switch (cells[x, y])
                {
                    case '#':
                        var wall = CreateBox($"Wall {x},{y}", pos + Vector3.up * (wallHeight * 0.5f),
                            new Vector3(cellSize, wallHeight, cellSize), wallMat, solid: true);
                        var k = 1f + ((float)random.NextDouble() * 2f - 1f) * wallColorVariation;
                        block.SetColor(BaseColorId, baseWall * k);
                        wall.GetComponent<Renderer>().SetPropertyBlock(block);
                        break;
                    case 'G':
                        CreateGoal(pos, glowMat);
                        break;
                    case 'E':
                        CreateEnemy(c, glowMat);
                        break;
                    case 'V':
                        items[c] = ('V', CreateItem("Vision Item", pos, glowMat, itemColor, new Color(0.4f, 0.7f, 1f)));
                        break;
                    case 'L':
                        items[c] = ('L', CreateItem("Light Item", pos, glowMat, lightItemColor, new Color(1f, 0.9f, 0.5f)));
                        break;
                    case 'X':
                        items[c] = ('X', CreateItem("Cursed Item", pos, glowMat, cursedItemColor, new Color(0.9f, 0.3f, 1f)));
                        break;
                }

                // 迷路の外に面している通路はふさぐ。
                // 出口 G の外は見た目だけ開けておき、見えない壁で出られないようにする
                if (cells[x, y] != '#')
                    foreach (var d in Directions)
                    {
                        var n = c + d;
                        if (n.x >= 0 && n.y >= 0 && n.x < Width && n.y < Height) continue;
                        var edgePos = CellToWorld(n) - transform.position + Vector3.up * (wallHeight * 0.5f);
                        var edgeSize = new Vector3(cellSize, wallHeight, cellSize);
                        if (cells[x, y] == 'G') CreateBlocker($"Exit Blocker {n.x},{n.y}", edgePos, edgeSize);
                        else CreateBox($"Edge Wall {n.x},{n.y}", edgePos, edgeSize, wallMat, solid: true);
                    }
            }

            PlaceMarks();
        }

        /// <summary>
        /// 通路の壁に、ところどころ目印を描く。迷路の番号から決めるので、同じ迷路なら同じ場所・同じ形になる。
        /// </summary>
        void PlaceMarks()
        {
            var mat = markMaterial != null ? markMaterial : Resources.Load<Material>("MarkMaterial");
            if (mat == null || markChance <= 0f || markColors == null || markColors.Length == 0) return;

            var random = new System.Random(CurrentSeed * 31 + 7);
            var block = new MaterialPropertyBlock();
            var walls = new List<Vector2Int>(4);

            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var c = new Vector2Int(x, y);
                if (cells[x, y] == '#' || cells[x, y] == 'G') continue;
                if (random.NextDouble() >= markChance) continue;

                // このマスに面している壁（迷路の中にあるものだけ）
                walls.Clear();
                foreach (var d in Directions)
                {
                    var n = c + d;
                    if (n.x >= 0 && n.y >= 0 && n.x < Width && n.y < Height && cells[n.x, n.y] == '#') walls.Add(d);
                }
                if (walls.Count == 0) continue;

                var dir = walls[random.Next(walls.Count)];
                var dir3 = new Vector3(dir.x, 0f, dir.y);
                var markSize = 0.45f + (float)random.NextDouble() * 0.35f;
                var heightOnWall = 0.8f + (float)random.NextDouble() * 1.0f;
                var sideways = ((float)random.NextDouble() - 0.5f) * cellSize * 0.4f;
                var right = Vector3.Cross(Vector3.up, dir3);

                var mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(mark.GetComponent<Collider>());
                mark.name = $"Mark {x},{y}";
                mark.transform.SetParent(root, false);
                mark.transform.localPosition = CellToWorld(c) - transform.position
                                               + dir3 * (cellSize * 0.5f - 0.01f)
                                               + Vector3.up * heightOnWall
                                               + right * sideways;
                // 表の面を通路に向け、少しだけ傾ける
                mark.transform.localRotation = Quaternion.LookRotation(dir3) *
                                               Quaternion.Euler(0f, 0f, ((float)random.NextDouble() - 0.5f) * 30f);
                mark.transform.localScale = Vector3.one * markSize;

                var renderer = mark.GetComponent<Renderer>();
                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // 絵（4×2 のどれか）と色を選ぶ
                var shape = random.Next(8);
                block.SetVector(BaseMapStId, new Vector4(0.25f, 0.5f, (shape % 4) * 0.25f, (shape / 4) * 0.5f));
                block.SetColor(BaseColorId, markColors[random.Next(markColors.Length)]);
                renderer.SetPropertyBlock(block);
            }
        }

        void CreateGoal(Vector3 pos, Material glowMat)
        {
            var plate = CreateBox("Goal", pos + Vector3.up * 0.02f, new Vector3(cellSize * 0.8f, 0.04f, cellSize * 0.8f), glowMat);
            SetColor(plate, goalColor);
            AddPointLight(plate.transform, new Color(0.3f, 1f, 0.5f), cellSize * 1.5f, 2f, Vector3.up * 0.5f);
        }

        void CreateEnemy(Vector2Int cell, Material glowMat)
        {
            // 体（歩く担当）
            var body = new GameObject($"Enemy {cell.x},{cell.y}");
            body.transform.SetParent(root, false);
            var walker = body.AddComponent<EnemyWalker3D>();
            walker.Setup(this, cell, ActiveStage?.enemySpeedMultiplier ?? 1f);
            enemies.Add(walker);

            // 目（光る担当）
            var go = new GameObject("Eyes");
            go.transform.SetParent(body.transform, false);
            go.transform.localPosition = Vector3.up * objectHeight;

            var renderers = new Renderer[2];
            for (var i = 0; i < 2; i++)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(eye.GetComponent<Collider>());
                eye.name = i == 0 ? "Eye L" : "Eye R";
                eye.transform.SetParent(go.transform, false);
                eye.transform.localPosition = new Vector3(i == 0 ? -0.11f : 0.11f, 0f, 0f);
                eye.transform.localScale = new Vector3(0.09f, 0.055f, 0.03f);
                eye.GetComponent<Renderer>().sharedMaterial = glowMat;
                renderers[i] = eye.GetComponent<Renderer>();
            }

            go.AddComponent<EnemyEyes3D>().Setup(renderers, eyeColor, cellSize);
        }

        GameObject CreateItem(string name, Vector3 pos, Material glowMat, Color color, Color lightColor)
        {
            var item = CreateBox(name, pos + Vector3.up * objectHeight * 0.7f, Vector3.one * 0.25f, glowMat);
            SetColor(item, color);
            AddPointLight(item.transform, lightColor, cellSize * 0.8f, 1.5f, Vector3.zero);
            return item;
        }

        // ---------- 小物 ----------

        /// <param name="solid">true なら当たり判定（Collider）を残す。壁はぶつかれるように true</param>
        GameObject CreateBox(string name, Vector3 localPos, Vector3 scale, Material mat, bool solid = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!solid) Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>見えない壁（当たり判定だけ）</summary>
        void CreateBlocker(string name, Vector3 localPos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = localPos;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void SetColor(GameObject go, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, color);
            go.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        static void AddPointLight(Transform parent, Color color, float range, float intensity, Vector3 offset)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = parent.position + offset;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        static Material CreateMaterial(string shaderName, Color color)
        {
            var shader = Shader.Find(shaderName);
            var mat = new Material(shader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            return mat;
        }
    }
}
