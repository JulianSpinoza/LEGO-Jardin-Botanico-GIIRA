using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    /// <summary>
    /// Semiplano en el plano XZ (Vector2.x = X, Vector2.y = Z).
    /// Un punto p está dentro si Dot(n, p) >= d. n es unitario, así Eval() da la distancia con signo.
    /// </summary>
    public struct HalfPlane : IEquatable<HalfPlane>
    {
        public Vector2 n;
        public float d;

        public static HalfPlane Through(Vector2 point, Vector2 inwardNormal)
        {
            var nn = inwardNormal.normalized;
            return new HalfPlane { n = nn, d = Vector2.Dot(nn, point) };
        }

        public float Eval(Vector2 p) => Vector2.Dot(n, p) - d;

        public bool Equals(HalfPlane o) => (n - o.n).sqrMagnitude < 1e-10f && Mathf.Abs(d - o.d) < 1e-5f;
        public override bool Equals(object obj) => obj is HalfPlane o && Equals(o);
        public override int GetHashCode() => 0; // igualdad aproximada: solo se usa en listas pequeñas
    }

    /// <summary>Utilidades para polígonos convexos 2D (en sentido antihorario).</summary>
    public static class Poly2D
    {
        public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static List<Vector2> Rect(float x, float z, float w, float h) => new List<Vector2>
        {
            new Vector2(x, z), new Vector2(x + w, z), new Vector2(x + w, z + h), new Vector2(x, z + h)
        };

        /// <summary>Recorta un polígono convexo con un semiplano (Sutherland–Hodgman).</summary>
        public static List<Vector2> Clip(List<Vector2> poly, HalfPlane hp)
        {
            var res = new List<Vector2>(poly.Count + 1);
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n];
                float da = hp.Eval(a), db = hp.Eval(b);
                bool ina = da >= -1e-5f, inb = db >= -1e-5f;
                if (ina) res.Add(a);
                if (ina != inb) res.Add(a + (b - a) * (da / (da - db)));
            }
            return res;
        }

        /// <summary>Quita vértices duplicados y colineales.</summary>
        public static List<Vector2> Clean(List<Vector2> p)
        {
            var r = new List<Vector2>(p.Count);
            foreach (var v in p)
                if (r.Count == 0 || (v - r[r.Count - 1]).sqrMagnitude > 1e-8f) r.Add(v);
            if (r.Count > 1 && (r[0] - r[r.Count - 1]).sqrMagnitude <= 1e-8f) r.RemoveAt(r.Count - 1);

            bool changed = true;
            while (changed && r.Count >= 3)
            {
                changed = false;
                int n = r.Count;
                for (int i = 0; i < n; i++)
                {
                    Vector2 a = r[(i - 1 + n) % n], b = r[i], c = r[(i + 1) % n];
                    if (Mathf.Abs(Cross(b - a, c - b)) < 1e-6f)
                    {
                        r.RemoveAt(i);
                        changed = true;
                        break;
                    }
                }
            }
            return r;
        }

        public static float SignedArea(List<Vector2> p)
        {
            float a = 0f;
            for (int i = 0, n = p.Count; i < n; i++) a += Cross(p[i], p[(i + 1) % n]);
            return a * 0.5f;
        }

        public static float Area(List<Vector2> p) => Mathf.Abs(SignedArea(p));

        public static void MakeCCW(List<Vector2> p)
        {
            if (SignedArea(p) < 0f) p.Reverse();
        }

        public static float Perimeter(List<Vector2> p)
        {
            float s = 0f;
            for (int i = 0, n = p.Count; i < n; i++) s += (p[(i + 1) % n] - p[i]).magnitude;
            return s;
        }

        /// <summary>Distancia mínima de p a los bordes (positiva si está dentro de un polígono antihorario).</summary>
        public static float InsideDistance(List<Vector2> p, Vector2 q)
        {
            float min = float.MaxValue;
            for (int i = 0, n = p.Count; i < n; i++)
            {
                Vector2 a = p[i], e = p[(i + 1) % n] - a;
                float len = e.magnitude;
                if (len < 1e-6f) continue;
                min = Mathf.Min(min, Cross(e, q - a) / len);
            }
            return min;
        }

        public static Vector2 BoundsCenter(List<Vector2> p)
        {
            Vector2 mn = p[0], mx = p[0];
            foreach (var v in p) { mn = Vector2.Min(mn, v); mx = Vector2.Max(mx, v); }
            return (mn + mx) * 0.5f;
        }

        /// <summary>Radio inscrito aproximado (exacto para triángulos).</summary>
        public static float InRadius(List<Vector2> p)
        {
            float per = Perimeter(p);
            return per > 1e-6f ? 2f * Area(p) / per : 0f;
        }

        /// <summary>
        /// Achaflana las esquinas verticales. En ángulos agudos corta más,
        /// para que el bisel superior (Inset) siga siendo válido.
        /// </summary>
        public static List<Vector2> Chamfer(List<Vector2> p, float b)
        {
            int n = p.Count;
            var r = new List<Vector2>(n * 2);
            for (int i = 0; i < n; i++)
            {
                Vector2 v = p[i];
                Vector2 dp = p[(i - 1 + n) % n] - v, dn = p[(i + 1) % n] - v;
                float lp = dp.magnitude, ln = dn.magnitude;
                float ang = Vector2.Angle(dp, dn) * Mathf.Deg2Rad;

                float c = 1.2f * b * Mathf.Tan((Mathf.PI - ang) * 0.25f) / Mathf.Max(0.05f, Mathf.Sin(ang * 0.5f));
                c = Mathf.Max(c, 0.5f * b);
                c = Mathf.Min(c, 0.3f * Mathf.Min(lp, ln));

                if (c < 1e-4f) { r.Add(v); continue; }
                r.Add(v + dp / lp * c);
                r.Add(v + dn / ln * c);
            }
            return r;
        }

        /// <summary>Encoge el polígono d unidades hacia adentro. Devuelve null si se invierte.</summary>
        public static List<Vector2> Inset(List<Vector2> p, float d)
        {
            int n = p.Count;
            if (n < 3) return null;
            var r = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 a = p[(i - 1 + n) % n], b = p[i], c = p[(i + 1) % n];
                Vector2 e1 = (b - a).normalized, e2 = (c - b).normalized;
                Vector2 n1 = new Vector2(-e1.y, e1.x), n2 = new Vector2(-e2.y, e2.x); // normales interiores (CCW)
                Vector2 p1 = a + n1 * d, p2 = b + n2 * d;
                float den = Cross(e1, e2);
                if (Mathf.Abs(den) < 1e-6f) r.Add(b + n1 * d);
                else r.Add(p1 + e1 * (Cross(p2 - p1, e2) / den));
            }
            for (int i = 0; i < n; i++)
                if (Vector2.Dot(r[(i + 1) % n] - r[i], p[(i + 1) % n] - p[i]) <= 0f) return null;
            return r;
        }
    }
}
