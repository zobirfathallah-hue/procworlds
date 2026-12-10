using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Champ de densité 3D (SDF approximatif, en mètres). Convention : d > 0 = solide, d <= 0 = vide.
    /// Toutes les passes (terrain, grottes, structures) écrivent dedans, puis le mesher en extrait la surface.
    /// </summary>
    public sealed class DensityField
    {
        public readonly int nx, ny, nz;
        public readonly float cell;
        public readonly Vector3 origin;
        public readonly float[] d;

        public DensityField(int nx, int ny, int nz, float cell, Vector3 origin)
        {
            this.nx = nx; this.ny = ny; this.nz = nz;
            this.cell = cell; this.origin = origin;
            d = new float[nx * ny * nz];
        }

        public float Height => (ny - 1) * cell;
        public Vector3 Size => new Vector3((nx - 1) * cell, (ny - 1) * cell, (nz - 1) * cell);

        public int Idx(int x, int y, int z) => (z * ny + y) * nx + x;

        public float this[int x, int y, int z]
        {
            get => d[(z * ny + y) * nx + x];
            set => d[(z * ny + y) * nx + x] = value;
        }

        public Vector3 Pos(int x, int y, int z) => origin + new Vector3(x * cell, y * cell, z * cell);

        /// <summary>Échantillonnage trilinéaire en coordonnées monde. Hors grille = vide.</summary>
        public float SampleWorld(Vector3 w)
        {
            float gx = (w.x - origin.x) / cell, gy = (w.y - origin.y) / cell, gz = (w.z - origin.z) / cell;
            int x0 = Mathf.FloorToInt(gx), y0 = Mathf.FloorToInt(gy), z0 = Mathf.FloorToInt(gz);
            if (x0 < 0 || y0 < 0 || z0 < 0 || x0 >= nx - 1 || y0 >= ny - 1 || z0 >= nz - 1) return -cell;
            float tx = gx - x0, ty = gy - y0, tz = gz - z0;
            int i = Idx(x0, y0, z0), sy = nx, sz = nx * ny;
            float c00 = Mathf.Lerp(d[i], d[i + 1], tx);
            float c10 = Mathf.Lerp(d[i + sy], d[i + sy + 1], tx);
            float c01 = Mathf.Lerp(d[i + sz], d[i + sz + 1], tx);
            float c11 = Mathf.Lerp(d[i + sy + sz], d[i + sy + sz + 1], tx);
            return Mathf.Lerp(Mathf.Lerp(c00, c10, ty), Mathf.Lerp(c01, c11, ty), tz);
        }

        /// <summary>Lissage (moyenne des 6 voisins) : adoucit les formes avant le maillage.</summary>
        public void Smooth(float amount)
        {
            var src = (float[])d.Clone();
            int sy = nx, sz = nx * ny;
            Par.For(nz, z =>
            {
                if (z == 0 || z == nz - 1) return;
                for (int y = 1; y < ny - 1; y++)
                for (int x = 1; x < nx - 1; x++)
                {
                    int i = (z * ny + y) * nx + x;
                    float avg = (src[i - 1] + src[i + 1] + src[i - sy] + src[i + sy] + src[i - sz] + src[i + sz]) / 6f;
                    d[i] = Mathf.Lerp(src[i], avg, amount);
                }
            });
        }

        /// <summary>Force le vide sur les 6 faces de la grille : la surface est toujours fermée.</summary>
        public void CloseBorders()
        {
            for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                if (x == 0 || y == 0 || z == 0 || x == nx - 1 || y == ny - 1 || z == nz - 1)
                {
                    int i = Idx(x, y, z);
                    d[i] = Mathf.Min(d[i], -cell);
                }
            }
        }
    }
}
