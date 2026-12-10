// Érosion hydraulique par gouttes d'eau simulées.
// Adapté de Sebastian Lague, Hydraulic-Erosion (MIT) https://github.com/SebLague/Hydraulic-Erosion
// Changements : classe sans MonoBehaviour, carte rectangulaire, paramètres passés en argument.
// Voir THIRD_PARTY_NOTICES.md à la racine du dépôt.
using UnityEngine;

namespace ProcWorlds
{
    [System.Serializable]
    public class ErosionSettings
    {
        [Tooltip("Nombre de gouttes simulées (0 = pas d'érosion). ~1 goutte par cellule de heightmap x 3 donne de belles ravines.")]
        public int droplets = 40000;
        [Range(2, 8)] public int radius = 3;
        [Range(0, 1)] public float inertia = 0.05f;
        public float sedimentCapacityFactor = 4f;
        public float minSedimentCapacity = 0.01f;
        [Range(0, 1)] public float erodeSpeed = 0.3f;
        [Range(0, 1)] public float depositSpeed = 0.3f;
        [Range(0, 1)] public float evaporateSpeed = 0.01f;
        public float gravity = 4f;
        public int maxLifetime = 30;
    }

    public static class HydraulicErosion
    {
        struct HG { public float h, gx, gy; }

        /// <summary>Érode map (hauteurs normalisées ~0..1), taille w x h, index = y * w + x.</summary>
        public static void Erode(float[] map, int w, int h, ErosionSettings s, int seed)
        {
            if (s == null || s.droplets <= 0) return;
            var prng = new System.Random(seed);
            BuildBrush(w, h, s.radius, out var brushIdx, out var brushW);

            for (int it = 0; it < s.droplets; it++)
            {
                float posX = prng.Next(0, w - 1);
                float posY = prng.Next(0, h - 1);
                float dirX = 0, dirY = 0, speed = 1, water = 1, sediment = 0;

                for (int life = 0; life < s.maxLifetime; life++)
                {
                    int nodeX = (int)posX, nodeY = (int)posY;
                    int di = nodeY * w + nodeX;
                    float cx = posX - nodeX, cy = posY - nodeY;
                    HG hg = Sample(map, w, posX, posY);

                    dirX = dirX * s.inertia - hg.gx * (1 - s.inertia);
                    dirY = dirY * s.inertia - hg.gy * (1 - s.inertia);
                    float len = Mathf.Sqrt(dirX * dirX + dirY * dirY);
                    if (len != 0) { dirX /= len; dirY /= len; }
                    posX += dirX; posY += dirY;

                    if ((dirX == 0 && dirY == 0) || posX < 0 || posX >= w - 1 || posY < 0 || posY >= h - 1) break;

                    float dh = Sample(map, w, posX, posY).h - hg.h;
                    float cap = Mathf.Max(-dh * speed * water * s.sedimentCapacityFactor, s.minSedimentCapacity);

                    if (sediment > cap || dh > 0)
                    {
                        float dep = dh > 0 ? Mathf.Min(dh, sediment) : (sediment - cap) * s.depositSpeed;
                        sediment -= dep;
                        map[di] += dep * (1 - cx) * (1 - cy);
                        map[di + 1] += dep * cx * (1 - cy);
                        map[di + w] += dep * (1 - cx) * cy;
                        map[di + w + 1] += dep * cx * cy;
                    }
                    else
                    {
                        float ero = Mathf.Min((cap - sediment) * s.erodeSpeed, -dh);
                        var idx = brushIdx[di];
                        var wts = brushW[di];
                        for (int b = 0; b < idx.Length; b++)
                        {
                            int ni = idx[b];
                            float we = ero * wts[b];
                            float d = map[ni] < we ? map[ni] : we;
                            map[ni] -= d;
                            sediment += d;
                        }
                    }

                    speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed + dh * s.gravity));
                    water *= 1 - s.evaporateSpeed;
                }
            }
        }

        static HG Sample(float[] n, int w, float px, float py)
        {
            int x0 = (int)px, y0 = (int)py;
            float x = px - x0, y = py - y0;
            int i = y0 * w + x0;
            float nw = n[i], ne = n[i + 1], sw = n[i + w], se = n[i + w + 1];
            return new HG
            {
                gx = (ne - nw) * (1 - y) + (se - sw) * y,
                gy = (sw - nw) * (1 - x) + (se - ne) * x,
                h = nw * (1 - x) * (1 - y) + ne * x * (1 - y) + sw * (1 - x) * y + se * x * y
            };
        }

        static void BuildBrush(int w, int h, int radius, out int[][] idx, out float[][] wts)
        {
            idx = new int[w * h][];
            wts = new float[w * h][];
            var xs = new int[radius * radius * 4 + 4];
            var ys = new int[radius * radius * 4 + 4];
            var ws = new float[radius * radius * 4 + 4];
            for (int i = 0; i < w * h; i++)
            {
                int cx = i % w, cy = i / w;
                int n = 0; float sum = 0;
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    float sq = x * x + y * y;
                    if (sq >= radius * radius) continue;
                    int px = cx + x, py = cy + y;
                    if (px < 0 || px >= w || py < 0 || py >= h) continue;
                    float wt = 1 - Mathf.Sqrt(sq) / radius;
                    sum += wt; xs[n] = x; ys[n] = y; ws[n] = wt; n++;
                }
                idx[i] = new int[n];
                wts[i] = new float[n];
                for (int j = 0; j < n; j++)
                {
                    idx[i][j] = (ys[j] + cy) * w + xs[j] + cx;
                    wts[i][j] = ws[j] / sum;
                }
            }
        }
    }
}
