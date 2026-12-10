using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    public struct SurfaceSample
    {
        public Vector3 pos;
        public Vector3 normal;
        public float area;
        public bool cave;
    }

    public delegate Color ShadeFn(Vector3 p, Vector3 n, out bool cave);

    /// <summary>
    /// Passe 4 : extraction de la surface iso 0 par Marching Cubes (tables MIT de ProceduralStages / Scrawk).
    /// Rendu lisse : les sommets sont partagés par arête de la grille, et la normale de chaque sommet vient
    /// du gradient du champ de densité (pas de couture visible entre chunks, pas d'effet « facettes Minecraft »).
    /// Couleur par sommet (AO, taches, grottes). Les triangles servent aussi d'échantillons pour placer les props.
    /// </summary>
    public static class SurfaceMesher
    {
        public sealed class Chunk
        {
            public Vector3Int min;
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> indices = new List<int>();
            public readonly List<SurfaceSample> samples = new List<SurfaceSample>();
            internal readonly List<bool> caves = new List<bool>();
        }

        public static Vector3 Normal(DensityField f, Vector3 p)
        {
            float h = f.cell * 0.5f;
            Vector3 g = new Vector3(
                f.SampleWorld(p + new Vector3(h, 0, 0)) - f.SampleWorld(p - new Vector3(h, 0, 0)),
                f.SampleWorld(p + new Vector3(0, h, 0)) - f.SampleWorld(p - new Vector3(0, h, 0)),
                f.SampleWorld(p + new Vector3(0, 0, h)) - f.SampleWorld(p - new Vector3(0, 0, h)));
            // La densité diminue vers le vide : la normale sortante est -gradient.
            return g.sqrMagnitude > 1e-12f ? (-g).normalized : Vector3.up;
        }

        public static Chunk Build(DensityField f, Vector3Int min, int size, ShadeFn shade)
        {
            var T = MarchingCubesTables.TriangleConnectionTable;
            var counts = MarchingCubesTables.TriangleConnectionTableTriangleCount;
            var flagsT = MarchingCubesTables.CubeEdgeFlags;
            var off = MarchingCubesTables.VertexOffset;
            var con = MarchingCubesTables.EdgeConnection;

            var ch = new Chunk { min = min };
            var map = new Dictionary<long, int>();
            int x1 = Mathf.Min(min.x + size, f.nx - 1);
            int y1 = Mathf.Min(min.y + size, f.ny - 1);
            int z1 = Mathf.Min(min.z + size, f.nz - 1);
            var val = new float[8];
            var edgeVert = new int[12];

            for (int z = min.z; z < z1; z++)
            for (int y = min.y; y < y1; y++)
            for (int x = min.x; x < x1; x++)
            {
                int cube = 0;
                for (int i = 0; i < 8; i++)
                {
                    val[i] = f[x + off[i, 0], y + off[i, 1], z + off[i, 2]];
                    if (val[i] > 0) cube |= 1 << i;
                }
                int flags = flagsT[cube];
                if (flags == 0) continue;

                for (int e = 0; e < 12; e++)
                {
                    if ((flags & (1 << e)) == 0) continue;
                    int c0 = con[e, 0], c1 = con[e, 1];
                    int ax = x + off[c0, 0], ay = y + off[c0, 1], az = z + off[c0, 2];
                    int bx = x + off[c1, 0], by = y + off[c1, 1], bz = z + off[c1, 2];
                    int lx = Mathf.Min(ax, bx), ly = Mathf.Min(ay, by), lz = Mathf.Min(az, bz);
                    int axis = ax != bx ? 0 : ay != by ? 1 : 2;
                    long key = ((long)((lz * f.ny + ly) * f.nx + lx)) * 3 + axis;
                    if (!map.TryGetValue(key, out int vi))
                    {
                        float v0 = val[c0], v1 = val[c1];
                        float t = v0 / (v0 - v1);
                        Vector3 pa = f.Pos(ax, ay, az), pb = f.Pos(bx, by, bz);
                        Vector3 p = pa + (pb - pa) * t;
                        Vector3 n = Normal(f, p);
                        Color col = shade(p, n, out bool cave);
                        vi = ch.verts.Count;
                        ch.verts.Add(p);
                        ch.normals.Add(n);
                        ch.colors.Add(col);
                        ch.caves.Add(cave);
                        map[key] = vi;
                    }
                    edgeVert[e] = vi;
                }

                for (int tIdx = 0; tIdx < counts[cube]; tIdx++)
                {
                    int ia = edgeVert[T[cube, 3 * tIdx]];
                    int ib = edgeVert[T[cube, 3 * tIdx + 1]];
                    int ic = edgeVert[T[cube, 3 * tIdx + 2]];
                    if (ia == ib || ib == ic || ia == ic) continue;
                    Vector3 a = ch.verts[ia], b = ch.verts[ib], c = ch.verts[ic];
                    Vector3 fn = Vector3.Cross(b - a, c - a);
                    float len = fn.magnitude;
                    if (len < 1e-6f) continue;
                    Vector3 outward = ch.normals[ia] + ch.normals[ib] + ch.normals[ic];
                    if (Vector3.Dot(fn, outward) < 0) { int tmp = ib; ib = ic; ic = tmp; fn = -fn; }
                    ch.indices.Add(ia); ch.indices.Add(ib); ch.indices.Add(ic);
                    int caveVotes = (ch.caves[ia] ? 1 : 0) + (ch.caves[ib] ? 1 : 0) + (ch.caves[ic] ? 1 : 0);
                    ch.samples.Add(new SurfaceSample
                    {
                        pos = (a + b + c) / 3f,
                        normal = fn / len,
                        area = len * 0.5f,
                        cave = caveVotes >= 2
                    });
                }
            }
            return ch;
        }
    }
}
