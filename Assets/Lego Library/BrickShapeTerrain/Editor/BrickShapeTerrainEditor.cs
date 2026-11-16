using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace BrickTerrain.EditorTools
{
    /// <summary>
    /// Inspector y herramienta de Scene view para BrickShapeTerrain:
    /// arrastrar vértices (con imantado a ángulos LEGO), Shift + clic para borrar,
    /// clic en el punto blanco de un tramo para insertar un vértice.
    /// </summary>
    [CustomEditor(typeof(BrickShapeTerrain))]
    public class BrickShapeTerrainEditor : UnityEditor.Editor
    {
        static readonly Color ColStraight = new Color(1f, 0.85f, 0.2f);
        static readonly Color ColWedge = new Color(0.3f, 0.9f, 0.4f);
        static readonly Color ColInvalid = new Color(1f, 0.25f, 0.2f);
        static readonly Color ColPiece = new Color(1f, 0.55f, 0.2f, 0.35f);
        static readonly Color ColPieceLine = new Color(1f, 0.55f, 0.2f, 0.9f);
        static readonly Color ColFallback = new Color(1f, 0.2f, 0.2f, 0.45f);

        GUIStyle labelStyle;

        public override void OnInspectorGUI()
        {
            var t = (BrickShapeTerrain)target;

            EditorGUILayout.HelpBox(
                "Scene view:\n" +
                "• Arrastra los puntos para mover vértices (se imantan a ángulos LEGO).\n" +
                "• Clic en el punto blanco de un tramo: inserta un vértice.\n" +
                "• Shift + clic en un vértice: lo borra.\n" +
                "Colores: verde = wedges, amarillo = recto, rojo = no se puede armar.",
                MessageType.Info);

            DrawPlanSummary(t);

            EditorGUILayout.Space(4);
            if (GUILayout.Button("Generar terreno", GUILayout.Height(32))) Run(t);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Nueva semilla"))
            {
                Undo.RecordObject(t, "Nueva semilla");
                t.seed = Random.Range(0, 1000000);
                Run(t);
            }
            if (GUILayout.Button("Limpiar"))
            {
                t.Clear();
                MarkDirty(t);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Formas de ejemplo", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Octágono + rombo")) SetPreset(t, 0);
            if (GUILayout.Button("Hexágono 63°")) SetPreset(t, 1);
            if (GUILayout.Button("Isla irregular")) SetPreset(t, 2);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.LabelField("Anillos", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Contorno")) AddRing(t, false);
            if (GUILayout.Button("+ Hueco")) AddRing(t, true);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);
            DrawDefaultInspector();
        }

        void DrawPlanSummary(BrickShapeTerrain t)
        {
            var plan = t.GetPlan();
            if (!plan.Valid)
            {
                EditorGUILayout.HelpBox(string.Join("\n", plan.errors), MessageType.Error);
                return;
            }

            var counts = new SortedDictionary<string, int>();
            int used = 0;
            foreach (var p in plan.pieces)
            {
                if (p.removed) continue;
                used++;
                counts.TryGetValue(p.name, out int c);
                counts[p.name] = c + 1;
            }

            var lines = new List<string> { $"Área: {plan.width} × {plan.depth} studs · {used} wedges por capa" };
            foreach (var kv in counts) lines.Add($"   {kv.Value} × {kv.Key}");
            if (plan.invalidEdges > 0) lines.Add($"{plan.invalidEdges} tramos no se pueden armar con wedges (en rojo).");
            if (plan.removedPieces > 0) lines.Add($"{plan.removedPieces} wedges quitadas en uniones que no calzan.");
            if (plan.fallbackCells.Count > 0) lines.Add($"{plan.fallbackCells.Count} celdas quedan como escalón (cuadros rojos).");

            bool warn = plan.invalidEdges > 0 || plan.fallbackCells.Count > 0;
            EditorGUILayout.HelpBox(string.Join("\n", lines), warn ? MessageType.Warning : MessageType.None);
        }

        static void Run(BrickShapeTerrain t)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            t.Generate();
            Debug.Log($"BrickShapeTerrain generado en {sw.ElapsedMilliseconds} ms");
            MarkDirty(t);
        }

        static void MarkDirty(BrickShapeTerrain t)
        {
            EditorUtility.SetDirty(t);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
        }

        static void SetPreset(BrickShapeTerrain t, int index)
        {
            Undo.RecordObject(t, "Forma de ejemplo");
            t.rings = BrickShapeTerrain.CreatePreset(index);
            MarkDirty(t);
            SceneView.RepaintAll();
        }

        static void AddRing(BrickShapeTerrain t, bool hole)
        {
            Undo.RecordObject(t, hole ? "Agregar hueco" : "Agregar contorno");
            var plan = t.GetPlan();
            int cx = plan.Valid ? plan.width / 2 : 8;
            int cz = plan.Valid ? plan.depth / 2 : 8;
            int r = hole ? 4 : 8;
            if (!hole && plan.Valid) cx = plan.width + r + 4; // contorno nuevo al lado, para no cruzarse
            cx = Mathf.Max(r, cx);
            cz = Mathf.Max(r, cz);
            t.rings.Add(new ShapeRing(hole,
                new Vector2Int(cx - r, cz - r), new Vector2Int(cx + r, cz - r),
                new Vector2Int(cx + r, cz + r), new Vector2Int(cx - r, cz + r)));
            MarkDirty(t);
            SceneView.RepaintAll();
        }

        // ------------------------------------------------------------------
        // Scene view
        // ------------------------------------------------------------------

        void OnSceneGUI()
        {
            var t = (BrickShapeTerrain)target;
            if (t.rings == null) return;

            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Color.white } };
            }

            var oldMatrix = Handles.matrix;
            Handles.matrix = t.transform.localToWorldMatrix;
            float y = 0.05f;

            var plan = t.GetPlan();
            if (t.showPiecePreview && plan.Valid) DrawPlanPreview(plan, y);

            for (int r = 0; r < t.rings.Count; r++)
            {
                var ring = t.rings[r];
                if (ring == null || ring.points == null || ring.points.Count < 2) continue;
                var pts = ring.points;
                int n = pts.Count;

                // Tramos
                for (int i = 0; i < n; i++)
                {
                    var a = pts[i];
                    var b = pts[(i + 1) % n];
                    var info = BrickOutlinePlanner.Classify(a, b, t.wedgeCatalog);
                    Handles.color = info.kind == EdgeKind.Wedge ? ColWedge
                                  : info.kind == EdgeKind.Straight ? ColStraight : ColInvalid;
                    var pa = new Vector3(a.x, y, a.y);
                    var pb = new Vector3(b.x, y, b.y);
                    Handles.DrawAAPolyLine(ring.isHole ? 3f : 5f, pa, pb);

                    var mid = (pa + pb) * 0.5f;
                    if (t.showEdgeLabels || info.kind == EdgeKind.Invalid)
                        Handles.Label(mid + Vector3.up * 0.3f, info.label, labelStyle);

                    // Insertar vértice
                    Handles.color = Color.white;
                    float ms = HandleUtility.GetHandleSize(mid) * 0.04f;
                    if (Handles.Button(mid, Quaternion.identity, ms, ms * 1.5f, Handles.DotHandleCap))
                    {
                        Undo.RecordObject(t, "Insertar vértice");
                        var np = new Vector2Int(Mathf.RoundToInt(mid.x), Mathf.RoundToInt(mid.z));
                        if (np != a && np != b)
                        {
                            pts.Insert(i + 1, np);
                            MarkDirty(t);
                        }
                        Handles.matrix = oldMatrix;
                            return;
                    }
                }

                // Vértices
                for (int i = 0; i < n; i++)
                {
                    var p = pts[i];
                    var pos = new Vector3(p.x, y, p.y);
                    float size = HandleUtility.GetHandleSize(pos) * 0.08f;

                    if (Event.current.shift)
                    {
                        Handles.color = ColInvalid;
                        if (Handles.Button(pos, Quaternion.identity, size, size, Handles.SphereHandleCap) && n > 3)
                        {
                            Undo.RecordObject(t, "Borrar vértice");
                            pts.RemoveAt(i);
                            MarkDirty(t);
                            Handles.matrix = oldMatrix;
                            return;
                        }
                        continue;
                    }

                    Handles.color = ring.isHole ? new Color(0.5f, 0.8f, 1f) : Color.white;
                    EditorGUI.BeginChangeCheck();
                    var moved = Handles.Slider2D(pos, Vector3.up, Vector3.right, Vector3.forward, size,
                                                 Handles.SphereHandleCap, Vector2.zero);
                    if (EditorGUI.EndChangeCheck())
                    {
                        var raw = new Vector2(moved.x, moved.z);
                        var snapped = t.snapToLegoAngles
                            ? BrickOutlinePlanner.SnapVertex(pts, i, raw, t.wedgeCatalog)
                            : new Vector2Int(Mathf.Max(0, Mathf.RoundToInt(raw.x)), Mathf.Max(0, Mathf.RoundToInt(raw.y)));
                        if (snapped != p)
                        {
                            Undo.RecordObject(t, "Mover vértice");
                            pts[i] = snapped;
                            MarkDirty(t);
                        }
                    }
                }
            }

            Handles.matrix = oldMatrix;
        }

        static void DrawPlanPreview(OutlinePlan plan, float y)
        {
            foreach (var piece in plan.pieces)
            {
                if (piece.removed) continue;
                var verts = new Vector3[piece.poly.Count];
                for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(piece.poly[i].x, y, piece.poly[i].y);
                Handles.color = ColPiece;
                Handles.DrawAAConvexPolygon(verts);
                Handles.color = ColPieceLine;
                var loop = new Vector3[verts.Length + 1];
                verts.CopyTo(loop, 0);
                loop[verts.Length] = verts[0];
                Handles.DrawAAPolyLine(1.5f, loop);
            }

            foreach (var c in plan.fallbackCells)
            {
                var quad = new[]
                {
                    new Vector3(c.x, y, c.y), new Vector3(c.x + 1, y, c.y),
                    new Vector3(c.x + 1, y, c.y + 1), new Vector3(c.x, y, c.y + 1),
                };
                Handles.DrawSolidRectangleWithOutline(quad, ColFallback, ColInvalid);
            }
        }
    }
}
