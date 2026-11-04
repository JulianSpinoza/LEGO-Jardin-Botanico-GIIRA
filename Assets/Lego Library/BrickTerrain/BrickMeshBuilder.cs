using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BrickTerrain
{
    /// <summary>
    /// Acumula geometría (plates con bisel, studs, tiles redondeados) en una sola malla
    /// con un submesh por material.
    /// </summary>
    public class BrickMeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly SortedDictionary<int, List<int>> submeshes = new SortedDictionary<int, List<int>>();

        public bool IsEmpty => verts.Count == 0;

        public Mesh ToMesh(string name, out List<int> keys)
        {
            keys = new List<int>(submeshes.Keys);
            if (verts.Count == 0) return null;

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = keys.Count;
            for (int i = 0; i < keys.Count; i++)
                mesh.SetTriangles(submeshes[keys[i]], i, false);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------
        // Primitivas
        // ------------------------------------------------------------------

        /// <summary>Caja centrada en el origen local con aristas biseladas. Sin cara inferior.</summary>
        public void AddBox(Matrix4x4 m, Vector3 size, float bevel, int key)
        {
            var t = Tris(key);
            Vector3 h = size * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            Vector3 inner = h - new Vector3(b, b, b);

            // 5 caras planas (se omite la de abajo, nunca se ve)
            for (int axis = 0; axis < 3; axis++)
            {
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    if (axis == 1 && sign < 0) continue;
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    Vector3 n = Vector3.zero;
                    n[axis] = sign;

                    Vector3 F(int su, int sv)
                    {
                        var p = Vector3.zero;
                        p[axis] = sign * h[axis];
                        p[u] = su * inner[u];
                        p[v] = sv * inner[v];
                        return p;
                    }

                    Quad(m, t, F(-1, -1), F(1, -1), F(1, 1), F(-1, 1), n);
                }
            }

            // 12 biseles de arista
            for (int a = 0; a < 3; a++)
            {
                for (int c = a + 1; c < 3; c++)
                {
                    int o = 3 - a - c;
                    for (int sa = -1; sa <= 1; sa += 2)
                    {
                        for (int sc = -1; sc <= 1; sc += 2)
                        {
                            Vector3 n = Vector3.zero;
                            n[a] = sa;
                            n[c] = sc;
                            n.Normalize();

                            Vector3 E(int so, bool onA)
                            {
                                var p = Vector3.zero;
                                p[o] = so * inner[o];
                                p[a] = sa * (onA ? h[a] : inner[a]);
                                p[c] = sc * (onA ? inner[c] : h[c]);
                                return p;
                            }

                            Quad(m, t, E(-1, true), E(1, true), E(1, false), E(-1, false), n);
                        }
                    }
                }
            }

            // 8 esquinas
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        var n = new Vector3(sx, sy, sz).normalized;
                        Tri(m, t,
                            new Vector3(sx * h.x, sy * inner.y, sz * inner.z),
                            new Vector3(sx * inner.x, sy * h.y, sz * inner.z),
                            new Vector3(sx * inner.x, sy * inner.y, sz * h.z), n);
                    }
                }
            }
        }

        /// <summary>Stud cilíndrico con bisel superior. La base está en el origen local (y = 0).</summary>
        public void AddStud(Matrix4x4 m, float radius, float height, float bevel, int segments, int key)
        {
            var t = Tris(key);
            float b = Mathf.Min(bevel, Mathf.Min(radius, height) * 0.5f);
            int start = verts.Count;

            for (int k = 0; k < segments; k++)
            {
                float ang = k * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                AddRing(m, d, radius, height, b);
            }
            int center = AddVertex(m, Vector3.up * height, Vector3.up);

            for (int k = 0; k < segments; k++)
            {
                int a = start + k * 5;
                int n = start + ((k + 1) % segments) * 5;
                RingTris(t, a, n, center);
            }
        }

        /// <summary>
        /// Tile 1x1 de cuarto de círculo. El centro del arco está en el origen local;
        /// dx y dz son las direcciones (unitarias) hacia los dos bordes rectos.
        /// </summary>
        public void AddQuarterRound(Matrix4x4 m, Vector3 dx, Vector3 dz, float radius, float height, float bevel, int segments, int key)
        {
            var t = Tris(key);
            float b = Mathf.Min(bevel, height * 0.45f);
            int start = verts.Count;

            for (int k = 0; k <= segments; k++)
            {
                float ang = k * Mathf.PI * 0.5f / segments;
                Vector3 d = dx * Mathf.Cos(ang) + dz * Mathf.Sin(ang);
                AddRing(m, d, radius, height, b);
            }
            int center = AddVertex(m, Vector3.up * height, Vector3.up);

            for (int k = 0; k < segments; k++)
                RingTris(t, start + k * 5, start + (k + 1) * 5, center);

            // Caras planas laterales
            Vector3 top = Vector3.up * height, topB = Vector3.up * (height - b);
            Poly(m, t, new[] { Vector3.zero, top, dx * (radius - b) + top, dx * radius + topB, dx * radius }, -dz);
            Poly(m, t, new[] { Vector3.zero, dz * radius, dz * radius + topB, dz * (radius - b) + top, top }, -dx);
        }

        /// <summary>Quad sin transformar (para la malla de colisión).</summary>
        public void AddQuadRaw(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, int key)
        {
            Quad(Matrix4x4.identity, Tris(key), a, b, c, d, n);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        List<int> Tris(int key)
        {
            if (!submeshes.TryGetValue(key, out var t))
            {
                t = new List<int>();
                submeshes[key] = t;
            }
            return t;
        }

        int AddVertex(Matrix4x4 m, Vector3 p, Vector3 n)
        {
            Vector3 wp = m.MultiplyPoint3x4(p);
            verts.Add(wp);
            normals.Add(m.MultiplyVector(n).normalized);
            uvs.Add(new Vector2(wp.x, wp.z));
            return verts.Count - 1;
        }

        /// <summary>5 vértices por dirección: lado-base, lado-arriba, bisel-abajo, bisel-arriba, tapa.</summary>
        void AddRing(Matrix4x4 m, Vector3 d, float r, float height, float b)
        {
            var nb = (d + Vector3.up).normalized;
            AddVertex(m, d * r, d);
            AddVertex(m, d * r + Vector3.up * (height - b), d);
            AddVertex(m, d * r + Vector3.up * (height - b), nb);
            AddVertex(m, d * (r - b) + Vector3.up * height, nb);
            AddVertex(m, d * (r - b) + Vector3.up * height, Vector3.up);
        }

        void RingTris(List<int> t, int a, int n, int center)
        {
            TriIdx(t, a, a + 1, n + 1); TriIdx(t, a, n + 1, n);             // lado
            TriIdx(t, a + 2, a + 3, n + 3); TriIdx(t, a + 2, n + 3, n + 2); // bisel
            TriIdx(t, a + 4, center, n + 4);                                // tapa
        }

        /// <summary>Añade un triángulo con índices existentes, corrigiendo el orden según las normales.</summary>
        void TriIdx(List<int> t, int i0, int i1, int i2)
        {
            Vector3 n = normals[i0] + normals[i1] + normals[i2];
            if (Vector3.Dot(Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]), n) < 0f)
            {
                t.Add(i0); t.Add(i2); t.Add(i1);
            }
            else
            {
                t.Add(i0); t.Add(i1); t.Add(i2);
            }
        }

        void Tri(Matrix4x4 m, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) { var tmp = b; b = c; c = tmp; }
            t.Add(AddVertex(m, a, n));
            t.Add(AddVertex(m, b, n));
            t.Add(AddVertex(m, c, n));
        }

        void Quad(Matrix4x4 m, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) { var tmp = b; b = d; d = tmp; }
            int s = verts.Count;
            AddVertex(m, a, n); AddVertex(m, b, n); AddVertex(m, c, n); AddVertex(m, d, n);
            t.Add(s); t.Add(s + 1); t.Add(s + 2);
            t.Add(s); t.Add(s + 2); t.Add(s + 3);
        }

        void Poly(Matrix4x4 m, List<int> t, Vector3[] p, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), n) < 0f) System.Array.Reverse(p);
            int s = verts.Count;
            foreach (var v in p) AddVertex(m, v, n);
            for (int k = 1; k < p.Length - 1; k++)
            {
                t.Add(s); t.Add(s + k); t.Add(s + k + 1);
            }
        }
    }
}
