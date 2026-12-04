using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    /// <summary>
    /// Planta flores LEGO sobre la cara superior de un BrickTerrainGenerator o BrickShapeTerrain.
    /// Cada flor va centrada en un stud (1 por celda), con rotación en pasos de 90°,
    /// y su color (o el de sus cabezas) sale al azar del array Flower Materials.
    /// Ponlo en el mismo GameObject que el terreno: con Auto Regenerate se rehace solo
    /// cada vez que se genera el terreno.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("Brick Terrain/Brick Flower Garden")]
    public class BrickFlowerGarden : MonoBehaviour
    {
        const float PLATE = 0.4f;
        const string ROOT_NAME = "__BrickFlowers_Generated";

        public enum ColorMode
        {
            [InspectorName("Un color por flor")] PerFlower = 0,
            [InspectorName("Un color por cada pieza pintada")] PerPiece = 1,
        }

        public enum RotationMode
        {
            [InspectorName("Sin rotación")] None = 0,
            [InspectorName("Pasos de 90° (como LEGO real)")] Steps90 = 1,
            [InspectorName("Libre")] Free = 2,
        }

        [Flags]
        public enum SurfaceMask
        {
            Pasto = 1 << 0,
            Camino = 1 << 1,
            Arena = 1 << 2,
            Lecho = 1 << 3,
        }

        [Serializable]
        public class FlowerVariant
        {
            public string name = "Flor";

            [Tooltip("Prefab o modelo importado de la flor (p. ej. LDraw 3741 + 3742).")]
            public GameObject prefab;

            [Tooltip("Alternativa al prefab: una malla suelta. Se usa solo si Prefab está vacío.")]
            public Mesh mesh;
            [Tooltip("Material base de la malla suelta (se reemplaza si hay Flower Materials).")]
            public Material meshMaterial;

            [Min(0f), Tooltip("Probabilidad relativa de esta variante frente a las demás.")]
            public float weight = 1f;

            [Tooltip("Pintar esta flor con un material aleatorio de Flower Materials.")]
            public bool applyRandomColor = true;

            [Tooltip("Qué se pinta. Vacío = toda la flor. Si escribes texto (separado por comas, p. ej. \"3742, Petal\"), " +
                     "solo se pintan los renderers cuyo nombre lo contenga, o los slots cuyo material actual se llame así. " +
                     "Úsalo para pintar solo las cabezas y dejar el tallo verde.")]
            public string colorTargetFilter = "";

            public bool IsValid => weight > 0f && (prefab != null || mesh != null);
        }

        [Header("Terreno")]
        [Tooltip("BrickTerrainGenerator o BrickShapeTerrain. Si está vacío se busca en este mismo GameObject.")]
        public MonoBehaviour terrain;
        [Tooltip("Rehacer las flores automáticamente cada vez que se genera o limpia el terreno.")]
        public bool autoRegenerate = true;

        [Header("Flores")]
        public FlowerVariant[] flowers = { new FlowerVariant() };

        [Header("Colores")]
        [Tooltip("Cada flor (o cada pieza pintada) toma un material al azar de esta lista. Vacío = se dejan los materiales originales.")]
        public Material[] flowerMaterials = new Material[0];
        public ColorMode colorMode = ColorMode.PerFlower;

        [Header("Distribución")]
        public int seed = 4321;
        [Range(0f, 1f), Tooltip("Probabilidad de poner una flor en cada stud válido.")]
        public float density = 0.08f;
        [Min(1), Tooltip("Distancia mínima entre flores, en studs. 1 = pueden ir en studs vecinos.")]
        public int minSpacing = 1;
        [Min(0)] public int maxFlowers = 600;
        [Tooltip("Sobre qué superficies del terreno se plantan flores.")]
        public SurfaceMask allowedSurfaces = SurfaceMask.Pasto;
        [Tooltip("No plantar bajo el nivel del agua.")]
        public bool avoidWater = true;
        [Tooltip("No plantar en studs junto a un escalón o al borde del terreno.")]
        public bool avoidEdges = true;

        [Header("Manchas (agrupar flores)")]
        [Range(0.01f, 0.5f)] public float clusterScale = 0.08f;
        [Range(0f, 1f), Tooltip("0 = flores repartidas parejo; 1 = solo en manchas.")]
        public float clusterStrength = 0.6f;

        [Header("Ajuste del modelo")]
        public RotationMode rotationMode = RotationMode.Steps90;
        [Tooltip("Rotación fija para corregir modelos importados de lado (p. ej. X = -90 o 180).")]
        public Vector3 rotationOffset = Vector3.zero;
        [Tooltip("Escala para que 1 stud del modelo mida 1 unidad de Unity (igual que el terreno).")]
        public float modelScale = 1f;
        [Tooltip("Variación de tamaño aleatoria (mín, máx) multiplicada por Model Scale.")]
        public Vector2 scaleRange = Vector2.one;
        [Tooltip("Apoya la parte más baja del modelo justo sobre la plate (el stud queda dentro de la base de la flor).")]
        public bool alignBottomToSurface = true;
        [Tooltip("Desplazamiento vertical extra, en unidades (1 plate = 0.4).")]
        public float heightOffset = 0f;
        [Tooltip("Quitar los colliders que traiga el prefab (ahorra rendimiento).")]
        public bool removeColliders = true;

        [SerializeField, HideInInspector] Transform generatedRoot;
        [SerializeField, HideInInspector] int lastCount;

        [NonSerialized] IBrickSurface subscribed;

        public int FlowerCount => generatedRoot != null ? lastCount : 0;

        /// <summary>El terreno asociado (el campo Terrain o el del mismo GameObject).</summary>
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

        // ------------------------------------------------------------------
        // Suscripción al terreno
        // ------------------------------------------------------------------

        void OnEnable() => Subscribe();
        void OnDisable() => Unsubscribe();

        void OnValidate()
        {
            if (terrain != null && !(terrain is IBrickSurface))
            {
                Debug.LogWarning("BrickFlowerGarden: Terrain debe ser un BrickTerrainGenerator o BrickShapeTerrain.", this);
                terrain = null;
            }
            if (scaleRange.y < scaleRange.x) scaleRange.y = scaleRange.x;
            if (isActiveAndEnabled) Subscribe();
        }

        void Subscribe()
        {
            var s = Surface;
            if (ReferenceEquals(s, subscribed)) return;
            Unsubscribe();
            subscribed = s;
            if (s == null) return;
            s.Generated += OnTerrainGenerated;
            s.Cleared += OnTerrainCleared;
        }

        void Unsubscribe()
        {
            if (subscribed == null) return;
            subscribed.Generated -= OnTerrainGenerated;
            subscribed.Cleared -= OnTerrainCleared;
            subscribed = null;
        }

        void OnTerrainGenerated()
        {
            if (!autoRegenerate || this == null || !isActiveAndEnabled) return;
            try { Generate(); }
            catch (Exception e) { Debug.LogException(e, this); }
        }

        void OnTerrainCleared()
        {
            if (!autoRegenerate || this == null || !isActiveAndEnabled) return;
            Clear();
        }

        // ------------------------------------------------------------------
        // Generación
        // ------------------------------------------------------------------

        /// <summary>Borra las flores anteriores y planta nuevas. Devuelve cuántas se plantaron.</summary>
        [ContextMenu("Generar flores")]
        public int Generate()
        {
            Clear();

            var s = Surface;
            if (s == null)
            {
                Debug.LogWarning("BrickFlowerGarden: no encuentro el terreno. Ponlo en el mismo GameObject que BrickTerrainGenerator o BrickShapeTerrain.", this);
                return 0;
            }
            if (!s.HasSurfaceData)
            {
                Debug.LogWarning("BrickFlowerGarden: el terreno no tiene datos en memoria (Unity los borra al recompilar o reabrir la escena). " +
                                 "Pulsa \"Generar terreno\" o \"Regenerar terreno y flores\".", this);
                return 0;
            }

            var variants = new List<FlowerVariant>();
            float totalWeight = 0f;
            if (flowers != null)
                foreach (var v in flowers)
                    if (v != null && v.IsValid) { variants.Add(v); totalWeight += v.weight; }
            if (variants.Count == 0)
            {
                Debug.LogWarning("BrickFlowerGarden: asigna al menos un Prefab (o Mesh) en Flowers.", this);
                return 0;
            }

            var mats = new List<Material>();
            if (flowerMaterials != null)
                foreach (var m in flowerMaterials)
                    if (m != null) mats.Add(m);

            var terrainT = ((Component)s).transform;
            var root = new GameObject(ROOT_NAME).transform;
            root.SetParent(terrainT, false);
            generatedRoot = root;

            var rng = new System.Random(seed);
            float ox = rng.Next(0, 5000) + 0.37f, oz = rng.Next(0, 5000) + 0.71f;

            var cells = new List<Vector2Int>();
            for (int x = 0; x < s.GridWidth; x++)
                for (int z = 0; z < s.GridDepth; z++)
                    if (CanHost(s, x, z)) cells.Add(new Vector2Int(x, z));
            Shuffle(cells, rng);

            var occupied = new HashSet<Vector2Int>();
            int count = 0;
            foreach (var c in cells)
            {
                if (count >= maxFlowers) break;
                double p = density * ClusterFactor(c, ox, oz);
                if (rng.NextDouble() >= p) continue;
                if (TooClose(occupied, c)) continue;

                occupied.Add(c);
                Spawn(PickVariant(variants, totalWeight, rng), s, terrainT, root, c, mats, rng);
                count++;
            }

            lastCount = count;
            return count;
        }

        [ContextMenu("Limpiar flores")]
        public void Clear()
        {
            if (generatedRoot != null) DestroyObj(generatedRoot.gameObject);
            generatedRoot = null;
            lastCount = 0;
        }

        bool CanHost(IBrickSurface s, int x, int z)
        {
            if (!s.IsInside(x, z) || !s.IsFullCell(x, z)) return false;

            int surf = s.SurfaceAt(x, z);
            if (surf < 0 || surf > 30 || ((int)allowedSurfaces & (1 << surf)) == 0) return false;

            int h = s.HeightAt(x, z);
            if (avoidWater && s.HasWater && h <= s.WaterLevelPlates) return false;

            if (avoidEdges)
            {
                if (!SameHeight(s, x - 1, z, h) || !SameHeight(s, x + 1, z, h) ||
                    !SameHeight(s, x, z - 1, h) || !SameHeight(s, x, z + 1, h)) return false;
            }
            return true;
        }

        static bool SameHeight(IBrickSurface s, int x, int z, int h) =>
            s.IsInside(x, z) && s.IsFullCell(x, z) && s.HeightAt(x, z) == h;

        float ClusterFactor(Vector2Int c, float ox, float oz)
        {
            if (clusterStrength <= 0f) return 1f;
            float n = Mathf.PerlinNoise((c.x + ox) * clusterScale, (c.y + oz) * clusterScale);
            float t = Mathf.Clamp01((n - 0.3f) / 0.4f);
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(1f, 2f * t, clusterStrength);
        }

        bool TooClose(HashSet<Vector2Int> occupied, Vector2Int c)
        {
            int r = minSpacing - 1;
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                    if (occupied.Contains(new Vector2Int(c.x + dx, c.y + dz))) return true;
            return false;
        }

        static FlowerVariant PickVariant(List<FlowerVariant> list, float total, System.Random rng)
        {
            float r = (float)rng.NextDouble() * total;
            foreach (var v in list)
            {
                r -= v.weight;
                if (r <= 0f) return v;
            }
            return list[list.Count - 1];
        }

        void Spawn(FlowerVariant v, IBrickSurface s, Transform terrainT, Transform root, Vector2Int c,
                   List<Material> mats, System.Random rng)
        {
            GameObject go;
            Vector3 baseScale = Vector3.one;
            if (v.prefab != null)
            {
                go = Instantiate(v.prefab, root);
                baseScale = v.prefab.transform.localScale;
            }
            else
            {
                go = new GameObject();
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = v.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = v.meshMaterial;
            }
            go.name = $"{v.name}_{c.x}_{c.y}";

            // Posición: centro del stud, sobre la cara superior de la plate
            var local = new Vector3(c.x + 0.5f, s.HeightAt(c.x, c.y) * PLATE, c.y + 0.5f);

            float yaw = 0f;
            if (rotationMode == RotationMode.Steps90) yaw = rng.Next(4) * 90f;
            else if (rotationMode == RotationMode.Free) yaw = (float)rng.NextDouble() * 360f;

            float sc = modelScale * Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());

            var t = go.transform;
            t.localPosition = local;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(rotationOffset);
            t.localScale = baseScale * sc;

            if (removeColliders)
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    DestroyObj(col);

            if (alignBottomToSurface && TryGetBounds(go, out var b))
            {
                float targetY = terrainT.TransformPoint(local).y;
                t.position += Vector3.up * (targetY - b.min.y);
            }
            t.position += Vector3.up * heightOffset;

            if (v.applyRandomColor && mats.Count > 0) Paint(go, v.colorTargetFilter, mats, rng);
        }

        void Paint(GameObject go, string filter, List<Material> mats, System.Random rng)
        {
            string[] keys = null;
            if (!string.IsNullOrWhiteSpace(filter))
            {
                var parts = filter.Split(',');
                var list = new List<string>();
                foreach (var p in parts)
                {
                    var k = p.Trim();
                    if (k.Length > 0) list.Add(k);
                }
                if (list.Count > 0) keys = list.ToArray();
            }

            Material flowerMat = mats[rng.Next(mats.Count)];

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool wholeRenderer = keys == null || Matches(r.gameObject.name, keys);
                var slots = r.sharedMaterials;
                bool changed = false;
                Material pieceMat = colorMode == ColorMode.PerPiece ? mats[rng.Next(mats.Count)] : flowerMat;

                for (int i = 0; i < slots.Length; i++)
                {
                    if (!wholeRenderer && (slots[i] == null || !Matches(slots[i].name, keys))) continue;
                    slots[i] = pieceMat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = slots;
            }
        }

        static bool Matches(string name, string[] keys)
        {
            foreach (var k in keys)
                if (name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        static bool TryGetBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (!any) { bounds = r.bounds; any = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return any;
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        static void DestroyObj(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
