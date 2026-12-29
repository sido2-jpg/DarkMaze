using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkMaze.EditorTools
{
    /// <summary>
    /// 壁・床・天井の模様（色 + 凹凸）と、壁の目印の絵をプログラムで作り、マテリアルに設定する。
    /// メニュー「DarkMaze › 見た目の素材を作る」から実行する。何度実行しても同じものができる。
    /// </summary>
    public static class MazeArtGenerator
    {
        const string TextureFolder = "Assets/Textures";
        const string MaterialFolder = "Assets/Materials";
        const string MarkMaterialPath = "Assets/Resources/MarkMaterial.mat";

        [MenuItem("DarkMaze/見た目の素材を作る（模様・目印）")]
        public static void Generate()
        {
            EnsureFolder("Assets", "Textures");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Resources");

            try
            {
                EditorUtility.DisplayProgressBar("見た目の素材", "壁の模様を作っています…", 0.1f);
                var wall = MakeWall(512, 640, out var wallHeight);
                var wallAlbedo = SaveTexture("Wall_Albedo", wall, false, TextureWrapMode.Repeat);
                var wallNormal = SaveTexture("Wall_Normal", HeightToNormal(wallHeight, 512, 640, 3f), true, TextureWrapMode.Repeat);

                EditorUtility.DisplayProgressBar("見た目の素材", "床の模様を作っています…", 0.35f);
                var floor = MakeFloor(512, out var floorHeight);
                var floorAlbedo = SaveTexture("Floor_Albedo", floor, false, TextureWrapMode.Repeat);
                var floorNormal = SaveTexture("Floor_Normal", HeightToNormal(floorHeight, 512, 512, 2.5f), true, TextureWrapMode.Repeat);

                EditorUtility.DisplayProgressBar("見た目の素材", "天井の模様を作っています…", 0.6f);
                var ceiling = MakeCeiling(512, out var ceilingHeight);
                var ceilingAlbedo = SaveTexture("Ceiling_Albedo", ceiling, false, TextureWrapMode.Repeat);
                var ceilingNormal = SaveTexture("Ceiling_Normal", HeightToNormal(ceilingHeight, 512, 512, 2f), true, TextureWrapMode.Repeat);

                EditorUtility.DisplayProgressBar("見た目の素材", "目印の絵を作っています…", 0.8f);
                var marks = SaveTexture("Marks", MakeMarks(512, 256), false, TextureWrapMode.Clamp, alpha: true);

                // --- マテリアルに設定 ---
                SetupSurface($"{MaterialFolder}/Wall.mat", wallAlbedo, wallNormal, new Color(0.95f, 0.93f, 0.9f), 0.12f);
                SetupSurface($"{MaterialFolder}/Floor.mat", floorAlbedo, floorNormal, new Color(0.8f, 0.78f, 0.75f), 0.2f);
                SetupSurface($"{MaterialFolder}/Ceiling.mat", ceilingAlbedo, ceilingNormal, new Color(0.55f, 0.55f, 0.57f), 0.05f);
                SetupMarkMaterial(marks);

                AssetDatabase.SaveAssets();
                Debug.Log("[MazeArtGenerator] 壁・床・天井の模様と、目印の素材を作りました。");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // ================= 模様を作る =================

        // 石積みの壁（8段、1段に3個、段ごとに半分ずらす）
        static Color[] MakeWall(int w, int h, out float[] height)
        {
            var colors = new Color[w * h];
            height = new float[w * h];
            const int rows = 8, perRow = 3;
            var rowH = h / (float)rows;
            var brickW = w / (float)perRow;
            var random = new System.Random(7);
            var tints = new float[rows * perRow * 2];
            for (var i = 0; i < tints.Length; i++) tints[i] = 0.82f + (float)random.NextDouble() * 0.3f;

            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var row = Mathf.FloorToInt(y / rowH);
                var shift = row % 2 == 1 ? brickW * 0.5f : 0f;
                var fx = Mathf.Repeat(x + shift, w);
                var col = Mathf.FloorToInt(fx / brickW);
                var bx = fx - col * brickW;
                var by = y - row * rowH;
                var edge = Mathf.Min(Mathf.Min(bx, brickW - bx), Mathf.Min(by, rowH - by));

                var n = Fbm(x / 64f, y / 64f, 4);
                var fine = Fbm(x / 9f + 50f, y / 9f + 50f, 2);
                var stain = Mathf.SmoothStep(0f, 1f, Fbm(x / 220f + 9f, y / 220f + 3f, 3));

                float hgt;
                Color c;
                if (edge < 3.5f)
                {
                    // 目地（石と石のすき間）
                    hgt = 0.15f + fine * 0.1f;
                    c = new Color(0.2f, 0.19f, 0.18f) * (0.85f + fine * 0.3f);
                }
                else
                {
                    var bevel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 12f, edge));
                    hgt = 0.45f + 0.35f * bevel + (n - 0.5f) * 0.25f + (fine - 0.5f) * 0.1f;
                    var tint = tints[(row * perRow + col) % tints.Length];
                    c = new Color(0.46f, 0.43f, 0.39f) * tint * (0.8f + n * 0.4f) * (0.9f + fine * 0.2f);
                }

                c *= Mathf.Lerp(1f, 0.65f, Mathf.Clamp01((stain - 0.55f) * 3f)); // 黒ずみ
                c.a = 1f;
                colors[y * w + x] = c;
                height[y * w + x] = hgt;
            }
            return colors;
        }

        // 石の床（1マスに2×2枚の石板。ふちの目地で、マスのつなぎ目を目立たなくする）
        static Color[] MakeFloor(int size, out float[] height)
        {
            var colors = new Color[size * size];
            height = new float[size * size];
            var half = size / 2f;
            var random = new System.Random(11);
            var tints = new float[4];
            for (var i = 0; i < 4; i++) tints[i] = 0.85f + (float)random.NextDouble() * 0.25f;

            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var sx = x % half;
                var sy = y % half;
                var edge = Mathf.Min(Mathf.Min(sx, half - sx), Mathf.Min(sy, half - sy));
                var slab = (x < half ? 0 : 1) + (y < half ? 0 : 2);

                var n = Fbm(x / 80f + 3f, y / 80f + 1f, 4);
                var fine = Fbm(x / 7f + 20f, y / 7f, 2);
                var crack = Mathf.Abs(Mathf.PerlinNoise(x / 45f + 100f, y / 45f + 30f) * 2f - 1f);

                float hgt;
                Color c;
                if (edge < 4f)
                {
                    hgt = 0.1f;
                    c = new Color(0.12f, 0.115f, 0.11f);
                }
                else
                {
                    var bevel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 14f, edge));
                    hgt = 0.5f + 0.3f * bevel + (n - 0.5f) * 0.2f;
                    c = new Color(0.36f, 0.34f, 0.32f) * tints[slab] * (0.8f + n * 0.4f) * (0.92f + fine * 0.16f);
                    if (crack < 0.025f)
                    {
                        // ひび割れ
                        hgt -= 0.25f;
                        c *= 0.45f;
                    }
                }

                c.a = 1f;
                colors[y * size + x] = c;
                height[y * size + x] = hgt;
            }
            return colors;
        }

        // ざらざらしたコンクリートの天井
        static Color[] MakeCeiling(int size, out float[] height)
        {
            var colors = new Color[size * size];
            height = new float[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var edge = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                var n = Fbm(x / 40f + 7f, y / 40f + 2f, 5);
                var hgt = edge < 3 ? 0.2f : 0.5f + (n - 0.5f) * 0.5f;
                var c = new Color(0.3f, 0.3f, 0.31f) * (0.75f + n * 0.5f);
                if (edge < 3) c *= 0.5f;
                c.a = 1f;
                colors[y * size + x] = c;
                height[y * size + x] = hgt;
            }
            return colors;
        }

        // 目印の絵（4×2 = 8種類）。白い線で描き、線以外は透明にする。色はゲーム中に付ける
        static Color[] MakeMarks(int w, int h)
        {
            var colors = new Color[w * h];
            var cell = h / 2;
            var shapes = MarkShapes();

            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var col = x / cell;
                var row = y / cell;
                var index = row * 4 + col;
                // マスの中の座標（-1〜1）
                var u = ((x % cell) + 0.5f) / cell * 2f - 1f;
                var v = ((y % cell) + 0.5f) / cell * 2f - 1f;

                var d = shapes[index](new Vector2(u, v));
                // チョークでこすったような、ガタガタした線
                var thickness = 0.075f + (Mathf.PerlinNoise(x / 6f, y / 6f) - 0.5f) * 0.05f;
                var inside = d < thickness && Mathf.PerlinNoise(x / 3f + 40f, y / 3f) > 0.22f;
                colors[y * w + x] = inside ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
            return colors;
        }

        delegate float Shape(Vector2 p);

        static Shape[] MarkShapes()
        {
            Vector2 P(float x, float y) => new Vector2(x, y);

            Shape Lines(params Vector2[] pts) // 2点ずつ線分
            {
                return p =>
                {
                    var d = float.MaxValue;
                    for (var i = 0; i + 1 < pts.Length; i += 2) d = Mathf.Min(d, Segment(p, pts[i], pts[i + 1]));
                    return d;
                };
            }

            var star = new List<Vector2>();
            for (var i = 0; i < 5; i++)
            {
                float A(int k) => Mathf.PI * 0.5f + k * Mathf.PI * 2f / 5f;
                star.Add(P(Mathf.Cos(A(i)) * 0.72f, Mathf.Sin(A(i)) * 0.72f));
                star.Add(P(Mathf.Cos(A(i + 2)) * 0.72f, Mathf.Sin(A(i + 2)) * 0.72f));
            }

            return new Shape[]
            {
                // 0：丸
                p => Mathf.Abs(p.magnitude - 0.6f),
                // 1：三角
                Lines(P(0f, 0.7f), P(0.68f, -0.55f), P(0.68f, -0.55f), P(-0.68f, -0.55f), P(-0.68f, -0.55f), P(0f, 0.7f)),
                // 2：×
                Lines(P(-0.6f, -0.6f), P(0.6f, 0.6f), P(-0.6f, 0.6f), P(0.6f, -0.6f)),
                // 3：矢印
                Lines(P(0f, -0.7f), P(0f, 0.7f), P(0f, 0.7f), P(-0.42f, 0.28f), P(0f, 0.7f), P(0.42f, 0.28f)),
                // 4：つめあと
                Lines(P(-0.65f, -0.7f), P(-0.25f, 0.7f), P(-0.3f, -0.7f), P(0.1f, 0.7f), P(0.05f, -0.7f), P(0.45f, 0.7f)),
                // 5：四角
                Lines(P(-0.6f, -0.6f), P(0.6f, -0.6f), P(0.6f, -0.6f), P(0.6f, 0.6f), P(0.6f, 0.6f), P(-0.6f, 0.6f), P(-0.6f, 0.6f), P(-0.6f, -0.6f)),
                // 6：数を数えた線（正の字のような刻み）
                Lines(P(-0.45f, -0.6f), P(-0.45f, 0.6f), P(-0.15f, -0.6f), P(-0.15f, 0.6f), P(0.15f, -0.6f), P(0.15f, 0.6f), P(0.45f, -0.6f), P(0.45f, 0.6f), P(-0.65f, -0.45f), P(0.65f, 0.45f)),
                // 7：星
                Lines(star.ToArray()),
            };
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
            for (var i = 0; i < octaves; i++)
            {
                sum += amp * Mathf.PerlinNoise(x * freq + i * 17.3f, y * freq + i * 9.1f);
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        // 高さ → 凹凸（ノーマルマップ）
        static Color[] HeightToNormal(float[] height, int w, int h, float strength)
        {
            var result = new Color[w * h];
            float H(int x, int y) => height[((y + h) % h) * w + ((x + w) % w)];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var dx = (H(x - 1, y) - H(x + 1, y)) * strength;
                var dy = (H(x, y - 1) - H(x, y + 1)) * strength;
                var n = new Vector3(dx, dy, 1f).normalized;
                result[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
            return result;
        }

        // ================= 保存・設定 =================

        static Texture2D SaveTexture(string name, Color[] pixels, bool normalMap, TextureWrapMode wrap, bool alpha = false)
        {
            var count = pixels.Length;
            // 幅は 512 固定にしているので、高さは画素数から求める
            const int width = 512;
            var heightPx = count / width;

            var tex = new Texture2D(width, heightPx, TextureFormat.RGBA32, false, normalMap);
            tex.SetPixels(pixels);
            tex.Apply();
            var path = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.alphaIsTransparency = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.wrapMode = wrap;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.filterMode = FilterMode.Trilinear;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void SetupSurface(string path, Texture2D albedo, Texture2D normal, Color color, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        static void SetupMarkMaterial(Texture2D marks)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MarkMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MarkMaterialPath);
            }

            mat.SetTexture("_BaseMap", marks);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.05f);
            // 透明な部分を切り抜く（アルファクリップ）
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
