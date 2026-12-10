using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Bruit de gradient 3D (Perlin "improved") à graine, sans état mutable : utilisable depuis plusieurs threads.
    /// Fournit fBm, ridged multifractal et un hash pour les variations par facette.
    /// </summary>
    public sealed class Noise
    {
        readonly int[] p = new int[512];

        public Noise(int seed)
        {
            var r = new System.Random(seed);
            var perm = new int[256];
            for (int i = 0; i < 256; i++) perm[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = r.Next(i + 1);
                int t = perm[i]; perm[i] = perm[j]; perm[j] = t;
            }
            for (int i = 0; i < 512; i++) p[i] = perm[i & 255];
        }

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);
        static float Lerp(float t, float a, float b) => a + t * (b - a);

        static float Grad(int h, float x, float y, float z)
        {
            h &= 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        /// <summary>Bruit 3D dans [-1, 1] environ.</summary>
        public float Sample(float x, float y, float z)
        {
            int X = Mathf.FloorToInt(x), Y = Mathf.FloorToInt(y), Z = Mathf.FloorToInt(z);
            x -= X; y -= Y; z -= Z;
            X &= 255; Y &= 255; Z &= 255;
            float u = Fade(x), v = Fade(y), w = Fade(z);
            int A = p[X] + Y, AA = p[A] + Z, AB = p[A + 1] + Z;
            int B = p[X + 1] + Y, BA = p[B] + Z, BB = p[B + 1] + Z;
            return Lerp(w,
                Lerp(v, Lerp(u, Grad(p[AA], x, y, z), Grad(p[BA], x - 1, y, z)),
                        Lerp(u, Grad(p[AB], x, y - 1, z), Grad(p[BB], x - 1, y - 1, z))),
                Lerp(v, Lerp(u, Grad(p[AA + 1], x, y, z - 1), Grad(p[BA + 1], x - 1, y, z - 1)),
                        Lerp(u, Grad(p[AB + 1], x, y - 1, z - 1), Grad(p[BB + 1], x - 1, y - 1, z - 1))));
        }

        /// <summary>fBm normalisé, résultat ~[-0.7, 0.7].</summary>
        public float Fbm(float x, float y, float z, int octaves, float lacunarity = 2f, float gain = 0.5f)
        {
            float sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Sample(x, y, z);
                norm += amp;
                amp *= gain;
                x = x * lacunarity + 17.31f;
                y = y * lacunarity + 3.77f;
                z = z * lacunarity + 11.13f;
            }
            return sum / norm;
        }

        /// <summary>Ridged multifractal, résultat [0, 1] : crêtes nettes, idéal pour falaises et arêtes.</summary>
        public float Ridged(float x, float y, float z, int octaves)
        {
            float sum = 0, amp = 0.5f, weight = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                float v = 1f - Mathf.Abs(Sample(x, y, z));
                v *= v;
                v *= weight;
                weight = Mathf.Clamp01(v * 2f);
                sum += v * amp;
                norm += amp;
                amp *= 0.5f;
                x = x * 2.03f + 5.1f;
                y = y * 2.03f + 1.7f;
                z = z * 2.03f + 9.3f;
            }
            return sum / norm;
        }

        /// <summary>Hash déterministe [0, 1) d'une position (variations par facette).</summary>
        public static float Hash(Vector3 v)
        {
            float h = Mathf.Sin(v.x * 12.9898f + v.y * 78.233f + v.z * 37.719f) * 43758.5453f;
            return h - Mathf.Floor(h);
        }
    }

    public static class RandExt
    {
        public static float F(this System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
        public static float F01(this System.Random r) => (float)r.NextDouble();
    }

    public static class Par
    {
        /// <summary>Parallel.For sauf en WebGL (pas de threads).</summary>
        public static void For(int count, System.Action<int> body)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            for (int i = 0; i < count; i++) body(i);
#else
            System.Threading.Tasks.Parallel.For(0, count, body);
#endif
        }
    }
}
