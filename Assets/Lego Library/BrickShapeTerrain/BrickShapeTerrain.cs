using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    /// <summary>
    /// Terreno LEGO con contorno libre: uno o varios polígonos (con huecos) que se dibujan en la Scene view.
    /// Los tramos inclinados se construyen con wedge plates reales; el interior funciona igual que en
    /// BrickTerrainGenerator (height map / surface map, plates rectangulares, cut corners, agua, colisión).
    /// Necesita en el proyecto: BrickTerrainGenerator.cs (tipos de catálogo), BrickShapes.cs,
    /// BrickMeshBuilder.cs, BrickPacker.cs y BrickOutlinePlanner.cs.
    /// </summary>
    public class BrickShapeTerrain : MonoBehaviour, IBrickSurface
    {
        public const float PLATE = 0.4f;
        const string ROOT_NAME = "__BrickShapeTerrain_Generated";

        const float STUD_RADIUS = 0.3f;
        const float STUD_HEIGHT = 0.2125f;
        const float STUD_BEVEL = 0.03f;
        const float STUD_MARGIN = 0.05f;

        [Header("Forma (se edita en la Scene view)")]
        [Tooltip("Contornos del terreno. Los marcados como hueco son espacios vacíos. Vértices en studs, X y Z ≥ 0.")]
        public List<ShapeRing> rings = CreatePreset(0);
        [Tooltip("Al mover un vértice, lo imanta a la posición más cercana donde sus tramos se pueden armar con wedges reales.")]
        public bool snapToLegoAngles = true;
        [Tooltip("Dibuja en la Scene view las wedges que se van a usar y las celdas que quedan como escalón.")]
        public bool showPiecePreview = true;
        [Tooltip("Muestra el ángulo y largo de cada tramo en la Scene view.")]
        public bool showEdgeLabels = true;

        [Header("General")]
        [Min(4)] public int chunkSize = 16;
        public int seed = 1234;

        [Header("Altura (en plates)")]
        [Tooltip("Opcional. Escala de grises con Read/Write. Se estira sobre el rectángulo que encierra la forma.")]
        public Texture2D heightMap;
        public float noiseScale = 0.035f;
        [Range(1, 6)] public int octaves = 3;
        [Range(0.5f, 3f)] public float heightContrast = 1.6f;
        [Min(1)] public int maxHeightPlates = 18;
        [Min(1)] public int heightStepPlates = 2;
        [Range(0f, 1f)] public float stepJitter = 0.35f;
        [Min(1)] public int minHeightPlates = 1;

        [Header("Superficies (orden: Pasto, Camino, Arena, Lecho)")]
        public Texture2D surfaceMap;
        public SurfaceDef[] surfaces =
        {
            new SurfaceDef("Pasto",  new Color(0.56f, 0.67f, 0.47f), 0.65f, 0.5f, -1),
            new SurfaceDef("Camino", new Color(0.80f, 0.43f, 0.31f), 0.08f, 0.3f,  1),
            new SurfaceDef("Arena",  new Color(0.87f, 0.74f, 0.58f), 0.12f, 0.4f, -1),
            new SurfaceDef("Lecho",  new Color(0.52f, 0.58f, 0.60f), 0.50f, 0.3f, -1),
        };
        public SurfaceType baseSurface = SurfaceType.Grass;
        public float pathNoiseScale = 0.03f;
        [Range(0f, 0.2f)] public float pathWidth = 0.035f;
        [Min(0)] public int beachWidth = 2;

        [Header("Agua")]
        public int waterLevelPlates = 5;
        [Min(0)] public int waterBedDepth = 2;
        public Material waterMaterial;

        [Header("Piezas rectangulares")]
        public Vector2Int[] pieceSizes =
        {
            new Vector2Int(1, 1), new Vector2Int(1, 2), new Vector2Int(1, 3), new Vector2Int(1, 4),
            new Vector2Int(1, 6), new Vector2Int(2, 2), new Vector2Int(2, 3), new Vector2Int(2, 4),
            new Vector2Int(2, 6),
        };
        [Range(0f, 1f)] public float pieceSkipChance = 0.3f;
        [Range(0f, 0.1f)] public float bevel = 0.035f;
        [Range(0f, 0.05f)] public float gap = 0.008f;
        public bool studs = true;
        [Range(6, 24)] public int studSegments = 12;
        [Range(4, 16)] public int roundSegments = 8;

        [Header("Wedge plates (tramos inclinados)")]
        public WedgeDef[] wedgeCatalog =
        {
            new WedgeDef("Tile 2x2 triangular 45°", "35787",         2, 2, 0, true),
            new WedgeDef("Wedge plate 2x2 63°",     "24299 / 24307", 2, 2, 1),
            new WedgeDef("Wedge plate 4x2 63°",     "65426 / 65429", 4, 2, 0),
            new WedgeDef("Wedge plate 6x4 63°",     "48205 / 48208", 6, 4, 1),
            new WedgeDef("Wedge plate 3x2 72°",     "43722 / 43723", 3, 2, 1),
            new WedgeDef("Wedge plate 6x3 72°",     "54383 / 54384", 6, 3, 1),
            new WedgeDef("Wedge plate 4x2 76°",     "41769 / 41770", 4, 2, 1),
            new WedgeDef("Wedge plate 8x3 76°",     "3544 / 3545",   8, 3, 1),
            new WedgeDef("Wedge plate 6x2 80°",     "78443 / 78444", 6, 2, 1),
            new WedgeDef("Wedge plate 12x3 80°",    "47397 / 47398", 12, 3, 1),
        };

        [Header("Esquinas diagonales de los escalones (cut corner)")]
        [Range(0f, 1f)] public float diagonalCornerChance = 0.6f;
        [Min(1)] public int diagonalMaxLayers = 6;
        public CornerDef[] cornerCatalog =
        {
            new CornerDef("Wedge plate 2x2 cut corner", "26601", 2, 1),
            new CornerDef("Wedge plate 3x3 cut corner", "2450",  3, 2),
            new CornerDef("Wedge plate 4x4 cut corner", "30503", 4, 3),
        };

        [Header("Variación")]
        [Range(1, 8)] public int colorVariants = 3;
        [Range(0f, 0.15f)] public float colorJitter = 0.04f;
        [Range(0f, 0.03f)] public float positionJitter = 0.004f;
        [Range(0f, 2f)] public float rotationJitter = 0.4f;

        [Header("Otros")]
        public bool generateColliders = true;
        public bool generateOnStart = false;

        [SerializeField, HideInInspector]
        List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();

        class FixedPiece
        {
            public List<Vector2> poly;
            public Vector2Int cell;
            public int from, to;
            public bool tile;
            public bool jitter;
        }

        // --- Estado ---
        [NonSerialized] OutlinePlan cachedPlan;
        [NonSerialized] int cachedHash;
        OutlinePlan plan;
        int gridWidth, gridDepth;
        int[,] heights;
        int[,] surface;
        int[,] owner;
        int[,] ownFrom;
        readonly List<FixedPiece> fixedPieces = new List<FixedPiece>();
        Material[] materials;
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

        /// <summary>Se dispara al terminar Generate() (lo usa BrickFlowerGarden para regenerarse solo).</summary>
        public event Action Generated;
        /// <summary>Se dispara al terminar Clear().</summary>
        public event Action Cleared;

        /// <summary>¿Hay datos de la última generación en memoria? (se pierden al recompilar o reabrir la escena)</summary>
        public bool HasSurfaceData => plan != null && heights != null;
        public bool HasWater => waterMaterial != null;
        public int WaterLevelPlates => waterLevelPlates;

        public int GridWidth => gridWidth;
        public int GridDepth => gridDepth;

        public bool IsInside(int x, int z) => plan != null && plan.IsInside(x, z);
        public int HeightAt(int x, int z) => IsInside(x, z) ? heights[x, z] : 0;
        public int SurfaceAt(int x, int z) => IsInside(x, z) ? surface[x, z] : -1;
        public Vector3 TopOfCell(int x, int z) => new Vector3(x + 0.5f, HeightAt(x, z) * PLATE, z + 0.5f);
        public bool IsFullCell(int x, int z) => IsInside(x, z) && (owner == null || owner[x, z] < 0);

        /// <summary>Plan del contorno (se recalcula solo si cambian la forma, el catálogo o la semilla).</summary>
        public OutlinePlan GetPlan()
        {
            int h = ShapeHash();
            if (cachedPlan == null || h != cachedHash)
            {
                cachedPlan = BrickOutlinePlanner.Plan(rings, wedgeCatalog, seed);
                cachedHash = h;
            }
            return cachedPlan;
        }

        int ShapeHash()
        {
            unchecked
            {
                int h = 17 * 31 + seed;
                if (rings != null)
                    foreach (var r in rings)
                    {
                        if (r == null) continue;
                        h = h * 31 + (r.isHole ? 1 : 2);
                        if (r.points != null)
                            foreach (var p in r.points) h = h * 31 + (p.x * 73856093 ^ p.y * 19349663);
                    }
                if (wedgeCatalog != null)
                    foreach (var w in wedgeCatalog)
                    {
                        if (w == null) continue;
                        h = h * 31 + (w.enabled ? 1 : 0);
                        h = h * 31 + w.length * 1000 + w.backWidth * 100 + w.tipWidth;
                    }
                return h;
            }
        }

        /// <summary>Formas de ejemplo para probar.</summary>
        public static List<ShapeRing> CreatePreset(int index)
        {
            Vector2Int V(int x, int z) => new Vector2Int(x, z);
            switch (index)
            {
                case 1: // Hexágono a 63° con un hueco hexagonal
                    return new List<ShapeRing>
                    {
                        new ShapeRing(false, V(16, 0), V(48, 0), V(64, 32), V(48, 64), V(16, 64), V(0, 32)),
                        new ShapeRing(true, V(26, 24), V(38, 24), V(44, 36), V(38, 48), V(26, 48), V(20, 36)),
                    };
                case 2: // Isla irregular con una muesca y un hueco triangular
                    return new List<ShapeRing>
                    {
                        new ShapeRing(false, V(8, 0), V(40, 0), V(52, 12), V(56, 28), V(56, 40), V(44, 52),
                                      V(32, 52), V(28, 40), V(22, 52), V(8, 52), V(0, 36), V(0, 16)),
                        new ShapeRing(true, V(20, 14), V(32, 14), V(26, 26)),
                    };
                default: // Octágono a 45° con un hueco en rombo
                    return new List<ShapeRing>
                    {
                        new ShapeRing(false, V(16, 0), V(48, 0), V(64, 16), V(64, 48), V(48, 64), V(16, 64), V(0, 48), V(0, 16)),
                        new ShapeRing(true, V(32, 22), V(42, 32), V(32, 42), V(22, 32)),
                    };
            }
        }

        [ContextMenu("Generar")]
        public void Generate()
        {
            Clear();

            if (surfaces == null || surfaces.Length < 4)
            {
                Debug.LogError("BrickShapeTerrain: se necesitan al menos 4 superficies (Pasto, Camino, Arena, Lecho).", this);
                return;
            }
            if (heightMap != null && !heightMap.isReadable)
            {
                Debug.LogError("BrickShapeTerrain: activa Read/Write en el import del Height Map.", heightMap);
                return;
            }
            if (surfaceMap != null && !surfaceMap.isReadable)
            {
                Debug.LogError("BrickShapeTerrain: activa Read/Write en el import del Surface Map.", surfaceMap);
                return;
            }

            plan = GetPlan();
            if (!plan.Valid)
            {
                foreach (var e in plan.errors) Debug.LogError("BrickShapeTerrain: " + e, this);
                return;
            }
            if (plan.invalidEdges > 0 || plan.fallbackCells.Count > 0)
                Debug.LogWarning($"BrickShapeTerrain: {plan.invalidEdges} tramos sin wedge válida y " +
                                 $"{plan.fallbackCells.Count} celdas que quedan como escalón (en rojo en la Scene view).", this);

            gridWidth = plan.width;
            gridDepth = plan.depth;

            var rng = new System.Random(seed);
            BuildHeights(rng);
            BuildSurfaces(rng);
            BuildMaterials(rng);

            owner = new int[gridWidth, gridDepth];
            ownFrom = new int[gridWidth, gridDepth];
            for (int x = 0; x < gridWidth; x++)
                for (int z = 0; z < gridDepth; z++)
                    owner[x, z] = -1;
            fixedPieces.Clear();

            PlaceOutlinePieces();
            PlaceCornerPieces(rng);

            int ncx = Mathf.CeilToInt(gridWidth / (float)chunkSize);
            int ncz = Mathf.CeilToInt(gridDepth / (float)chunkSize);
            var chunks = new BrickMeshBuilder[ncx, ncz];
            for (int i = 0; i < ncx; i++)
                for (int j = 0; j < ncz; j++)
                    chunks[i, j] = new BrickMeshBuilder();

            // 1) Celdas visibles que no son de piezas fijas, agrupadas por (capa, superficie, ¿arriba?)
            var groups = new Dictionary<(int y, int s, bool top), List<Vector2Int>>();
            var roundCells = new List<(Vector2Int cell, int corner)>();

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridDepth; z++)
                {
                    if (!plan.inside[x, z]) continue;
                    bool owned = owner[x, z] >= 0;
                    if (owned && ownFrom[x, z] == 0) continue;

                    int h = heights[x, z];
                    int low = Mathf.Min(h - 1, MinNeighborHeight(x, z));
                    int roundCorner = -1;

                    if (owned)
                    {
                        low = Mathf.Min(low, ownFrom[x, z] - 1);
                    }
                    else if (h >= 2)
                    {
                        int corner = PickConvexCorner(x, z, rng);
                        if (corner >= 0 && rng.NextDouble() < Def(surface[x, z]).roundCornerChance)
                        {
                            roundCorner = corner;
                            low = Mathf.Min(low, h - 2);
                        }
                    }
                    low = Mathf.Max(0, low);

                    for (int y = low; y < h; y++)
                    {
                        if (owned && y >= ownFrom[x, z]) break;
                        bool top = y == h - 1;
                        if (top && roundCorner >= 0)
                        {
                            roundCells.Add((new Vector2Int(x, z), roundCorner));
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

            // 2) Plates rectangulares + piezas fijas
            foreach (var kv in groups)
            {
                var (y, s, top) = kv.Key;
                var rects = BrickPacker.Pack(kv.Value, pieceSizes, pieceSkipChance, rng);
                foreach (var r in rects) AddBrick(chunks, r, y, s, top, rng);
            }
            foreach (var (cell, corner) in roundCells) AddRoundTile(chunks, cell, corner, rng);
            foreach (var p in fixedPieces) AddFixedPiece(chunks, p, rng);

            // 3) GameObjects por chunk
            var root = new GameObject(ROOT_NAME).transform;
            root.SetParent(transform, false);

            for (int i = 0; i < ncx; i++)
            {
                for (int j = 0; j < ncz; j++)
                {
                    var mesh = chunks[i, j].ToMesh($"BrickShapeChunk_{i}_{j}", out var keys);
                    // El collider se calcula por celdas, pero las piezas se dibujan en el chunk de su esquina:
                    // un chunk puede quedar sin malla visible y aun así necesitar collider (p. ej. la esquina
                    // del fondo cuando una pieza grande del chunk vecino la cubre). Por eso no se salta el chunk
                    // solo porque no tenga malla visible.
                    Mesh col = generateColliders ? BuildColliderMesh(i, j) : null;
                    if (mesh == null && col == null) continue;

                    var go = new GameObject($"Chunk_{i}_{j}");
                    go.transform.SetParent(root, false);

                    if (mesh != null)
                    {
                        Track(mesh);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mats = new Material[keys.Count];
                        for (int k = 0; k < keys.Count; k++) mats[k] = materials[keys[k]];
                        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
                    }

                    if (col != null)
                    {
                        Track(col);
                        go.AddComponent<MeshCollider>().sharedMesh = col;
                    }
                    go.isStatic = true;
                }
            }

            if (waterMaterial != null) CreateWater(root);
            Generated?.Invoke();
        }

        [ContextMenu("Limpiar")]
        public void Clear()
        {
            var root = transform.Find(ROOT_NAME);
            if (root != null) DestroyObj(root.gameObject);
            foreach (var o in generatedAssets)
                if (o != null) DestroyObj(o);
            generatedAssets.Clear();
            Cleared?.Invoke();
        }

        // ------------------------------------------------------------------
        // Altura y superficies
        // ------------------------------------------------------------------

        void BuildHeights(System.Random rng)
        {
            heights = new int[gridWidth, gridDepth];
            float ox = rng.Next(-10000, 10000);
            float oz = rng.Next(-10000, 10000);

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridDepth; z++)
                {
                    float v;
                    if (heightMap != null)
                    {
                        v = heightMap.GetPixelBilinear((x + 0.5f) / gridWidth, (z + 0.5f) / gridDepth).grayscale;
                    }
                    else
                    {
                        v = Fbm(x * noiseScale + ox, z * noiseScale + oz);
                        v = Mathf.Clamp01((v - 0.5f) * heightContrast + 0.5f);
                    }

                    float jitter = (Mathf.PerlinNoise(x * 0.25f + oz, z * 0.25f + ox) - 0.5f)
                                   * 2f * stepJitter * heightStepPlates;
                    int h = Mathf.FloorToInt((v * maxHeightPlates + jitter) / heightStepPlates) * heightStepPlates;
                    heights[x, z] = plan.inside[x, z] ? Mathf.Max(minHeightPlates, h) : 0;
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
            surface = new int[gridWidth, gridDepth];
            float px = rng.Next(-10000, 10000);
            float pz = rng.Next(-10000, 10000);

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridDepth; z++)
                {
                    if (!plan.inside[x, z]) { surface[x, z] = -1; continue; }

                    if (surfaceMap != null)
                    {
                        surface[x, z] = NearestSurface(
                            surfaceMap.GetPixelBilinear((x + 0.5f) / gridWidth, (z + 0.5f) / gridDepth));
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

            for (int x = 0; x < gridWidth; x++)
                for (int z = 0; z < gridDepth; z++)
                    if (plan.inside[x, z] && surface[x, z] == (int)SurfaceType.WaterBed)
                        heights[x, z] = Mathf.Max(minHeightPlates, heights[x, z] - waterBedDepth);
        }

        bool NearWater(int x, int z)
        {
            for (int dx = -beachWidth; dx <= beachWidth; dx++)
            {
                for (int dz = -beachWidth; dz <= beachWidth; dz++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (!IsInside(nx, nz)) continue;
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
        // Piezas fijas: wedges del contorno y cut corners
        // ------------------------------------------------------------------

        void PlaceOutlinePieces()
        {
            var counts = new int[surfaces.Length];
            foreach (var piece in plan.pieces)
            {
                if (piece.removed || piece.cells.Count == 0) continue;

                float sum = 0f;
                Array.Clear(counts, 0, counts.Length);
                foreach (var c in piece.cells)
                {
                    sum += heights[c.x, c.y];
                    counts[Mathf.Clamp(surface[c.x, c.y], 0, counts.Length - 1)]++;
                }

                // La wedge se repite igual en todas las capas: su zona se nivela a una sola altura
                int h = Mathf.RoundToInt(sum / piece.cells.Count / heightStepPlates) * heightStepPlates;
                h = Mathf.Max(minHeightPlates, h);
                int s = 0;
                for (int i = 1; i < counts.Length; i++) if (counts[i] > counts[s]) s = i;

                int id = fixedPieces.Count;
                foreach (var c in piece.cells)
                {
                    heights[c.x, c.y] = h;
                    surface[c.x, c.y] = s;
                    owner[c.x, c.y] = id;
                    ownFrom[c.x, c.y] = 0;
                }

                fixedPieces.Add(new FixedPiece
                {
                    poly = piece.poly,
                    cell = piece.cells[0],
                    from = 0,
                    to = h,
                    tile = piece.tile,
                    jitter = false,
                });
            }
        }

        void PlaceCornerPieces(System.Random rng)
        {
            if (diagonalCornerChance <= 0f || cornerCatalog == null) return;

            var defs = new List<CornerDef>();
            foreach (var c in cornerCatalog)
                if (c != null && c.enabled && c.size >= 2) defs.Add(c);
            if (defs.Count == 0) return;

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridDepth; z++)
                {
                    if (!plan.inside[x, z] || owner[x, z] >= 0 || heights[x, z] < 2) continue;
                    int corner = PickConvexCorner(x, z, rng);
                    if (corner < 0 || rng.NextDouble() >= diagonalCornerChance) continue;

                    for (int i = defs.Count - 1; i > 0; i--)
                    {
                        int j = rng.Next(i + 1);
                        (defs[i], defs[j]) = (defs[j], defs[i]);
                    }
                    foreach (var def in defs)
                        if (TryPlaceCorner(x, z, corner, def)) break;
                }
            }
        }

        bool TryPlaceCorner(int x, int z, int corner, CornerDef def)
        {
            int h = heights[x, z];
            int sx = (corner == 1 || corner == 2) ? -1 : 1;
            int sz = (corner == 2 || corner == 3) ? -1 : 1;
            int n = def.size, a = Mathf.Clamp(def.cutLegs, 1, n);

            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int cx = x + i * sx, cz = z + j * sz;
                    if (!IsInside(cx, cz) || owner[cx, cz] >= 0 || heights[cx, cz] != h) return false;
                }

            int from = Mathf.Max(0, h - diagonalMaxLayers);
            for (int j = 0; j < a; j++)
            {
                int nh = HeightAt(x - sx, z + j * sz);
                if (nh >= h) return false;
                from = Mathf.Max(from, nh);
            }
            for (int i = 0; i < a; i++)
            {
                int nh = HeightAt(x + i * sx, z - sz);
                if (nh >= h) return false;
                from = Mathf.Max(from, nh);
            }

            int x0 = sx > 0 ? x : x - n + 1;
            int z0 = sz > 0 ? z : z - n + 1;
            var cornerPt = new Vector2(sx > 0 ? x : x + 1, sz > 0 ? z : z + 1);
            var cut = HalfPlane.Through(cornerPt + new Vector2(sx * a, 0f), new Vector2(sx, sz));
            var poly = Poly2D.Clean(Poly2D.Clip(Poly2D.Rect(x0, z0, n, n), cut));

            int id = fixedPieces.Count;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    owner[x + i * sx, z + j * sz] = id;
                    ownFrom[x + i * sx, z + j * sz] = from;
                }

            fixedPieces.Add(new FixedPiece
            {
                poly = poly,
                cell = new Vector2Int(x + (n - 1) * sx, z + (n - 1) * sz),
                from = from,
                to = h,
                tile = false,
                jitter = true,
            });
            return true;
        }

        void AddFixedPiece(BrickMeshBuilder[,] chunks, FixedPiece p, System.Random rng)
        {
            var b = chunks[p.cell.x / chunkSize, p.cell.y / chunkSize];
            var c2 = Poly2D.BoundsCenter(p.poly);

            var local = new List<Vector2>(p.poly.Count);
            foreach (var v in p.poly) local.Add(v - c2);
            Poly2D.MakeCCW(local);
            var shrunk = gap > 0f ? Poly2D.Inset(local, gap * 0.5f) : null;
            var shape = shrunk ?? local;

            for (int y = p.from; y < p.to; y++)
            {
                int s = LayerSurface(p.cell.x, p.cell.y, y);
                int key = s * colorVariants + rng.Next(colorVariants);
                var offset = p.jitter ? Jitter(rng) : Vector3.zero;
                var m = Matrix4x4.Translate(new Vector3(c2.x, y * PLATE, c2.y) + offset);
                b.AddPrism(m, shape, PLATE, bevel, key);

                bool topLayer = y == p.to - 1;
                if (!topLayer || p.tile || !studs || rng.NextDouble() >= Def(s).studChance) continue;

                Vector2 mn = local[0], mx = local[0];
                foreach (var v in local) { mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v); }
                for (float sxp = Mathf.Floor(mn.x + c2.x) + 0.5f; sxp < mx.x + c2.x; sxp += 1f)
                {
                    for (float szp = Mathf.Floor(mn.y + c2.y) + 0.5f; szp < mx.y + c2.y; szp += 1f)
                    {
                        var q = new Vector2(sxp, szp) - c2;
                        if (Poly2D.InsideDistance(local, q) < STUD_RADIUS + STUD_MARGIN) continue;
                        b.AddStud(m * Matrix4x4.Translate(new Vector3(q.x, PLATE, q.y)),
                                  STUD_RADIUS, STUD_HEIGHT, STUD_BEVEL, studSegments, key);
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Piezas rectangulares y redondeadas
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

        /// <summary>Tapa por celda (con la forma real en el borde) + paredes donde hay desnivel o vacío.</summary>
        Mesh BuildColliderMesh(int ci, int cj)
        {
            var b = new BrickMeshBuilder();
            int x0 = ci * chunkSize, z0 = cj * chunkSize;
            int x1 = Mathf.Min(gridWidth, x0 + chunkSize), z1 = Mathf.Min(gridDepth, z0 + chunkSize);

            for (int x = x0; x < x1; x++)
            {
                for (int z = z0; z < z1; z++)
                {
                    if (!plan.inside[x, z]) continue;
                    int h = heights[x, z];
                    float top = h * PLATE;

                    var poly = plan.CellShape(x, z);
                    int n = poly.Count;
                    if (n < 3) continue;

                    var pts = new Vector3[n];
                    for (int k = 0; k < n; k++) pts[k] = new Vector3(poly[k].x, top, poly[k].y);
                    b.AddPolygonRaw(pts, Vector3.up, 0);

                    for (int k = 0; k < n; k++)
                    {
                        Vector2 a = poly[k], c = poly[(k + 1) % n];
                        int side = EdgeSide(x, z, a, c);
                        int nh = side >= 0 ? HeightAt(x + Dirs[side].x, z + Dirs[side].y) : 0;
                        if (nh >= h) continue;

                        float bottom = nh * PLATE;
                        Vector2 e = (c - a).normalized;
                        var nrm = new Vector3(e.y, 0f, -e.x);
                        b.AddQuadRaw(new Vector3(a.x, bottom, a.y), new Vector3(a.x, top, a.y),
                                     new Vector3(c.x, top, c.y), new Vector3(c.x, bottom, c.y), nrm, 0);
                    }
                }
            }
            return b.ToMesh($"BrickShapeCollider_{ci}_{cj}", out _);
        }

        static int EdgeSide(int x, int z, Vector2 a, Vector2 b)
        {
            const float e = 1e-3f;
            if (Mathf.Abs(a.x - x) < e && Mathf.Abs(b.x - x) < e) return 0;
            if (Mathf.Abs(a.x - (x + 1)) < e && Mathf.Abs(b.x - (x + 1)) < e) return 1;
            if (Mathf.Abs(a.y - z) < e && Mathf.Abs(b.y - z) < e) return 2;
            if (Mathf.Abs(a.y - (z + 1)) < e && Mathf.Abs(b.y - (z + 1)) < e) return 3;
            return -1;
        }

        /// <summary>Agua solo sobre las celdas de lecho (no tapa los huecos).</summary>
        void CreateWater(Transform root)
        {
            float y = (waterLevelPlates + 0.6f) * PLATE;
            var builder = new BrickMeshBuilder();
            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridDepth; z++)
                {
                    if (!plan.inside[x, z] || heights[x, z] > waterLevelPlates) continue;
                    var poly = plan.CellShape(x, z);
                    if (poly.Count < 3) continue;
                    var pts = new Vector3[poly.Count];
                    for (int k = 0; k < poly.Count; k++) pts[k] = new Vector3(poly[k].x, y, poly[k].y);
                    builder.AddPolygonRaw(pts, Vector3.up, 0);
                }
            }
            var mesh = builder.ToMesh("BrickShapeWater", out _);
            if (mesh == null) return;
            Track(mesh);

            var go = new GameObject("Water");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = waterMaterial;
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

