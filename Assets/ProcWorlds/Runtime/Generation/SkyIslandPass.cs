using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    public enum IslandStructure { None, Ruins, Arch, IceSpires, Obelisks, Mushroom }

    /// <summary>
    /// Îles célestes « dessinées » (réf. Sky Meadow de RoR2, No Man's Sky, Peak) tamponnées dans la densité :
    ///  - dessus : plateau légèrement bombé au contour irrégulier (reçoit herbe, arbres, textures du sol) ;
    ///  - dessous : plusieurs masses rocheuses pendantes de profondeurs différentes, nervurées, avec stalactites ;
    ///  - satellites : petits îlots autour des grandes îles ;
    ///  - structure par biome posée sur la grande île : ruines à colonnes, arche, flèches de glace,
    ///    obélisque flottant et anneau brisé, champignon géant.
    /// Tout est en SDF, donc fondu dans le même maillage lisse que le terrain.
    /// </summary>
    public static class SkyIslandPass
    {
        struct Lobe { public Vector2 off; public float radius, depth; }

        /// <summary>Île posée : centre (haut du plateau), rayon, grande île (porte la structure du biome).</summary>
        public struct IslandInfo { public Vector3 center; public float radius; public bool big; }

        public static List<IslandInfo> Build(DensityField f, TerrainSettings ts, Noise noise, float[] heights, int seed)
        {
            var result = new List<IslandInfo>();
            if (ts.skyIslands <= 0) return result;
            var rng = new System.Random(seed ^ 0x2c1b3c6d);
            Vector3 size = f.Size;
            float yMin = f.origin.y + size.y * ts.islandBand.x;
            float yMax = f.origin.y + size.y * ts.islandBand.y;
            var placed = new List<Vector4>();

            for (int i = 0; i < ts.skyIslands; i++)
            {
                bool big = i < Mathf.Max(1, ts.skyIslands / 3);
                float R = big ? rng.F(13f, 20f) : rng.F(6f, 11f);
                Vector3 c = Vector3.zero;
                bool ok = false;
                for (int attempt = 0; attempt < 40 && !ok; attempt++)
                {
                    float m = 0.12f + R / size.x;
                    c = new Vector3(f.origin.x + size.x * rng.F(m, 1f - m),
                                    rng.F(yMin, yMax - 4f),
                                    f.origin.z + size.z * rng.F(m, 1f - m));
                    // Ne pas toucher le sol : il faut du vide sous l'île.
                    float g = Ground(f, heights, c.x, c.z);
                    if (c.y - R * 1.5f < g + 6f) c.y = Mathf.Min(yMax - 3f, g + 6f + R * 1.5f);
                    if (big) c.y = Mathf.Min(c.y, f.origin.y + size.y - 22f); // place pour la structure
                    if (c.y - R * 1.5f < g + 4f) continue;
                    ok = true;
                    foreach (var q in placed)
                        if (new Vector2(q.x - c.x, q.z - c.z).magnitude < q.w + R + 10f) { ok = false; break; }
                }
                if (!ok) continue;
                placed.Add(new Vector4(c.x, c.y, c.z, R));
                result.Add(new IslandInfo { center = c, radius = R, big = big });
                Island(f, noise, rng, c, R, ts.structureJitter);

                if (big)
                {
                    // Îlots satellites.
                    int sats = rng.Next(2, 4);
                    for (int s = 0; s < sats; s++)
                    {
                        float a = rng.F(0, Mathf.PI * 2f);
                        float r = Mathf.Max(rng.F(3f, 5.5f), f.cell * 1.7f);
                        float dist = R + r + rng.F(4f, 9f);
                        Vector3 sc = c + new Vector3(Mathf.Cos(a) * dist, rng.F(-9f, 6f), Mathf.Sin(a) * dist);
                        Island(f, noise, rng, sc, r, ts.structureJitter * 0.5f);
                    }
                    Structure(f, noise, rng, ts.islandStructure, c, R, ts.structureJitter);
                }
                else if (rng.NextDouble() < 0.35)
                {
                    // Petite ruine sur certaines îles moyennes.
                    var st = ts.islandStructure == IslandStructure.Obelisks ? ts.islandStructure : IslandStructure.None;
                    if (st != IslandStructure.None) Structure(f, noise, rng, st, c, R * 0.7f, ts.structureJitter);
                }
            }
            return result;
        }

        static float Ground(DensityField f, float[] heights, float x, float z)
        {
            int ix = Mathf.Clamp(Mathf.RoundToInt((x - f.origin.x) / f.cell), 0, f.nx - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((z - f.origin.z) / f.cell), 0, f.nz - 1);
            return heights[iz * f.nx + ix];
        }

        /// <summary>Hauteur du dessus de l'île (au centre c.y + dôme).</summary>
        public static float TopAt(Vector3 c, float R, float d) => c.y + 1.2f * (1f - Mathf.Clamp01(d / R) * Mathf.Clamp01(d / R));

        static void Island(DensityField f, Noise noise, System.Random rng, Vector3 c, float R, float jitter)
        {
            float T = Mathf.Max(2.5f, R * 0.18f);
            int nl = R > 10f ? rng.Next(3, 6) : rng.Next(1, 3);
            var lobes = new Lobe[nl];
            float maxDepth = 0;
            for (int j = 0; j < nl; j++)
            {
                float a = rng.F(0, Mathf.PI * 2f), o = j == 0 ? 0f : rng.F(0.15f, 0.5f) * R;
                lobes[j] = new Lobe
                {
                    off = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * o,
                    radius = (j == 0 ? rng.F(0.75f, 0.95f) : rng.F(0.35f, 0.6f)) * R,
                    depth = (j == 0 ? rng.F(0.9f, 1.3f) : rng.F(0.5f, 1.1f)) * R
                };
                maxDepth = Mathf.Max(maxDepth, lobes[j].depth);
            }
            float seedOff = rng.F(0f, 1000f);
            float fk = Mathf.Min(1f, 1.7f / f.cell);

            float pad = 3f + jitter;
            Vector3 min = new Vector3(c.x - R * 1.3f - pad, c.y - T - maxDepth - pad, c.z - R * 1.3f - pad);
            Vector3 max = new Vector3(c.x + R * 1.3f + pad, c.y + 3f + pad, c.z + R * 1.3f + pad);
            ForBox(f, min, max, (p, i) =>
            {
                Vector2 rel = new Vector2(p.x - c.x, p.z - c.z);
                float d = rel.magnitude;
                // Contour irrégulier : rayon modulé par un bruit 2D sur la direction.
                Vector2 dir = d > 0.001f ? rel / d : Vector2.right;
                float rim = R * (1f + 0.22f * noise.Fbm(dir.x * 1.7f + seedOff, 0.5f, dir.y * 1.7f, 2));
                float top = TopAt(c, R, d) + noise.Sample(p.x * 0.09f, seedOff, p.z * 0.09f) * 0.5f;

                // Fond : le plus profond des lobes pendants.
                float bottom = c.y - T;
                foreach (var L in lobes)
                {
                    float dl = (rel - L.off).magnitude / L.radius;
                    if (dl >= 1f) continue;
                    float b = c.y - T - L.depth * Mathf.Pow(1f - dl, 1.5f);
                    if (b < bottom) bottom = b;
                }
                float dens = Mathf.Min(rim - d, Mathf.Min(top - p.y, p.y - bottom));
                // Nervures verticales et bosses sous le plateau : roche travaillée, pas de cône lisse.
                if (p.y < c.y - T * 0.5f)
                {
                    // Fréquences adaptées à la taille des cellules : sur mobile (cellules plus grandes) le bruit
                    // ne doit pas descendre sous la résolution, sinon il découpe la roche en fragments.
                    float ridge = Mathf.Abs(noise.Sample(p.x * 0.16f * fk + seedOff, p.y * 0.035f, p.z * 0.16f * fk));
                    dens += (0.35f - ridge) * 2.2f + noise.Fbm(p.x * 0.07f * fk, p.y * 0.07f * fk + seedOff, p.z * 0.07f * fk, 2) * 1.6f;
                }
                else dens += noise.Sample(p.x * 0.12f, p.y * 0.12f, p.z * 0.12f + seedOff) * jitter * 0.6f;
                if (dens > f.d[i]) f.d[i] = dens;
            });

            // Stalactites / racines pendantes.
            int drips = R > 10f ? rng.Next(4, 8) : rng.Next(1, 3);
            for (int k = 0; k < drips; k++)
            {
                var L = lobes[rng.Next(nl)];
                float a = rng.F(0, Mathf.PI * 2f), o = rng.F(0f, 0.6f) * L.radius;
                Vector2 xz = L.off + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * o;
                float dl = o / L.radius;
                float yb = c.y - T - L.depth * Mathf.Pow(1f - dl, 1.5f);
                Vector3 a0 = new Vector3(c.x + xz.x, yb + 2f, c.z + xz.y);
                float len = rng.F(3f, 8f) * Mathf.Clamp(R / 12f, 0.5f, 1.4f);
                float r0 = Mathf.Max(rng.F(1.2f, 2f) * Mathf.Clamp(R / 14f, 0.6f, 1.3f), f.cell * 0.95f);
                Vector3 a1 = a0 + new Vector3(rng.F(-0.6f, 0.6f), -len * 0.55f, rng.F(-0.6f, 0.6f));
                Vector3 a2 = a1 + new Vector3(rng.F(-0.4f, 0.4f), -len * 0.45f, rng.F(-0.4f, 0.4f));
                StructurePass.Capsule(f, noise, a0, a1, r0, 0.4f);
                StructurePass.Capsule(f, noise, a1, a2, Mathf.Max(r0 * 0.6f, f.cell * 0.8f), 0.2f);
            }
        }

        // ---------------------------------------------------------------- structures

        static void Structure(DensityField f, Noise noise, System.Random rng, IslandStructure kind, Vector3 c, float R, float jitter)
        {
            float ground = TopAt(c, R, 0f) - 0.6f;
            Vector3 g = new Vector3(c.x, ground, c.z);
            switch (kind)
            {
                case IslandStructure.Ruins:
                {
                    // Parvis dallé ; colonnes, arches et statue sont des modèles CC0 posés par IslandDecor.
                    float yaw = rng.F(0, Mathf.PI * 2f);
                    // Dalle épaisse enfoncée dans le plateau : seul le dessus plat dépasse (stable même en basse résolution).
                    float half = Mathf.Max(1.4f, f.cell * 0.9f);
                    Box(f, noise, g + Vector3.up * (0.7f - half), new Vector3(R * 0.32f, half, R * 0.32f), yaw, 0.1f);
                    break;
                }
                case IslandStructure.Arch:
                {
                    float AR = R * rng.F(0.45f, 0.6f), th = Mathf.Clamp(R * 0.12f, 1.5f, 3f);
                    float yaw = rng.F(0, Mathf.PI * 2f);
                    Vector3 axis = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
                    Vector3 prev = g + axis * AR;
                    for (int s = 1; s <= 10; s++)
                    {
                        float ang = Mathf.PI * s / 10;
                        Vector3 pt = g + axis * (Mathf.Cos(ang) * AR) + Vector3.up * (Mathf.Sin(ang) * AR * 1.1f);
                        StructurePass.Capsule(f, noise, prev, pt, th * (1f + 0.4f * (1f - Mathf.Sin(ang))), jitter);
                        prev = pt;
                    }
                    break;
                }
                case IslandStructure.IceSpires:
                {
                    int n = rng.Next(3, 6);
                    for (int k = 0; k < n; k++)
                    {
                        float a = rng.F(0, Mathf.PI * 2f), o = rng.F(0f, 0.35f) * R;
                        Vector3 b = g + new Vector3(Mathf.Cos(a) * o, -0.5f, Mathf.Sin(a) * o);
                        float len = rng.F(6f, 14f) * Mathf.Clamp(R / 16f, 0.6f, 1.2f);
                        Vector3 dir = new Vector3(Mathf.Cos(a) * 0.35f, 1f, Mathf.Sin(a) * 0.35f).normalized;
                        float r = Mathf.Max(rng.F(1.4f, 2.4f), f.cell * 0.9f);
                        Vector3 m = b + dir * len * 0.5f;
                        StructurePass.Capsule(f, noise, b, m, r, 0.1f);
                        StructurePass.Capsule(f, noise, m, b + dir * len, Mathf.Max(r * 0.6f, f.cell * 0.8f), 0.05f);
                    }
                    break;
                }
                case IslandStructure.Obelisks:
                {
                    // Obélisque massif sur un socle (les colonnes autour sont des modèles CC0 posés par IslandDecor).
                    float yaw = rng.F(0, Mathf.PI * 2f);
                    float sh = Mathf.Max(1.2f, f.cell * 0.8f);
                    Box(f, noise, g + Vector3.up * (1f - sh), new Vector3(3f, sh, 3f), yaw, 0.08f);
                    float oh = rng.F(10f, 15f) * Mathf.Clamp(R / 18f, 0.7f, 1.1f);
                    Vector3 ob = g + Vector3.up * 1f;
                    int segs = 3;
                    for (int s = 0; s < segs; s++)
                    {
                        float w = Mathf.Max(Mathf.Lerp(1.8f, 1.1f, (float)s / (segs - 1)), f.cell * 0.75f);
                        Box(f, noise, ob + Vector3.up * (oh * (s + 0.5f) / segs), new Vector3(w, oh / segs * 0.5f + 0.3f, w), yaw, 0.05f);
                    }
                    break;
                }
                case IslandStructure.Mushroom:
                {
                    float h = rng.F(10f, 16f) * Mathf.Clamp(R / 18f, 0.6f, 1.1f);
                    Vector3 b = g + Vector3.down * 0.5f;
                    Vector3 bend = new Vector3(rng.F(-2f, 2f), 0, rng.F(-2f, 2f));
                    Vector3 m = b + Vector3.up * h * 0.5f + bend * 0.5f;
                    Vector3 t = b + Vector3.up * h + bend;
                    StructurePass.Capsule(f, noise, b, m, 1.6f, 0.2f);
                    StructurePass.Capsule(f, noise, m, t, 1.3f, 0.2f);
                    float capR = h * 0.55f;
                    Ellipsoid(f, noise, t + Vector3.up * 0.8f, new Vector3(capR, capR * 0.35f, capR), 0.3f, t.y - 0.2f);
                    break;
                }
            }
        }

        static void Box(DensityField f, Noise noise, Vector3 center, Vector3 half, float yaw, float jitter)
        {
            float cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
            float hm = f.cell * 0.6f; // plus fin qu'une cellule = fragments
            half = new Vector3(Mathf.Max(half.x, hm), Mathf.Max(half.y, hm), Mathf.Max(half.z, hm));
            float ext = half.magnitude + 1f;
            ForBox(f, center - Vector3.one * ext, center + Vector3.one * ext, (p, i) =>
            {
                Vector3 q = p - center;
                Vector3 l = new Vector3(Mathf.Abs(q.x * cs + q.z * sn), Mathf.Abs(q.y), Mathf.Abs(-q.x * sn + q.z * cs)) - half;
                float outside = new Vector3(Mathf.Max(l.x, 0), Mathf.Max(l.y, 0), Mathf.Max(l.z, 0)).magnitude;
                float inside = Mathf.Min(Mathf.Max(l.x, Mathf.Max(l.y, l.z)), 0f);
                float s = -(outside + inside) + noise.Sample(p.x * 0.3f, p.y * 0.3f, p.z * 0.3f) * jitter;
                if (s > f.d[i]) f.d[i] = s;
            });
        }

        static void Ellipsoid(DensityField f, Noise noise, Vector3 center, Vector3 radii, float jitter, float cutBelow)
        {
            Vector3 ext = radii + Vector3.one * 2f;
            float rmin = Mathf.Min(radii.x, Mathf.Min(radii.y, radii.z));
            ForBox(f, center - ext, center + ext, (p, i) =>
            {
                Vector3 q = p - center;
                float k = new Vector3(q.x / radii.x, q.y / radii.y, q.z / radii.z).magnitude;
                float s = (1f - k) * rmin + noise.Sample(p.x * 0.2f, p.y * 0.2f, p.z * 0.2f) * jitter;
                s = Mathf.Min(s, p.y - cutBelow);
                if (s > f.d[i]) f.d[i] = s;
            });
        }

        static void ForBox(DensityField f, Vector3 min, Vector3 max, System.Action<Vector3, int> fn)
        {
            int x0 = Mathf.Max(1, Mathf.FloorToInt((min.x - f.origin.x) / f.cell));
            int y0 = Mathf.Max(1, Mathf.FloorToInt((min.y - f.origin.y) / f.cell));
            int z0 = Mathf.Max(1, Mathf.FloorToInt((min.z - f.origin.z) / f.cell));
            int x1 = Mathf.Min(f.nx - 2, Mathf.CeilToInt((max.x - f.origin.x) / f.cell));
            int y1 = Mathf.Min(f.ny - 3, Mathf.CeilToInt((max.y - f.origin.y) / f.cell));
            int z1 = Mathf.Min(f.nz - 2, Mathf.CeilToInt((max.z - f.origin.z) / f.cell));
            for (int z = z0; z <= z1; z++)
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                fn(f.Pos(x, y, z), f.Idx(x, y, z));
        }
    }
}
