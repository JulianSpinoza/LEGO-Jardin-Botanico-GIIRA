using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    /// <summary>
    /// Un polígono cerrado del contorno. Los vértices están en studs enteros (X, Z locales).
    /// Si isHole es true, marca un espacio vacío dentro del terreno.
    /// </summary>
    [Serializable]
    public class ShapeRing
    {
        [Tooltip("Marca este anillo como un hueco (espacio vacío dentro del terreno).")]
        public bool isHole;
        public List<Vector2Int> points = new List<Vector2Int>();

        public ShapeRing() { }

        public ShapeRing(bool hole, params Vector2Int[] pts)
        {
            isHole = hole;
            points.AddRange(pts);
        }
    }

    public enum EdgeKind { Straight, Wedge, Invalid }

    /// <summary>Clasificación de un tramo del contorno.</summary>
    public struct EdgeInfo
    {
        public EdgeKind kind;
        public int k;        // pendiente 1:k (solo Wedge)
        public int major;    // 0 = el tramo avanza sobre todo en X, 1 = en Z, -1 = 45° (se decide con los vecinos)
        public int length;   // largo en el eje principal (studs)
        public string label; // texto para la Scene view
    }

    /// <summary>Una wedge plate real colocada sobre un tramo inclinado.</summary>
    public class OutlinePiece
    {
        public List<Vector2> poly;
        public string name;
        public bool tile;
        public int ring, edge;
        public bool removed;
        public string removedReason;
        public float area;
        public readonly List<Vector2Int> cells = new List<Vector2Int>();
    }

    /// <summary>Resultado del planeador: qué celdas son terreno y qué wedges van en el contorno.</summary>
    public class OutlinePlan
    {
        public int width, depth;
        public float[,] coverage;  // fracción de cada celda dentro del contorno (0..1)
        public bool[,] inside;     // la celda se construye
        public int[,] owner;       // índice de la wedge dueña de la celda, -1 si es plate normal
        public readonly List<OutlinePiece> pieces = new List<OutlinePiece>();
        public readonly List<Vector2Int> fallbackCells = new List<Vector2Int>();
        public readonly List<string> errors = new List<string>();
        public int invalidEdges;
        public int removedPieces;

        public bool Valid => errors.Count == 0;

        public bool IsInside(int x, int z) =>
            inside != null && x >= 0 && z >= 0 && x < width && z < depth && inside[x, z];

        /// <summary>Forma real de la celda: cuadrado completo o la parte que cubre su wedge.</summary>
        public List<Vector2> CellShape(int x, int z)
        {
            if (!IsInside(x, z)) return new List<Vector2>();
            int o = owner[x, z];
            if (o < 0) return Poly2D.Rect(x, z, 1, 1);
            return BrickOutlinePlanner.ClipToCell(pieces[o].poly, x, z);
        }
    }

    /// <summary>
    /// Convierte polígonos (contornos y huecos) en un plan construible solo con piezas LEGO reales:
    /// los tramos inclinados se llenan con cadenas de wedge plates del catálogo; si en alguna unión
    /// no cabe una pieza real, esas celdas quedan como escalón (plate completa o vacío).
    /// </summary>
    public static class BrickOutlinePlanner
    {
        const float AREA_EPS = 1e-4f;
        const float EXACT_EPS = 2e-3f;

        public static float SlopeAngle(int k) => Mathf.Atan(k) * Mathf.Rad2Deg;

        // ------------------------------------------------------------------
        // Clasificación de tramos
        // ------------------------------------------------------------------

        public static EdgeInfo Classify(Vector2Int a, Vector2Int b, WedgeDef[] catalog)
        {
            int dx = b.x - a.x, dz = b.y - a.y;
            int ax = Mathf.Abs(dx), az = Mathf.Abs(dz);
            var info = new EdgeInfo { major = az > ax ? 1 : 0 };

            if (ax == 0 && az == 0)
            {
                info.kind = EdgeKind.Invalid;
                info.label = "Largo 0";
                return info;
            }
            if (ax == 0 || az == 0)
            {
                info.kind = EdgeKind.Straight;
                info.length = ax + az;
                info.label = $"Recto · {info.length}";
                return info;
            }

            int big = Mathf.Max(ax, az), small = Mathf.Min(ax, az);
            info.length = big;
            if (big % small != 0)
            {
                info.kind = EdgeKind.Invalid;
                info.label = $"Pendiente {small}:{big} no existe en LEGO";
                return info;
            }

            int k = big / small;
            info.k = k;
            var lengths = FamilyLengths(k, catalog);
            if (lengths.Count == 0)
            {
                info.kind = EdgeKind.Invalid;
                info.label = $"No hay wedges activas de 1:{k}";
                return info;
            }
            if (!CanFill(big, lengths))
            {
                info.kind = EdgeKind.Invalid;
                info.label = $"{SlopeAngle(k):0}°: largo {big} no se arma con piezas de {string.Join(", ", lengths)}";
                return info;
            }

            info.kind = EdgeKind.Wedge;
            info.label = $"{SlopeAngle(k):0}° (1:{k}) · {big}";
            if (ax == az) info.major = -1;
            return info;
        }

        static List<WedgeDef> Family(int k, WedgeDef[] catalog)
        {
            var list = new List<WedgeDef>();
            if (catalog == null) return list;
            foreach (var w in catalog)
                if (w != null && w.enabled && w.SlopeK == k) list.Add(w);
            return list;
        }

        static List<int> FamilyLengths(int k, WedgeDef[] catalog)
        {
            var lengths = new List<int>();
            foreach (var w in Family(k, catalog))
                if (!lengths.Contains(w.length)) lengths.Add(w.length);
            lengths.Sort();
            return lengths;
        }

        static bool[] Reachable(int total, IList<int> lengths)
        {
            var reach = new bool[total + 1];
            reach[0] = true;
            for (int n = 1; n <= total; n++)
                foreach (int l in lengths)
                    if (l <= n && reach[n - l]) { reach[n] = true; break; }
            return reach;
        }

        static bool CanFill(int total, IList<int> lengths) => Reachable(total, lengths)[total];

        /// <summary>Wedges que suman exactamente 'total', con las más chicas en los extremos.</summary>
        static List<WedgeDef> BuildChain(int total, List<WedgeDef> family, System.Random rng)
        {
            var lengths = new List<int>();
            foreach (var w in family) if (!lengths.Contains(w.length)) lengths.Add(w.length);
            var reach = Reachable(total, lengths);

            var chain = new List<WedgeDef>();
            var options = new List<WedgeDef>();
            int rem = total;
            while (rem > 0)
            {
                options.Clear();
                foreach (var w in family)
                    if (w.length <= rem && reach[rem - w.length]) options.Add(w);
                if (options.Count == 0) break;
                var pick = options[rng.Next(options.Count)];
                chain.Add(pick);
                rem -= pick.length;
            }

            if (chain.Count <= 2) return chain;
            // Las piezas chicas van en las puntas: si hay que quitar una en una unión, se pierde poco
            chain.Sort((p, q) => p.length.CompareTo(q.length));
            var middle = chain.GetRange(2, chain.Count - 2);
            for (int i = middle.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (middle[i], middle[j]) = (middle[j], middle[i]);
            }
            var ordered = new List<WedgeDef>(chain.Count) { chain[0] };
            ordered.AddRange(middle);
            ordered.Add(chain[1]);
            return ordered;
        }

        // ------------------------------------------------------------------
        // Plan completo
        // ------------------------------------------------------------------

        public static OutlinePlan Plan(IList<ShapeRing> rings, WedgeDef[] catalog, int seed)
        {
            var plan = new OutlinePlan();
            var rng = new System.Random(seed);

            // 1) Validación básica
            if (rings == null || rings.Count == 0)
            {
                plan.errors.Add("No hay ningún contorno.");
                return plan;
            }

            var loops = new List<List<Vector2Int>>();
            int outers = 0;
            for (int r = 0; r < rings.Count; r++)
            {
                var ring = rings[r];
                if (ring == null || ring.points == null || ring.points.Count < 3)
                {
                    plan.errors.Add($"El anillo {r + 1} necesita al menos 3 vértices.");
                    continue;
                }
                var pts = new List<Vector2Int>(ring.points);
                for (int i = 0; i < pts.Count; i++)
                {
                    if (pts[i].x < 0 || pts[i].y < 0)
                        plan.errors.Add($"El anillo {r + 1} tiene coordenadas negativas (vértice {i + 1}).");
                    if (pts[i] == pts[(i + 1) % pts.Count])
                        plan.errors.Add($"El anillo {r + 1} tiene dos vértices repetidos seguidos ({i + 1}).");
                }

                // Exteriores en sentido antihorario y huecos en horario: el terreno queda siempre a la izquierda
                long area2 = SignedArea2(pts);
                if (area2 == 0) plan.errors.Add($"El anillo {r + 1} no tiene área.");
                if ((!ring.isHole && area2 < 0) || (ring.isHole && area2 > 0)) pts.Reverse();
                if (!ring.isHole) outers++;
                loops.Add(pts);
            }
            if (outers == 0) plan.errors.Add("Se necesita al menos un contorno que no sea hueco.");
            if (!plan.Valid) return plan;

            CheckIntersections(loops, plan.errors);
            if (!plan.Valid) return plan;

            foreach (var l in loops)
                foreach (var p in l)
                {
                    plan.width = Mathf.Max(plan.width, p.x);
                    plan.depth = Mathf.Max(plan.depth, p.y);
                }

            var floatLoops = new List<List<Vector2>>();
            foreach (var l in loops)
            {
                var f = new List<Vector2>(l.Count);
                foreach (var p in l) f.Add(new Vector2(p.x, p.y));
                floatLoops.Add(f);
            }

            // 2) Clasificar tramos (45°: toma el eje del vecino inclinado para que no choquen)
            var infos = new List<EdgeInfo[]>();
            foreach (var l in loops)
            {
                int n = l.Count;
                var arr = new EdgeInfo[n];
                for (int i = 0; i < n; i++) arr[i] = Classify(l[i], l[(i + 1) % n], catalog);
                for (int i = 0; i < n; i++)
                {
                    if (arr[i].kind != EdgeKind.Wedge || arr[i].major >= 0) continue;
                    var prev = arr[(i - 1 + n) % n];
                    var next = arr[(i + 1) % n];
                    if (prev.kind == EdgeKind.Wedge && prev.major >= 0) arr[i].major = prev.major;
                    else if (next.kind == EdgeKind.Wedge && next.major >= 0) arr[i].major = next.major;
                    else arr[i].major = 1;
                }
                for (int i = 0; i < n; i++) if (arr[i].kind == EdgeKind.Invalid) plan.invalidEdges++;
                infos.Add(arr);
            }

            // 3) Cobertura de cada celda
            ComputeCoverage(plan, loops, floatLoops);

            // 4) Cadenas de wedges en cada tramo inclinado
            for (int li = 0; li < loops.Count; li++)
            {
                var l = loops[li];
                for (int i = 0; i < l.Count; i++)
                {
                    var info = infos[li][i];
                    if (info.kind != EdgeKind.Wedge) continue;
                    var chain = BuildChain(info.length, Family(info.k, catalog), rng);
                    PlaceChain(plan, l[i], l[(i + 1) % l.Count], info.major, chain, li, i);
                }
            }

            // 5) Uniones: quitar wedges que no calzan exacto o que chocan con otra
            ResolvePieces(plan);

            // 6) Clasificación final de celdas
            plan.inside = new bool[plan.width, plan.depth];
            plan.owner = new int[plan.width, plan.depth];
            for (int x = 0; x < plan.width; x++)
                for (int z = 0; z < plan.depth; z++)
                    plan.owner[x, z] = -1;

            for (int p = 0; p < plan.pieces.Count; p++)
            {
                var piece = plan.pieces[p];
                if (piece.removed) continue;
                foreach (var c in piece.cells) plan.owner[c.x, c.y] = p;
            }

            for (int x = 0; x < plan.width; x++)
            {
                for (int z = 0; z < plan.depth; z++)
                {
                    float c = plan.coverage[x, z];
                    if (plan.owner[x, z] >= 0 || c >= 0.999f) plan.inside[x, z] = true;
                    else if (c > 1e-3f)
                    {
                        // Celda cortada sin wedge posible: escalón (plate completa si está más de la mitad dentro)
                        plan.inside[x, z] = c >= 0.5f;
                        plan.fallbackCells.Add(new Vector2Int(x, z));
                    }
                }
            }
            return plan;
        }

        static void PlaceChain(OutlinePlan plan, Vector2Int a, Vector2Int b, int major, List<WedgeDef> chain, int ring, int edge)
        {
            int dx = b.x - a.x, dz = b.y - a.y;
            float a0 = major == 0 ? a.x : a.y, a1 = major == 0 ? b.x : b.y;
            float b0 = major == 0 ? a.y : a.x, b1 = major == 0 ? b.y : b.x;
            int s = a1 > a0 ? 1 : -1;
            float slope = (b1 - b0) / (a1 - a0);

            // El terreno está a la izquierda del tramo: normal izquierda = (-dz, dx)
            float nMinor = major == 0 ? dx : -dz;
            int ws = nMinor > 0 ? 1 : -1;

            float p = a0;
            foreach (var w in chain)
            {
                float q = p + s * w.length;
                float e0 = b0 + (p - a0) * slope, e1 = b0 + (q - a0) * slope;
                float outer = ws > 0 ? Mathf.Min(e0, e1) : Mathf.Max(e0, e1);
                float inner = outer + ws * w.backWidth;

                var ab = new[] { new Vector2(p, e0), new Vector2(q, e1), new Vector2(q, inner), new Vector2(p, inner) };
                var poly = new List<Vector2>(4);
                foreach (var v in ab) poly.Add(major == 0 ? v : new Vector2(v.y, v.x));
                poly = Poly2D.Clean(poly);
                Poly2D.MakeCCW(poly);

                var piece = new OutlinePiece
                {
                    poly = poly,
                    name = w.name,
                    tile = w.isTile,
                    ring = ring,
                    edge = edge,
                    area = Poly2D.Area(poly),
                };

                Vector2 mn = poly[0], mx = poly[0];
                foreach (var v in poly) { mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v); }
                for (int cx = Mathf.FloorToInt(mn.x); cx < Mathf.CeilToInt(mx.x); cx++)
                {
                    for (int cz = Mathf.FloorToInt(mn.y); cz < Mathf.CeilToInt(mx.y); cz++)
                    {
                        var part = ClipToCell(poly, cx, cz);
                        if (part.Count >= 3 && Poly2D.Area(part) > AREA_EPS) piece.cells.Add(new Vector2Int(cx, cz));
                    }
                }
                plan.pieces.Add(piece);
                p = q;
            }
        }

        static void ResolvePieces(OutlinePlan plan)
        {
            // a) Cada celda de la wedge debe cubrir exactamente la parte de terreno de esa celda
            foreach (var piece in plan.pieces)
            {
                foreach (var c in piece.cells)
                {
                    if (c.x < 0 || c.y < 0 || c.x >= plan.width || c.y >= plan.depth)
                    {
                        Remove(plan, piece, "se sale del área");
                        break;
                    }
                    var part = ClipToCell(piece.poly, c.x, c.y);
                    float pa = part.Count >= 3 ? Poly2D.Area(part) : 0f;
                    if (Mathf.Abs(pa - plan.coverage[c.x, c.y]) > EXACT_EPS)
                    {
                        Remove(plan, piece, "no calza con el contorno");
                        break;
                    }
                }
            }

            // b) Dos wedges no pueden ocupar la misma celda: se quita la más chica
            var claims = new Dictionary<Vector2Int, List<OutlinePiece>>();
            foreach (var piece in plan.pieces)
            {
                if (piece.removed) continue;
                foreach (var c in piece.cells)
                {
                    if (!claims.TryGetValue(c, out var list)) claims[c] = list = new List<OutlinePiece>();
                    list.Add(piece);
                }
            }
            foreach (var kv in claims)
            {
                while (true)
                {
                    OutlinePiece smallest = null;
                    int alive = 0;
                    foreach (var piece in kv.Value)
                    {
                        if (piece.removed) continue;
                        alive++;
                        if (smallest == null || piece.area < smallest.area) smallest = piece;
                    }
                    if (alive <= 1) break;
                    Remove(plan, smallest, "choca con otra wedge");
                }
            }
        }

        static void Remove(OutlinePlan plan, OutlinePiece piece, string reason)
        {
            if (piece.removed) return;
            piece.removed = true;
            piece.removedReason = reason;
            plan.removedPieces++;
        }

        // ------------------------------------------------------------------
        // Cobertura
        // ------------------------------------------------------------------

        static void ComputeCoverage(OutlinePlan plan, List<List<Vector2Int>> loops, List<List<Vector2>> floatLoops)
        {
            int w = plan.width, d = plan.depth;
            plan.coverage = new float[w, d];
            var touched = new bool[w, d];

            // Celdas por donde pasa algún tramo: cobertura exacta. El resto: dentro o fuera.
            foreach (var l in loops)
            {
                for (int i = 0; i < l.Count; i++)
                {
                    Vector2Int a = l[i], b = l[(i + 1) % l.Count];
                    int x0 = Mathf.Max(0, Mathf.Min(a.x, b.x) - 1), x1 = Mathf.Min(w - 1, Mathf.Max(a.x, b.x));
                    int z0 = Mathf.Max(0, Mathf.Min(a.y, b.y) - 1), z1 = Mathf.Min(d - 1, Mathf.Max(a.y, b.y));
                    for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                            touched[x, z] = true;
                }
            }

            for (int x = 0; x < w; x++)
            {
                for (int z = 0; z < d; z++)
                {
                    if (touched[x, z])
                    {
                        float area = 0f;
                        foreach (var poly in floatLoops)
                        {
                            var part = ClipToCell(poly, x, z);
                            if (part.Count >= 3) area += Poly2D.SignedArea(part); // huecos restan (horario)
                        }
                        plan.coverage[x, z] = Mathf.Clamp01(area);
                    }
                    else
                    {
                        plan.coverage[x, z] = PointInside(floatLoops, new Vector2(x + 0.5f, z + 0.5f)) ? 1f : 0f;
                    }
                }
            }
        }

        public static List<Vector2> ClipToCell(List<Vector2> poly, int x, int z)
        {
            var r = Poly2D.Clip(poly, HalfPlane.Through(new Vector2(x, 0), new Vector2(1, 0)));
            if (r.Count >= 3) r = Poly2D.Clip(r, HalfPlane.Through(new Vector2(x + 1, 0), new Vector2(-1, 0)));
            if (r.Count >= 3) r = Poly2D.Clip(r, HalfPlane.Through(new Vector2(0, z), new Vector2(0, 1)));
            if (r.Count >= 3) r = Poly2D.Clip(r, HalfPlane.Through(new Vector2(0, z + 1), new Vector2(0, -1)));
            return r.Count >= 3 ? r : new List<Vector2>();
        }

        static bool PointInside(List<List<Vector2>> loops, Vector2 p)
        {
            bool inside = false;
            foreach (var l in loops)
            {
                for (int i = 0, j = l.Count - 1; i < l.Count; j = i++)
                {
                    Vector2 a = l[i], b = l[j];
                    if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;
                }
            }
            return inside;
        }

        // ------------------------------------------------------------------
        // Geometría entera
        // ------------------------------------------------------------------

        static long SignedArea2(List<Vector2Int> p)
        {
            long a = 0;
            for (int i = 0; i < p.Count; i++)
            {
                var u = p[i];
                var v = p[(i + 1) % p.Count];
                a += (long)u.x * v.y - (long)v.x * u.y;
            }
            return a;
        }

        static long Orient(Vector2Int a, Vector2Int b, Vector2Int c) =>
            (long)(b.x - a.x) * (c.y - a.y) - (long)(b.y - a.y) * (c.x - a.x);

        static bool OnSegment(Vector2Int a, Vector2Int b, Vector2Int p) =>
            Mathf.Min(a.x, b.x) <= p.x && p.x <= Mathf.Max(a.x, b.x) &&
            Mathf.Min(a.y, b.y) <= p.y && p.y <= Mathf.Max(a.y, b.y);

        static bool SegmentsTouch(Vector2Int p1, Vector2Int p2, Vector2Int q1, Vector2Int q2)
        {
            long d1 = Orient(q1, q2, p1), d2 = Orient(q1, q2, p2);
            long d3 = Orient(p1, p2, q1), d4 = Orient(p1, p2, q2);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0))) return true;
            if (d1 == 0 && OnSegment(q1, q2, p1)) return true;
            if (d2 == 0 && OnSegment(q1, q2, p2)) return true;
            if (d3 == 0 && OnSegment(p1, p2, q1)) return true;
            if (d4 == 0 && OnSegment(p1, p2, q2)) return true;
            return false;
        }

        static void CheckIntersections(List<List<Vector2Int>> loops, List<string> errors)
        {
            for (int la = 0; la < loops.Count; la++)
            {
                var A = loops[la];
                for (int i = 0; i < A.Count; i++)
                {
                    for (int lb = la; lb < loops.Count; lb++)
                    {
                        var B = loops[lb];
                        for (int j = (lb == la ? i + 1 : 0); j < B.Count; j++)
                        {
                            if (la == lb)
                            {
                                int n = A.Count;
                                if (j == i + 1 || (i == 0 && j == n - 1)) continue; // tramos vecinos
                            }
                            if (SegmentsTouch(A[i], A[(i + 1) % A.Count], B[j], B[(j + 1) % B.Count]))
                            {
                                errors.Add(la == lb
                                    ? $"El anillo {la + 1} se cruza consigo mismo (tramos {i + 1} y {j + 1})."
                                    : $"Los anillos {la + 1} y {lb + 1} se tocan o se cruzan.");
                                return;
                            }
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Ayuda para el editor
        // ------------------------------------------------------------------

        /// <summary>
        /// Busca cerca de 'raw' el punto entero que deja válidos los dos tramos del vértice.
        /// Si no hay ninguno dentro del radio, devuelve el punto entero más cercano.
        /// </summary>
        public static Vector2Int SnapVertex(List<Vector2Int> pts, int index, Vector2 raw, WedgeDef[] catalog, int radius = 3)
        {
            int n = pts.Count;
            var prev = pts[(index - 1 + n) % n];
            var next = pts[(index + 1) % n];
            var basePt = new Vector2Int(Mathf.Max(0, Mathf.RoundToInt(raw.x)), Mathf.Max(0, Mathf.RoundToInt(raw.y)));

            var best = basePt;
            float bestScore = float.MaxValue;
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dz = -radius; dz <= radius; dz++)
                {
                    var c = new Vector2Int(basePt.x + dx, basePt.y + dz);
                    if (c.x < 0 || c.y < 0 || c == prev || c == next) continue;
                    float score = (new Vector2(c.x, c.y) - raw).magnitude;
                    if (Classify(prev, c, catalog).kind == EdgeKind.Invalid) score += 2.5f;
                    if (Classify(c, next, catalog).kind == EdgeKind.Invalid) score += 2.5f;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
            }
            return best;
        }
    }
}
