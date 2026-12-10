using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Passe 3 : grandes structures naturelles "tamponnées" dans la densité en SDF (union = max).
    /// Elles font partie du terrain (même maillage, mêmes couleurs) : aiguilles/hoodoos, arches, ponts naturels.
    /// C'est ce qui donne les silhouettes fortes visibles de loin.
    /// </summary>
    public static class StructurePass
    {
        public static void Build(DensityField f, TerrainSettings ts, Noise noise, float[] heights, int seed)
        {
            var rng = new System.Random(seed ^ 0x5bd1e995);
            Vector3 size = f.Size;

            Vector3 RandomGround(float margin)
            {
                float x = f.origin.x + size.x * rng.F(margin, 1f - margin);
                float z = f.origin.z + size.z * rng.F(margin, 1f - margin);
                return new Vector3(x, Ground(f, heights, x, z), z);
            }

            // Aiguilles : capsules empilées, penchées, avec parfois un chapeau (hoodoo).
            for (int s = 0; s < ts.spires; s++)
            {
                Vector3 p = RandomGround(0.18f) - Vector3.up * 4f;
                float total = rng.F(25f, 55f), r = rng.F(4f, 7f);
                Vector3 dir = new Vector3(rng.F(-0.2f, 0.2f), 1f, rng.F(-0.2f, 0.2f)).normalized;
                int segs = 5;
                for (int k = 0; k < segs; k++)
                {
                    Vector3 n = p + (dir + new Vector3(rng.F(-0.25f, 0.25f), 0, rng.F(-0.25f, 0.25f))).normalized * (total / segs);
                    Capsule(f, noise, p, n, r, ts.structureJitter);
                    p = n;
                    r *= rng.F(0.78f, 0.9f);
                }
                if (rng.NextDouble() < 0.5) Capsule(f, noise, p, p + Vector3.up * 2f, r * 1.8f, ts.structureJitter);
            }

            // Arches : demi-cercle de capsules, plus épais aux pieds.
            for (int a = 0; a < ts.arches; a++)
            {
                Vector3 c = RandomGround(0.2f) - Vector3.up * 3f;
                float R = rng.F(14f, 26f), th = rng.F(3.5f, 6f), hMul = rng.F(0.8f, 1.3f);
                float yaw = rng.F(0, Mathf.PI * 2f);
                Vector3 axis = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                const int steps = 12;
                Vector3 prev = c + axis * R;
                for (int i = 1; i <= steps; i++)
                {
                    float ang = Mathf.PI * i / steps;
                    Vector3 pt = c + axis * (Mathf.Cos(ang) * R) + Vector3.up * (Mathf.Sin(ang) * R * hMul);
                    float foot = 1f + 0.4f * (1f - Mathf.Sin(ang));
                    Capsule(f, noise, prev, pt, th * foot, ts.structureJitter);
                    prev = pt;
                }
            }

            // Ponts naturels entre deux points hauts.
            if (ts.bridges > 0)
            {
                var high = new List<Vector3>();
                for (int i = 0; i < 60; i++) high.Add(RandomGround(0.12f));
                high.Sort((u, v) => v.y.CompareTo(u.y));
                int made = 0;
                for (int i = 0; i < Mathf.Min(16, high.Count) && made < ts.bridges; i++)
                for (int j = i + 1; j < Mathf.Min(16, high.Count) && made < ts.bridges; j++)
                {
                    Vector3 a = high[i], b = high[j];
                    float dist = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z));
                    if (dist < 40f || dist > 110f) continue;
                    Vector3 mid = (a + b) * 0.5f - Vector3.up * rng.F(0f, 6f);
                    float r = rng.F(2.5f, 3.5f);
                    Capsule(f, noise, a, mid, r, ts.structureJitter);
                    Capsule(f, noise, mid, b, r, ts.structureJitter);
                    high.RemoveAt(j); // évite plusieurs ponts depuis le même couple
                    made++;
                }
            }
        }

        static float Ground(DensityField f, float[] heights, float x, float z)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((x - f.origin.x) / f.cell), 0, f.nx - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((z - f.origin.z) / f.cell), 0, f.nz - 1);
            return heights[iz * f.nx + ix];
        }

        /// <summary>Union d'une capsule bruitée dans le champ (densité = r - distance au segment).</summary>
        public static void Capsule(DensityField f, Noise noise, Vector3 a, Vector3 b, float r, float jitter)
        {
            r = Mathf.Max(r, f.cell * 0.75f); // en dessous d'une cellule, le maillage casse en fragments flottants
            float pad = r + jitter + f.cell;
            Vector3 min = Vector3.Min(a, b) - Vector3.one * pad;
            Vector3 max = Vector3.Max(a, b) + Vector3.one * pad;
            int x0 = Mathf.Max(1, Mathf.FloorToInt((min.x - f.origin.x) / f.cell));
            int y0 = Mathf.Max(1, Mathf.FloorToInt((min.y - f.origin.y) / f.cell));
            int z0 = Mathf.Max(1, Mathf.FloorToInt((min.z - f.origin.z) / f.cell));
            int x1 = Mathf.Min(f.nx - 2, Mathf.CeilToInt((max.x - f.origin.x) / f.cell));
            int y1 = Mathf.Min(f.ny - 3, Mathf.CeilToInt((max.y - f.origin.y) / f.cell));
            int z1 = Mathf.Min(f.nz - 2, Mathf.CeilToInt((max.z - f.origin.z) / f.cell));
            Vector3 ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-6f);
            for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector3 p = f.Pos(x, y, z);
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
                float dist = Vector3.Distance(p, a + ab * t);
                float s = r - dist + noise.Sample(p.x * 0.12f, p.y * 0.12f, p.z * 0.12f) * jitter;
                int i = f.Idx(x, y, z);
                if (s > f.d[i]) f.d[i] = s;
            }
        }
    }
}
