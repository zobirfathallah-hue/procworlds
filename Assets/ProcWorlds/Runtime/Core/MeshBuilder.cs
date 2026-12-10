using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Construit des maillages low-poly à facettes (sommets dupliqués par triangle = flat shading).
    /// Couleur par sommet : rgb = couleur, alpha = 1 opaque mat, alpha 0 = entièrement émissif (néon).
    /// L'orientation de chaque triangle est corrigée à partir d'un point intérieur : pas d'erreur de winding.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Color> c = new List<Color>();

        public void Tri(Vector3 a, Vector3 b, Vector3 cc, Color col, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, cc - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, (a + b + cc) / 3f - inside) < 0) { Vector3 t = b; b = cc; cc = t; }
            v.Add(a); v.Add(b); v.Add(cc);
            c.Add(col); c.Add(col); c.Add(col);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Color col, Vector3 inside)
        {
            Tri(a, b, cc, col, inside);
            Tri(a, cc, d, col, inside);
        }

        /// <summary>Prisme (ou tronc de cône) à N côtés entre a et b. r1 = 0 donne un cône.</summary>
        public void Prism(Vector3 a, Vector3 b, float r0, float r1, int sides, Color col,
                          System.Random rng = null, float jitter = 0f, float phase = 0f,
                          bool capA = true, bool capB = true)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-8f) return;
            Vector3 up = axis.normalized;
            Vector3 t = Vector3.Cross(up, Mathf.Abs(up.y) < 0.99f ? Vector3.up : Vector3.right).normalized;
            Vector3 bt = Vector3.Cross(up, t);
            var ra = new Vector3[sides];
            var rb = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float ang = phase + i * Mathf.PI * 2f / sides;
                Vector3 dir = t * Mathf.Cos(ang) + bt * Mathf.Sin(ang);
                float j0 = rng != null ? 1f + rng.F(-jitter, jitter) : 1f;
                float j1 = rng != null ? 1f + rng.F(-jitter, jitter) : 1f;
                ra[i] = a + dir * r0 * j0;
                rb[i] = b + dir * r1 * j1;
            }
            Vector3 mid = (a + b) * 0.5f;
            bool cone = r1 < 1e-4f;
            for (int i = 0; i < sides; i++)
            {
                int k = (i + 1) % sides;
                if (cone) Tri(ra[i], ra[k], b, col, mid);
                else Quad(ra[i], ra[k], rb[k], rb[i], col, mid);
                if (capA && r0 > 1e-4f) Tri(a, ra[i], ra[k], col, mid);
                if (capB && !cone) Tri(b, rb[i], rb[k], col, mid);
            }
        }

        static readonly float Phi = (1f + Mathf.Sqrt(5f)) * 0.5f;
        static readonly Vector3[] IcoV =
        {
            new Vector3(-1, Phi, 0), new Vector3(1, Phi, 0), new Vector3(-1, -Phi, 0), new Vector3(1, -Phi, 0),
            new Vector3(0, -1, Phi), new Vector3(0, 1, Phi), new Vector3(0, -1, -Phi), new Vector3(0, 1, -Phi),
            new Vector3(Phi, 0, -1), new Vector3(Phi, 0, 1), new Vector3(-Phi, 0, -1), new Vector3(-Phi, 0, 1)
        };
        static readonly int[] IcoF =
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };

        /// <summary>Rocher : icosaèdre déformé (20 facettes), taille = demi-axes.</summary>
        public void Rock(Vector3 center, Vector3 size, Quaternion rot, Color col, System.Random rng, float jitter)
        {
            var p = new Vector3[12];
            for (int i = 0; i < 12; i++)
            {
                Vector3 n = IcoV[i].normalized * (1f + (rng != null ? rng.F(-jitter, jitter) : 0f));
                p[i] = center + rot * Vector3.Scale(n, size);
            }
            for (int f = 0; f < IcoF.Length; f += 3)
                Tri(p[IcoF[f]], p[IcoF[f + 1]], p[IcoF[f + 2]], col, center);
        }

        /// <summary>Éclat de cristal : base effilée, ventre, pointe.</summary>
        public void Shard(Vector3 basePos, Vector3 dir, float len, float r, int sides, Color col)
        {
            Vector3 a = basePos - dir * (len * 0.12f);
            Vector3 m = basePos + dir * (len * 0.62f);
            Vector3 tip = basePos + dir * len;
            Prism(a, m, r * 0.65f, r, sides, col, null, 0, 0, true, false);
            Prism(m, tip, r, 0f, sides, col, null, 0, 0, false, false);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetColors(c);
            var idx = new int[v.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            m.SetTriangles(idx, 0);
            m.SetNormals(SmoothNormals(v, smoothAngle));
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Angle sous lequel les facettes voisines sont lissées (0 = facettes plates, rendu low-poly).</summary>
        public float smoothAngle = 70f;

        /// <summary>
        /// Normales lissées entre triangles voisins (même position de sommet) dont l'angle est inférieur au seuil :
        /// rochers arrondis et feuillages doux, mais arêtes franches conservées (bases, socles, cristaux).
        /// </summary>
        static List<Vector3> SmoothNormals(List<Vector3> verts, float angle)
        {
            int n = verts.Count;
            var face = new Vector3[n / 3];
            for (int t = 0; t < face.Length; t++)
                face[t] = Vector3.Cross(verts[t * 3 + 1] - verts[t * 3], verts[t * 3 + 2] - verts[t * 3]); // pondéré par l'aire
            var normals = new List<Vector3>(n);
            if (angle <= 0f)
            {
                for (int i = 0; i < n; i++) normals.Add(face[i / 3].normalized);
                return normals;
            }
            float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            var groups = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < n; i++)
            {
                var p = verts[i];
                var k = new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
                if (!groups.TryGetValue(k, out var l)) { l = new List<int>(6); groups[k] = l; }
                l.Add(i);
            }
            for (int i = 0; i < n; i++) normals.Add(Vector3.up);
            foreach (var l in groups.Values)
            {
                foreach (int i in l)
                {
                    Vector3 own = face[i / 3].normalized, sum = Vector3.zero;
                    foreach (int j in l)
                    {
                        Vector3 fj = face[j / 3];
                        if (Vector3.Dot(own, fj.normalized) >= cos) sum += fj;
                    }
                    normals[i] = sum.sqrMagnitude > 1e-12f ? sum.normalized : own;
                }
            }
            return normals;
        }
    }
}
