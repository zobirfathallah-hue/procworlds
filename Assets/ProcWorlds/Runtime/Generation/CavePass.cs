using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Passe 2 : grottes.
    ///  - Spaghetti : tunnels là où deux bruits 3D sont tous les deux proches de 0 (intersection de deux "nappes").
    ///    Ils percent la surface -> entrées de grottes naturelles.
    ///  - Automate cellulaire 3D : grandes cavités organiques sous la surface (règle 26 voisins, seuil 13).
    /// </summary>
    public static class CavePass
    {
        public static void Spaghetti(DensityField f, TerrainSettings ts, Noise noise)
        {
            if (ts.spaghettiWidth <= 0) return;
            float w = ts.spaghettiWidth, fr = ts.spaghettiFrequency, cell = f.cell;
            Par.For(f.nz, z =>
            {
                for (int y = 3; y < f.ny - 2; y++)
                for (int x = 0; x < f.nx; x++)
                {
                    int i = f.Idx(x, y, z);
                    if (f.d[i] <= 0) continue;
                    Vector3 p = f.Pos(x, y, z);
                    // y étiré -> tunnels plutôt horizontaux, praticables.
                    float n1 = noise.Sample(p.x * fr + 100f, p.y * fr * 1.8f, p.z * fr);
                    float n2 = noise.Sample(p.x * fr - 37f, p.y * fr * 1.8f + 200f, p.z * fr + 50f);
                    float t = Mathf.Max(Mathf.Abs(n1), Mathf.Abs(n2));
                    if (t < w * 1.6f)
                    {
                        float carve = (t - w) / w * cell * 2f; // < 0 au cœur du tunnel
                        f.d[i] = Mathf.Min(f.d[i], carve);
                    }
                }
            });
        }

        public static void Cellular(DensityField f, TerrainSettings ts, float[] heights, int seed)
        {
            if (ts.caveFill <= 0) return;
            int nx = f.nx, ny = f.ny, nz = f.nz, N = nx * ny * nz;
            var region = new bool[N];
            var solid = new bool[N];
            var next = new bool[N];
            var rng = new System.Random(seed + 99);

            // Initialisation aléatoire, seulement dans la roche suffisamment profonde.
            for (int z = 0; z < nz; z++)
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                int i = f.Idx(x, y, z);
                float wy = f.origin.y + y * f.cell;
                bool r = x > 1 && x < nx - 2 && z > 1 && z < nz - 2 && y > 2 && y < ny - 3
                         && heights[z * nx + x] - wy > ts.caveMinDepth && f.d[i] > 0;
                region[i] = r;
                solid[i] = !r || rng.NextDouble() > ts.caveFill;
            }

            for (int it = 0; it < ts.caveIterations; it++)
            {
                var src = solid; var dst = next;
                Par.For(nz, z =>
                {
                    for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        int i = (z * ny + y) * nx + x;
                        if (!region[i]) { dst[i] = true; continue; }
                        int cnt = 0;
                        for (int dz = -1; dz <= 1; dz++)
                        for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0 && dz == 0) continue;
                            int xx = x + dx, yy = y + dy, zz = z + dz;
                            if (xx < 0 || yy < 0 || zz < 0 || xx >= nx || yy >= ny || zz >= nz) { cnt++; continue; }
                            if (src[(zz * ny + yy) * nx + xx]) cnt++;
                        }
                        dst[i] = cnt > 13 || (cnt == 13 && src[i]);
                    }
                });
                solid = dst; next = src;
            }

            // Creusement adouci : fraction de vide sur le voisinage -> parois lisses.
            var finalSolid = solid;
            int sy = nx, sz = nx * ny;
            Par.For(nz, z =>
            {
                if (z == 0 || z == nz - 1) return;
                for (int y = 1; y < ny - 1; y++)
                for (int x = 1; x < nx - 1; x++)
                {
                    int i = (z * ny + y) * nx + x;
                    if (!region[i]) continue;
                    int empty = 0;
                    if (!finalSolid[i]) empty++;
                    if (!finalSolid[i - 1]) empty++;
                    if (!finalSolid[i + 1]) empty++;
                    if (!finalSolid[i - sy]) empty++;
                    if (!finalSolid[i + sy]) empty++;
                    if (!finalSolid[i - sz]) empty++;
                    if (!finalSolid[i + sz]) empty++;
                    if (empty == 0) continue;
                    float cut = empty / 7f;
                    float dd = Mathf.Min(f.d[i], 2f * f.cell);
                    f.d[i] = Mathf.Lerp(dd, -f.cell, cut);
                }
            });
        }
    }
}
