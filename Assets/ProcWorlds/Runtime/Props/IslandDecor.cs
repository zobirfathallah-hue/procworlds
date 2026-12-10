using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Habille les îles célestes avec les ruines CC0 (Quaternius, Ultimate Modular Ruins) :
    /// temple circulaire de colonnes et d'arches envahies de lierre autour d'une statue (Plaines),
    /// vestiges teintés selon le biome ailleurs, quelques jarres. Les pièces sont posées sur la surface réelle
    /// (recherche verticale dans le champ de densité), orientées vers le centre de l'île.
    /// </summary>
    public static class IslandDecor
    {
        const string P = "Ruins/";

        public static int Place(BiomeTheme theme, DensityField f, List<SkyIslandPass.IslandInfo> islands, Transform parent,
                                int seed, ModelScatter.Session session)
        {
            if (session == null || islands == null || islands.Count == 0) return 0;
            var rule = theme.islandRuins;
            var rng = new System.Random(seed * 911 + 7);
            int n = 0;
            var group = new GameObject("Ruines").transform;
            group.SetParent(parent, false);

            foreach (var isl in islands)
            {
                Vector3 c = isl.center;
                float R = isl.radius;
                if (isl.big)
                {
                    switch (theme.terrain.islandStructure)
                    {
                        case IslandStructure.Ruins: n += Temple(f, rng, rule, session, group, c, R); break;
                        case IslandStructure.Obelisks: n += Ring(f, rng, rule, session, group, c, R * 0.78f, 6, new[] { "Column_Square" }, 7f, 0.15f); break;
                        case IslandStructure.Arch: n += Scatter(f, rng, rule, session, group, c, R, 4, new[] { "Column_Square", "Column_Round_Short", "Pot1", "Pot1_Broken", "Statue_Fox" }); break;
                        default: n += Scatter(f, rng, rule, session, group, c, R, 3, new[] { "Wall_Broken", "Column_Round_Short", "Pot1_Broken" }); break;
                    }
                }
                else if (rng.NextDouble() < 0.5)
                {
                    n += Scatter(f, rng, rule, session, group, c, R, rng.Next(1, 4),
                                 new[] { "Wall_ArchRound_Overgrown_Broken", "Column_Round_Short", "Wall_Broken", "Pot1", "Pot1_Broken", "Window_Bars_Overgrown" });
                }
            }
            return n;
        }

        static float Height(string name)
        {
            if (name.StartsWith("Pot")) return 0.9f;
            if (name.StartsWith("Statue")) return 3.4f;
            if (name.StartsWith("Arch")) return 6.5f;
            if (name.StartsWith("Column_Round_Short")) return 2.2f;
            if (name.StartsWith("Column")) return 5.5f;
            if (name.StartsWith("Stairs")) return 2.5f;
            return 4.5f; // murs, fenêtres, courbes
        }

        /// <summary>Surface la plus haute sous (x, z) entre yTop et yBottom ; NaN si rien.</summary>
        static float SurfaceY(DensityField f, float x, float z, float yTop, float yBottom)
        {
            float step = f.cell * 0.5f;
            float prev = f.SampleWorld(new Vector3(x, yTop, z));
            if (prev > 0) return float.NaN; // déjà dans la roche (sous une structure)
            for (float y = yTop - step; y >= yBottom; y -= step)
            {
                float d = f.SampleWorld(new Vector3(x, y, z));
                if (d > 0)
                {
                    float t = prev / (prev - d);
                    return y + step - t * step;
                }
                prev = d;
            }
            return float.NaN;
        }

        static GameObject Put(DensityField f, ModelRule rule, ModelScatter.Session s, Transform g, string name, Vector3 c,
                              float x, float z, float yaw, float scale = 1f)
        {
            float y = SurfaceY(f, x, z, c.y + 6f, c.y - 6f);
            if (float.IsNaN(y)) return null;
            return ModelScatter.PlaceOne(s, rule, P + name, Height(name) * scale, new Vector3(x, y, z), yaw, g);
        }

        static int Temple(DensityField f, System.Random rng, ModelRule rule, ModelScatter.Session s, Transform g, Vector3 c, float R)
        {
            int n = 0;
            int count = R > 15f ? 8 : 6;
            float ring = R * 0.42f;
            float yaw0 = rng.F(0f, 360f);
            string[] whole = { "Arch_Round_RoundColumn", "Wall_ArchRound_Overgrown", "Column_Round", "Arch_Round" };
            string[] broken = { "Wall_ArchRound_Overgrown_Broken", "Column_Round_Short", "Wall_Broken" };
            for (int k = 0; k < count; k++)
            {
                float a = yaw0 + 360f * k / count;
                float rad = a * Mathf.Deg2Rad;
                float x = c.x + Mathf.Cos(rad) * ring, z = c.z + Mathf.Sin(rad) * ring;
                bool isBroken = rng.NextDouble() < 0.35;
                string name = isBroken ? broken[rng.Next(broken.Length)] : whole[k % whole.Length];
                // Face tangente au cercle : les arches forment une galerie autour du centre.
                if (Put(f, rule, s, g, name, c, x, z, -a + 90f, rng.F(0.9f, 1.1f)) != null) n++;
            }
            if (Put(f, rule, s, g, rng.NextDouble() < 0.5 ? "Statue_Stag" : "Statue_Fox", c, c.x, c.z, rng.F(0f, 360f)) != null) n++;
            int pots = rng.Next(2, 5);
            for (int k = 0; k < pots; k++)
            {
                float rad = rng.F(0f, Mathf.PI * 2f), d = rng.F(0.2f, 0.65f) * R;
                if (Put(f, rule, s, g, rng.NextDouble() < 0.5 ? "Pot1" : "Pot1_Broken", c,
                        c.x + Mathf.Cos(rad) * d, c.z + Mathf.Sin(rad) * d, rng.F(0f, 360f), rng.F(0.8f, 1.3f)) != null) n++;
            }
            return n;
        }

        static int Ring(DensityField f, System.Random rng, ModelRule rule, ModelScatter.Session s, Transform g, Vector3 c, float ring,
                        int count, string[] names, float h, float brokenChance)
        {
            int n = 0;
            float yaw0 = rng.F(0f, 360f);
            for (int k = 0; k < count; k++)
            {
                float a = yaw0 + 360f * k / count, rad = a * Mathf.Deg2Rad;
                string name = rng.NextDouble() < brokenChance ? "Column_Round_Short" : names[rng.Next(names.Length)];
                float sc = name == "Column_Round_Short" ? 1f : h / Height(name);
                if (Put(f, rule, s, g, name, c, c.x + Mathf.Cos(rad) * ring, c.z + Mathf.Sin(rad) * ring, -a, sc) != null) n++;
            }
            return n;
        }

        static int Scatter(DensityField f, System.Random rng, ModelRule rule, ModelScatter.Session s, Transform g, Vector3 c, float R,
                           int count, string[] names)
        {
            int n = 0;
            for (int k = 0; k < count; k++)
            {
                float rad = rng.F(0f, Mathf.PI * 2f), d = rng.F(0.25f, 0.6f) * R;
                if (Put(f, rule, s, g, names[rng.Next(names.Length)], c, c.x + Mathf.Cos(rad) * d, c.z + Mathf.Sin(rad) * d,
                        rng.F(0f, 360f), rng.F(0.85f, 1.15f)) != null) n++;
            }
            return n;
        }
    }
}
