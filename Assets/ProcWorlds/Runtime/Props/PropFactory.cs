using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Fabrique de props procéduraux low-poly à forte silhouette.
    /// Principes : formes lisibles de loin (aiguilles, chapeaux, anneaux), 5 à 9 côtés max,
    /// 2 ou 3 couleurs par prop, et un accent émissif (alpha du vertex color = 0) sur certaines parties.
    /// Chaque (type, variante, teinte) est construit une seule fois puis réutilisé.
    /// </summary>
    public sealed class PropFactory
    {
        readonly Palette pal;
        readonly int seed;
        readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        public readonly List<Mesh> created = new List<Mesh>();

        public PropFactory(Palette palette, int seed)
        {
            pal = palette;
            this.seed = seed;
        }

        public Mesh Get(PropRule rule, int variant)
        {
            string key = rule.kind + "_" + variant + "_" + ColorUtility.ToHtmlStringRGBA(rule.tint) + ColorUtility.ToHtmlStringRGBA(rule.glow);
            if (cache.TryGetValue(key, out var mesh)) return mesh;

            var r = new System.Random(seed * 31 + (int)rule.kind * 977 + variant * 7919);
            var b = new MeshBuilder();
            Color main = Mul(pal.propMain, rule.tint);
            Color acc = Mul(pal.propAccent, rule.tint);
            Color glow = rule.glow.a > 0 ? rule.glow : pal.glow;
            Color top = Mul(pal.topColor, rule.tint);
            Color side = Mul(pal.sideColor, rule.tint);

            switch (rule.kind)
            {
                case PropKind.Rock: Rock(b, r, main); break;
                case PropKind.Spire: Spire(b, r, side, glow); break;
                case PropKind.Arch: Arch(b, r, side); break;
                case PropKind.Mushroom: Mushroom(b, r, main, acc, glow); break;
                case PropKind.Crystal: Crystal(b, r, main, glow); break;
                case PropKind.Pine: Pine(b, r, main, acc); break;
                case PropKind.BlobTree: BlobTree(b, r, main, acc, glow); break;
                case PropKind.DeadTree: DeadTree(b, r, main); break;
                case PropKind.Monolith: Monolith(b, r, main, glow); break;
                case PropKind.RuinRing: RuinRing(b, r, main, glow); break;
                case PropKind.Grass: Grass(b, r, top); break;
                case PropKind.Stalactite: Stalactite(b, r, side, glow); break;
                case PropKind.FloatingRock: FloatingRock(b, r, top, side, glow); break;
                case PropKind.Coral: Coral(b, r, main, acc, glow); break;
            }

            mesh = b.ToMesh(key);
            cache[key] = mesh;
            created.Add(mesh);
            return mesh;
        }

        // ---------------------------------------------------------------- couleurs
        static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, 1f);
        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
        static Color Var(Color c, System.Random r, float amt = 0.08f) => Shade(c, 1f + r.F(-amt, amt));
        /// <summary>strength 1 = entièrement émissif.</summary>
        static Color Emissive(Color c, float strength) => new Color(c.r, c.g, c.b, 1f - strength);

        static Quaternion RandRot(System.Random r, float tilt) =>
            Quaternion.Euler(r.F(-tilt, tilt), r.F(0, 360), r.F(-tilt, tilt));

        // ---------------------------------------------------------------- builders (mètres, base en y = 0)
        static void Rock(MeshBuilder b, System.Random r, Color main)
        {
            int n = r.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                float k = i == 0 ? 1f : r.F(0.45f, 0.7f);
                var size = new Vector3(r.F(1.6f, 2.6f), r.F(1.0f, 1.8f), r.F(1.4f, 2.4f)) * k;
                var c = i == 0 ? new Vector3(0, size.y * 0.45f, 0) : new Vector3(r.F(-2f, 2f), size.y * 0.35f, r.F(-2f, 2f));
                b.Rock(c, size, RandRot(r, 15), Var(main, r), r, 0.22f);
            }
        }

        static void Spire(MeshBuilder b, System.Random r, Color side, Color glow)
        {
            float h = r.F(10f, 18f), rad = r.F(1.8f, 2.6f);
            int segs = r.Next(4, 7), sides = r.Next(5, 7);
            Vector3 p = Vector3.down * 0.5f, dir = Vector3.up;
            int glowSeg = r.NextDouble() < 0.45 ? r.Next(1, segs) : -1;
            for (int s = 0; s < segs; s++)
            {
                dir = (dir + new Vector3(r.F(-0.22f, 0.22f), 0, r.F(-0.22f, 0.22f))).normalized;
                Vector3 n = p + dir * (h / segs);
                float rn = rad * r.F(0.72f, 0.86f);
                b.Prism(p, n, rad, rn, sides, Var(s % 2 == 0 ? side : Shade(side, 0.85f), r), r, 0.12f);
                if (s == glowSeg)
                    b.Prism(p - dir * 0.15f, p + dir * 0.3f, rad * 1.08f, rad * 1.05f, sides, Emissive(glow, 1f));
                p = n; rad = rn;
            }
            if (r.NextDouble() < 0.35) b.Rock(p + dir * 0.5f, new Vector3(rad * 1.6f, rad * 0.8f, rad * 1.6f), RandRot(r, 10), side, r, 0.2f);
        }

        static void Arch(MeshBuilder b, System.Random r, Color side)
        {
            float R = r.F(5f, 8f), th = r.F(1.1f, 1.6f), hMul = r.F(1f, 1.4f);
            const int seg = 9;
            Vector3 prev = new Vector3(R, -0.8f, 0);
            for (int i = 1; i <= seg; i++)
            {
                float a = Mathf.PI * i / seg;
                Vector3 pt = new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R * hMul - 0.8f, 0);
                float rad = th * (1f + 0.45f * (1f - Mathf.Sin(a)));
                b.Prism(prev, pt, rad, rad * 0.95f, 6, Var(i % 2 == 0 ? side : Shade(side, 0.88f), r), r, 0.12f);
                prev = pt;
            }
            b.Rock(new Vector3(R, 0.3f, 0), new Vector3(th * 2f, th * 1.2f, th * 2f), RandRot(r, 10), Shade(side, 0.9f), r, 0.2f);
            b.Rock(new Vector3(-R, 0.3f, 0), new Vector3(th * 2f, th * 1.2f, th * 2f), RandRot(r, 10), Shade(side, 0.9f), r, 0.2f);
        }

        static void Mushroom(MeshBuilder b, System.Random r, Color stem, Color cap, Color glow)
        {
            float H = r.F(4f, 7f), sr = r.F(0.45f, 0.75f);
            Vector3 lean = new Vector3(r.F(-0.35f, 0.35f), 1f, r.F(-0.35f, 0.35f)).normalized;
            Vector3 p = Vector3.down * 0.3f;
            for (int s = 0; s < 3; s++)
            {
                Vector3 n = p + Vector3.Slerp(Vector3.up, lean, s / 2f) * (H / 3f);
                b.Prism(p, n, sr * (1.25f - s * 0.15f), sr * (1.1f - s * 0.15f), 6, Var(stem, r), r, 0.08f);
                p = n;
            }
            Vector3 up = lean;
            float cr = r.F(2.2f, 3.6f), chh = r.F(0.9f, 1.5f);
            b.Prism(p - up * 0.3f, p + up * chh, cr, cr * 0.3f, 9, Var(cap, r), r, 0.06f);
            b.Prism(p - up * 0.55f, p - up * 0.3f, cr * 0.55f, cr * 0.97f, 9, Emissive(glow, 0.9f), null, 0, 0, true, false);
            int spots = r.Next(3, 7);
            Vector3 t = Vector3.Cross(up, Vector3.right).normalized, bt = Vector3.Cross(up, t);
            for (int i = 0; i < spots; i++)
            {
                float a = r.F(0, Mathf.PI * 2f), rr = r.F(0.25f, 0.6f) * cr;
                Vector3 sp = p + up * (chh * (1f - rr / cr) * 0.9f + 0.05f) + (t * Mathf.Cos(a) + bt * Mathf.Sin(a)) * rr;
                Color sc = r.NextDouble() < 0.5 ? Emissive(glow, 0.7f) : Shade(stem, 1.1f);
                b.Rock(sp, Vector3.one * r.F(0.2f, 0.38f), RandRot(r, 30), sc, r, 0.2f);
            }
        }

        static void Crystal(MeshBuilder b, System.Random r, Color main, Color glow)
        {
            b.Rock(new Vector3(0, 0.15f, 0), new Vector3(1.3f, 0.55f, 1.3f), RandRot(r, 8), Shade(main, 0.6f), r, 0.2f);
            int n = r.Next(3, 8);
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = i == 0 ? new Vector3(r.F(-0.15f, 0.15f), 1, r.F(-0.15f, 0.15f)).normalized
                                     : new Vector3(r.F(-0.6f, 0.6f), 1, r.F(-0.6f, 0.6f)).normalized;
                float len = i == 0 ? r.F(3f, 4.5f) : r.F(1.3f, 3f);
                float rad = len * r.F(0.13f, 0.18f);
                Vector3 o = i == 0 ? Vector3.zero : new Vector3(r.F(-0.7f, 0.7f), 0, r.F(-0.7f, 0.7f));
                b.Shard(o, dir, len, rad, 5, Emissive(Var(glow, r, 0.12f), r.F(0.55f, 0.9f)));
            }
        }

        static void Pine(MeshBuilder b, System.Random r, Color trunk, Color leaves)
        {
            float H = r.F(6f, 10f);
            b.Prism(Vector3.down * 0.3f, Vector3.up * H * 0.35f, 0.38f, 0.26f, 5, Shade(trunk, 0.6f), r, 0.1f);
            int layers = r.Next(3, 5);
            for (int l = 0; l < layers; l++)
            {
                float y0 = H * (0.2f + 0.68f * l / layers);
                float rad = H * 0.3f * (1f - l / (layers + 0.6f));
                b.Prism(Vector3.up * y0, Vector3.up * (y0 + H * 0.4f), rad, 0f, 6, Var(leaves, r), r, 0.12f, r.F(0, 1f));
            }
        }

        static void BlobTree(MeshBuilder b, System.Random r, Color trunk, Color canopy, Color glow)
        {
            float H = r.F(4.5f, 7f);
            Vector3 lean = new Vector3(r.F(-0.3f, 0.3f), 1, r.F(-0.3f, 0.3f)).normalized;
            Vector3 mid = Vector3.up * (H * 0.5f) + lean * 0.4f;
            Vector3 topP = mid + lean * (H * 0.5f);
            b.Prism(Vector3.down * 0.3f, mid, 0.5f, 0.38f, 5, Shade(trunk, 0.7f), r, 0.1f);
            b.Prism(mid, topP, 0.38f, 0.25f, 5, Shade(trunk, 0.7f), r, 0.1f);
            int blobs = r.Next(2, 4);
            for (int i = 0; i < blobs; i++)
            {
                Vector3 c = topP + new Vector3(r.F(-1.5f, 1.5f), r.F(0f, 1.2f), r.F(-1.5f, 1.5f));
                float s = r.F(2.2f, 3.3f);
                b.Rock(c, new Vector3(s, s * 0.8f, s), RandRot(r, 20), Var(canopy, r, 0.1f), r, 0.18f);
            }
            if (r.NextDouble() < 0.5)
                for (int i = 0; i < 3; i++)
                    b.Rock(topP + new Vector3(r.F(-2f, 2f), r.F(-1.2f, -0.3f), r.F(-2f, 2f)), Vector3.one * 0.3f, RandRot(r, 30), Emissive(glow, 1f), r, 0.1f);
        }

        static void DeadTree(MeshBuilder b, System.Random r, Color main)
        {
            Color col = Shade(main, 0.75f);
            void Branch(Vector3 p, Vector3 dir, float len, float rad, int depth)
            {
                Vector3 e = p + dir * len;
                b.Prism(p, e, rad, rad * 0.62f, 5, Var(col, r), r, 0.1f);
                if (depth <= 0) return;
                int kids = r.Next(2, 4);
                for (int k = 0; k < kids; k++)
                {
                    Vector3 nd = (dir + new Vector3(r.F(-0.9f, 0.9f), r.F(-0.1f, 0.4f), r.F(-0.9f, 0.9f))).normalized;
                    Branch(e, nd, len * r.F(0.55f, 0.75f), rad * 0.6f, depth - 1);
                }
            }
            Branch(Vector3.down * 0.3f, new Vector3(r.F(-0.15f, 0.15f), 1, r.F(-0.15f, 0.15f)).normalized, r.F(3.5f, 5f), 0.45f, 2);
        }

        static void Monolith(MeshBuilder b, System.Random r, Color main, Color glow)
        {
            float h = r.F(6f, 10f), w = r.F(1.0f, 1.4f);
            b.Prism(Vector3.down * 0.5f, Vector3.up * h, w, w * 0.85f, 4, Var(main, r), null, 0, Mathf.PI * 0.25f);
            // Bande de runes lumineuse sur une face.
            b.Prism(new Vector3(0, h * 0.1f, -w * 0.73f), new Vector3(0, h * 0.85f, -w * 0.63f), 0.12f, 0.1f, 4, Emissive(glow, 1f));
            b.Rock(Vector3.up * (h + r.F(1.2f, 2f)), new Vector3(w * 0.7f, w * 0.45f, w * 0.7f), RandRot(r, 20), Emissive(glow, 0.4f), r, 0.2f);
        }

        static void RuinRing(MeshBuilder b, System.Random r, Color main, Color glow)
        {
            float R = r.F(7f, 10f);
            int n = r.Next(6, 9);
            b.Prism(Vector3.down * 1.5f, Vector3.up * 0.4f, R + 2.2f, R + 1.8f, 12, Shade(main, 0.8f));
            var tops = new Vector3[n];
            var full = new bool[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 bp = new Vector3(Mathf.Cos(a) * R, 0, Mathf.Sin(a) * R);
                bool broken = r.NextDouble() < 0.35;
                float h = broken ? r.F(1.5f, 4f) : r.F(6.5f, 7.5f);
                b.Prism(bp, bp + Vector3.up * h, 0.9f, 0.75f, 6, Var(main, r), r, 0.08f);
                tops[i] = bp + Vector3.up * h;
                full[i] = !broken;
                if (broken) b.Rock(bp + new Vector3(r.F(-2f, 2f), 0.3f, r.F(-2f, 2f)), new Vector3(0.9f, 0.5f, 0.7f), RandRot(r, 30), Var(main, r), r, 0.2f);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (full[i] && full[j]) b.Prism(tops[i] + Vector3.up * 0.3f, tops[j] + Vector3.up * 0.3f, 0.6f, 0.6f, 4, Var(main, r));
            }
            b.Prism(Vector3.zero, Vector3.up * 1.2f, 1.2f, 0.9f, 6, main);
            b.Rock(Vector3.up * 2.6f, Vector3.one * 0.8f, RandRot(r, 30), Emissive(glow, 1f), r, 0.15f);
        }

        static void Grass(MeshBuilder b, System.Random r, Color top)
        {
            int n = r.Next(5, 10);
            for (int i = 0; i < n; i++)
            {
                Vector3 bp = new Vector3(r.F(-0.45f, 0.45f), -0.05f, r.F(-0.45f, 0.45f));
                Vector3 dir = new Vector3(bp.x * 0.8f + r.F(-0.2f, 0.2f), 1, bp.z * 0.8f + r.F(-0.2f, 0.2f)).normalized;
                b.Prism(bp, bp + dir * r.F(0.5f, 1.1f), r.F(0.08f, 0.14f), 0f, 3, Var(top, r, 0.12f), null, 0, r.F(0, 3f));
            }
        }

        static void Stalactite(MeshBuilder b, System.Random r, Color side, Color glow)
        {
            float L = r.F(2f, 5f), rad = L * r.F(0.18f, 0.25f);
            bool tipGlow = r.NextDouble() < 0.4;
            Vector3 mid = Vector3.up * (L * 0.8f);
            b.Prism(Vector3.down * 0.4f, mid, rad, rad * 0.25f, 5, Var(side, r), r, 0.15f);
            b.Prism(mid, Vector3.up * L, rad * 0.25f, 0f, 5, tipGlow ? Emissive(glow, 1f) : side, null, 0, 0, false);
            int extra = r.Next(0, 3);
            for (int i = 0; i < extra; i++)
            {
                Vector3 o = new Vector3(r.F(-1.2f, 1.2f), -0.3f, r.F(-1.2f, 1.2f));
                float l = L * r.F(0.35f, 0.6f);
                b.Prism(o, o + Vector3.up * l, rad * 0.5f, 0f, 5, Var(side, r), r, 0.15f);
            }
        }

        static void FloatingRock(MeshBuilder b, System.Random r, Color top, Color side, Color glow)
        {
            float R = r.F(2.5f, 5f);
            b.Prism(Vector3.down * 0.6f, Vector3.zero, R, R * 0.95f, 7, Var(side, r), r, 0.1f);
            b.Prism(Vector3.zero, Vector3.up * 0.35f, R * 0.95f, R * 0.85f, 7, Var(top, r), r, 0.05f);
            b.Prism(Vector3.down * 0.6f, Vector3.down * (R * r.F(1.2f, 2f)), R, 0f, 7, Shade(side, 0.85f), r, 0.18f);
            int n = r.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = new Vector3(r.F(-R * 0.5f, R * 0.5f), -0.6f, r.F(-R * 0.5f, R * 0.5f));
                b.Shard(o, new Vector3(r.F(-0.3f, 0.3f), -1, r.F(-0.3f, 0.3f)).normalized, r.F(1f, 2f), 0.25f, 5, Emissive(glow, 0.85f));
            }
        }

        static void Coral(MeshBuilder b, System.Random r, Color main, Color acc, Color glow)
        {
            int n = r.Next(4, 9);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = new Vector3(r.F(-1f, 1f), -0.3f, r.F(-1f, 1f));
                Vector3 dir = new Vector3(p.x * 0.6f + r.F(-0.3f, 0.3f), 1, p.z * 0.6f + r.F(-0.3f, 0.3f)).normalized;
                float rad = r.F(0.25f, 0.5f), len = r.F(1.5f, 4f);
                Vector3 m = p + dir * (len * 0.5f);
                dir = (dir + new Vector3(r.F(-0.3f, 0.3f), 0, r.F(-0.3f, 0.3f))).normalized;
                Vector3 e = m + dir * (len * 0.5f);
                Color c = Var(i % 2 == 0 ? main : acc, r);
                b.Prism(p, m, rad, rad * 0.9f, 6, c, r, 0.08f);
                b.Prism(m, e, rad * 0.9f, rad * 1.1f, 6, c, r, 0.08f, 0, true, false);
                b.Prism(e, e + dir * 0.2f, rad * 0.9f, rad * 0.9f, 6, Emissive(glow, 1f));
            }
        }
    }
}
