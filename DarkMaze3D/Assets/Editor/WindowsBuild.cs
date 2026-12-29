using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DarkMaze.EditorTools
{
    /// <summary>
    /// Windows で遊べる形（.exe）に書き出すメニュー。
    /// 出力先：DarkMaze3D/Builds/Windows/DarkMaze.exe（Builds フォルダーは Git に入れない）
    /// 書き出したあと、配りやすいように Builds/DarkMaze-Windows.zip も作る。
    /// </summary>
    public static class WindowsBuild
    {
        const string GameTitle = "暗闇の迷路";
        const string OutputFolder = "Builds/Windows";
        const string ExeName = "DarkMaze.exe";
        const string ZipPath = "Builds/DarkMaze-Windows.zip";
        const string ExtraFilesFolder = "BuildFiles";

        [MenuItem("DarkMaze/Windows用に書き出す")]
        public static void BuildFromMenu()
        {
            if (!Build(out var message))
            {
                EditorUtility.DisplayDialog("書き出しに失敗しました", message, "OK");
                return;
            }

            EditorUtility.DisplayDialog("書き出しました", message, "OK");
            EditorUtility.RevealInFinder(Path.GetFullPath(Path.Combine(OutputFolder, ExeName)));
        }

        /// <summary>コマンドライン（-batchmode -executeMethod）用。失敗したら終了コード 1。</summary>
        public static void BuildBatch()
        {
            var ok = Build(out var message);
            Debug.Log("[WindowsBuild] " + message);
            if (!ok) EditorApplication.Exit(1);
        }

        static bool Build(out string message)
        {
            // ウィンドウのタイトルに出る名前と、起動時の画面設定
            PlayerSettings.productName = GameTitle;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;

            var scenes = new[] { "Assets/Scenes/Title.unity", "Assets/Scenes/Maze3D.unity" };
            foreach (var scene in scenes)
            {
                if (!File.Exists(scene))
                {
                    message = $"シーンが見つかりません：{scene}\nDarkMaze メニューからシーンを作り直してください。";
                    return false;
                }
            }

            // 前回の書き出しが残っていると古いファイルが混ざるので消してから作る
            if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
            Directory.CreateDirectory(OutputFolder);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputFolder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                message = $"結果：{summary.result}（エラー {summary.totalErrors} 件）\nConsole ウィンドウの赤いメッセージを確認してください。";
                return false;
            }

            // 書き出しに付いてくる、遊ぶのに不要なデバッグ用フォルダーを消す
            foreach (var dir in Directory.GetDirectories(OutputFolder, "*_BurstDebugInformation_DoNotShip"))
                Directory.Delete(dir, true);

            // BuildFiles フォルダーの説明書（遊び方.txt など）を exe の横に入れる。
            // メモ帳で文字化けしないよう、BOM付き UTF-8・Windows の改行にそろえる。
            if (Directory.Exists(ExtraFilesFolder))
            {
                foreach (var file in Directory.GetFiles(ExtraFilesFolder, "*.txt"))
                {
                    var text = File.ReadAllText(file).Replace("\r\n", "\n").Replace("\n", "\r\n");
                    File.WriteAllText(Path.Combine(OutputFolder, Path.GetFileName(file)), text, new System.Text.UTF8Encoding(true));
                }
            }

            var zipNote = "";
            try
            {
                if (File.Exists(ZipPath)) File.Delete(ZipPath);
                System.IO.Compression.ZipFile.CreateFromDirectory(OutputFolder, ZipPath);
                zipNote = $"\n配る用の zip：{Path.GetFullPath(ZipPath)}";
            }
            catch (System.Exception e)
            {
                zipNote = $"\n（zip は作れませんでした：{e.Message}）";
            }

            var sizeMb = summary.totalSize / (1024f * 1024f);
            message = $"できあがり：{Path.GetFullPath(Path.Combine(OutputFolder, ExeName))}\n" +
                      $"大きさ：約 {sizeMb:0} MB　かかった時間：{summary.totalTime.TotalSeconds:0} 秒" + zipNote;
            return true;
        }
    }
}
