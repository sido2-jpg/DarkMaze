using System.Collections.Generic;
using UnityEngine;

namespace DarkMaze
{
    /// <summary>
    /// 迷路を自動で作る（穴掘り法 = 深さ優先探索）。
    /// 結果は MazeBuilder3D の文字と同じ記号のマス目（cells[x, y]、y=0 が南）で返す。
    ///   # 壁 / . 通路 / S スタート / G 出口 / E 敵 / V 視界アイテム / L 光るアイテム / X 取ってはいけないアイテム
    /// </summary>
    public static class MazeGenerator
    {
        public struct Settings
        {
            /// <summary>迷路の幅・高さ（マス、外周の壁をふくむ）。奇数にそろえる</summary>
            public int width, height;

            /// <summary>行き止まりをつなげて「ぐるっと回れる道」を作る割合（0〜1）。敵から逃げやすくなる</summary>
            public float loopChance;

            public int enemyCount, visionItemCount, lightItemCount, cursedItemCount;

            /// <summary>敵はスタートから（道のりで）この距離より遠くに置く</summary>
            public int minEnemyDistance;
        }

        static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public static char[,] Generate(Settings s, int seed)
        {
            var w = Mathf.Max(5, s.width | 1);   // 奇数にする
            var h = Mathf.Max(5, s.height | 1);
            var random = new System.Random(seed);
            var cells = new char[w, h];
            for (var x = 0; x < w; x++)
            for (var y = 0; y < h; y++)
                cells[x, y] = '#';

            // --- 穴掘り：奇数座標の「部屋」を、間の壁を壊しながらつないでいく ---
            var start = new Vector2Int(1, 1);
            cells[start.x, start.y] = '.';
            var stack = new Stack<Vector2Int>();
            stack.Push(start);
            var order = new int[] { 0, 1, 2, 3 };
            while (stack.Count > 0)
            {
                var current = stack.Peek();
                Shuffle(order, random);
                var carved = false;
                foreach (var i in order)
                {
                    var next = current + Dirs[i] * 2;
                    if (next.x <= 0 || next.y <= 0 || next.x >= w - 1 || next.y >= h - 1) continue;
                    if (cells[next.x, next.y] != '#') continue;

                    var between = current + Dirs[i];
                    cells[between.x, between.y] = '.';
                    cells[next.x, next.y] = '.';
                    stack.Push(next);
                    carved = true;
                    break;
                }
                if (!carved) stack.Pop();
            }

            // --- ところどころ壁を壊して、ぐるっと回れる道を作る ---
            for (var x = 1; x < w - 1; x++)
            for (var y = 1; y < h - 1; y++)
            {
                if (cells[x, y] != '#' || (x + y) % 2 == 0) continue; // 部屋と部屋の間の壁だけ
                var horizontal = cells[x - 1, y] != '#' && cells[x + 1, y] != '#';
                var vertical = cells[x, y - 1] != '#' && cells[x, y + 1] != '#';
                if ((horizontal || vertical) && random.NextDouble() < s.loopChance)
                    cells[x, y] = '.';
            }

            // --- スタートと出口：出口はスタートからいちばん遠いマス ---
            var distance = Distances(cells, start);
            var goal = start;
            foreach (var kv in distance)
                if (kv.Value > distance[goal]) goal = kv.Key;
            cells[start.x, start.y] = 'S';
            cells[goal.x, goal.y] = 'G';

            // --- 敵とアイテムを置く ---
            var deadEnds = new List<Vector2Int>();
            var corridors = new List<Vector2Int>();
            foreach (var kv in distance)
            {
                var c = kv.Key;
                if (c == start || c == goal) continue;
                (OpenNeighbors(cells, c) == 1 ? deadEnds : corridors).Add(c);
            }
            Shuffle(deadEnds, random);
            Shuffle(corridors, random);

            // 敵：スタートから遠いところ（行き止まり優先）
            Place(cells, 'E', s.enemyCount, Concat(deadEnds, corridors), c => distance[c] >= s.minEnemyDistance);
            // 視界・光るアイテム：行き止まり（寄り道のごほうび）
            Place(cells, 'V', s.visionItemCount, Concat(deadEnds, corridors), c => distance[c] >= 3);
            Place(cells, 'L', s.lightItemCount, Concat(deadEnds, corridors), c => distance[c] >= 3);
            // 取ってはいけないアイテム：通り道の途中（うっかり取りそうな場所）
            Place(cells, 'X', s.cursedItemCount, Concat(corridors, deadEnds), c => distance[c] >= 3);

            return cells;
        }

        // 道のり（何マス歩くか）を幅優先探索で数える
        static Dictionary<Vector2Int, int> Distances(char[,] cells, Vector2Int from)
        {
            var result = new Dictionary<Vector2Int, int> { [from] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in Dirs)
                {
                    var n = c + d;
                    if (cells[n.x, n.y] == '#' || result.ContainsKey(n)) continue;
                    result[n] = result[c] + 1;
                    queue.Enqueue(n);
                }
            }
            return result;
        }

        static int OpenNeighbors(char[,] cells, Vector2Int c)
        {
            var count = 0;
            foreach (var d in Dirs)
                if (cells[c.x + d.x, c.y + d.y] != '#') count++;
            return count;
        }

        static void Place(char[,] cells, char kind, int count, List<Vector2Int> candidates, System.Func<Vector2Int, bool> ok)
        {
            foreach (var c in candidates)
            {
                if (count <= 0) return;
                if (cells[c.x, c.y] != '.' || !ok(c)) continue;
                cells[c.x, c.y] = kind;
                count--;
            }
        }

        static List<Vector2Int> Concat(List<Vector2Int> a, List<Vector2Int> b)
        {
            var list = new List<Vector2Int>(a);
            list.AddRange(b);
            return list;
        }

        static void Shuffle<T>(IList<T> list, System.Random random)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
