using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkMaze.EditorTools
{
    /// <summary>
    /// 3D試作用のシーン（Assets/Scenes/Maze3D.unity）を自動で組み立てる。
    /// メニュー「DarkMaze › 3D試作シーンを作り直す」からも実行できる。
    /// </summary>
    public static class Maze3DSceneSetup
    {
        const string ScenePath = "Assets/Scenes/Maze3D.unity";
        const string MaterialFolder = "Assets/Materials";
        const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
        const float EyeHeight = 1.3f;

        [MenuItem("DarkMaze/3D試作シーンを作り直す")]
        static void CreateFromMenu()
        {
            if (!EditorUtility.DisplayDialog("3D試作シーン",
                    $"{ScenePath} を作り直します。このシーンに加えた変更は消えます。よろしいですか？", "作り直す", "やめる"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Create();
        }

        /// <summary>コマンドライン（-executeMethod）用</summary>
        public static void CreateBatch() => Create();

        const string StageTablePath = "Assets/Resources/StageTable.asset";

        /// <summary>ステージ設定ファイルを作って、Inspector に表示する（もうあれば表示だけ）</summary>
        [MenuItem("DarkMaze/ステージ設定ファイルを作る")]
        static void CreateStageTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<StageTable>(StageTablePath);
            if (table == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                    AssetDatabase.CreateFolder("Assets", "Resources");
                table = ScriptableObject.CreateInstance<StageTable>();
                AssetDatabase.CreateAsset(table, StageTablePath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Maze3DSceneSetup] {StageTablePath} を作成しました。");
            }

            Selection.activeObject = table;
            EditorGUIUtility.PingObject(table);
        }

        const string SoundSettingsPath = "Assets/Resources/SoundSettings.asset";

        /// <summary>音の設定ファイルを作って、Inspector に表示する（もうあれば表示だけ）</summary>
        [MenuItem("DarkMaze/音の設定ファイルを作る")]
        static void CreateSoundSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SoundSettings>(SoundSettingsPath);
            if (settings == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                    AssetDatabase.CreateFolder("Assets", "Resources");
                settings = ScriptableObject.CreateInstance<SoundSettings>();
                AssetDatabase.CreateAsset(settings, SoundSettingsPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Maze3DSceneSetup] {SoundSettingsPath} を作成しました。");
            }

            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
        }

        const string TitleScenePath = "Assets/Scenes/Title.unity";

        [MenuItem("DarkMaze/タイトルシーンを作る")]
        static void CreateTitleFromMenu()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath) != null &&
                !EditorUtility.DisplayDialog("タイトルシーン",
                    $"{TitleScenePath} を作り直します。このシーンに加えた変更は消えます。よろしいですか？", "作り直す", "やめる"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateTitle();
        }

        /// <summary>タイトル画面のシーン（真っ暗な背景 + TitleMenu）</summary>
        static void CreateTitle()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();

            new GameObject("Title Menu").AddComponent<TitleMenu>();

            EditorSceneManager.SaveScene(scene, TitleScenePath);
            UpdateBuildScenes();
            Debug.Log($"[Maze3DSceneSetup] {TitleScenePath} を作成しました。");
        }

        /// <summary>ビルドに入れるシーン：タイトル（あれば）→ 迷路 の順にする</summary>
        static void UpdateBuildScenes()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TitleScenePath) != null)
                list.Add(new EditorBuildSettingsScene(TitleScenePath, true));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                list.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void Create()
        {
            // --- マテリアル ---
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var wallMat = GetOrCreateMaterial("Wall", "Universal Render Pipeline/Lit", new Color(0.55f, 0.53f, 0.5f));
            var floorMat = GetOrCreateMaterial("Floor", "Universal Render Pipeline/Lit", new Color(0.3f, 0.28f, 0.26f));
            var ceilMat = GetOrCreateMaterial("Ceiling", "Universal Render Pipeline/Lit", new Color(0.15f, 0.15f, 0.16f));
            var glowMat = GetOrCreateMaterial("Glow", "Universal Render Pipeline/Unlit", Color.white);

            // --- シーン ---
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.32f, 0.36f);
            RenderSettings.reflectionIntensity = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogStartDistance = 2f;
            RenderSettings.fogEndDistance = 7f;

            // 迷路
            var mazeGo = new GameObject("Maze");
            var maze = mazeGo.AddComponent<MazeBuilder3D>();
            var game = mazeGo.AddComponent<MazeGame3D>();

            // プレイヤー
            var playerGo = new GameObject("Player");
            var mover = playerGo.AddComponent<FirstPersonController>(); // CharacterController も自動で付く
            var vision = playerGo.AddComponent<Vision3D>();
            var body = playerGo.GetComponent<CharacterController>();
            body.height = 1.6f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.8f, 0f);
            body.skinWidth = 0.03f;
            body.stepOffset = 0.1f;
            body.minMoveDistance = 0f;

            // カメラ（プレイヤーの頭）
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = new Vector3(0f, EyeHeight, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            camGo.AddComponent<AudioListener>();
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // 手元のライト
            var lightGo = new GameObject("Vision Light");
            lightGo.transform.SetParent(camGo.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.92f, 0.8f);
            light.intensity = 3f;
            light.range = 8f;
            light.shadows = LightShadows.None;

            // ポストプロセス（Bloom で光るものがにじむ）
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);

            // --- 参照をつなぐ ---
            SetRefs(maze, ("wallMaterial", wallMat), ("floorMaterial", floorMat),
                ("ceilingMaterial", ceilMat), ("glowMaterial", glowMat));
            SetRefs(mover, ("maze", maze), ("head", camGo.transform));
            SetRefs(vision, ("maze", maze), ("visionLight", light));
            SetRefs(game, ("maze", maze), ("player", mover), ("vision", vision));

            EditorSceneManager.SaveScene(scene, ScenePath);
            UpdateBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Maze3DSceneSetup] {ScenePath} を作成しました。");
        }

        static Material GetOrCreateMaterial(string name, string shaderName, Color color)
        {
            var path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            mat = new Material(Shader.Find(shaderName));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void SetRefs(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                var prop = so.FindProperty(field);
                if (prop == null)
                {
                    Debug.LogError($"[Maze3DSceneSetup] {target.GetType().Name}.{field} が見つかりません。");
                    continue;
                }
                prop.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
