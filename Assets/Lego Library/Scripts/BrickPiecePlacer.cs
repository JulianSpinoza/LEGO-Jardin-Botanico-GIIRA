using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BrickTerrain
{
    /// <summary>
    /// Se añade al jugador. Con R aparece una ficha "fantasma" (con su prefab encima):
    ///  - gris: no hay sitio válido donde apunta (fuera del terreno, desnivel, agua...);
    ///  - verde: se puede colocar; el fantasma salta a los studs exactos donde quedará;
    ///  - rojo: se sobrepone a otra ficha; el fantasma se dibuja encima de ella.
    /// Clic izquierdo coloca la ficha. Q gira 90°, Tab o la rueda cambian de ficha, R o Esc salen.
    /// Las fichas y reglas salen del BrickPieceBoard del terreno al que se apunta.
    /// </summary>
    [AddComponentMenu("Brick Terrain/Brick Piece Placer (jugador)")]
    public class BrickPiecePlacer : MonoBehaviour
    {
        public enum AimMode
        {
            [InspectorName("Automático (cursor, o centro si el cursor está bloqueado)")] Auto = 0,
            [InspectorName("Centro de la pantalla")] ScreenCenter = 1,
            [InspectorName("Cursor del ratón")] MouseCursor = 2,
            [InspectorName("Área alrededor del jugador (se queda en el borde)")] AroundPlayer = 3,
        }

        [Header("Teclas")]
        public KeyCode toggleKey = KeyCode.R;
        [Tooltip("0 = clic izquierdo, 1 = derecho, 2 = central.")]
        [Range(0, 2)] public int placeMouseButton = 0;
        public KeyCode rotateKey = KeyCode.Q;
        public KeyCode nextPieceKey = KeyCode.Tab;
        [Tooltip("Cambiar de ficha con la rueda del ratón (desactívalo si la rueda hace zoom de la cámara).")]
        public bool mouseWheelChangesPiece = true;
        public KeyCode cancelKey = KeyCode.Escape;
        [Tooltip("Salir del modo colocar después de poner una ficha.")]
        public bool exitAfterPlacing = false;

        [Header("Apuntar")]
        [Tooltip("Área alrededor del jugador: apuntas con el cursor (o el centro si está bloqueado) y, si te sales del radio, " +
                 "la ficha se queda en el borde del área siguiendo la dirección del cursor. " +
                 "Los otros modos ponen la ficha gris si está más lejos que Max Reach.")]
        public AimMode aimMode = AimMode.AroundPlayer;
        [Tooltip("Cámara desde la que se apunta. Vacío = Camera.main.")]
        public Camera aimCamera;
        [Min(0f), Tooltip("Radio del área alrededor del jugador (unidades, 1 stud = 1). En los otros modos, distancia máxima. 0 = sin límite.")]
        public float maxReach = 8f;
        [Tooltip("Dibujar en el suelo el borde del área mientras colocas (solo en 'Área alrededor del jugador').")]
        public bool showArea = true;
        public Color areaColor = new Color(1f, 1f, 1f, 0.35f);
        [Range(0, 6), Tooltip("Si donde apuntas no cabe (desnivel o borde), busca un sitio válido a esta distancia en studs y salta ahí.")]
        public int snapSearchRadius = 2;
        [Tooltip("Terreno fijo. Vacío = el terreno (con BrickPieceBoard) al que se apunta.")]
        public BrickPieceBoard board;
        [Tooltip("Capas que puede tocar el rayo de apuntar.")]
        public LayerMask aimMask = ~0;
        [Tooltip("Marcar en rojo si la ficha caería encima del propio jugador.")]
        public bool blockOnPlayer = true;

        [Header("Fantasma")]
        [Tooltip("Material transparente para el fantasma. Vacío = se crea uno (Sprites/Default).")]
        public Material ghostMaterial;
        public Color neutralColor = new Color(0.65f, 0.65f, 0.65f, 0.35f);
        public Color validColor = new Color(0.2f, 1f, 0.3f, 0.45f);
        public Color blockedColor = new Color(1f, 0.15f, 0.15f, 0.45f);
        [Min(0f), Tooltip("Suavizado del movimiento del fantasma. 0 = salta sin suavizar.")]
        public float followSpeed = 25f;

        [Header("Fichas ya colocadas")]
        [Tooltip("Mientras estás en modo colocar, marcar con un borde de color las fichas ya puestas. " +
                 "El color y el ancho se configuran en el BrickPieceBoard del terreno.")]
        public bool highlightPlacedPieces = true;

        [Header("Ayuda en pantalla")]
        public bool showHelp = true;

        /// <summary>Se dispara al colocar una ficha.</summary>
        public event Action<GameObject> Placed;

        public bool IsPlacing { get; private set; }
        public int CurrentPiece => pieceIndex;
        public int CurrentRotation => rotation;
        public PlacementResult CurrentResult => result;

        int pieceIndex;
        int rotation;

        BrickPieceBoard refBoard;      // de dónde sale la forma del fantasma
        BrickPieceBoard targetBoard;   // terreno donde se colocaría
        PlacementResult result = PlacementResult.Invalid;
        Vector2Int targetOrigin;
        int targetHeight;

        GameObject ghost;
        Material ghostMat;
        BrickPieceBoard ghostBoard;
        int ghostIndex = -1, ghostRotation = -1, ghostVersion = -1;
        bool ghostPlaced;

        Collider[] ownColliders;
        static readonly RaycastHit[] hits = new RaycastHit[32];
        static List<Vector2Int> searchOffsets;

        // ------------------------------------------------------------------

        void Awake()
        {
            ownColliders = GetComponentsInChildren<Collider>();
        }

        void OnDisable() => SetPlacing(false);

        void OnDestroy()
        {
            DestroyGhost();
            if (ghostMat != null) Destroy(ghostMat);
            if (area != null) Destroy(area.gameObject);
            if (areaMat != null) Destroy(areaMat);
        }

        public void SetPlacing(bool on)
        {
            if (on)
            {
                refBoard = board != null ? board : FindObjectOfType<BrickPieceBoard>();
                if (refBoard == null || !EnsureValidPiece(refBoard))
                {
                    Debug.LogWarning("BrickPiecePlacer: no hay ningún terreno con BrickPieceBoard, o ninguna de sus fichas es válida " +
                                     "(revisa Min Piece Width).", this);
                    on = false;
                }
            }
            bool changed = IsPlacing != on;
            IsPlacing = on;
            if (!on) { DestroyGhost(); HideArea(); }
            if (changed && (highlightPlacedPieces || !on))
                foreach (var b in FindObjectsOfType<BrickPieceBoard>())
                    b.ShowOutlines(on && highlightPlacedPieces);
        }

        void Update()
        {
            if (Input.GetKeyDown(toggleKey)) SetPlacing(!IsPlacing);
            if (!IsPlacing) return;
            if (Input.GetKeyDown(cancelKey)) { SetPlacing(false); return; }

            if (Input.GetKeyDown(rotateKey)) rotation = (rotation + 1) % 4;
            int step = 0;
            if (Input.GetKeyDown(nextPieceKey)) step = 1;
            if (mouseWheelChangesPiece)
            {
                float wheel = Input.mouseScrollDelta.y;
                if (wheel > 0.01f) step = 1;
                else if (wheel < -0.01f) step = -1;
            }
            if (step != 0 && refBoard != null) StepPiece(refBoard, step);

            UpdateTarget(out Vector3 freePoint);
            UpdateGhost(freePoint);
            UpdateArea();

            if (Input.GetMouseButtonDown(placeMouseButton) && !PointerOverUI() &&
                result == PlacementResult.Valid && targetBoard != null)
            {
                var go = targetBoard.Place(pieceIndex, rotation, targetOrigin);
                if (go != null)
                {
                    Placed?.Invoke(go);
                    if (exitAfterPlacing) SetPlacing(false);
                }
            }
        }

        // ------------------------------------------------------------------
        // Dónde se apunta y si se puede colocar
        // ------------------------------------------------------------------

        void UpdateTarget(out Vector3 freePoint)
        {
            result = PlacementResult.Invalid;
            targetBoard = null;

            bool hasHit = GetAim(out Vector3 point, out Collider col, out freePoint);
            if (hasHit) freePoint = point;

            var b = board;
            if (b == null && hasHit) b = col.GetComponentInParent<BrickPieceBoard>();
            if (b != null && b != refBoard && b.PieceCount > 0)
            {
                refBoard = b;
                pieceIndex %= b.PieceCount;
                EnsureValidPiece(b);
            }
            if (b == null || !hasHit || !b.IsPieceValid(pieceIndex)) return;
            if (maxReach > 0f && aimMode != AimMode.AroundPlayer)
            {
                var d = point - transform.position;
                d.y = 0f;
                if (d.magnitude > maxReach) return;
            }

            var size = b.GetSize(pieceIndex, rotation);
            if (size == Vector2Int.zero) return;
            var local = b.Grid.InverseTransformPoint(point);
            var o0 = new Vector2Int(Mathf.RoundToInt(local.x - size.x * 0.5f), Mathf.RoundToInt(local.z - size.y * 0.5f));

            var r0 = Check(b, o0, out int h0);
            if (r0 != PlacementResult.Invalid)
            {
                Set(b, r0, o0, h0);
                return;
            }

            // Donde se apunta no cabe (desnivel, borde, agua): buscar el sitio válido más cercano
            foreach (var off in SearchOffsets(snapSearchRadius))
            {
                var o = o0 + off;
                if (Check(b, o, out int h) == PlacementResult.Valid)
                {
                    Set(b, PlacementResult.Valid, o, h);
                    return;
                }
            }
        }

        void Set(BrickPieceBoard b, PlacementResult r, Vector2Int origin, int h)
        {
            targetBoard = b;
            result = r;
            targetOrigin = origin;
            targetHeight = h;
        }

        PlacementResult Check(BrickPieceBoard b, Vector2Int origin, out int h)
        {
            var r = b.Evaluate(pieceIndex, rotation, origin, out h);
            if (r == PlacementResult.Valid && blockOnPlayer && OverlapsPlayer(b, origin, h))
                r = PlacementResult.Overlap;
            return r;
        }

        bool OverlapsPlayer(BrickPieceBoard b, Vector2Int origin, int h)
        {
            var cells = b.GetCells(pieceIndex, rotation);
            if (cells == null || ownColliders == null) return false;
            var grid = b.Grid;
            float y0 = h * BrickPieceBoard.PLATE + 0.05f;
            float y1 = y0 + b.PieceHeight + 0.5f;

            foreach (var oc in ownColliders)
            {
                if (oc == null || !oc.enabled || oc.isTrigger) continue;
                var pb = oc.bounds;
                foreach (var c in cells)
                {
                    var g = origin + c;
                    var cb = new Bounds(grid.TransformPoint(new Vector3(g.x + 0.05f, y0, g.y + 0.05f)), Vector3.zero);
                    cb.Encapsulate(grid.TransformPoint(new Vector3(g.x + 0.95f, y1, g.y + 0.95f)));
                    if (cb.Intersects(pb)) return true;
                }
            }
            return false;
        }

        /// <summary>Punto apuntado. freePoint = dónde dibujar el fantasma gris si no se toca nada.</summary>
        bool GetAim(out Vector3 point, out Collider col, out Vector3 freePoint)
        {
            point = Vector3.zero;
            col = null;
            var cam = aimCamera != null ? aimCamera : Camera.main;
            Vector3 feet = transform.position;

            if (cam == null)
            {
                // Sin cámara: justo delante del jugador
                var fwd = transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                freePoint = feet + fwd.normalized * 3f;
                return RaycastDown(freePoint, out point, out col);
            }

            bool center = aimMode == AimMode.ScreenCenter ||
                          (aimMode != AimMode.MouseCursor && Cursor.lockState == CursorLockMode.Locked);
            Vector3 sp = center ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f) : Input.mousePosition;
            var ray = cam.ScreenPointToRay(sp);
            float camToPlayer = Vector3.Distance(cam.transform.position, feet);
            bool hit = RaycastFirst(ray, 200f, out point, out col);

            if (aimMode != AimMode.AroundPlayer || maxReach <= 0f)
            {
                freePoint = hit ? point : ray.GetPoint(camToPlayer + 3f);
                return hit;
            }

            // Área alrededor del jugador: si el punto queda fuera del radio, se lleva al borde
            Vector3 aim = point;
            if (!hit)
            {
                // Apuntando al cielo o al vacío: se usa el plano a la altura de los pies
                var plane = new Plane(Vector3.up, feet);
                aim = plane.Raycast(ray, out float enter) && enter > 0f ? ray.GetPoint(enter) : ray.GetPoint(camToPlayer + maxReach);
            }
            var flat = aim - feet;
            flat.y = 0f;
            if (hit && flat.magnitude <= maxReach)
            {
                freePoint = point;
                return true;
            }

            if (flat.sqrMagnitude < 1e-6f) flat = transform.forward;
            flat.y = 0f;
            var edge = feet + flat.normalized * Mathf.Min(flat.magnitude, maxReach);
            freePoint = edge;
            return RaycastDown(edge, out point, out col);
        }

        /// <summary>Primer collider que toca el rayo, sin contar al jugador ni al fantasma.</summary>
        bool RaycastFirst(Ray ray, float maxDist, out Vector3 point, out Collider col)
        {
            point = Vector3.zero;
            col = null;
            int n = Physics.RaycastNonAlloc(ray, hits, maxDist, aimMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= best || IsOwn(h.collider)) continue;
                best = h.distance;
                point = h.point;
                col = h.collider;
            }
            return col != null;
        }

        /// <summary>Lo que hay debajo de un punto (busca desde bien arriba).</summary>
        bool RaycastDown(Vector3 p, out Vector3 point, out Collider col)
        {
            float top = Mathf.Max(p.y, transform.position.y) + 50f;
            return RaycastFirst(new Ray(new Vector3(p.x, top, p.z), Vector3.down), 200f, out point, out col);
        }

        bool EnsureValidPiece(BrickPieceBoard b)
        {
            if (b == null || b.PieceCount == 0) return false;
            pieceIndex = Mathf.Clamp(pieceIndex, 0, b.PieceCount - 1);
            if (b.IsPieceValid(pieceIndex)) return true;
            return StepPiece(b, 1);
        }

        /// <summary>Pasa a la siguiente (o anterior) ficha válida.</summary>
        bool StepPiece(BrickPieceBoard b, int step)
        {
            int n = b.PieceCount;
            int idx = pieceIndex;
            for (int k = 0; k < n; k++)
            {
                idx = ((idx + step) % n + n) % n;
                if (b.IsPieceValid(idx)) { pieceIndex = idx; return true; }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Borde del área
        // ------------------------------------------------------------------

        LineRenderer area;
        Material areaMat;
        const int AREA_SEGMENTS = 64;

        void UpdateArea()
        {
            if (!showArea || aimMode != AimMode.AroundPlayer || maxReach <= 0f) { HideArea(); return; }
            if (area == null)
            {
                var go = new GameObject("BrickPlacerArea");
                go.layer = 2;
                area = go.AddComponent<LineRenderer>();
                area.loop = true;
                area.useWorldSpace = true;
                area.positionCount = AREA_SEGMENTS;
                area.widthMultiplier = 0.06f;
                area.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                area.receiveShadows = false;
                EnsureGhostMaterial();
                areaMat = new Material(ghostMat) { name = "BrickPlacerArea (instancia)" };
                area.sharedMaterial = areaMat;
            }
            area.gameObject.SetActive(true);
            if (areaMat.HasProperty("_BaseColor")) areaMat.SetColor("_BaseColor", areaColor);
            if (areaMat.HasProperty("_Color")) areaMat.SetColor("_Color", areaColor);

            var c = transform.position + Vector3.up * 0.08f;
            for (int i = 0; i < AREA_SEGMENTS; i++)
            {
                float a = i * Mathf.PI * 2f / AREA_SEGMENTS;
                area.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * maxReach);
            }
        }

        void HideArea()
        {
            if (area != null) area.gameObject.SetActive(false);
        }

        bool IsOwn(Collider c) => c.transform.IsChildOf(transform) || (ghost != null && c.transform.IsChildOf(ghost.transform));

        static bool PointerOverUI() =>
            EventSystem.current != null && Cursor.lockState != CursorLockMode.Locked &&
            EventSystem.current.IsPointerOverGameObject();

        static List<Vector2Int> SearchOffsets(int radius)
        {
            if (searchOffsets == null)
            {
                searchOffsets = new List<Vector2Int>();
                for (int x = -6; x <= 6; x++)
                    for (int z = -6; z <= 6; z++)
                        if (x != 0 || z != 0) searchOffsets.Add(new Vector2Int(x, z));
                searchOffsets.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            }
            var list = new List<Vector2Int>();
            foreach (var o in searchOffsets)
                if (Mathf.Abs(o.x) <= radius && Mathf.Abs(o.y) <= radius) list.Add(o);
            return list;
        }

        // ------------------------------------------------------------------
        // Fantasma
        // ------------------------------------------------------------------

        void UpdateGhost(Vector3 freePoint)
        {
            if (refBoard == null) { DestroyGhost(); return; }

            if (ghost == null || ghostBoard != refBoard || ghostIndex != pieceIndex ||
                ghostRotation != rotation || ghostVersion != refBoard.Version)
                BuildGhost();
            if (ghost == null) return;

            var grid = refBoard.Grid;
            Vector3 targetPos;
            Quaternion targetRot = grid.rotation;
            bool snapped = result != PlacementResult.Invalid && targetBoard == refBoard;

            if (snapped)
            {
                // Justo sobre los studs donde quedaría (un poco elevado para que no parpadee con el terreno)
                targetPos = refBoard.OriginToWorld(targetOrigin, targetHeight) + grid.up * 0.01f;
            }
            else
            {
                // Gris: flota centrado en el punto apuntado
                var size = refBoard.GetSize(pieceIndex, rotation);
                var half = grid.TransformVector(new Vector3(size.x * 0.5f, 0f, size.y * 0.5f));
                targetPos = freePoint - half + grid.up * 0.05f;
            }

            var t = ghost.transform;
            if (!ghostPlaced || followSpeed <= 0f)
            {
                t.SetPositionAndRotation(targetPos, targetRot);
                ghostPlaced = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
                t.SetPositionAndRotation(Vector3.Lerp(t.position, targetPos, k), Quaternion.Slerp(t.rotation, targetRot, k));
            }

            Color c = result == PlacementResult.Valid && snapped ? validColor
                    : result == PlacementResult.Overlap && snapped ? blockedColor
                    : neutralColor;
            SetGhostColor(c);
        }

        void BuildGhost()
        {
            DestroyGhost();
            var b = refBoard;
            var mesh = b.GetPieceMesh(pieceIndex, rotation);
            if (mesh == null) return;
            EnsureGhostMaterial();

            ghost = new GameObject("BrickPieceGhost");
            ghost.layer = 2; // Ignore Raycast
            var grid = b.Grid;
            ghost.transform.localScale = grid.lossyScale;

            AddGhostRenderer(ghost.transform, "Ficha", mesh, Matrix4x4.identity);

            if (b.TryGetPrefabPose(pieceIndex, rotation, out var pose))
            {
                var pr = new GameObject(pose.prefab.name).transform;
                pr.gameObject.layer = 2;
                pr.SetParent(ghost.transform, false);
                pr.localPosition = pose.localPosition;
                pr.localRotation = pose.localRotation;
                pr.localScale = pose.localScale;
                var parts = b.GetRenderParts(pose.prefab);
                if (parts != null)
                    for (int i = 0; i < parts.Count; i++)
                        AddGhostRenderer(pr, $"Parte_{i}", parts[i].mesh, parts[i].relative);
            }

            ghostBoard = b;
            ghostIndex = pieceIndex;
            ghostRotation = rotation;
            ghostVersion = b.Version;
            ghostPlaced = false;
        }

        void AddGhostRenderer(Transform parent, string name, Mesh mesh, Matrix4x4 local)
        {
            var go = new GameObject(name);
            go.layer = 2;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = local.GetColumn(3);
            t.localRotation = local.rotation;
            t.localScale = local.lossyScale;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (int i = 0; i < mats.Length; i++) mats[i] = ghostMat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void EnsureGhostMaterial()
        {
            if (ghostMat != null) return;
            if (ghostMaterial != null)
            {
                ghostMat = new Material(ghostMaterial);
            }
            else
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null)
                {
                    Debug.LogWarning("BrickPiecePlacer: no encuentro el shader Sprites/Default. Asigna un material transparente en Ghost Material.", this);
                    sh = Shader.Find("Unlit/Color");
                }
                ghostMat = new Material(sh);
            }
            ghostMat.name = "BrickPieceGhost (instancia)";
            ghostMat.renderQueue = 3000;
        }

        Color lastColor = new Color(-1, -1, -1, -1);

        void SetGhostColor(Color c)
        {
            if (ghostMat == null || c == lastColor) return;
            lastColor = c;
            if (ghostMat.HasProperty("_BaseColor")) ghostMat.SetColor("_BaseColor", c);
            if (ghostMat.HasProperty("_Color")) ghostMat.SetColor("_Color", c);
        }

        void DestroyGhost()
        {
            if (ghost != null) Destroy(ghost);
            ghost = null;
            ghostBoard = null;
            ghostIndex = ghostRotation = ghostVersion = -1;
        }

        // ------------------------------------------------------------------

        void OnGUI()
        {
            if (!showHelp || !IsPlacing || refBoard == null) return;
            var def = refBoard.GetDef(pieceIndex);
            string estado = result == PlacementResult.Valid ? "se puede colocar"
                          : result == PlacementResult.Overlap ? "ocupado"
                          : "busca un sitio plano";
            string text = $"Ficha: {(def != null ? def.name : "?")} ({pieceIndex + 1}/{refBoard.PieceCount})  ·  {estado}\n" +
                          $"Clic: colocar   {rotateKey}: girar   {nextPieceKey}" +
                          (mouseWheelChangesPiece ? "/rueda" : "") + $": cambiar   {toggleKey}: salir";
            var style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 14, wordWrap = false };
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(12, Screen.height - size.y - 12, size.x + 16, size.y + 4), text, style);
        }
    }
}
