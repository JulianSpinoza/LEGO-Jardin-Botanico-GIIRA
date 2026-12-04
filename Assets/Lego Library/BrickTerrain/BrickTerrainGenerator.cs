using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    public enum SurfaceType { Grass = 0, Path = 1, Sand = 2, WaterBed = 3 }

    /// <summary>Inclinación de un lado del terreno. Solo ángulos que existen en wedge plates reales.</summary>
    public enum SideSlope
    {
        [InspectorName("Recto")] Straight = 0,
        [InspectorName("45° (1:1)")] Deg45 = 1,
        [InspectorName("63° (1:2)")] Deg63 = 2,
        [InspectorName("72° (1:3)")] Deg72 = 3,
        [InspectorName("76° (1:4)")] Deg76 = 4,
        [InspectorName("80° (1:6)")] Deg80 = 6,
    }

    public enum SideDirection
    {
        [InspectorName("Se cierra hacia el fondo")] Inward = 0,
        [InspectorName("Se abre hacia el fondo")] Outward = 1,
    }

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
    /// Wedge plate real con forma de trapecio rectángulo: un lado recto de largo Length,
    /// un extremo de ancho Back Width y la punta de ancho Tip Width. Pendiente = Length / (Back - Tip).
    /// </summary>
    [Serializable]
    public class WedgeDef
    {
        public bool enabled = true;
        public string name;
        [Tooltip("Números de pieza (versión y su espejo).")]
        public string partNumbers;
        [Min(1)] public int length = 4;
        [Min(1)] public int backWidth = 2;
        [Min(0)] public int tipWidth = 1;
        [Tooltip("Es un tile (sin studs).")]
        public bool isTile;

        public WedgeDef() { }

        public WedgeDef(string name, string parts, int length, int back, int tip, bool tile = false)
        {
            this.name = name;
            partNumbers = parts;
            this.length = length;
            backWidth = back;
            tipWidth = tip;
            isTile = tile;
        }

        /// <summary>k de la pendiente 1:k, o -1 si no es entera.</summary>
        public int SlopeK
        {
            get
            {
                int taper = backWidth - tipWidth;
                if (taper <= 0 || length % taper != 0) return -1;
                return length / taper;
            }
        }
    }

    /// <summary>Wedge plate "cut corner": cuadrado NxN con una esquina cortada a 45°.</summary>
    [Serializable]
    public class CornerDef
    {
        public bool enabled = true;
        public string name;
        public string partNumber;
        [Min(2)] public int size = 2;
        [Min(1), Tooltip("Largo (en studs) de cada cateto del triángulo que se corta.")]
        public int cutLegs = 1;

        public CornerDef() { }

        public CornerDef(string name, string part, int size, int legs)
        {
            this.name = name;
            partNumber = part;
            this.size = size;
            cutLegs = legs;
        }
    }

    /// <summary>
    /// Genera un terreno hecho de plates/tiles estilo LEGO a partir de un heightmap (o ruido).
    /// Unidades: 1 stud = 1 unidad de Unity, 1 plate = 0.4.
    /// Los lados inclinados y las esquinas diagonales usan solo formas de piezas LEGO reales (catálogo editable).
    /// </summary>
    public class BrickTerrainGenerator : MonoBehaviour, IBrickSurface
    {
        public const float STUD = 1f;     // 8 mm
        public const float PLATE = 0.4f;  // 3.2 mm
        const string ROOT_NAME = "__BrickTerrain_Generated";

        // Medidas reales de un stud escaladas (4.8 mm de diámetro, 1.7 mm de alto)
        const float STUD_RADIUS = 0.3f;
        const float STUD_HEIGHT = 0.2125f;
        const float STUD_BEVEL = 0.03f;
        const float STUD_MARGIN = 0.05f; // distancia mínima del stud a un borde inclinado

        [Header("Tamaño (en studs)")]
        [Min(1), Tooltip("Ancho del borde frontal (Z = 0).")]
        public int width = 64;
        [Min(1)] public int depth = 64;
        [Min(4)] public int chunkSize = 16;
        public int seed = 1234;

        [Header("Forma del terreno (lados X- y X+)")]
        public SideSlope leftSlope = SideSlope.Straight;
        public SideDirection leftDirection = SideDirection.Inward;
        public SideSlope rightSlope = SideSlope.Deg76;
        public SideDirection rightDirection = SideDirection.Inward;
        [Min(0), Tooltip("Cuántas filas (en Z) son inclinadas. 0 = todo el largo. El resto del lado sigue recto.")]
        public int slantLength = 0;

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

        [Header("Piezas rectangulares")]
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

        [Header("Wedge plates (lados inclinados)")]
        [Tooltip("Solo se usan piezas cuya pendiente coincide con la del lado. Puedes desactivar o agregar piezas.")]
        public WedgeDef[] wedgeCatalog =
        {
            new WedgeDef("Tile 2x2 triangular 45°",   "35787",         2, 2, 0, true),
            new WedgeDef("Wedge plate 2x2 63°",       "24299 / 24307", 2, 2, 1),
            new WedgeDef("Wedge plate 4x2 63°",       "65426 / 65429", 4, 2, 0),
            new WedgeDef("Wedge plate 6x4 63°",       "48205 / 48208", 6, 4, 1),
            new WedgeDef("Wedge plate 3x2 72°",       "43722 / 43723", 3, 2, 1),
            new WedgeDef("Wedge plate 6x3 72°",       "54383 / 54384", 6, 3, 1),
            new WedgeDef("Wedge plate 4x2 76°",       "41769 / 41770", 4, 2, 1),
            new WedgeDef("Wedge plate 8x3 76°",       "3544 / 3545",   8, 3, 1),
            new WedgeDef("Wedge plate 6x2 80°",       "78443 / 78444", 6, 2, 1),
            new WedgeDef("Wedge plate 12x3 80°",      "47397 / 47398", 12, 3, 1),
        };

        [Header("Esquinas diagonales (cut corner)")]
        [Range(0f, 1f), Tooltip("Probabilidad de poner una wedge plate de esquina cortada en una esquina convexa de un escalón.")]
        public float diagonalCornerChance = 0.6f;
        [Min(1), Tooltip("Máximo de plates que se cortan en diagonal hacia abajo en esa esquina.")]
        public int diagonalMaxLayers = 6;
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
        [Range(0f, 2f), Tooltip("Grados de rotación aleatoria por pieza rectangular.")]
        public float rotationJitter = 0.4f;

        [Header("Otros")]
        public bool generateColliders = true;
        public bool generateOnStart = false;

        [SerializeField, HideInInspector]
        List<UnityEngine.Object> generatedAssets = new List<UnityEngine.Object>();

        // --- Pieza con forma fija (wedge o cut corner), repetida en las capas [from, to) ---
        class FixedPiece
        {
            public List<Vector2> poly;   // coordenadas de la grilla (X, Z)
            public Vector2Int cell;     // celda representativa (superficie y chunk)
            public int from, to;
            public bool tile;
            public bool jitter;
        }

        class EdgePlan
        {
            public List<Vector2> poly;
            public RectInt footprint;
            public bool tile;
        }

        // --- Estado de la última generación ---
        int gridWidth;
        int[,] heights;
        int[,] surface;
        bool[,] inside;
        int[,] owner;     // índice en fixedPieces, -1 si nadie
        int[,] ownFrom;   // desde qué capa la celda pertenece a la pieza fija
        readonly List<FixedPiece> fixedPieces = new List<FixedPiece>();
        readonly List<EdgePlan> edgePlans = new List<EdgePlan>();
        Material[] materials; // índice = superficie * colorVariants + variante

        // Contorno: x del lado izquierdo/derecho en función de z
        float bL, bR, kL, kR, sL, sR;
        int dirL, dirR; // +1 = el lado avanza hacia la derecha al subir en Z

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
        public bool HasSurfaceData => heights != null;
        public bool HasWater => waterMaterial != null;
        public int WaterLevelPlates => waterLevelPlates;
        public int GridDepth => depth;

        /// <summary>Ancho real de la grilla (puede ser mayor que width si un lado se abre hacia afuera).</summary>
        public int GridWidth => gridWidth > 0 ? gridWidth : width;

        /// <summary>¿La celda pertenece al terreno?</summary>
        public bool IsInside(int x, int z)
        {
            if (inside == null || x < 0 || z < 0 || x >= inside.GetLength(0) || z >= inside.GetLength(1)) return false;
            return inside[x, z];
        }

        /// <summary>Altura en plates de una columna (0 fuera del terreno).</summary>
        public int HeightAt(int x, int z) => IsInside(x, z) ? heights[x, z] : 0;

        /// <summary>Superficie de una columna (-1 fuera del terreno).</summary>
        public int SurfaceAt(int x, int z) => IsInside(x, z) ? surface[x, z] : -1;

        /// <summary>Posición local de la parte superior de una celda (útil para colocar decoración).</summary>
        public Vector3 TopOfCell(int x, int z) => new Vector3(x + 0.5f, HeightAt(x, z) * PLATE, z + 0.5f);

        /// <summary>¿La celda está cubierta por una plate rectangular (no por una wedge ni un cut corner)?</summary>
        public bool IsFullCell(int x, int z) => IsInside(x, z) && (owner == null || owner[x, z] < 0);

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
            if (!BuildOutline(rng)) return;
            BuildHeights(rng);
            BuildSurfaces(rng);
            BuildMaterials(rng);

            owner = new int[gridWidth, depth];
            ownFrom = new int[gridWidth, depth];
            for (int x = 0; x < gridWidth; x++)
                for (int z = 0; z < depth; z++)
                    owner[x, z] = -1;
            fixedPieces.Clear();

            if (!PlaceEdgeWedges()) return;
            PlaceCornerPieces(rng);

            int ncx = Mathf.CeilToInt(gridWidth / (float)chunkSize);
            int ncz = Mathf.CeilToInt(depth / (float)chunkSize);
            var chunks = new BrickMeshBuilder[ncx, ncz];
            for (int i = 0; i < ncx; i++)
                for (int j = 0; j < ncz; j++)
                    chunks[i, j] = new BrickMeshBuilder();

            // 1) Agrupar las celdas visibles (que no son de piezas fijas) por (capa, superficie, ¿capa superior?)
            var groups = new Dictionary<(int y, int s, bool top), List<Vector2Int>>();
            var roundCells = new List<(Vector2Int cell, int corner)>();

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    if (!inside[x, z]) continue;
                    bool owned = owner[x, z] >= 0;
                    if (owned && ownFrom[x, z] == 0) continue; // toda la columna es de una wedge

                    int h = heights[x, z];
                    int low = Mathf.Min(h - 1, MinNeighborHeight(x, z));
                    int roundCorner = -1;

                    if (owned)
                    {
                        low = Mathf.Min(low, ownFrom[x, z] - 1); // que se vea la plate bajo el corte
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

            // 2) Empaquetar en plates rectangulares + piezas fijas
            foreach (var kv in groups)
            {
                var (y, s, top) = kv.Key;
                var rects = BrickPacker.Pack(kv.Value, pieceSizes, pieceSkipChance, rng);
                foreach (var r in rects) AddBrick(chunks, r, y, s, top, rng);
            }
            foreach (var (cell, corner) in roundCells) AddRoundTile(chunks, cell, corner, rng);
            foreach (var p in fixedPieces) AddFixedPiece(chunks, p, rng);

            // 3) Crear los GameObjects por chunk
            var root = new GameObject(ROOT_NAME).transform;
            root.SetParent(transform, false);

            for (int i = 0; i < ncx; i++)
            {
                for (int j = 0; j < ncz; j++)
                {
                    var mesh = chunks[i, j].ToMesh($"BrickChunk_{i}_{j}", out var keys);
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
        // Contorno: lados rectos o hechos con cadenas de wedge plates reales
        // ------------------------------------------------------------------

        bool BuildOutline(System.Random rng)
        {
            edgePlans.Clear();
            int lim = slantLength > 0 ? Mathf.Min(slantLength, depth) : depth;

            var chainL = PlanChain((int)leftSlope, lim, "izquierdo", rng);
            var chainR = PlanChain((int)rightSlope, lim, "derecho", rng);

            kL = chainL != null ? (int)leftSlope : 0;
            kR = chainR != null ? (int)rightSlope : 0;
            dirL = leftDirection == SideDirection.Inward ? 1 : -1;
            dirR = rightDirection == SideDirection.Inward ? -1 : 1;
            sL = Sum(chainL);
            sR = Sum(chainR);

            float shiftL = kL > 0 ? sL / kL : 0f;
            float shiftR = kR > 0 ? sR / kR : 0f;
            bL = dirL < 0 ? shiftL : 0f;
            bR = bL + width;

            float farL = EdgeX(true, depth), farR = EdgeX(false, depth);
            if (farR - farL < 1f)
            {
                Debug.LogError($"BrickTerrain: el borde del fondo queda de {farR - farL:0.#} studs. " +
                               "Usa un ángulo más empinado, menos Slant Length o más Width.", this);
                return false;
            }
            gridWidth = Mathf.CeilToInt(Mathf.Max(bR, farR) - 1e-4f);

            // Planear la posición de cada wedge a lo largo de cada lado
            PlaceChain(chainL, true);
            PlaceChain(chainR, false);

            inside = new bool[gridWidth, depth];
            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    var poly = CellPolygon(x, z);
                    inside[x, z] = poly.Count >= 3 && Poly2D.Area(poly) > 1e-3f;
                }
            }
            return true;
        }

        static int Sum(List<WedgeDef> chain)
        {
            int s = 0;
            if (chain != null) foreach (var w in chain) s += w.length;
            return s;
        }

        /// <summary>Elige wedges de la pendiente pedida que sumen el largo más cercano posible a 'length'.</summary>
        List<WedgeDef> PlanChain(int k, int length, string side, System.Random rng)
        {
            if (k <= 0) return null;

            var family = new List<WedgeDef>();
            if (wedgeCatalog != null)
                foreach (var w in wedgeCatalog)
                    if (w != null && w.enabled && w.SlopeK == k) family.Add(w);

            if (family.Count == 0)
            {
                Debug.LogWarning($"BrickTerrain: no hay wedges activas con pendiente 1:{k}; el lado {side} queda recto.", this);
                return null;
            }

            var chain = new List<WedgeDef>();
            int remaining = length;
            var fit = new List<WedgeDef>();
            while (true)
            {
                fit.Clear();
                foreach (var w in family) if (w.length <= remaining) fit.Add(w);
                if (fit.Count == 0) break;
                var pick = fit[rng.Next(fit.Count)];
                chain.Add(pick);
                remaining -= pick.length;
            }

            if (chain.Count == 0)
            {
                Debug.LogWarning($"BrickTerrain: el lado {side} es muy corto para las wedges 1:{k}; queda recto.", this);
                return null;
            }
            if (remaining > 0)
                Debug.Log($"BrickTerrain: el lado {side} es inclinado en {length - remaining} filas y recto en las " +
                          $"últimas {remaining} (las wedges 1:{k} no suman exacto {length}).", this);
            return chain;
        }

        /// <summary>X del lado izquierdo (left = true) o derecho a la altura z.</summary>
        float EdgeX(bool left, float z)
        {
            if (left)
            {
                if (kL <= 0) return bL;
                return bL + dirL * Mathf.Min(z, sL) / kL;
            }
            if (kR <= 0) return bR;
            return bR + dirR * Mathf.Min(z, sR) / kR;
        }

        void PlaceChain(List<WedgeDef> chain, bool left)
        {
            if (chain == null) return;
            int z0 = 0;
            foreach (var w in chain)
            {
                int L = w.length, W = w.backWidth, T = w.tipWidth;
                // Forma canónica: lado recto en x = 0, extremo ancho en z = 0, punta en z = L
                var canon = new List<Vector2>
                {
                    new Vector2(0, 0), new Vector2(W, 0), new Vector2(T, L), new Vector2(0, L)
                };

                int dir = left ? dirL : dirR;
                bool inward = left ? dir > 0 : dir < 0;
                // El extremo ancho va donde el lado está más afuera
                float zWide = inward ? z0 : z0 + L;
                float xWide = EdgeX(left, zWide);

                var poly = new List<Vector2>(4);
                foreach (var c in canon)
                {
                    float pz = inward ? z0 + c.y : z0 + L - c.y;
                    float px = left ? xWide + W - c.x : xWide - W + c.x;
                    poly.Add(new Vector2(px, pz));
                }

                float minX = left ? xWide : xWide - W;
                edgePlans.Add(new EdgePlan
                {
                    poly = poly,
                    footprint = new RectInt(Mathf.RoundToInt(minX), z0, W, L),
                    tile = w.isTile,
                });
                z0 += L;
            }
        }

        /// <summary>Forma de la celda recortada por el contorno.</summary>
        List<Vector2> CellPolygon(int x, int z)
        {
            var poly = Poly2D.Rect(x, z, 1, 1);
            poly = Poly2D.Clip(poly, SideCut(true, z));
            if (poly.Count >= 3) poly = Poly2D.Clip(poly, SideCut(false, z));
            return poly;
        }

        /// <summary>Semiplano del lado para la fila z (inclinado en el tramo con wedges, recto después).</summary>
        HalfPlane SideCut(bool left, int z)
        {
            float x0 = EdgeX(left, z), x1 = EdgeX(left, z + 1);
            var a = new Vector2(x0, z);
            var e = new Vector2(x1 - x0, 1f);
            // Normal hacia adentro: a la derecha del borde izquierdo, a la izquierda del derecho
            var n = left ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x);
            return HalfPlane.Through(a, n);
        }

        // ------------------------------------------------------------------
        // Altura y superficies
        // ------------------------------------------------------------------

        void BuildHeights(System.Random rng)
        {
            heights = new int[gridWidth, depth];
            float ox = rng.Next(-10000, 10000);
            float oz = rng.Next(-10000, 10000);

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    float v;
                    if (heightMap != null)
                    {
                        v = heightMap.GetPixelBilinear((x + 0.5f) / gridWidth, (z + 0.5f) / depth).grayscale;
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
                    heights[x, z] = inside[x, z] ? Mathf.Max(minHeightPlates, h) : 0;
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
            surface = new int[gridWidth, depth];
            float px = rng.Next(-10000, 10000);
            float pz = rng.Next(-10000, 10000);

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < depth; z++)
                {
                    if (!inside[x, z]) { surface[x, z] = -1; continue; }

                    if (surfaceMap != null)
                    {
                        surface[x, z] = NearestSurface(
                            surfaceMap.GetPixelBilinear((x + 0.5f) / gridWidth, (z + 0.5f) / depth));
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
            for (int x = 0; x < gridWidth; x++)
                for (int z = 0; z < depth; z++)
                    if (inside[x, z] && surface[x, z] == (int)SurfaceType.WaterBed)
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
        // Piezas fijas: wedges del contorno y cut corners
        // ------------------------------------------------------------------

        /// <summary>
        /// Cada wedge del contorno ocupa una pila de celdas. Se nivela esa zona a una sola altura
        /// para que la pieza se repita igual en todas las capas (como al construir de verdad).
        /// </summary>
        bool PlaceEdgeWedges()
        {
            var cells = new List<Vector2Int>();
            var counts = new int[surfaces.Length];

            foreach (var plan in edgePlans)
            {
                cells.Clear();
                var f = plan.footprint;
                for (int x = f.xMin; x < f.xMax; x++)
                    for (int z = f.yMin; z < f.yMax; z++)
                        if (IsInside(x, z)) cells.Add(new Vector2Int(x, z));
                if (cells.Count == 0) continue;

                float sum = 0f;
                Array.Clear(counts, 0, counts.Length);
                foreach (var c in cells)
                {
                    if (owner[c.x, c.y] >= 0)
                    {
                        Debug.LogError("BrickTerrain: las wedges de los dos lados se cruzan. " +
                                       "Aumenta Width o usa un ángulo más empinado.", this);
                        return false;
                    }
                    sum += heights[c.x, c.y];
                    counts[Mathf.Clamp(surface[c.x, c.y], 0, counts.Length - 1)]++;
                }

                int h = Mathf.RoundToInt(sum / cells.Count / heightStepPlates) * heightStepPlates;
                h = Mathf.Max(minHeightPlates, h);
                int s = 0;
                for (int i = 1; i < counts.Length; i++) if (counts[i] > counts[s]) s = i;

                int id = fixedPieces.Count;
                foreach (var c in cells)
                {
                    heights[c.x, c.y] = h;
                    surface[c.x, c.y] = s;
                    owner[c.x, c.y] = id;
                    ownFrom[c.x, c.y] = 0;
                }

                fixedPieces.Add(new FixedPiece
                {
                    poly = plan.poly,
                    cell = cells[0],
                    from = 0,
                    to = h,
                    tile = plan.tile,
                    jitter = false,
                });
            }
            return true;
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
                for (int z = 0; z < depth; z++)
                {
                    if (!inside[x, z] || owner[x, z] >= 0 || heights[x, z] < 2) continue;
                    int corner = PickConvexCorner(x, z, rng);
                    if (corner < 0 || rng.NextDouble() >= diagonalCornerChance) continue;

                    // Probar tamaños en orden aleatorio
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
            int sx = (corner == 1 || corner == 2) ? -1 : 1; // hacia adentro del bloque
            int sz = (corner == 2 || corner == 3) ? -1 : 1;
            int n = def.size, a = Mathf.Clamp(def.cutLegs, 1, n);

            // El bloque NxN debe estar libre y a la misma altura
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    int cx = x + i * sx, cz = z + j * sz;
                    if (!IsInside(cx, cz) || owner[cx, cz] >= 0 || heights[cx, cz] != h) return false;
                }

            // Los dos lados que toca el corte deben estar expuestos (vecinos más bajos)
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
            var corner2 = new Vector2(sx > 0 ? x : x + 1, sz > 0 ? z : z + 1);
            var cut = HalfPlane.Through(corner2 + new Vector2(sx * a, 0f), new Vector2(sx, sz));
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

                // Studs donde caben completos dentro de la pieza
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

        /// <summary>
        /// Malla de colisión simple: tapa plana por celda (recortada por el contorno) + paredes donde hay desnivel.
        /// Los cut corners de los escalones se ignoran (diferencia pequeña).
        /// </summary>
        Mesh BuildColliderMesh(int ci, int cj)
        {
            var b = new BrickMeshBuilder();
            int x0 = ci * chunkSize, z0 = cj * chunkSize;
            int x1 = Mathf.Min(gridWidth, x0 + chunkSize), z1 = Mathf.Min(depth, z0 + chunkSize);

            for (int x = x0; x < x1; x++)
            {
                for (int z = z0; z < z1; z++)
                {
                    if (!inside[x, z]) continue;
                    int h = heights[x, z];
                    float top = h * PLATE;

                    var poly = CellPolygon(x, z);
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
            return b.ToMesh($"BrickCollider_{ci}_{cj}", out _);
        }

        /// <summary>Qué lado de la celda ocupa la arista (índice en Dirs), o -1 si es diagonal.</summary>
        static int EdgeSide(int x, int z, Vector2 a, Vector2 b)
        {
            const float e = 1e-3f;
            if (Mathf.Abs(a.x - x) < e && Mathf.Abs(b.x - x) < e) return 0;
            if (Mathf.Abs(a.x - (x + 1)) < e && Mathf.Abs(b.x - (x + 1)) < e) return 1;
            if (Mathf.Abs(a.y - z) < e && Mathf.Abs(b.y - z) < e) return 2;
            if (Mathf.Abs(a.y - (z + 1)) < e && Mathf.Abs(b.y - (z + 1)) < e) return 3;
            return -1;
        }

        /// <summary>Plano de agua con la misma forma que el contorno (una franja por fila).</summary>
        void CreateWater(Transform root)
        {
            float y = (waterLevelPlates + 0.6f) * PLATE;
            var builder = new BrickMeshBuilder();
            for (int z = 0; z < depth; z++)
            {
                builder.AddPolygonRaw(new[]
                {
                    new Vector3(EdgeX(true, z), y, z), new Vector3(EdgeX(false, z), y, z),
                    new Vector3(EdgeX(false, z + 1), y, z + 1), new Vector3(EdgeX(true, z + 1), y, z + 1),
                }, Vector3.up, 0);
            }
            var mesh = builder.ToMesh("BrickWater", out _);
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


