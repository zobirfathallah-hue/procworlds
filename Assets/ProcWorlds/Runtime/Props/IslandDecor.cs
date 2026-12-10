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
                        case IslandStructure.Obelisks: n += Ring(f, rng, rule, session, group, c, R * 0.62f, 6, new[] { "Column_Square" }, 7f, 0.15f); break;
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

        static float Foot(string name)
        {
            if (name.StartsWith("Pot")) return 0.35f;
            if (name.StartsWith("Statue")) return 1.1f;
            if (name.StartsWith("Arch")) return 2.4f;
            if (name.StartsWith("Column")) return 0.7f;
            return 2f;
        }

        /// <summary>Yaw (degrés) pour que l'avant (+Z) du modèle regarde le centre de l'île.</summary>
        static float FaceCenter(float x, float z, Vector3 c) => Mathf.Atan2(c.x - x, c.z - z) * Mathf.Rad2Deg;

        static GameObject Put(DensityField f, ModelRule rule, ModelScatter.Session s, Transform g, string name, Vector3 c,
                              float x, float z, float yaw, float scale = 1f)
        {
            if (!ModelScatter.Footprint(f, new Vector3(x, c.y + 1f, z), Foot(name) * scale, out float y)) return null;
            return ModelScatter.PlaceOne(s, rule, P + name, Height(name) * scale, new Vector3(x, y, z), yaw, g);
        }

        static int Temple(DensityField f, System.Random rng, ModelRule rule, ModelScatter.Session s, Transform g, Vector3 c, float R)
        {
            // Péristyle : colonnes régulièrement espacées (jamais collées), deux portiques face à face,
            // statue au centre, quelques jarres et pans de murs autour.
            int n = 0;
            float ring = R * 0.5f;
            int count = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * ring / 4.5f), 5, 10);
            if (count % 2 == 1) count++;
            float a0 = rng.F(0f, Mathf.PI * 2f);
            int gate2 = count / 2;
            for (int k = 0; k < count; k++)
            {
                bool gate = k == 0 || k == gate2;
                bool nextToGate = !gate && (k == 1 || k == count - 1 || k == gate2 - 1 || k == gate2 + 1);
                if (nextToGate) continue; // place libre pour la largeur des portiques
                float a = a0 + Mathf.PI * 2f * k / count;
                float x = c.x + Mathf.Cos(a) * ring, z = c.z + Mathf.Sin(a) * ring;
                string name = gate ? "Arch_Round_RoundColumn" : (rng.NextDouble() < 0.3 ? "Column_Round_Short" : "Column_Round");
                if (Put(f, rule, s, g, name, c, x, z, FaceCenter(x, z, c), gate ? 1f : rng.F(0.92f, 1.05f)) != null) n++;
            }
            if (Put(f, rule, s, g, rng.NextDouble() < 0.5 ? "Statue_Stag" : "Statue_Fox", c, c.x, c.z, rng.F(0f, 360f)) != null) n++;
            n += Scatter(f, rng, rule, s, g, c, R, rng.Next(2, 5), new[] { "Pot1", "Pot1_Broken" }, 0.25f, 0.42f);
            n += Scatter(f, rng, rule, s, g, c, R, rng.Next(1, 3), new[] { "Wall_ArchRound_Overgrown_Broken", "Wall_Broken" }, 0.68f, 0.8f);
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
                float x = c.x + Mathf.Cos(rad) * ring, z = c.z + Mathf.Sin(rad) * ring;
                if (Put(f, rule, s, g, name, c, x, z, FaceCenter(x, z, c), sc) != null) n++;
            }
            return n;
        }

        static int Scatter(DensityField f, System.Random rng, ModelRule rule, ModelScatter.Session s, Transform g, Vector3 c, float R,
                           int count, string[] names, float dMin = 0.25f, float dMax = 0.6f)
        {
            int n = 0;
            var used = new List<Vector2>();
            for (int tries = 0; tries < count * 6 && n < count; tries++)
            {
                string name = names[rng.Next(names.Length)];
                float rad = rng.F(0f, Mathf.PI * 2f), d = rng.F(dMin, dMax) * R;
                var q = new Vector2(c.x + Mathf.Cos(rad) * d, c.z + Mathf.Sin(rad) * d);
                bool clash = false;
                foreach (var u in used) if ((u - q).sqrMagnitude < 9f) { clash = true; break; }
                if (clash) continue;
                if (Put(f, rule, s, g, name, c, q.x, q.y, FaceCenter(q.x, q.y, c) + rng.F(-25f, 25f), rng.F(0.85f, 1.1f)) != null)
                {
                    used.Add(q);
                    n++;
                }
            }
            return n;
        }
    }
}
