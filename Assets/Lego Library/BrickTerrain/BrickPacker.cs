using System;
using System.Collections.Generic;
using UnityEngine;

namespace BrickTerrain
{
    /// <summary>
    /// Llena un conjunto de celdas con rectángulos (piezas) de los tamaños permitidos.
    /// Recorre las celdas en orden aleatorio y prueba primero las piezas grandes,
    /// con algo de azar para que las juntas no formen una cuadrícula.
    /// </summary>
    public static class BrickPacker
    {
        /// <param name="canMerge">
        /// Opcional: decide si un rectángulo puede ser una sola pieza (p. ej. si sus celdas
        /// diagonales comparten el mismo corte). Los 1x1 siempre se aceptan.
        /// </param>
        public static List<RectInt> Pack(List<Vector2Int> cells, Vector2Int[] sizes, float skipChance,
                                         System.Random rng, Func<RectInt, bool> canMerge = null)
        {
            var free = new HashSet<Vector2Int>(cells);
            var order = new List<Vector2Int>(cells);
            Shuffle(order, rng);

            // Formas permitidas, incluyendo la versión rotada 90°
            var shapes = new List<Vector2Int>();
            foreach (var s in sizes)
            {
                if (s.x < 1 || s.y < 1) continue;
                if (!shapes.Contains(s)) shapes.Add(s);
                var rot = new Vector2Int(s.y, s.x);
                if (!shapes.Contains(rot)) shapes.Add(rot);
            }

            var result = new List<RectInt>();
            var candidates = new List<(float score, Vector2Int size)>(shapes.Count);

            foreach (var cell in order)
            {
                if (!free.Contains(cell)) continue;

                // Ordenar por área con un poco de azar
                candidates.Clear();
                foreach (var s in shapes)
                    candidates.Add((s.x * s.y * (0.75f + 0.5f * (float)rng.NextDouble()), s));
                candidates.Sort((p, q) => q.score.CompareTo(p.score));

                var chosen = new RectInt(cell.x, cell.y, 1, 1);
                foreach (var (_, s) in candidates)
                {
                    if (s.x * s.y == 1) break;
                    if (rng.NextDouble() < skipChance) continue;
                    if (TryPlace(free, cell, s, rng, canMerge, out var r)) { chosen = r; break; }
                }

                for (int x = chosen.xMin; x < chosen.xMax; x++)
                    for (int z = chosen.yMin; z < chosen.yMax; z++)
                        free.Remove(new Vector2Int(x, z));

                result.Add(chosen);
            }
            return result;
        }

        /// <summary>Intenta colocar la pieza de forma que cubra la celda, probando todos los desplazamientos.</summary>
        static bool TryPlace(HashSet<Vector2Int> free, Vector2Int cell, Vector2Int size, System.Random rng,
                             Func<RectInt, bool> canMerge, out RectInt rect)
        {
            int ox0 = rng.Next(size.x), oz0 = rng.Next(size.y);
            for (int i = 0; i < size.x; i++)
            {
                for (int j = 0; j < size.y; j++)
                {
                    int ox = (ox0 + i) % size.x, oz = (oz0 + j) % size.y;
                    var r = new RectInt(cell.x - ox, cell.y - oz, size.x, size.y);
                    if (Fits(free, r) && (canMerge == null || canMerge(r))) { rect = r; return true; }
                }
            }
            rect = default;
            return false;
        }

        static bool Fits(HashSet<Vector2Int> free, RectInt r)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++)
                    if (!free.Contains(new Vector2Int(x, z))) return false;
            return true;
        }

        static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
