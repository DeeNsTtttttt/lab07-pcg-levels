using UnityEngine;
using UnityEngine.Tilemaps;
using System.Collections;
using System.Collections.Generic;

namespace Lab07.PCG
{
    public sealed class LevelDemoController : MonoBehaviour
    {
        [SerializeField] private GeneratorKind generator = GeneratorKind.BSP;
        [SerializeField] private int seed = 7;
        [SerializeField] private int width = 64;
        [SerializeField] private int height = 48;

        private Tilemap tilemap;
        private TileBase[] tiles;
        private LevelGenerator.Metrics metrics;
        private string seedInput;
        private Sprite tileSprite;
        private GameObject walker;
        private Coroutine traversal;
        private List<Vector3Int> path = new List<Vector3Int>();
        private bool traversalFinished;

        private void Awake()
        {
            BuildView();
            Generate();
        }

        private void BuildView()
        {
            var gridObject = new GameObject("Level Grid", typeof(Grid));
            var mapObject = new GameObject("Generated Level", typeof(Tilemap), typeof(TilemapRenderer));
            mapObject.transform.SetParent(gridObject.transform, false);
            tilemap = mapObject.GetComponent<Tilemap>();
            mapObject.GetComponent<TilemapRenderer>().sortingOrder = 0;

            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            tileSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f);
            tiles = new TileBase[4];
            tiles[LevelGenerator.Floor] = CreateTile(tileSprite, new Color(.86f, .83f, .75f));
            tiles[LevelGenerator.Wall] = CreateTile(tileSprite, new Color(.16f, .19f, .23f));
            tiles[LevelGenerator.Start] = CreateTile(tileSprite, new Color(.22f, .68f, .39f));
            tiles[LevelGenerator.Finish] = CreateTile(tileSprite, new Color(.83f, .29f, .25f));

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = height * .56f;
            camera.backgroundColor = new Color(.09f, .105f, .13f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(width * .5f, height * .5f, -10f);
        }

        private static Tile CreateTile(Sprite sprite, Color color)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.color = color;
            return tile;
        }

        private void Generate()
        {
            if (tilemap == null) return;
            int[,] grid = LevelGenerator.Generate(generator, width, height, seed);
            metrics = LevelGenerator.Validate(grid);
            if (traversal != null) StopCoroutine(traversal);
            traversal = null;
            traversalFinished = false;
            path = FindPath(grid);
            if (walker != null) Destroy(walker);
            tilemap.ClearAllTiles();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    tilemap.SetTile(new Vector3Int(x, y, 0), tiles[grid[y, x]]);
            seedInput = seed.ToString();
            Camera.main.orthographicSize = height * .56f;
            Camera.main.transform.position = new Vector3(width * .5f, height * .5f, -10f);
        }

        private List<Vector3Int> FindPath(int[,] grid)
        {
            int h = grid.GetLength(0), w = grid.GetLength(1);
            Vector3Int start = default, finish = default;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (grid[y, x] == LevelGenerator.Start) start = new Vector3Int(x, y, 0);
                    if (grid[y, x] == LevelGenerator.Finish) finish = new Vector3Int(x, y, 0);
                }

            var parents = new Dictionary<Vector3Int, Vector3Int>();
            var visited = new HashSet<Vector3Int> { start };
            var queue = new Queue<Vector3Int>();
            queue.Enqueue(start);
            Vector3Int[] directions = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down };
            while (queue.Count > 0)
            {
                Vector3Int current = queue.Dequeue();
                if (current == finish) break;
                foreach (Vector3Int direction in directions)
                {
                    Vector3Int next = current + direction;
                    if (next.x < 0 || next.y < 0 || next.x >= w || next.y >= h ||
                        grid[next.y, next.x] == LevelGenerator.Wall || !visited.Add(next)) continue;
                    parents[next] = current;
                    queue.Enqueue(next);
                }
            }

            var result = new List<Vector3Int>();
            if (!visited.Contains(finish)) return result;
            for (Vector3Int current = finish; current != start; current = parents[current]) result.Add(current);
            result.Add(start);
            result.Reverse();
            return result;
        }

        private void StartTraversal()
        {
            if (path.Count == 0) return;
            if (traversal != null) StopCoroutine(traversal);
            if (walker != null) Destroy(walker);
            walker = new GameObject("Route Walker");
            var renderer = walker.AddComponent<SpriteRenderer>();
            renderer.sprite = tileSprite;
            renderer.color = new Color(.2f, .55f, 1f);
            renderer.sortingOrder = 2;
            walker.transform.localScale = Vector3.one * .65f;
            walker.transform.position = tilemap.GetCellCenterWorld(path[0]);
            traversalFinished = false;
            traversal = StartCoroutine(TraversePath());
        }

        private IEnumerator TraversePath()
        {
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 from = tilemap.GetCellCenterWorld(path[i - 1]);
                Vector3 to = tilemap.GetCellCenterWorld(path[i]);
                float elapsed = 0f;
                while (elapsed < .12f)
                {
                    elapsed += Time.deltaTime;
                    walker.transform.position = Vector3.Lerp(from, to, elapsed / .12f);
                    yield return null;
                }
                walker.transform.position = to;
            }
            traversalFinished = true;
            traversal = null;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 340, 260), GUI.skin.window);
            GUILayout.Label("ЛР 7 · Процедурная генерация уровней", GUI.skin.label);
            GUILayout.Label("S — зелёный · F — красный");
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(generator == GeneratorKind.BSP, "BSP", GUI.skin.button)) generator = GeneratorKind.BSP;
            if (GUILayout.Toggle(generator == GeneratorKind.CellularAutomata, "Клеточный автомат", GUI.skin.button))
                generator = GeneratorKind.CellularAutomata;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed", GUILayout.Width(48));
            seedInput = GUILayout.TextField(seedInput ?? seed.ToString());
            if (GUILayout.Button("−", GUILayout.Width(36))) { seed--; seedInput = seed.ToString(); }
            if (GUILayout.Button("+", GUILayout.Width(36))) { seed++; seedInput = seed.ToString(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Сгенерировать"))
            {
                if (int.TryParse(seedInput, out int parsed)) seed = parsed;
                Generate();
            }
            GUI.enabled = path.Count > 0 && traversal == null;
            if (GUILayout.Button(traversalFinished ? "Пройти маршрут ещё раз" : "Запустить проход S → F")) StartTraversal();
            GUI.enabled = true;
            if (metrics != null)
            {
                GUILayout.Label($"Seed {seed} · {(metrics.Playable ? "проходимый" : "ошибка связности")}");
                GUILayout.Label($"Доля пола: {metrics.FloorRatio:P1} · достижимость: {metrics.ReachRatio:P1}");
                GUILayout.Label($"Маршрут S→F: {metrics.PathLength} клеток");
            }
            GUILayout.EndArea();
        }
    }
}
