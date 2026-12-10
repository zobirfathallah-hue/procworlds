using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Herbe dense : des dizaines de milliers de brins courbés, regroupés en touffes (masque de bruit),
    /// placés sur les surfaces « dessus » du terrain et animés par le vent dans le shader ProcWorlds/Grass.
    /// Les brins sont fusionnés en un mesh par case de 32 m (culling par case, très peu de draw calls).
    /// </summary>
    public static class GrassField
    {
        const float CellSize = 32f;

        public static int Build(BiomeTheme theme, DensityField f, List<SurfaceSample> samples, Noise noise, int seed,
                                Material mat, Transform parent, int maxBlades, List<Object> created)
        {
            var fs = theme.foliage;
            if (!fs.grass || maxBlades <= 0) return 0;
            float minUp = Mathf.Clamp01(theme.palette.topThreshold + 0.06f);
            var rng = new System.Random(seed * 7919 + 13);

            // 1. Poids de chaque triangle (aire x masque de touffes).
            var weights = new float[samples.Count];
            double total = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (s.cave || s.normal.y < minUp) continue;
                float clump = noise.Fbm(s.pos.x * 0.045f, 11.3f, s.pos.z * 0.045f, 3) * 1.2f + 0.5f;
                float mask = Mathf.Clamp01((clump - (1f - fs.grassCoverage)) * 4f);
                if (mask <= 0) continue;
                weights[i] = s.area * mask * fs.grassDensity;
                total += weights[i];
            }
            if (total <= 0) return 0;
            double scale = total > maxBlades ? maxBlades / total : 1.0;

            // 2. Brins répartis par case.
            var cells = new Dictionary<long, CellData>();
            int count = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                if (weights[i] <= 0) continue;
                double want = weights[i] * scale;
                int n = (int)want;
                if (rng.NextDouble() < want - n) n++;
                if (n == 0) continue;
                var s = samples[i];
                float radius = Mathf.Sqrt(s.area) * 0.75f;
                Vector3 t1 = Vector3.Cross(s.normal, Vector3.forward);
                if (t1.sqrMagnitude < 1e-4f) t1 = Vector3.Cross(s.normal, Vector3.right);
                t1.Normalize();
                Vector3 t2 = Vector3.Cross(s.normal, t1);
                for (int k = 0; k < n; k++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                    Vector3 p = s.pos + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * r - s.normal * 0.05f;
                    long key = Key(p);
                    if (!cells.TryGetValue(key, out var cd)) { cd = new CellData(); cells[key] = cd; }
                    AddBlade(cd, p, fs, rng, noise);
                    count++;
                }
            }

            // 3. Un mesh par case.
            var root = new GameObject("Herbe").transform;
            root.SetParent(parent, false);
            foreach (var kv in cells)
            {
                var cd = kv.Value;
                var mesh = new Mesh { name = "PW_Grass" };
                if (cd.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(cd.v);
                mesh.SetNormals(cd.n);
                mesh.SetColors(cd.c);
                mesh.SetUVs(0, cd.uv);
                mesh.SetTriangles(cd.idx, 0);
                mesh.RecalculateBounds();
                var b = mesh.bounds; b.Expand(1.5f); mesh.bounds = b; // le vent déplace les pointes
                created.Add(mesh);
                var go = new GameObject("Touffes");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return count;
        }

        sealed class CellData
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> idx = new List<int>();
        }

        static long Key(Vector3 p)
        {
            long x = Mathf.FloorToInt(p.x / CellSize) + 1000, z = Mathf.FloorToInt(p.z / CellSize) + 1000;
            return x * 100000 + z;
        }

        /// <summary>Un brin : 3 segments qui s'affinent et se courbent. uv.y = hauteur relative (poids du vent), uv.x = phase.</summary>
        static void AddBlade(CellData cd, Vector3 p, FoliageSettings fs, System.Random rng, Noise noise)
        {
            float h = Mathf.Lerp(fs.grassHeight.x, fs.grassHeight.y, (float)rng.NextDouble());
            // les touffes ont une hauteur cohérente (plus haute au centre des zones denses)
            h *= 0.75f + 0.5f * Mathf.Clamp01(noise.Fbm(p.x * 0.08f, 3.1f, p.z * 0.08f, 2) + 0.5f);
            float w = h * Mathf.Lerp(0.07f, 0.12f, (float)rng.NextDouble());
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector3 side = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang));
            Vector3 lean = new Vector3(-side.z, 0, side.x) * Mathf.Lerp(-0.35f, 0.35f, (float)rng.NextDouble());
            float phase = (float)rng.NextDouble();
            float tint = Mathf.Lerp(0.85f, 1.12f, (float)rng.NextDouble());
            Color col = new Color(tint, tint, tint, 1f);

            int b = cd.v.Count;
            const int seg = 3;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                Vector3 c = p + Vector3.up * (h * t) + lean * (h * t * t);
                float hw = w * (1f - t * 0.92f) * 0.5f;
                cd.v.Add(c - side * hw);
                cd.v.Add(c + side * hw);
                for (int k = 0; k < 2; k++)
                {
                    cd.n.Add(Vector3.up);
                    cd.c.Add(col);
                    cd.uv.Add(new Vector2(phase, t));
                }
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = b + i * 2;
                cd.idx.Add(a0); cd.idx.Add(a0 + 2); cd.idx.Add(a0 + 1);
                cd.idx.Add(a0 + 1); cd.idx.Add(a0 + 2); cd.idx.Add(a0 + 3);
            }
        }
    }
}
