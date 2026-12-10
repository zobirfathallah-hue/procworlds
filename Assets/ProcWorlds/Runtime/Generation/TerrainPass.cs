using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Passe 1 : heightmap 2D (fBm + ridged + domain warping + terrasses + murs d'enceinte),
    /// érosion hydraulique, puis conversion en densité 3D enrichie de surplombs et d'îles flottantes.
    /// </summary>
    public static class TerrainPass
    {
        public static void Fill(DensityField f, TerrainSettings ts, Noise noise, int seed, out float[] heights)
        {
            int nx = f.nx, ny = f.ny, nz = f.nz;
            float cell = f.cell, H = f.Height;
            var h = new float[nx * nz];
            heights = h;

            // 1. Heightmap 2D
            Par.For(nz, z =>
            {
                for (int x = 0; x < nx; x++)
                {
                    Vector3 w0 = f.Pos(x, 0, z);
                    h[z * nx + x] = Height(f, ts, noise, w0.x, w0.z);
                }
            });

            // 2. Érosion hydraulique (ravines, cônes de débris, vallées adoucies)
            if (ts.erosion != null && ts.erosion.droplets > 0)
            {
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < h.Length; i++) { if (h[i] < min) min = h[i]; if (h[i] > max) max = h[i]; }
                float range = Mathf.Max(1e-3f, max - min);
                var map = new float[h.Length];
                for (int i = 0; i < h.Length; i++) map[i] = (h[i] - min) / range;
                // Le nombre de gouttes est donné pour une carte 128 x 128 : on l'adapte à la résolution.
                var es = JsonUtility.FromJson<ErosionSettings>(JsonUtility.ToJson(ts.erosion));
                es.droplets = Mathf.RoundToInt(ts.erosion.droplets * (nx * nz) / (128f * 128f));
                HydraulicErosion.Erode(map, nx, nz, es, seed);
                for (int i = 0; i < h.Length; i++) h[i] = min + map[i] * range;
            }

            // 3. Densité 3D
            Par.For(nz, z =>
            {
                for (int x = 0; x < nx; x++)
                {
                    Vector3 w0 = f.Pos(x, 0, z);
                    float ground = h[z * nx + x];

                    for (int y = 0; y < ny; y++)
                    {
                        float wy = f.origin.y + y * cell;
                        float dd = ground - wy;

                        // Surplombs : bruit 3D ajouté près de la surface -> falaises creusées, corniches.
                        if (ts.overhangStrength > 0 && Mathf.Abs(dd) < ts.overhangStrength * 3f + 6f)
                        {
                            float of = ts.overhangFrequency;
                            dd += noise.Fbm(w0.x * of, wy * of * 1.6f, w0.z * of, 3) * ts.overhangStrength;
                        }

                        // Îles flottantes : bruit 3D aplati, limité à une bande d'altitude.
                        if (ts.islandAmount > 0)
                        {
                            float y01 = (wy - f.origin.y) / H;
                            float band = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ts.islandBand.x, ts.islandBand.x + 0.08f, y01))
                                       * (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ts.islandBand.y - 0.08f, ts.islandBand.y, y01)));
                            if (band > 0.001f)
                            {
                                float fi = ts.islandFrequency;
                                float n = noise.Fbm(w0.x * fi + 300f, wy * fi * 2.4f, w0.z * fi - 120f, 3);
                                float thr = Mathf.Lerp(0.55f, 0.18f, ts.islandAmount);
                                float isl = (n - thr) * 50f - (1f - band) * 30f;
                                dd = Mathf.Max(dd, isl);
                            }
                        }

                        dd = Mathf.Max(dd, (f.origin.y + cell * 1.5f) - wy);
                        dd = Mathf.Min(dd, (f.origin.y + H - cell * 1.5f) - wy);
                        f.d[f.Idx(x, y, z)] = dd;
                    }
                }
            });
        }

        /// <summary>Hauteur du sol (mètres monde) en (x, z).</summary>
        public static float Height(DensityField f, TerrainSettings ts, Noise noise, float wx, float wz)
        {
            // Domain warping : on déforme les coordonnées avec un autre bruit -> formes organiques, vallées sinueuses.
            float u = wx * ts.warpFrequency, v = wz * ts.warpFrequency;
            float qx = noise.Fbm(u + 5.2f, 1.3f, v + 1.7f, 3) * ts.warpMeters;
            float qz = noise.Fbm(u + 8.3f, 7.1f, v + 2.8f, 3) * ts.warpMeters;
            float px = (wx + qx) * ts.frequency, pz = (wz + qz) * ts.frequency;

            float baseN = Mathf.Clamp01(noise.Fbm(px, 0.5f, pz, ts.octaves) * 0.9f + 0.5f);
            float ridge = noise.Ridged(px * 0.7f + 40f, 3.3f, pz * 0.7f, ts.octaves);
            float h01 = Mathf.Lerp(baseN, ridge, ts.ridgedMix);

            // Terrasses : marches nettes -> mesas et falaises verticales (gros gain de silhouette).
            if (ts.terraceSteps > 0 && ts.terraceAmount > 0)
            {
                float t = h01 * ts.terraceSteps;
                float fl = Mathf.Floor(t);
                float fr = Mathf.Clamp01((t - fl - 0.5f) * 4f + 0.5f);
                fr = fr * fr * (3f - 2f * fr);
                h01 = Mathf.Lerp(h01, (fl + fr) / ts.terraceSteps, ts.terraceAmount);
            }

            // Murs d'enceinte : l'arène est une cuvette fermée par des falaises (verticalité + horizon).
            Vector3 size = f.Size;
            float cx = f.origin.x + size.x * 0.5f, cz = f.origin.z + size.z * 0.5f;
            float rx = (wx - cx) / (size.x * 0.5f), rz = (wz - cz) / (size.z * 0.5f);
            float r = Mathf.Sqrt(rx * rx + rz * rz);
            float wall = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ts.wallStart, 1f, r));
            float wallNoise = 0.7f + 0.6f * (noise.Fbm(wx * 0.02f, 9.1f, wz * 0.02f, 2) + 0.5f);

            return f.origin.y + ts.baseHeight + h01 * ts.heightScale + wall * ts.wallHeight * wallNoise;
        }
    }
}
