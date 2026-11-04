using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    public enum SurfaceType { Grass = 0, Path = 1, Sand = 2, WaterBed = 3 }

    [Serializable]
    public class SurfaceDef
    {
        public string name = "Superficie";

        [Tooltip("Material base (URP/Lit, HDRP/Lit o Standard). Si está vacío se crea uno con Map Color.")]
        public Material material;

        [Tooltip("Color que representa esta superficie en el Surface Map (y color del material de respaldo).")]
        public Color mapColor = Color.white;

        [Range(0f, 1f), Tooltip("Probabilidad de que una pieza superior tenga studs (si no, es un tile liso).")]
        public float studChance = 0.6f;

        [Range(0f, 1f), Tooltip("Probabilidad de usar un tile redondeado 1x1 en las esquinas convexas.")]
        public float roundCornerChance = 0.4f;

        [Tooltip("Cuántas plates desde arriba usan este material. -1 = toda la columna. Debajo se usa la Base Surface.")]
        public int coverDepth = -1;

        public SurfaceDef() { }

        public SurfaceDef(string name, Color color, float studs, float round, int cover)
        {
            this.name = name;
            mapColor = color;
            studChance = studs;
            roundCornerChance = round;
            coverDepth = cover;
        }
    }

    /// <summary>
    /// Genera un terreno hecho de plates/tiles estilo LEGO a partir de un heightmap (o ruido).
    /// Unidades: 1 stud = 1 unidad de Unity, 1 plate = 0.4.
    /// </summary>
    public class BrickTerrainGenerator : MonoBehaviour
    {
        public const float STUD = 1f;     // 8 mm
        public const float PLATE = 0.4f;  // 3.2 mm
        const string ROOT_NAME = "__BrickTerrain_Generated";

        // Medidas reales de un stud escaladas (4.8 mm de diámetro, 1.7 mm de alto)
        const float STUD_RADIUS = 0.3f;
        const float STUD_HEIGHT = 0.2125f;
        const float STUD_BEVEL = 0.03f;

        [Header("Tamaño (en studs)")]
        [Min(1)] public int width = 64;
        [Min(1)] public int depth = 64;
        [Min(4)] public int chunkSize = 16;
        public int seed = 1234;

        [Header("Altura (en plates)")]
        [Tooltip("Opcional. Escala de grises, con Read/Write activado en el import.")]
        public Texture2D heightMap;
        public float noiseScale = 0.035f;
        [Range(1, 6)] public int octaves = 3;
        [Range(0.5f, 3f), Tooltip("Solo para el ruido: estira las alturas para tener más valles y colinas.")]
        public float heightContrast = 1.6f;
        [Min(1)] public int maxHeightPlates = 18;
        [Min(1), Tooltip("Las alturas se redondean a múltiplos de esto: 1 = muy suave, 3 = escalones de un brick.")]
        public int heightStepPlates = 2;
        [Range(0f, 1f), Tooltip("Ruido que desordena los bordes de cada escalón.")]
        public float stepJitter = 0.35f;
        [Min(1)] public int minHeightPlates = 1;

        [Header("Superficies (orden: Pasto, Camino, Arena, Lecho)")]
        [Tooltip("Opcional. Cada píxel se asigna a la superficie con el Map Color más parecido.")]
        public Texture2D surfaceMap;
        public SurfaceDef[] surfaces =
        {
            new SurfaceDef("Pasto",  new Color(0.56f, 0.67f, 0.47f), 0.65f, 0.5f, -1),
            new SurfaceDef("Camino", new Color(0.80f, 0.43f, 0.31f), 0.08f, 0.3f,  1),
            new SurfaceDef("Arena",  new Color(0.87f, 0.74f, 0.58f), 0.12f, 0.4f, -1),
            new SurfaceDef("Lecho",  new Color(0.52f, 0.58f, 0.60f), 0.50f, 0.3f, -1),
        };
        [Tooltip("Material que aparece debajo de superficies con Cover Depth (p. ej. el pasto bajo el camino).")]
        public SurfaceType baseSurface = SurfaceType.Grass;
        public float pathNoiseScale = 0.03f;
        [Range(0f, 0.2f)] public float pathWidth = 0.035f;
        [Min(0)] public int beachWidth = 2;

        [Header("Agua")]
        public int waterLevelPlates = 5;
        [Min(0), Tooltip("Cuántas plates se hunde el lecho bajo el nivel del agua.")]
        public int waterBedDepth = 2;
        public Material waterMaterial;

        [Header("Piezas")]
        public Vector2Int[] pieceSizes =
        {
            new Vector2Int(1, 1), new Vector2Int(1, 2), new Vector2Int(1, 3), new Vector2Int(1, 4),
            new Vector2Int(1, 6), new Vector2Int(2, 2), new Vector2Int(2, 3), new Vector2Int(2, 4),
            new Vector2Int(2, 6),
        };
        [Range(0f, 1f), Tooltip("Probabilidad de saltarse una pieza grande: más alto = más piezas pequeñas.")]
        public float pieceSkipChance = 0.3f;
        [Range(0f, 0.1f)] public float bevel = 0.035f;
        [Range(0f, 0.05f)] public float gap = 0.008f;
        public bool studs = true;
        [Range(6, 24)] public int studSegments = 12;
        [Range(4, 16)] public int roundSegments = 8;

        [Header("Variación")]
        [Range(1, 8)] public int colorVariants = 3;
        [Range(0f, 0.15f)] public float colorJitter = 0.04f;
        [Range(0f, 0.03f)] public float positionJitter = 0.004f;
        [Range(0f, 2f), Tooltip("Grados de rotación aleatoria por pieza.")]
        public float rotationJitter = 0.4f;

        [Header("Otros")]
        public bool generateColliders = true;
        public bool generateOnStart = false;

        [SerializeField, HideInInspector]
        List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();

        int[,] heights;
        int[,] surface;
        Material[] materials; // índice = superficie * colorVariants + variante
        readonly int[] cornerBuffer = new int[4];

        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(0, 1)
        };

        void Start()
        {
            if (generateOnStart && Application.isPlaying) Generate();
        }

        // ------------------------------------------------------------------
        // API pública
        // ------------------------------------------------------------------

        /// <summary>Altura en plates de una columna (0 fuera del mapa).</summary>
        public int HeightAt(int x, int z)
        {
            if (heights == null || x < 0 || z < 0 || x >= width || z >= depth) return 0;
            return heights[x, z];
        }

        /// <summary>Superficie de una columna (-1 fuera del mapa).</summary>
        public int SurfaceAt(int x, int z)
        {
            if (surface == null || x < 0 || z < 0 || x >= width || z >= depth) return -1;
            return surface[x, z];
        }

        /// <summary>Posición local de la parte superior de una celda (útil para colocar decoración).</summary>
        public Vector3 TopOfCell(int x, int z) => new Vector3(x + 0.5f, HeightAt(x, z) * PLATE, z + 0.5f);

        [ContextMenu("Generar")]
        public void Generate()
        {
            Clear();

            if (surfaces == null || surfaces.Length < 4)
            {
                Debug.LogError("BrickTerrain: se necesitan al menos 4 superficies (Pasto, Camino, Arena, Lecho).", this);
                return;
            }
            if (heightMap != null && !heightMap.isReadable)
            {
                Debug.LogError("BrickTerrain: activa Read/Write en el import del Height Map.", heightMap);
                return;
            }
            if (surfaceMap != null && !surfaceMap.isReadable)
            {
                Debug.LogError("BrickTerrain: activa Read/Write en el import del Surface Map.", surfaceMap);
                return;
            }

            var rng = new System.Random(seed);
            BuildHeights(rng);
            BuildSurfaces(rng);
            BuildMaterials(rng);

            int ncx = Mathf.CeilToInt(width / (float)chunkSize);
            int ncz = Mathf.CeilToInt(depth / (float)chunkSize);
            var chunks = new BrickMeshBuilder[ncx, ncz];
            for (int i = 0; i < ncx; i++)
                for (int j = 0; j < ncz; j++)
                    chunks[i, j] = new BrickMeshBuilder();

            // 1) Agrupar las celdas visibles por (capa, superficie, ¿es la capa superior?)
            var groups = new Dictionary<(int y, int s, bool top), List<Vector2Int>>();
            var roundCells = new List<(Vector2Int cell, int corner)>();

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    int h = heights[x, z];
                    int low = Mathf.Min(h - 1, MinNeighborHeight(x, z));

                    int corner = -1;
                    if (h >= 2)
                    {
                        corner = PickConvexCorner(x, z, rng);
                        if (corner >= 0 && rng.NextDouble() >= Def(surface[x, z]).roundCornerChance) corner = -1;
                        if (corner >= 0) low = Mathf.Min(low, h - 2); // que se vea la plate de debajo
                    }
                    low = Mathf.Max(0, low);

                    for (int y = low; y < h; y++)
                    {
                        bool top = y == h - 1;
                        if (top && corner >= 0)
                        {
                            roundCells.Add((new Vector2Int(x, z), corner));
                            continue;
                        }
                        var key = (y, LayerSurface(x, z, y), top);
                        if (!groups.TryGetValue(key, out var list))
                        {
                            list = new List<Vector2Int>();
                            groups[key] = list;
                        }
                        list.Add(new Vector2Int(x, z));
                    }
                }
            }

            // 2) Empaquetar cada grupo en piezas y construir la geometría
            foreach (var kv in groups)
            {
                var (y, s, top) = kv.Key;
                var rects = BrickPacker.Pack(kv.Value, pieceSizes, pieceSkipChance, rng);
                foreach (var r in rects) AddBrick(chunks, r, y, s, top, rng);
            }
            foreach (var (cell, corner) in roundCells) AddRoundTile(chunks, cell, corner, rng);

            // 3) Crear los GameObjects por chunk
            var root = new GameObject(ROOT_NAME).transform;
            root.SetParent(transform, false);

            for (int i = 0; i < ncx; i++)
            {
                for (int j = 0; j < ncz; j++)
                {
                    var mesh = chunks[i, j].ToMesh($"BrickChunk_{i}_{j}", out var keys);
                    if (mesh == null) continue;
                    Track(mesh);

                    var go = new GameObject($"Chunk_{i}_{j}");
                    go.transform.SetParent(root, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;

                    var mats = new Material[keys.Count];
                    for (int k = 0; k < keys.Count; k++) mats[k] = materials[keys[k]];
                    go.AddComponent<MeshRenderer>().sharedMaterials = mats;

                    if (generateColliders)
                    {
                        var col = BuildColliderMesh(i, j);
                        if (col != null)
                        {
                            Track(col);
                            go.AddComponent<MeshCollider>().sharedMesh = col;
                        }
                    }
                    go.isStatic = true;
                }
            }

            if (waterMaterial != null) CreateWater(root);
        }

        [ContextMenu("Limpiar")]
        public void Clear()
        {
            var root = transform.Find(ROOT_NAME);
            if (root != null) DestroyObj(root.gameObject);
            foreach (var o in generatedAssets)
                if (o != null) DestroyObj(o);
            generatedAssets.Clear();
        }

        // ------------------------------------------------------------------
        // Altura y superficies
        // ------------------------------------------------------------------

        void BuildHeights(System.Random rng)
        {
            heights = new int[width, depth];
            float ox = rng.Next(-10000, 10000);
            float oz = rng.Next(-10000, 10000);

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    float v;
                    if (heightMap != null)
                    {
                        v = heightMap.GetPixelBilinear((x + 0.5f) / width, (z + 0.5f) / depth).grayscale;
                    }
                    else
                    {
                        v = Fbm(x * noiseScale + ox, z * noiseScale + oz);
                        v = Mathf.Clamp01((v - 0.5f) * heightContrast + 0.5f);
                    }

                    // Ruido de alta frecuencia que mueve el umbral de cada escalón -> bordes irregulares
                    float jitter = (Mathf.PerlinNoise(x * 0.25f + oz, z * 0.25f + ox) - 0.5f)
                                   * 2f * stepJitter * heightStepPlates;

                    int h = Mathf.FloorToInt((v * maxHeightPlates + jitter) / heightStepPlates) * heightStepPlates;
                    heights[x, z] = Mathf.Max(minHeightPlates, h);
                }
            }
        }

        float Fbm(float x, float z)
        {
            float sum = 0f, amp = 1f, norm = 0f, freq = 1f;
            for (int o = 0; o < octaves; o++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        void BuildSurfaces(System.Random rng)
        {
            surface = new int[width, depth];
            float px = rng.Next(-10000, 10000);
            float pz = rng.Next(-10000, 10000);

            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    if (surfaceMap != null)
                    {
                        surface[x, z] = NearestSurface(
                            surfaceMap.GetPixelBilinear((x + 0.5f) / width, (z + 0.5f) / depth));
                        continue;
                    }

                    int h = heights[x, z];
                    if (h <= waterLevelPlates)
                        surface[x, z] = (int)SurfaceType.WaterBed;
                    else if (h <= waterLevelPlates + heightStepPlates && NearWater(x, z))
                        surface[x, z] = (int)SurfaceType.Sand;
                    else if (Mathf.Abs(Mathf.PerlinNoise(x * pathNoiseScale + px, z * pathNoiseScale + pz) - 0.5f) < pathWidth)
                        surface[x, z] = (int)SurfaceType.Path;
                    else
                        surface[x, z] = (int)SurfaceType.Grass;
                }
            }

            // Hundir el lecho del agua
            for (int x = 0; x < width; x++)
                for (int z = 0; z < depth; z++)
                    if (surface[x, z] == (int)SurfaceType.WaterBed)
                        heights[x, z] = Mathf.Max(minHeightPlates, heights[x, z] - waterBedDepth);
        }

        bool NearWater(int x, int z)
        {
            for (int dx = -beachWidth; dx <= beachWidth; dx++)
            {
                for (int dz = -beachWidth; dz <= beachWidth; dz++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= depth) continue;
                    if (heights[nx, nz] <= waterLevelPlates) return true;
                }
            }
            return false;
        }

        int NearestSurface(Color c)
        {
            int best = 0;
            float bestDist = float.MaxValue;
            for (int s = 0; s < surfaces.Length; s++)
            {
                Color m = surfaces[s].mapColor;
                float d = (c.r - m.r) * (c.r - m.r) + (c.g - m.g) * (c.g - m.g) + (c.b - m.b) * (c.b - m.b);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            return best;
        }

        SurfaceDef Def(int s) => surfaces[Mathf.Clamp(s, 0, surfaces.Length - 1)];

        int LayerSurface(int x, int z, int y)
        {
            int s = surface[x, z];
            int cover = Def(s).coverDepth;
            if (cover < 0) return s;
            return (heights[x, z] - 1 - y) < cover ? s : (int)baseSurface;
        }

        int MinNeighborHeight(int x, int z)
        {
            int min = int.MaxValue;
            foreach (var d in Dirs) min = Mathf.Min(min, HeightAt(x + d.x, z + d.y));
            return min;
        }

        /// <summary>
        /// Esquina convexa expuesta: 0 = (-x,-z), 1 = (+x,-z), 2 = (+x,+z), 3 = (-x,+z). -1 si no hay.
        /// </summary>
        int PickConvexCorner(int x, int z, System.Random rng)
        {
            int h = heights[x, z];
            bool l = HeightAt(x - 1, z) < h;
            bool r = HeightAt(x + 1, z) < h;
            bool d = HeightAt(x, z - 1) < h;
            bool u = HeightAt(x, z + 1) < h;

            int count = 0;
            if (l && d) cornerBuffer[count++] = 0;
            if (r && d) cornerBuffer[count++] = 1;
            if (r && u) cornerBuffer[count++] = 2;
            if (l && u) cornerBuffer[count++] = 3;
            return count == 0 ? -1 : cornerBuffer[rng.Next(count)];
        }

        // ------------------------------------------------------------------
        // Piezas
        // ------------------------------------------------------------------

        void AddBrick(BrickMeshBuilder[,] chunks, RectInt r, int y, int s, bool top, System.Random rng)
        {
            int key = s * colorVariants + rng.Next(colorVariants);
            var b = chunks[r.x / chunkSize, r.y / chunkSize];

            var center = new Vector3(r.x + r.width * 0.5f, y * PLATE + PLATE * 0.5f, r.y + r.height * 0.5f);
            var m = Matrix4x4.TRS(center + Jitter(rng),
                                  Quaternion.Euler(0f, RandRange(rng, -rotationJitter, rotationJitter), 0f),
                                  Vector3.one);

            b.AddBox(m, new Vector3(r.width - gap, PLATE, r.height - gap), bevel, key);

            if (top && studs && rng.NextDouble() < Def(s).studChance)
            {
                for (int dx = 0; dx < r.width; dx++)
                {
                    for (int dz = 0; dz < r.height; dz++)
                    {
                        var local = new Vector3(dx + 0.5f - r.width * 0.5f, PLATE * 0.5f, dz + 0.5f - r.height * 0.5f);
                        b.AddStud(m * Matrix4x4.Translate(local), STUD_RADIUS, STUD_HEIGHT, STUD_BEVEL, studSegments, key);
                    }
                }
            }
        }

        void AddRoundTile(BrickMeshBuilder[,] chunks, Vector2Int c, int corner, System.Random rng)
        {
            int y = heights[c.x, c.y] - 1;
            int s = LayerSurface(c.x, c.y, y);
            int key = s * colorVariants + rng.Next(colorVariants);
            var b = chunks[c.x / chunkSize, c.y / chunkSize];

            // Esquina expuesta (ex, ez) -> el centro del arco queda en la esquina opuesta
            int ex = (corner == 1 || corner == 2) ? 1 : 0;
            int ez = (corner == 2 || corner == 3) ? 1 : 0;
            var pivot = new Vector3(c.x + 1 - ex, y * PLATE, c.y + 1 - ez);
            var dx = new Vector3(ex == 1 ? 1f : -1f, 0f, 0f);
            var dz = new Vector3(0f, 0f, ez == 1 ? 1f : -1f);

            b.AddQuarterRound(Matrix4x4.Translate(pivot), dx, dz, 1f - gap, PLATE, bevel, roundSegments, key);
        }

        Vector3 Jitter(System.Random rng) =>
            new Vector3(RandRange(rng, -positionJitter, positionJitter), 0f, RandRange(rng, -positionJitter, positionJitter));

        static float RandRange(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ------------------------------------------------------------------
        // Materiales, colisión y agua
        // ------------------------------------------------------------------

        void BuildMaterials(System.Random rng)
        {
            materials = new Material[surfaces.Length * colorVariants];
            for (int s = 0; s < surfaces.Length; s++)
            {
                Material src = surfaces[s].material;
                if (src == null)
                {
                    src = CreateFallbackMaterial(surfaces[s]);
                    Track(src);
                }

                for (int v = 0; v < colorVariants; v++)
                {
                    if (v == 0)
                    {
                        materials[s * colorVariants] = src;
                        continue;
                    }

                    var m = new Material(src) { name = $"{src.name}_v{v}" };
                    Color c = GetColor(m);
                    Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                    vv = Mathf.Clamp01(vv + RandRange(rng, -colorJitter, colorJitter));
                    ss = Mathf.Clamp01(ss + RandRange(rng, -colorJitter, colorJitter) * 0.5f);
                    hh = Mathf.Repeat(hh + RandRange(rng, -colorJitter, colorJitter) * 0.1f, 1f);
                    Color nc = Color.HSVToRGB(hh, ss, vv);
                    nc.a = c.a;
                    SetColor(m, nc);
                    Track(m);
                    materials[s * colorVariants + v] = m;
                }
            }
        }

        static Material CreateFallbackMaterial(SurfaceDef d)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("HDRP/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            var m = new Material(shader) { name = "Brick_" + d.name };
            SetColor(m, d.mapColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.75f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.75f);
            return m;
        }

        static Color GetColor(Material m)
        {
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        /// <summary>Malla de colisión simple: tapa plana por celda + paredes donde hay desnivel.</summary>
        Mesh BuildColliderMesh(int ci, int cj)
        {
            var b = new BrickMeshBuilder();
            int x0 = ci * chunkSize, z0 = cj * chunkSize;
            int x1 = Mathf.Min(width, x0 + chunkSize), z1 = Mathf.Min(depth, z0 + chunkSize);

            for (int x = x0; x < x1; x++)
            {
                for (int z = z0; z < z1; z++)
                {
                    int h = heights[x, z];
                    float top = h * PLATE;
                    b.AddQuadRaw(new Vector3(x, top, z), new Vector3(x, top, z + 1),
                                 new Vector3(x + 1, top, z + 1), new Vector3(x + 1, top, z), Vector3.up, 0);

                    for (int d = 0; d < 4; d++)
                    {
                        int nh = HeightAt(x + Dirs[d].x, z + Dirs[d].y);
                        if (nh >= h) continue;
                        float bottom = nh * PLATE;

                        Vector3 a, c;
                        switch (d)
                        {
                            case 0: a = new Vector3(x, 0, z);         c = new Vector3(x, 0, z + 1);     break;
                            case 1: a = new Vector3(x + 1, 0, z);     c = new Vector3(x + 1, 0, z + 1); break;
                            case 2: a = new Vector3(x, 0, z);         c = new Vector3(x + 1, 0, z);     break;
                            default: a = new Vector3(x, 0, z + 1);    c = new Vector3(x + 1, 0, z + 1); break;
                        }
                        var n = new Vector3(Dirs[d].x, 0f, Dirs[d].y);
                        b.AddQuadRaw(a + Vector3.up * bottom, a + Vector3.up * top,
                                     c + Vector3.up * top, c + Vector3.up * bottom, n, 0);
                    }
                }
            }
            return b.ToMesh($"BrickCollider_{ci}_{cj}", out _);
        }

        void CreateWater(Transform root)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Water";
            DestroyObj(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(width * 0.5f, (waterLevelPlates + 0.6f) * PLATE, depth * 0.5f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(width, depth, 1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = waterMaterial;
        }

        void Track(UnityEngine.Object o) => generatedAssets.Add(o);

        static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
