using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    public enum PieceShape
    {
        [InspectorName("Rectángulo")] Rectangle = 0,
        [InspectorName("Cuadrado")] Square = 1,
        [InspectorName("L")] L = 2,
        [InspectorName("C (U)")] C = 3,
        [InspectorName("Personalizada (texto)")] Custom = 4,
        [InspectorName("T")] T = 5,
        [InspectorName("Cruz (+)")] Cross = 6,
        [InspectorName("Marco (cuadro hueco)")] Frame = 7,
    }

    /// <summary>Resultado de comprobar si una ficha cabe en un sitio.</summary>
    public enum PlacementResult
    {
        /// <summary>Se puede colocar (verde).</summary>
        Valid = 0,
        /// <summary>Se sobrepone a otra ficha (rojo).</summary>
        Overlap = 1,
        /// <summary>Fuera del terreno, desnivelada (quedaría volando) o bajo el agua (gris).</summary>
        Invalid = 2,
    }

    /// <summary>Un tipo de ficha de studs que el jugador puede colocar. Máximo 8x8.</summary>
    [Serializable]
    public class StudPieceDef
    {
        public const int MAX_SIZE = 8;

        public string name = "Placa 2x4";
        public PieceShape shape = PieceShape.Rectangle;

        [Range(1, MAX_SIZE), Tooltip("Studs en X (de izquierda a derecha). En Cuadrado es el lado.")]
        public int width = 4;
        [Range(1, MAX_SIZE), Tooltip("Studs en Z (de delante hacia atrás). No se usa en Cuadrado.")]
        public int depth = 2;
        [Range(1, 4), Tooltip("Grosor de los brazos (en studs) para L, C, T, Cruz y Marco. " +
                              "Si es menor que Min Piece Width del tablero, la ficha no se puede usar.")]
        public int armThickness = 2;
        [TextArea(2, 8), Tooltip("Solo para Personalizada. Una línea por fila, la primera es la fila del fondo (+Z). " +
                                 "X o # = stud, . = vacío. Máximo 8x8. Ej.:\nXXX\nX..\nXXX")]
        public string customRows = "XXX\nX..\nXXX";

        [Tooltip("Material de esta ficha. Vacío = uno al azar de Piece Materials.")]
        public Material material;

        [Tooltip("Prefab propio para esta ficha. Vacío = el Prefab general.")]
        public GameObject prefabOverride;
        [Tooltip("Esta ficha va sin prefab encima.")]
        public bool withoutPrefab;
        [Min(0f), Tooltip("Multiplica la escala del prefab solo en esta ficha.")]
        public float prefabScaleMultiplier = 1f;
        [Tooltip("Desplazamiento vertical extra del prefab solo en esta ficha (se suma al general).")]
        public float prefabHeightOffset = 0f;

        [TextArea(1, 8), Tooltip("Vista previa de la forma (solo lectura, se actualiza sola).")]
        public string preview = "";

        public StudPieceDef() { }

        public StudPieceDef(string name, PieceShape shape, int width, int depth, int arm = 1)
        {
            this.name = name;
            this.shape = shape;
            this.width = width;
            this.depth = depth;
            armThickness = arm;
        }

        /// <summary>Celdas ocupadas, mask[x, z]. Null si la forma está vacía.</summary>
        public bool[,] BuildMask()
        {
            if (shape == PieceShape.Custom) return ParseCustom();

            int t = Mathf.Clamp(armThickness, 1, 3);
            int w = Mathf.Clamp(width, 1, MAX_SIZE);
            int d = shape == PieceShape.Square ? w : Mathf.Clamp(depth, 1, MAX_SIZE);

            // Tamaño mínimo para que la forma tenga sentido (si no, se agranda)
            switch (shape)
            {
                case PieceShape.L: w = Mathf.Max(w, t + 1); d = Mathf.Max(d, t + 1); break;
                case PieceShape.C: w = Mathf.Max(w, 2 * t + 1); d = Mathf.Max(d, t + 1); break;
                case PieceShape.T: w = Mathf.Max(w, t + 2); d = Mathf.Max(d, t + 1); break;
                case PieceShape.Cross: w = Mathf.Max(w, t + 2); d = Mathf.Max(d, t + 2); break;
                case PieceShape.Frame: w = Mathf.Max(w, 2 * t + 1); d = Mathf.Max(d, 2 * t + 1); break;
            }

            int cx = (w - t) / 2, cz = (d - t) / 2;   // inicio de la banda central (T y Cruz)
            var m = new bool[w, d];
            for (int i = 0; i < w; i++)
            {
                for (int j = 0; j < d; j++)
                {
                    bool midX = i >= cx && i < cx + t;
                    bool midZ = j >= cz && j < cz + t;
                    switch (shape)
                    {
                        case PieceShape.L: m[i, j] = i < t || j < t; break;
                        case PieceShape.C: m[i, j] = j < t || i < t || i >= w - t; break; // abierta hacia +Z
                        case PieceShape.T: m[i, j] = j >= d - t || midX; break;             // barra al fondo
                        case PieceShape.Cross: m[i, j] = midX || midZ; break;
                        case PieceShape.Frame: m[i, j] = i < t || j < t || i >= w - t || j >= d - t; break;
                        default: m[i, j] = true; break;
                    }
                }
            }
            return m;
        }

        bool[,] ParseCustom()
        {
            var rows = new List<string>();
            foreach (var raw in (customRows ?? "").Replace("\r", "").Split('\n'))
            {
                var line = raw.Replace(" ", "").Replace("\t", "");
                if (line.Length > 0) rows.Add(line);
            }
            if (rows.Count == 0) return null;

            int d = Mathf.Min(rows.Count, MAX_SIZE);
            int w = 0;
            for (int r = 0; r < d; r++) w = Mathf.Max(w, Mathf.Min(rows[r].Length, MAX_SIZE));
            if (w == 0) return null;

            var m = new bool[w, d];
            int minX = w, minZ = d, maxX = -1, maxZ = -1;
            for (int r = 0; r < d; r++)
            {
                int z = d - 1 - r; // la primera línea es la fila del fondo
                for (int x = 0; x < w && x < rows[r].Length; x++)
                {
                    char c = rows[r][x];
                    if (c == 'X' || c == 'x' || c == '#' || c == 'O' || c == 'o' || c == '1')
                    {
                        m[x, z] = true;
                        minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                        minZ = Mathf.Min(minZ, z); maxZ = Mathf.Max(maxZ, z);
                    }
                }
            }
            if (maxX < 0) return null;

            // Recorta filas/columnas vacías de los bordes
            var t = new bool[maxX - minX + 1, maxZ - minZ + 1];
            for (int x = minX; x <= maxX; x++)
                for (int z = minZ; z <= maxZ; z++)
                    t[x - minX, z - minZ] = m[x, z];
            return t;
        }

        /// <summary>
        /// ¿Cada stud de la forma está dentro de algún cuadrado lleno de minWidth x minWidth?
        /// (o sea, ninguna parte de la ficha es más angosta que minWidth)
        /// </summary>
        public static bool MeetsMinWidth(bool[,] m, int minWidth)
        {
            if (m == null) return false;
            if (minWidth <= 1) return true;
            int w = m.GetLength(0), d = m.GetLength(1);
            var covered = new bool[w, d];
            for (int x = 0; x + minWidth <= w; x++)
            {
                for (int z = 0; z + minWidth <= d; z++)
                {
                    bool full = true;
                    for (int i = 0; i < minWidth && full; i++)
                        for (int j = 0; j < minWidth && full; j++)
                            full = m[x + i, z + j];
                    if (!full) continue;
                    for (int i = 0; i < minWidth; i++)
                        for (int j = 0; j < minWidth; j++)
                            covered[x + i, z + j] = true;
                }
            }
            for (int x = 0; x < w; x++)
                for (int z = 0; z < d; z++)
                    if (m[x, z] && !covered[x, z]) return false;
            return true;
        }

        public string BuildPreview(int minWidth = 1)
        {
            var m = BuildMask();
            if (m == null) return "(forma vacía)";
            int w = m.GetLength(0), d = m.GetLength(1);
            var sb = new System.Text.StringBuilder();
            sb.Append($"{w}x{d}");
            if (!MeetsMinWidth(m, minWidth))
                sb.Append($"  ⚠ NO SE USA: tiene partes de menos de {minWidth} de ancho");
            sb.Append('\n');
            for (int z = d - 1; z >= 0; z--)
            {
                for (int x = 0; x < w; x++) sb.Append(m[x, z] ? "X " : ". ");
                if (z > 0) sb.Append('\n');
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Se añade al GameObject del terreno (BrickTerrainGenerator o BrickShapeTerrain).
    /// Define qué fichas de studs se pueden colocar encima, el prefab que llevan y las reglas:
    ///  - las fichas no se pueden sobreponer unas a otras;
    ///  - toda la base de la ficha debe apoyarse sobre el mismo nivel del terreno (nada volando).
    /// El jugador las coloca con BrickPiecePlacer.
    /// Unidades: 1 stud = 1 unidad, 1 plate = 0.4. La ficha queda encajada en la grilla de studs del terreno.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Brick Terrain/Brick Piece Board (fichas colocables)")]
    public class BrickPieceBoard : MonoBehaviour
    {
        public const float PLATE = 0.4f;
        public const float STUD_RADIUS = 0.3f;
        public const float STUD_HEIGHT = 0.2125f;
        const float STUD_BEVEL = 0.03f;
        const string ROOT_NAME = "__BrickPieces_Placed";
        const string FLOWERS_ROOT = "__BrickFlowers_Generated";

        public enum PrefabSizeMode
        {
            [InspectorName("Cuadrado más grande que cabe en la ficha")] LargestSquare = 0,
            [InspectorName("Lado menor de la ficha")] ShortSide = 1,
            [InspectorName("Raíz del número de studs")] AreaRoot = 2,
            [InspectorName("Fijo (igual en todas)")] Fixed = 3,
        }

        public enum FlowerRule
        {
            [InspectorName("Quitar las flores de debajo")] RemoveFlowers = 0,
            [InspectorName("No dejar colocar encima (rojo)")] Block = 1,
            [InspectorName("Ignorar")] Ignore = 2,
        }

        [Header("Terreno")]
        [Tooltip("BrickTerrainGenerator o BrickShapeTerrain. Vacío = el de este mismo GameObject.")]
        public MonoBehaviour terrain;

        [Header("Fichas permitidas (máx. 8x8)")]
        public StudPieceDef[] pieces = DefaultPieces();
        [Range(1, 4), Tooltip("Ancho mínimo de cualquier parte de una ficha. Con 2, una L o C de brazo 1 (o una tira 1xN) no se usa.")]
        public int minPieceWidth = 2;
        [Range(1, 3), Tooltip("Alto de la ficha en plates: 1 = plate (0.4), 3 = ladrillo (1.2).")]
        public int pieceHeightPlates = 1;
        [Range(6, 24)] public int studSegments = 12;
        [Tooltip("Cada ficha colocada toma un material al azar de esta lista (si la ficha no tiene uno propio).")]
        public Material[] pieceMaterials = new Material[0];
        [Tooltip("Poner MeshCollider a las fichas colocadas para poder caminar encima.")]
        public bool addColliders = true;

        [Header("Prefab encima de la ficha")]
        [Tooltip("Lo que se pone sobre cada ficha (árbol, casa, flor...). Vacío = fichas sin nada encima.")]
        public GameObject prefab;
        [Tooltip("Rotación fija para corregir modelos importados de lado (p. ej. X = -90).")]
        public Vector3 prefabRotationOffset = Vector3.zero;
        [Tooltip("Qué medida de la ficha se usa para escalar el prefab.")]
        public PrefabSizeMode prefabSizeMode = PrefabSizeMode.LargestSquare;
        [Min(0f), Tooltip("Proporción. Con 'Ajustar al tamaño del prefab': 0.8 = el prefab ocupa el 80 % de la medida elegida. " +
                          "Sin ajustar: escala = proporción × medida (en studs).")]
        public float prefabProportion = 0.8f;
        [Tooltip("Mide el prefab y lo escala para que su ancho (X/Z) sea proporción × medida. " +
                 "Así un prefab enorme o diminuto queda bien sin tocar su escala.")]
        public bool fitToPrefabSize = true;
        [Tooltip("Escala mínima y máxima permitidas.")]
        public Vector2 prefabScaleLimits = new Vector2(0.01f, 100f);
        [Tooltip("Apoyar el prefab encima de los studs (si no, sobre la plate, con los studs metidos en el modelo).")]
        public bool prefabOnTopOfStuds = true;
        [Tooltip("Desplazamiento vertical extra del prefab.")]
        public float prefabHeightOffset = 0f;
        [Tooltip("Dejar los colliders que traiga el prefab.")]
        public bool keepPrefabColliders = true;

        [Header("Reglas")]
        [Tooltip("No dejar colocar fichas bajo el nivel del agua.")]
        public bool avoidWater = true;
        [Tooltip("Qué hacer con las flores de BrickFlowerGarden que queden debajo de una ficha.")]
        public FlowerRule flowerRule = FlowerRule.RemoveFlowers;
        [Min(0), Tooltip("Máximo de fichas colocadas. 0 = sin límite.")]
        public int maxPieces = 0;

        [Header("Contorno de fichas colocadas (al pulsar R)")]
        [Tooltip("Color del borde que marca las fichas ya colocadas mientras el jugador está en modo colocar.")]
        public Color outlineColor = new Color(1f, 0.85f, 0.1f, 1f);
        [Range(0.02f, 0.18f), Tooltip("Ancho de la franja del borde sobre la cara de arriba (unidades; 1 stud = 1).")]
        public float outlineWidth = 0.1f;
        [Tooltip("Pintar también las paredes de los lados de la ficha.")]
        public bool outlineSides = true;
        [Tooltip("Material propio para el contorno (opcional). Vacío = uno sin luz (Unlit/Color) del color de arriba.")]
        public Material outlineMaterial;

        /// <summary>¿Se están mostrando los contornos?</summary>
        public bool OutlinesVisible { get; private set; }

        /// <summary>Se dispara al colocar una ficha (el GameObject de la ficha).</summary>
        public event Action<GameObject> PiecePlaced;
        /// <summary>Cambia cuando se edita la configuración (para que el fantasma se reconstruya).</summary>
        public int Version { get; private set; }

        // ------------------------------------------------------------------
        // Datos internos
        // ------------------------------------------------------------------

        class ShapeData
        {
            public int w, d;
            public List<Vector2Int> cells;
            public int squareSize;
            public Vector2 squareCenter;
            public Mesh renderMesh, colliderMesh, outlineMesh;
            public bool[,] mask;
        }

        class PlacedInfo
        {
            public GameObject go;
            public List<Vector2Int> cells;
            public ShapeData shape;
            public GameObject outline;
        }

        class PrefabInfo
        {
            public Bounds bounds;       // en el espacio del prefab con su escala y Rotation Offset
            public bool hasBounds;
            public List<RenderPart> parts;
        }

        /// <summary>Malla de un prefab y su matriz relativa a la raíz (sin la escala de la raíz).</summary>
        public struct RenderPart
        {
            public Mesh mesh;
            public Matrix4x4 relative;
        }

        public struct PrefabPose
        {
            public GameObject prefab;
            public Vector3 localPosition;   // relativo al origen de la ficha
            public Quaternion localRotation;
            public Vector3 localScale;
        }

        readonly Dictionary<int, ShapeData> shapes = new Dictionary<int, ShapeData>();
        readonly Dictionary<GameObject, PrefabInfo> prefabInfos = new Dictionary<GameObject, PrefabInfo>();
        readonly Dictionary<Vector2Int, PlacedInfo> occupied = new Dictionary<Vector2Int, PlacedInfo>();
        readonly List<PlacedInfo> placed = new List<PlacedInfo>();
        readonly Dictionary<Vector2Int, int> heightCache = new Dictionary<Vector2Int, int>();
        Dictionary<Vector2Int, List<GameObject>> flowerCells;
        Material fallbackMaterial;
        Material outlineMat;
        Transform placedRoot;
        IBrickSurface subscribed;

        static readonly RaycastHit[] rayHits = new RaycastHit[32];
        static readonly Vector2[] samplePoints =
        {
            new Vector2(0.2f, 0.2f), new Vector2(0.8f, 0.2f), new Vector2(0.2f, 0.8f), new Vector2(0.8f, 0.8f)
        };
        const int NO_HEIGHT = int.MinValue;

        // ------------------------------------------------------------------
        // Acceso
        // ------------------------------------------------------------------

        public IBrickSurface Surface
        {
            get
            {
                if (terrain is IBrickSurface s) return s;
                var found = GetComponent<IBrickSurface>();
                if (found is MonoBehaviour mb) terrain = mb;
                return found;
            }
        }

        /// <summary>Transform de la grilla: celda (x, z) va de (x, z) a (x+1, z+1) en su espacio local.</summary>
        public Transform Grid
        {
            get
            {
                var s = Surface as Component;
                return s != null ? s.transform : transform;
            }
        }

        public int PieceCount => pieces != null ? pieces.Length : 0;
        public int PlacedCount => placed.Count;
        public float PieceHeight => pieceHeightPlates * PLATE;

        /// <summary>¿La ficha tiene una forma válida (no vacía y con el ancho mínimo)?</summary>
        public bool IsPieceValid(int index) => GetShape(index, 0) != null;

        public static StudPieceDef[] DefaultPieces() => new[]
        {
            new StudPieceDef("Cuadrado 2x2", PieceShape.Square, 2, 2),
            new StudPieceDef("Cuadrado 3x3", PieceShape.Square, 3, 3),
            new StudPieceDef("Cuadrado 4x4", PieceShape.Square, 4, 4),
            new StudPieceDef("Cuadrado 6x6", PieceShape.Square, 6, 6),
            new StudPieceDef("Cuadrado 8x8", PieceShape.Square, 8, 8),
            new StudPieceDef("Rectángulo 2x3", PieceShape.Rectangle, 3, 2),
            new StudPieceDef("Rectángulo 2x4", PieceShape.Rectangle, 4, 2),
            new StudPieceDef("Rectángulo 2x6", PieceShape.Rectangle, 6, 2),
            new StudPieceDef("Rectángulo 2x8", PieceShape.Rectangle, 8, 2),
            new StudPieceDef("Rectángulo 3x4", PieceShape.Rectangle, 4, 3),
            new StudPieceDef("Rectángulo 4x6", PieceShape.Rectangle, 6, 4),
            new StudPieceDef("Rectángulo 4x8", PieceShape.Rectangle, 8, 4),
            new StudPieceDef("Rectángulo 6x8", PieceShape.Rectangle, 8, 6),
            new StudPieceDef("L 4x4", PieceShape.L, 4, 4, 2),
            new StudPieceDef("L 6x4", PieceShape.L, 6, 4, 2),
            new StudPieceDef("L 6x6", PieceShape.L, 6, 6, 2),
            new StudPieceDef("L 8x8 gruesa", PieceShape.L, 8, 8, 3),
            new StudPieceDef("C 5x4", PieceShape.C, 5, 4, 2),
            new StudPieceDef("C 6x6", PieceShape.C, 6, 6, 2),
            new StudPieceDef("C 8x6", PieceShape.C, 8, 6, 2),
            new StudPieceDef("T 6x4", PieceShape.T, 6, 4, 2),
            new StudPieceDef("T 8x6", PieceShape.T, 8, 6, 2),
            new StudPieceDef("Cruz 6x6", PieceShape.Cross, 6, 6, 2),
            new StudPieceDef("Cruz 8x8", PieceShape.Cross, 8, 8, 2),
            new StudPieceDef("Marco 6x6", PieceShape.Frame, 6, 6, 2),
            new StudPieceDef("Marco 8x8", PieceShape.Frame, 8, 8, 2),
            new StudPieceDef("Escalera 6x6", PieceShape.Custom, 6, 6) { customRows = "XX....\nXX....\nXXXX..\nXXXX..\nXXXXXX\nXXXXXX" },
            new StudPieceDef("Z 6x4", PieceShape.Custom, 6, 4) { customRows = "..XXXX\n..XXXX\nXXXX..\nXXXX.." },
        };

        [ContextMenu("Cargar fichas de ejemplo (reemplaza la lista)")]
        void LoadDefaultPieces()
        {
#if UNITY_EDITOR
            UnityEditor.Undo.RecordObject(this, "Cargar fichas de ejemplo");
#endif
            pieces = DefaultPieces();
            OnValidate();
        }

        public StudPieceDef GetDef(int index) =>
            pieces != null && index >= 0 && index < pieces.Length ? pieces[index] : null;

        /// <summary>Tamaño (X, Z) de la ficha ya girada. (0,0) si la forma no es válida.</summary>
        public Vector2Int GetSize(int index, int rotation)
        {
            var sd = GetShape(index, rotation);
            return sd != null ? new Vector2Int(sd.w, sd.d) : Vector2Int.zero;
        }

        public IReadOnlyList<Vector2Int> GetCells(int index, int rotation) => GetShape(index, rotation)?.cells;
        public Mesh GetPieceMesh(int index, int rotation) => GetShape(index, rotation)?.renderMesh;

        /// <summary>Celda de la grilla bajo un punto del mundo.</summary>
        public Vector2Int WorldToCell(Vector3 world)
        {
            var l = Grid.InverseTransformPoint(world);
            return new Vector2Int(Mathf.FloorToInt(l.x), Mathf.FloorToInt(l.z));
        }

        /// <summary>Posición en el mundo de la esquina (origin) de una ficha a una altura en plates.</summary>
        public Vector3 OriginToWorld(Vector2Int origin, float heightPlates) =>
            Grid.TransformPoint(new Vector3(origin.x, heightPlates * PLATE, origin.y));

        public bool IsOccupied(Vector2Int cell) => occupied.ContainsKey(cell);

        // ------------------------------------------------------------------
        // Ciclo de vida
        // ------------------------------------------------------------------

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void OnDestroy()
        {
            ClearShapeCache(true);
            if (fallbackMaterial != null) DestroyObj(fallbackMaterial);
            if (outlineMat != null) DestroyObj(outlineMat);
        }

        void OnValidate()
        {
            if (terrain != null && !(terrain is IBrickSurface))
            {
                Debug.LogWarning("BrickPieceBoard: Terrain debe ser un BrickTerrainGenerator o BrickShapeTerrain.", this);
                terrain = null;
            }
            if (pieces != null)
                foreach (var p in pieces)
                    if (p != null) p.preview = p.BuildPreview(minPieceWidth);
            if (prefabScaleLimits.y < prefabScaleLimits.x) prefabScaleLimits.y = prefabScaleLimits.x;

            // No se destruyen las mallas: las fichas ya colocadas las siguen usando
            ClearShapeCache(false);
            prefabInfos.Clear();
            Version++;
            if (isActiveAndEnabled) Subscribe();
        }

        void Subscribe()
        {
            var s = Surface;
            if (ReferenceEquals(s, subscribed)) return;
            Unsubscribe();
            subscribed = s;
            if (s == null) return;
            s.Generated += OnTerrainChanged;
            s.Cleared += OnTerrainChanged;
        }

        void Unsubscribe()
        {
            if (subscribed == null) return;
            subscribed.Generated -= OnTerrainChanged;
            subscribed.Cleared -= OnTerrainChanged;
            subscribed = null;
        }

        void OnTerrainChanged()
        {
            if (this == null) return;
            heightCache.Clear();
            flowerCells = null;
            ClearPlaced(); // el terreno cambió: las fichas quedarían flotando
        }

        // ------------------------------------------------------------------
        // Reglas
        // ------------------------------------------------------------------

        /// <summary>
        /// Comprueba si la ficha (index, rotation) cabe con su esquina en origin.
        /// heightPlates: altura (en plates) de la base de la ficha. Con Overlap es la altura donde
        /// se dibujaría encima de lo que estorba.
        /// </summary>
        public PlacementResult Evaluate(int index, int rotation, Vector2Int origin, out int heightPlates)
        {
            heightPlates = 0;
            var sd = GetShape(index, rotation);
            if (sd == null) return PlacementResult.Invalid;

            var s = Surface;
            bool water = avoidWater && s != null && s.HasWater;
            int waterLevel = water ? s.WaterLevelPlates : 0;

            bool level = true, overlap = false, anyGround = false;
            int h0 = NO_HEIGHT, top = NO_HEIGHT;

            foreach (var c in sd.cells)
            {
                var g = origin + c;
                bool occ = occupied.ContainsKey(g);
                if (occ) overlap = true;
                if (flowerRule == FlowerRule.Block && HasFlower(g)) overlap = true;

                if (!TryGetCellHeight(g, out int h))
                {
                    level = false;
                    continue;
                }
                anyGround = true;
                top = Mathf.Max(top, h + (occ ? pieceHeightPlates : 0));
                if (h0 == NO_HEIGHT) h0 = h;
                else if (h != h0) level = false;
                if (water && h <= waterLevel) level = false;
            }

            if (overlap && anyGround)
            {
                heightPlates = top;
                return PlacementResult.Overlap;
            }
            if (!level || h0 == NO_HEIGHT) return PlacementResult.Invalid;
            if (maxPieces > 0 && placed.Count >= maxPieces) return PlacementResult.Invalid;

            heightPlates = h0;
            return PlacementResult.Valid;
        }

        /// <summary>Altura (en plates) del terreno en una celda. False si no hay terreno o la celda no es entera.</summary>
        public bool TryGetCellHeight(Vector2Int c, out int h)
        {
            var s = Surface;
            if (s != null && s.HasSurfaceData)
            {
                h = 0;
                if (!s.IsInside(c.x, c.y) || !s.IsFullCell(c.x, c.y)) return false;
                h = s.HeightAt(c.x, c.y);
                return true;
            }

            // Sin datos en memoria (p. ej. al entrar en Play Unity los borra): se mide con los colliders.
            if (heightCache.TryGetValue(c, out int cached))
            {
                h = cached;
                return cached != NO_HEIGHT;
            }
            bool ok = SampleColliders(c, out h);
            heightCache[c] = ok ? h : NO_HEIGHT;
            return ok;
        }

        bool SampleColliders(Vector2Int c, out int h)
        {
            h = 0;
            var grid = Grid;
            int found = NO_HEIGHT;
            foreach (var sp in samplePoints)
            {
                Vector3 a = grid.TransformPoint(new Vector3(c.x + sp.x, 1000f, c.y + sp.y));
                Vector3 b = grid.TransformPoint(new Vector3(c.x + sp.x, -1000f, c.y + sp.y));
                Vector3 dir = b - a;
                float len = dir.magnitude;
                int n = Physics.RaycastNonAlloc(a, dir / len, rayHits, len, ~0, QueryTriggerInteraction.Ignore);

                float best = float.MaxValue;
                Vector3 point = Vector3.zero;
                for (int i = 0; i < n; i++)
                {
                    if (rayHits[i].distance < best && IsTerrainCollider(rayHits[i].collider))
                    {
                        best = rayHits[i].distance;
                        point = rayHits[i].point;
                    }
                }
                if (best == float.MaxValue) return false;

                float ly = grid.InverseTransformPoint(point).y;
                int hh = Mathf.RoundToInt(ly / PLATE);
                if (Mathf.Abs(ly - hh * PLATE) > 0.05f) return false;   // no es una tapa de plate
                if (found == NO_HEIGHT) found = hh;
                else if (found != hh) return false;                     // celda partida (wedge / borde)
            }
            h = found;
            return true;
        }

        /// <summary>¿Es un collider de los chunks generados por el terreno?</summary>
        public bool IsTerrainCollider(Collider col)
        {
            if (!(col is MeshCollider)) return false;
            var parent = col.transform.parent;
            return parent != null && parent.parent == Grid && parent.name.EndsWith("Terrain_Generated");
        }

        bool HasFlower(Vector2Int c)
        {
            BuildFlowerIndex();
            return flowerCells.TryGetValue(c, out var list) && list.Exists(f => f != null);
        }

        void BuildFlowerIndex()
        {
            if (flowerCells != null) return;
            flowerCells = new Dictionary<Vector2Int, List<GameObject>>();
            var root = Grid.Find(FLOWERS_ROOT);
            if (root == null) return;
            foreach (Transform f in root)
            {
                var c = WorldToCell(f.position);
                if (!flowerCells.TryGetValue(c, out var list)) flowerCells[c] = list = new List<GameObject>();
                list.Add(f.gameObject);
            }
        }

        // ------------------------------------------------------------------
        // Colocar / quitar
        // ------------------------------------------------------------------

        /// <summary>Coloca la ficha si las reglas lo permiten. Devuelve la ficha creada o null.</summary>
        public GameObject Place(int index, int rotation, Vector2Int origin)
        {
            if (Evaluate(index, rotation, origin, out int h) != PlacementResult.Valid) return null;
            var sd = GetShape(index, rotation);
            var def = pieces[index];

            var go = new GameObject($"{def.name}_{origin.x}_{origin.y}");
            go.transform.SetParent(PlacedRoot(), false);
            go.transform.localPosition = new Vector3(origin.x, h * PLATE, origin.y);
            go.transform.localRotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = sd.renderMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = PickMaterial(def);
            if (addColliders && sd.colliderMesh != null)
                go.AddComponent<MeshCollider>().sharedMesh = sd.colliderMesh;

            if (TryGetPrefabPose(index, rotation, out var pose))
            {
                var p = Instantiate(pose.prefab, go.transform);
                p.name = pose.prefab.name;
                p.transform.localPosition = pose.localPosition;
                p.transform.localRotation = pose.localRotation;
                p.transform.localScale = pose.localScale;
                if (!keepPrefabColliders)
                    foreach (var col in p.GetComponentsInChildren<Collider>(true)) DestroyObj(col);
            }

            var info = new PlacedInfo { go = go, cells = new List<Vector2Int>(), shape = sd };
            foreach (var c in sd.cells)
            {
                var g = origin + c;
                info.cells.Add(g);
                occupied[g] = info;
                if (flowerRule == FlowerRule.RemoveFlowers) RemoveFlowers(g);
            }
            placed.Add(info);
            if (OutlinesVisible) SetOutline(info, true);

            PiecePlaced?.Invoke(go);
            return go;
        }

        /// <summary>Quita una ficha colocada (o la ficha a la que pertenece este objeto).</summary>
        public bool Remove(GameObject pieceOrChild)
        {
            if (pieceOrChild == null) return false;
            for (int i = 0; i < placed.Count; i++)
            {
                var info = placed[i];
                if (info.go == null || !pieceOrChild.transform.IsChildOf(info.go.transform)) continue;
                foreach (var c in info.cells) occupied.Remove(c);
                placed.RemoveAt(i);
                DestroyObj(info.go);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Contorno de las fichas colocadas
        // ------------------------------------------------------------------

        /// <summary>Muestra u oculta el borde de color de todas las fichas colocadas (lo llama BrickPiecePlacer con R).</summary>
        public void ShowOutlines(bool on)
        {
            OutlinesVisible = on;
            foreach (var info in placed) SetOutline(info, on);
        }

        void SetOutline(PlacedInfo info, bool on)
        {
            if (info.go == null) return;
            if (!on)
            {
                if (info.outline != null) info.outline.SetActive(false);
                return;
            }

            var mat = GetOutlineMaterial();
            if (info.outline == null)
            {
                var sd = info.shape;
                if (sd == null) return;
                if (sd.outlineMesh == null)
                    sd.outlineMesh = BuildOutlineMesh(sd.mask, "BrickPieceOutline");
                if (sd.outlineMesh == null) return;

                info.outline = new GameObject("Contorno");
                info.outline.layer = 2; // Ignore Raycast
                info.outline.transform.SetParent(info.go.transform, false);
                info.outline.AddComponent<MeshFilter>().sharedMesh = sd.outlineMesh;
                var r = info.outline.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            info.outline.GetComponent<MeshRenderer>().sharedMaterial = mat;
            info.outline.SetActive(true);
        }

        Material GetOutlineMaterial()
        {
            if (outlineMaterial != null) return outlineMaterial;
            if (outlineMat == null)
            {
                var sh = Shader.Find("Unlit/Color");
                if (sh == null) sh = Shader.Find("Sprites/Default");
                outlineMat = new Material(sh) { name = "BrickPieceOutline (instancia)" };
            }
            if (outlineMat.HasProperty("_BaseColor")) outlineMat.SetColor("_BaseColor", outlineColor);
            if (outlineMat.HasProperty("_Color")) outlineMat.SetColor("_Color", outlineColor);
            return outlineMat;
        }

        /// <summary>Franja sobre el borde de la cara de arriba (+ paredes de los lados), un poco por fuera de la ficha.</summary>
        Mesh BuildOutlineMesh(bool[,] mask, string name)
        {
            if (mask == null) return null;
            int w = mask.GetLength(0), d = mask.GetLength(1);
            const float lift = 0.006f;   // encima de la cara para que no parpadee
            float top = PieceHeight + lift;
            float bw = Mathf.Clamp(outlineWidth, 0.02f, 0.18f);
            var b = new BrickMeshBuilder();

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (!mask[x, z]) continue;
                    foreach (var dir in Dirs)
                    {
                        int nx = x + dir.x, nz = z + dir.y;
                        if (nx >= 0 && nz >= 0 && nx < w && nz < d && mask[nx, nz]) continue;

                        var n = new Vector3(dir.x, 0f, dir.y);
                        var c = new Vector3(x + 0.5f, 0f, z + 0.5f) + n * (0.5f + lift);
                        var t = new Vector3(-dir.y, 0f, dir.x) * (0.5f + lift);
                        var up = Vector3.up * top;

                        // Franja arriba, de la orilla hacia adentro
                        b.AddQuadRaw(c - t + up, c + t + up, c + t + up - n * (bw + lift), c - t + up - n * (bw + lift), Vector3.up, 0);
                        // Pared del lado
                        if (outlineSides)
                            b.AddQuadRaw(c - t, c - t + up, c + t + up, c + t, n, 0);
                    }
                }
            }
            return b.ToMesh(name, out _);
        }

        [ContextMenu("Quitar todas las fichas colocadas")]
        public void ClearPlaced()
        {
            foreach (var info in placed)
                if (info.go != null) DestroyObj(info.go);
            placed.Clear();
            occupied.Clear();
            if (placedRoot != null) DestroyObj(placedRoot.gameObject);
            placedRoot = null;
        }

        void RemoveFlowers(Vector2Int c)
        {
            BuildFlowerIndex();
            if (!flowerCells.TryGetValue(c, out var list)) return;
            foreach (var f in list)
                if (f != null) DestroyObj(f);
            flowerCells.Remove(c);
        }

        Transform PlacedRoot()
        {
            if (placedRoot != null) return placedRoot;
            placedRoot = new GameObject(ROOT_NAME).transform;
            placedRoot.SetParent(Grid, false);
            return placedRoot;
        }

        Material PickMaterial(StudPieceDef def)
        {
            if (def.material != null) return def.material;
            if (pieceMaterials != null && pieceMaterials.Length > 0)
            {
                var valid = Array.FindAll(pieceMaterials, m => m != null);
                if (valid.Length > 0) return valid[UnityEngine.Random.Range(0, valid.Length)];
            }
            if (fallbackMaterial == null)
            {
                // Mismo shader que el terreno, en rojo LEGO
                Shader sh = null;
                foreach (var r in Grid.GetComponentsInChildren<MeshRenderer>())
                    if (r.sharedMaterial != null) { sh = r.sharedMaterial.shader; break; }
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                fallbackMaterial = new Material(sh) { name = "BrickPiece_Fallback" };
                var red = new Color(0.79f, 0.1f, 0.04f);
                if (fallbackMaterial.HasProperty("_BaseColor")) fallbackMaterial.SetColor("_BaseColor", red);
                if (fallbackMaterial.HasProperty("_Color")) fallbackMaterial.SetColor("_Color", red);
            }
            return fallbackMaterial;
        }

        // ------------------------------------------------------------------
        // Prefab encima
        // ------------------------------------------------------------------

        /// <summary>Prefab que va encima de esta ficha y su posición/rotación/escala relativas a la ficha.</summary>
        public bool TryGetPrefabPose(int index, int rotation, out PrefabPose pose)
        {
            pose = default;
            var def = GetDef(index);
            var sd = GetShape(index, rotation);
            if (def == null || sd == null || def.withoutPrefab) return false;
            var pf = def.prefabOverride != null ? def.prefabOverride : prefab;
            if (pf == null) return false;

            var info = GetPrefabInfo(pf);
            float measure;
            switch (prefabSizeMode)
            {
                case PrefabSizeMode.ShortSide: measure = Mathf.Min(sd.w, sd.d); break;
                case PrefabSizeMode.AreaRoot: measure = Mathf.Sqrt(sd.cells.Count); break;
                case PrefabSizeMode.Fixed: measure = 1f; break;
                default: measure = sd.squareSize; break;
            }

            float k = prefabProportion * def.prefabScaleMultiplier * measure;
            if (fitToPrefabSize && info.hasBounds)
            {
                float footprint = Mathf.Max(info.bounds.size.x, info.bounds.size.z);
                if (footprint > 1e-4f) k /= footprint;
            }
            k = Mathf.Clamp(k, prefabScaleLimits.x, prefabScaleLimits.y);

            var yaw = Quaternion.Euler(0f, rotation * 90f, 0f);
            float y = PieceHeight + (prefabOnTopOfStuds ? STUD_HEIGHT : 0f) + prefabHeightOffset + def.prefabHeightOffset;
            var anchor = new Vector3(sd.squareCenter.x, y, sd.squareCenter.y);
            var b = info.hasBounds ? info.bounds : new Bounds();
            var pivotOffset = yaw * (new Vector3(b.center.x, b.min.y, b.center.z) * k);

            pose.prefab = pf;
            pose.localPosition = anchor - pivotOffset;
            pose.localRotation = yaw * Quaternion.Euler(prefabRotationOffset);
            pose.localScale = pf.transform.localScale * k;
            return true;
        }

        /// <summary>Mallas del prefab (para dibujar el fantasma sin instanciar sus scripts).</summary>
        public List<RenderPart> GetRenderParts(GameObject pf) => pf != null ? GetPrefabInfo(pf).parts : null;

        PrefabInfo GetPrefabInfo(GameObject pf)
        {
            if (prefabInfos.TryGetValue(pf, out var info)) return info;
            info = new PrefabInfo { parts = new List<RenderPart>() };

            var root = pf.transform;
            Matrix4x4 toRoot = root.worldToLocalMatrix;
            // Espacio para medir: escala de la raíz + Rotation Offset (sin la rotación ni posición de la raíz)
            Matrix4x4 measureSpace = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(prefabRotationOffset), root.localScale);

            // Si hay LODGroup, solo se usa el LOD 0
            var skip = new HashSet<Renderer>();
            var lodGroup = pf.GetComponentInChildren<LODGroup>();
            if (lodGroup != null)
            {
                var lods = lodGroup.GetLODs();
                for (int i = 1; i < lods.Length; i++)
                    foreach (var r in lods[i].renderers)
                        if (r != null) skip.Add(r);
            }

            foreach (var r in pf.GetComponentsInChildren<Renderer>())
            {
                if (skip.Contains(r) || !r.enabled) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null) mesh = mf.sharedMesh;
                }
                if (mesh == null) continue;

                var rel = toRoot * r.transform.localToWorldMatrix;
                info.parts.Add(new RenderPart { mesh = mesh, relative = rel });

                var m = measureSpace * rel;
                var mb = mesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!info.hasBounds) { info.bounds = new Bounds(p, Vector3.zero); info.hasBounds = true; }
                    else info.bounds.Encapsulate(p);
                }
            }

            prefabInfos[pf] = info;
            return info;
        }

        // ------------------------------------------------------------------
        // Formas y mallas
        // ------------------------------------------------------------------

        ShapeData GetShape(int index, int rotation)
        {
            var def = GetDef(index);
            if (def == null) return null;
            rotation = ((rotation % 4) + 4) % 4;
            int key = index * 4 + rotation;
            if (shapes.TryGetValue(key, out var sd)) return sd;

            var mask = def.BuildMask();
            if (!StudPieceDef.MeetsMinWidth(mask, minPieceWidth)) { shapes[key] = null; return null; }
            for (int r = 0; r < rotation; r++) mask = Rotate90(mask);

            sd = new ShapeData { w = mask.GetLength(0), d = mask.GetLength(1), cells = new List<Vector2Int>() };
            for (int x = 0; x < sd.w; x++)
                for (int z = 0; z < sd.d; z++)
                    if (mask[x, z]) sd.cells.Add(new Vector2Int(x, z));

            FindLargestSquare(mask, out sd.squareSize, out sd.squareCenter);
            sd.renderMesh = BuildMesh(mask, true, $"BrickPiece_{def.name}_r{rotation}");
            sd.colliderMesh = BuildMesh(mask, false, $"BrickPieceCollider_{def.name}_r{rotation}");
            sd.mask = mask;
            shapes[key] = sd;
            return sd;
        }

        void ClearShapeCache(bool destroyMeshes)
        {
            foreach (var sd in shapes.Values)
            {
                if (sd == null || !destroyMeshes) continue;
                if (sd.renderMesh != null) DestroyObj(sd.renderMesh);
                if (sd.colliderMesh != null) DestroyObj(sd.colliderMesh);
                if (sd.outlineMesh != null) DestroyObj(sd.outlineMesh);
            }
            shapes.Clear();
        }

        /// <summary>Gira 90° en el mismo sentido que Quaternion.Euler(0, 90, 0).</summary>
        static bool[,] Rotate90(bool[,] m)
        {
            int w = m.GetLength(0), d = m.GetLength(1);
            var r = new bool[d, w];
            for (int x = 0; x < w; x++)
                for (int z = 0; z < d; z++)
                    if (m[x, z]) r[z, w - 1 - x] = true;
            return r;
        }

        /// <summary>Cuadrado lleno más grande dentro de la forma (el prefab va en su centro).</summary>
        static void FindLargestSquare(bool[,] m, out int size, out Vector2 center)
        {
            int w = m.GetLength(0), d = m.GetLength(1);
            var dp = new int[w, d];
            size = 0;
            center = new Vector2(w * 0.5f, d * 0.5f);
            float bestDist = float.MaxValue;
            var mid = new Vector2(w * 0.5f, d * 0.5f);

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (!m[x, z]) continue;
                    int a = x > 0 ? dp[x - 1, z] : 0;
                    int b = z > 0 ? dp[x, z - 1] : 0;
                    int c = x > 0 && z > 0 ? dp[x - 1, z - 1] : 0;
                    int s = 1 + Mathf.Min(a, Mathf.Min(b, c));
                    dp[x, z] = s;

                    var cc = new Vector2(x + 1 - s * 0.5f, z + 1 - s * 0.5f);
                    float dist = (cc - mid).sqrMagnitude;
                    if (s > size || (s == size && dist < bestDist))
                    {
                        size = s;
                        center = cc;
                        bestDist = dist;
                    }
                }
            }
        }

        static readonly Vector2Int[] Dirs = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        Mesh BuildMesh(bool[,] mask, bool withStuds, string name)
        {
            int w = mask.GetLength(0), d = mask.GetLength(1);
            float top = PieceHeight;
            var b = new BrickMeshBuilder();

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (!mask[x, z]) continue;

                    b.AddQuadRaw(new Vector3(x, top, z), new Vector3(x + 1, top, z),
                                 new Vector3(x + 1, top, z + 1), new Vector3(x, top, z + 1), Vector3.up, 0);
                    b.AddQuadRaw(new Vector3(x, 0f, z), new Vector3(x + 1, 0f, z),
                                 new Vector3(x + 1, 0f, z + 1), new Vector3(x, 0f, z + 1), Vector3.down, 0);

                    foreach (var dir in Dirs)
                    {
                        int nx = x + dir.x, nz = z + dir.y;
                        if (nx >= 0 && nz >= 0 && nx < w && nz < d && mask[nx, nz]) continue;

                        // Lado de la celda que da hacia dir
                        var n = new Vector3(dir.x, 0f, dir.y);
                        var c = new Vector3(x + 0.5f, 0f, z + 0.5f) + n * 0.5f;
                        var t = new Vector3(-dir.y, 0f, dir.x) * 0.5f;   // a lo largo del borde
                        b.AddQuadRaw(c - t, c - t + Vector3.up * top, c + t + Vector3.up * top, c + t, n, 0);
                    }

                    if (withStuds)
                        b.AddStud(Matrix4x4.Translate(new Vector3(x + 0.5f, top, z + 0.5f)),
                                  STUD_RADIUS, STUD_HEIGHT, STUD_BEVEL, studSegments, 0);
                }
            }
            return b.ToMesh(name, out _);
        }

        static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
