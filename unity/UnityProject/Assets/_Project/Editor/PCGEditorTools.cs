using System;
using System.Globalization;
using System.IO;
using System.Text;
using Lab07.PCG;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Lab07.PCG.Editor
{
    public static class PCGEditorTools
    {
        private const int Width = 64;
        private const int Height = 48;
        private const int SampleCount = 100;
        private static readonly Color32 WallColor = new Color32(41, 49, 59, 255);
        private static readonly Color32 FloorColor = new Color32(232, 225, 206, 255);
        private static readonly Color32 StartColor = new Color32(72, 168, 104, 255);
        private static readonly Color32 FinishColor = new Color32(214, 95, 89, 255);

        private static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        [MenuItem("GameAI/PCG/Create Demo Scene")]
        public static void CreateDemoScene()
        {
            const string scenePath = "Assets/_Project/Scenes/PCGDemo.unity";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Project", "Scenes"));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var controller = new GameObject("PCG Demo Controller");
            controller.AddComponent<LevelDemoController>();
            EditorSceneManager.SaveScene(scene, scenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) };
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"Created {scenePath}. Enter Play mode to generate and inspect levels.");
        }

        [MenuItem("GameAI/PCG/Export 100 Seeds and 10 Images")]
        public static void ExportResults()
        {
            string results = Path.Combine(ProjectRoot, "results");
            string levels = Path.Combine(results, "unity_levels");
            Directory.CreateDirectory(levels);
            foreach (GeneratorKind kind in Enum.GetValues(typeof(GeneratorKind)))
            {
                ExportStatistics(kind, results);
                ExportImages(kind, levels);
            }
            UnityEngine.Debug.Log($"Unity PCG results exported to {results}");
        }

        public static void CreateAndExport()
        {
            CreateDemoScene();
            ExportResults();
            AssetDatabase.Refresh();
        }

        [MenuItem("GameAI/PCG/Build Windows Demo")]
        public static void BuildWindowsDemo()
        {
            string output = Path.Combine(ProjectRoot, "_scratch", "lab07_unity_build", "PCGDemo.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/_Project/Scenes/PCGDemo.unity" },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows demo build failed: {report.summary.result}");
            UnityEngine.Debug.Log($"Built playable demo: {output}");
        }

        private static void ExportStatistics(GeneratorKind kind, string results)
        {
            var csv = new StringBuilder("seed,generation_ms,floor_ratio,reachable_ratio,path_length,playable\n");
            var times = new double[SampleCount];
            double floorSum = 0, floorSquared = 0, reachSum = 0, pathSum = 0;
            int playable = 0;
            if (!SameGrid(LevelGenerator.Generate(kind, Width, Height, 42),
                    LevelGenerator.Generate(kind, Width, Height, 42)))
                throw new InvalidOperationException($"{kind} is not deterministic for seed 42.");
            LevelGenerator.Validate(LevelGenerator.Generate(kind, Width, Height, int.MinValue));
            for (int seed = 0; seed < SampleCount; seed++)
            {
                var timer = Stopwatch.StartNew();
                int[,] grid = LevelGenerator.Generate(kind, Width, Height, seed);
                timer.Stop();
                LevelGenerator.Metrics metrics = LevelGenerator.Validate(grid);
                times[seed] = timer.Elapsed.TotalMilliseconds;
                floorSum += metrics.FloorRatio;
                floorSquared += metrics.FloorRatio * metrics.FloorRatio;
                reachSum += metrics.ReachRatio;
                pathSum += metrics.PathLength;
                if (metrics.Playable) playable++;
                csv.Append(seed).Append(',')
                    .Append(times[seed].ToString("F6", CultureInfo.InvariantCulture)).Append(',')
                    .Append(metrics.FloorRatio.ToString("F6", CultureInfo.InvariantCulture)).Append(',')
                    .Append(metrics.ReachRatio.ToString("F6", CultureInfo.InvariantCulture)).Append(',')
                    .Append(metrics.PathLength).Append(',').Append(metrics.Playable ? "true" : "false").Append('\n');
            }

            double meanTime = Mean(times);
            double stdTime = StandardDeviation(times, meanTime);
            double meanFloor = floorSum / SampleCount;
            double stdFloor = Math.Sqrt(Math.Max(0, floorSquared / SampleCount - meanFloor * meanFloor));
            string stem = kind == GeneratorKind.BSP ? "bsp" : "ca";
            File.WriteAllText(Path.Combine(results, $"unity_stats_{stem}.csv"), csv.ToString(), Encoding.UTF8);
            string summary = "generator,n,playable_pct,floor_mean,floor_std,reachable_mean,path_mean,generation_ms_mean,generation_ms_std\n" +
                string.Join(",", stem, SampleCount.ToString(CultureInfo.InvariantCulture),
                    (100.0 * playable / SampleCount).ToString("F1", CultureInfo.InvariantCulture),
                    meanFloor.ToString("F6", CultureInfo.InvariantCulture), stdFloor.ToString("F6", CultureInfo.InvariantCulture),
                    (reachSum / SampleCount).ToString("F6", CultureInfo.InvariantCulture),
                    (pathSum / SampleCount).ToString("F2", CultureInfo.InvariantCulture),
                    meanTime.ToString("F6", CultureInfo.InvariantCulture), stdTime.ToString("F6", CultureInfo.InvariantCulture));
            File.WriteAllText(Path.Combine(results, $"unity_summary_{stem}.csv"), summary, Encoding.UTF8);
        }

        private static void ExportImages(GeneratorKind kind, string output)
        {
            const int scale = 8, gutter = 12, columns = 5, rows = 2;
            int imageWidth = Width * scale, imageHeight = Height * scale;
            var sheet = new Texture2D(columns * imageWidth + (columns + 1) * gutter,
                rows * imageHeight + (rows + 1) * gutter, TextureFormat.RGBA32, false);
            var background = new Color32(244, 243, 238, 255);
            var sheetPixels = new Color32[sheet.width * sheet.height];
            for (int i = 0; i < sheetPixels.Length; i++) sheetPixels[i] = background;

            string name = kind == GeneratorKind.BSP ? "bsp" : "ca";
            for (int seed = 0; seed < 10; seed++)
            {
                int[,] grid = LevelGenerator.Generate(kind, Width, Height, seed);
                var pixels = new Color32[imageWidth * imageHeight];
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                    {
                        Color32 color = ColorFor(grid[y, x]);
                        for (int py = 0; py < scale; py++)
                            for (int px = 0; px < scale; px++)
                                pixels[y * scale * imageWidth + py * imageWidth + x * scale + px] = color;
                    }

                var level = new Texture2D(imageWidth, imageHeight, TextureFormat.RGBA32, false);
                level.SetPixels32(pixels);
                level.Apply();
                File.WriteAllBytes(Path.Combine(output, $"{name}_{seed}.png"), level.EncodeToPNG());
                int column = seed % columns, row = seed / columns;
                int xOffset = gutter + column * (imageWidth + gutter);
                int yOffset = sheet.height - gutter - (row + 1) * imageHeight - row * gutter;
                for (int py = 0; py < imageHeight; py++)
                    Array.Copy(pixels, py * imageWidth, sheetPixels, (yOffset + py) * sheet.width + xOffset, imageWidth);
                UnityEngine.Object.DestroyImmediate(level);
            }
            sheet.SetPixels32(sheetPixels);
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(output, $"overview_{name}.png"), sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
        }

        private static Color32 ColorFor(int tile)
        {
            switch (tile)
            {
                case LevelGenerator.Wall: return WallColor;
                case LevelGenerator.Start: return StartColor;
                case LevelGenerator.Finish: return FinishColor;
                default: return FloorColor;
            }
        }

        private static bool SameGrid(int[,] a, int[,] b)
        {
            if (a.GetLength(0) != b.GetLength(0) || a.GetLength(1) != b.GetLength(1)) return false;
            for (int y = 0; y < a.GetLength(0); y++)
                for (int x = 0; x < a.GetLength(1); x++)
                    if (a[y, x] != b[y, x]) return false;
            return true;
        }

        private static double Mean(double[] values)
        {
            double sum = 0;
            foreach (double value in values) sum += value;
            return sum / values.Length;
        }

        private static double StandardDeviation(double[] values, double mean)
        {
            double sum = 0;
            foreach (double value in values) sum += (value - mean) * (value - mean);
            return Math.Sqrt(sum / values.Length);
        }
    }
}
