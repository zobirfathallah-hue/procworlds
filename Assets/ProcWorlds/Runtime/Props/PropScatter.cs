using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Placement des props. Les candidats sont les triangles du terrain (sol, murs, plafonds de grottes),
    /// tirés au sort proportionnellement à leur aire, puis filtrés :
    /// pente, altitude, intérieur/extérieur des grottes, masque de bosquets (bruit), espacement (Poisson par hash spatial),
    /// et emprise réservée par les gros landmarks (traités en premier).
    /// Les props "Air" (rochers flottants) sont placés dans le vide avec un test de dégagement sur la densité.
    /// </summary>
    public static class PropScatter
    {
        sealed class PointHash
        {
            readonly float cell;
            readonly Dictionary<Vector3Int, List<Vector4>> map = new Dictionary<Vector3Int, List<Vector4>>();
            public float maxRadius;

            public PointHash(float cell) { this.cell = Mathf.Max(0.5f, cell); }

            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));

            public void Add(Vector3 p, float radius)
            {
                var k = Key(p);
                if (!map.TryGetValue(k, out var list)) map[k] = list = new List<Vector4>();
                list.Add(new Vector4(p.x, p.y, p.z, radius));
                if (radius > maxRadius) maxRadius = radius;
            }

            /// <summary>Vrai si un point existant est à moins de (son rayon + extra) de p.</summary>
            public bool Overlaps(Vector3 p, float extra)
            {
                float reach = maxRadius + extra;
                int range = Mathf.CeilToInt(reach / cell);
                var k = Key(p);
                for (int z = -range; z <= range; z++)
                for (int y = -range; y <= range; y++)
                for (int x = -range; x <= range; x++)
                {
                    if (!map.TryGetValue(new Vector3Int(k.x + x, k.y + y, k.z + z), out var list)) continue;
                    foreach (var q in list)
                    {
                        float lim = q.w + extra;
                        if ((new Vector3(q.x, q.y, q.z) - p).sqrMagnitude < lim * lim) return true;
                    }
                }
                return false;
            }
        }

        public static int Scatter(BiomeTheme theme, DensityField f, List<SurfaceSample> samples, Noise noise,
                                  PropFactory factory, Material mat, Transform parent, int seed)
        {
            var rng = new System.Random(seed * 7919 + 13);
            var blockers = new PointHash(8f);
            var rules = new List<PropRule>(theme.props);
            rules.Sort((a, b) => b.footprint.CompareTo(a.footprint)); // landmarks d'abord
            int total = 0;
            foreach (var rule in rules)
            {
                if (rule == null) continue;
                // L'herbe animée (GrassField) remplace les anciennes touffes à facettes.
                if (rule.kind == PropKind.Grass && theme.foliage != null && theme.foliage.grass) continue;
                // Les modèles CC0 (ModelScatter) remplacent certains props procéduraux.
                if (Replaced(theme, rule.kind)) continue;
                total += rule.surface == PropSurface.Air
                    ? PlaceAir(rule, f, rng, factory, mat, parent, blockers)
                    : PlaceSurface(rule, f, samples, noise, rng, factory, mat, parent, blockers);
            }
            return total;
        }

        static bool Replaced(BiomeTheme theme, PropKind kind)
        {
            if (theme.models == null) return false;
            foreach (var m in theme.models)
                if (m != null && m.replaces != null && System.Array.IndexOf(m.replaces, kind) >= 0) return true;
            return false;
        }

        static bool SurfaceOk(PropRule r, in SurfaceSample s, DensityField f)
        {
            float slope = Mathf.Acos(Mathf.Clamp(s.normal.y, -1f, 1f)) * Mathf.Rad2Deg;
            switch (r.surface)
            {
                case PropSurface.Ground: if (slope > r.maxSlope) return false; break;
                case PropSurface.Wall: if (slope < 60f || slope > 120f) return false; break;
                case PropSurface.Ceiling: if (slope < 180f - r.maxSlope) return false; break;
            }
            float h01 = (s.pos.y - f.origin.y) / f.Height;
            if (h01 < r.heightRange.x || h01 > r.heightRange.y) return false;
            if (r.cave == CaveFilter.Outside && s.cave) return false;
            if (r.cave == CaveFilter.InCaves && !s.cave) return false;
            return true;
        }

        static int PlaceSurface(PropRule rule, DensityField f, List<SurfaceSample> samples, Noise noise, System.Random rng,
                                PropFactory factory, Material mat, Transform parent, PointHash blockers)
        {
            var elig = new List<int>();
            var cum = new List<float>();
            float acc = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (!SurfaceOk(rule, s, f)) continue;
                acc += s.area;
                elig.Add(i);
                cum.Add(acc);
            }
            if (acc <= 0) return 0;

            int target = rule.fixedCount > 0 ? rule.fixedCount : Mathf.Min(6000, Mathf.RoundToInt(acc / 1000f * rule.density));
            var spacing = new PointHash(rule.minSpacing);
            int placed = 0, attempts = target * 10 + 20;
            float own = Mathf.Max(rule.footprint, 0.5f);

            while (placed < target && attempts-- > 0)
            {
                float pick = rng.F01() * acc;
                int k = cum.BinarySearch(pick);
                if (k < 0) k = ~k;
                k = Mathf.Min(k, elig.Count - 1);
                var s = samples[elig[k]];

                // Point aléatoire autour du centre du triangle, dans son plan.
                Vector3 tan = Vector3.Cross(s.normal, Vector3.right);
                if (tan.sqrMagnitude < 0.01f) tan = Vector3.Cross(s.normal, Vector3.forward);
                tan.Normalize();
                Vector3 bit = Vector3.Cross(s.normal, tan);
                float jr = Mathf.Sqrt(s.area) * 0.35f;
                Vector3 p = s.pos + tan * rng.F(-jr, jr) + bit * rng.F(-jr, jr);

                if (rule.clusterScale > 0)
                {
                    float c = noise.Fbm(p.x / rule.clusterScale, 41.3f, p.z / rule.clusterScale, 2) + 0.5f;
                    if (c < rule.clusterThreshold) continue;
                }
                if (rule.minSpacing > 0 && spacing.Overlaps(p, rule.minSpacing)) continue;
                if (blockers.Overlaps(p, own)) continue;

                Vector3 baseUp = rule.surface == PropSurface.Ceiling ? Vector3.down : Vector3.up;
                Vector3 up = Vector3.Slerp(baseUp, s.normal, rule.alignToNormal).normalized;
                Spawn(rule, factory, mat, parent, rng, p, up);
                spacing.Add(p, 0f);
                if (rule.footprint > 0) blockers.Add(p, rule.footprint);
                placed++;
            }
            return placed;
        }

        static int PlaceAir(PropRule rule, DensityField f, System.Random rng, PropFactory factory, Material mat,
                            Transform parent, PointHash blockers)
        {
            Vector3 size = f.Size;
            int target = rule.fixedCount > 0 ? rule.fixedCount : Mathf.RoundToInt(size.x * size.z / 1000f * rule.density);
            var spacing = new PointHash(rule.minSpacing);
            int placed = 0, attempts = target * 30 + 20;
            float own = Mathf.Max(rule.footprint, 0.5f);
            while (placed < target && attempts-- > 0)
            {
                Vector3 p = f.origin + new Vector3(size.x * rng.F(0.1f, 0.9f),
                                                   size.y * rng.F(rule.heightRange.x, rule.heightRange.y),
                                                   size.z * rng.F(0.1f, 0.9f));
                float clear = 6f * rule.scale.y;
                if (f.SampleWorld(p) > -f.cell) continue;
                bool blocked = false;
                for (int i = 0; i < 6 && !blocked; i++)
                {
                    Vector3 o = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward
                              : i == 3 ? Vector3.back : i == 4 ? Vector3.up : Vector3.down * 1.6f;
                    if (f.SampleWorld(p + o * clear) > 0) blocked = true;
                }
                if (blocked) continue;
                if (rule.minSpacing > 0 && spacing.Overlaps(p, rule.minSpacing)) continue;
                if (blockers.Overlaps(p, own)) continue;
                Vector3 up = (Vector3.up + new Vector3(rng.F(-0.15f, 0.15f), 0, rng.F(-0.15f, 0.15f))).normalized;
                Spawn(rule, factory, mat, parent, rng, p, up);
                spacing.Add(p, 0f);
                if (rule.footprint > 0) blockers.Add(p, rule.footprint);
                placed++;
            }
            return placed;
        }

        static void Spawn(PropRule rule, PropFactory factory, Material mat, Transform parent, System.Random rng, Vector3 p, Vector3 up)
        {
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, rng.F(0, 360), 0);
            float sc = rng.F(rule.scale.x, rule.scale.y);
            Vector3 pos = p - up * (rule.sink * sc);

            if (rule.prefab != null)
            {
                var inst = Object.Instantiate(rule.prefab, pos, rot, parent);
                inst.transform.localScale *= sc;
                return;
            }

            var mesh = factory.Get(rule, rng.Next(Mathf.Max(1, rule.variants)));
            var go = new GameObject(rule.name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * sc;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = rule.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (rule.collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }
    }
}
