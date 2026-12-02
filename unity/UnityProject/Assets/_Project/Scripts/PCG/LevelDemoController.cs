using UnityEngine;
using UnityEngine.Tilemaps;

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
            var sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(.5f, .5f), 1f);
            tiles = new TileBase[4];
            tiles[LevelGenerator.Floor] = CreateTile(sprite, new Color(.86f, .83f, .75f));
            tiles[LevelGenerator.Wall] = CreateTile(sprite, new Color(.16f, .19f, .23f));
            tiles[LevelGenerator.Start] = CreateTile(sprite, new Color(.22f, .68f, .39f));
            tiles[LevelGenerator.Finish] = CreateTile(sprite, new Color(.83f, .29f, .25f));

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
            tilemap.ClearAllTiles();
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    tilemap.SetTile(new Vector3Int(x, y, 0), tiles[grid[y, x]]);
            seedInput = seed.ToString();
            Camera.main.orthographicSize = height * .56f;
            Camera.main.transform.position = new Vector3(width * .5f, height * .5f, -10f);
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16, 16, 340, 220), GUI.skin.window);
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
