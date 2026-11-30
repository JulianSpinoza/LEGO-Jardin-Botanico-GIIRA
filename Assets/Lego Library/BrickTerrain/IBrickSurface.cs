using System;

namespace BrickTerrain
{
    /// <summary>
    /// Lo que un terreno LEGO expone para colocar decoración encima (flores, árboles, etc.).
    /// Lo implementan BrickTerrainGenerator y BrickShapeTerrain.
    /// Coordenadas: celda (x, z) = 1 stud; altura en plates (1 plate = 0.4 unidades).
    /// </summary>
    public interface IBrickSurface
    {
        int GridWidth { get; }
        int GridDepth { get; }

        /// <summary>¿Hay datos de la última generación en memoria?</summary>
        bool HasSurfaceData { get; }

        bool IsInside(int x, int z);
        int HeightAt(int x, int z);
        int SurfaceAt(int x, int z);
        bool IsFullCell(int x, int z);

        bool HasWater { get; }
        int WaterLevelPlates { get; }

        void Generate();

        event Action Generated;
        event Action Cleared;
    }
}
