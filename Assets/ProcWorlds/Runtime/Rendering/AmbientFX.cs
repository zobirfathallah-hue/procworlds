using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>Eau qui remplit les creux du relief et particules d'ambiance (lucioles, poussière, neige).</summary>
    public static class AmbientFX
    {
        /// <summary>Niveau d'eau = percentile des hauteurs du sol (les vallées creusées par l'érosion se remplissent).</summary>
        public static float WaterLevel(float[] heights, float pct)
        {
            var sorted = (float[])heights.Clone();
            System.Array.Sort(sorted);
            return sorted[Mathf.Clamp(Mathf.RoundToInt(pct * (sorted.Length - 1)), 0, sorted.Length - 1)];
        }

        public static GameObject BuildWater(BiomeTheme t, DensityField f, float[] heights, Transform parent, List<Object> created, out float level)
        {
            level = float.NegativeInfinity;
            var fs = t.foliage;
            WaterWaves.Level = float.NegativeInfinity;
            if (!fs.water || fs.waterLevel <= 0f) return null;
            var shader = Shader.Find("ProcWorlds/Water");
            if (shader == null) return null;

            float min = float.MaxValue;
            foreach (var h in heights) min = Mathf.Min(min, h);
            level = WaterLevel(heights, fs.waterLevel);
            WaterWaves.Level = float.NegativeInfinity;
            if (level < min + 0.6f) { level = float.NegativeInfinity; return null; }
            WaterWaves.Level = level;
            WaterWaves.Amplitude = fs.waveHeight;
            WaterWaves.PushGlobals();

            var mat = new Material(shader) { name = "PW_Water" };
            mat.SetColor("_Shallow", fs.waterShallow);
            mat.SetColor("_Deep", fs.waterDeep);
            mat.SetColor("_Foam", fs.waterFoam);
            mat.SetColor("_SkyColor", Color.Lerp(t.sky.skyHorizon, t.sky.skyTop, 0.35f));
            created.Add(mat);

            // Grille subdivisée : la houle (WaterWaves) déplace les sommets dans le shader.
            Vector3 size = f.Size;
            float x0 = f.origin.x, z0 = f.origin.z;
            int n = Application.isMobilePlatform ? 72 : 128;
            var verts = new List<Vector3>((n + 1) * (n + 1));
            var normals = new List<Vector3>((n + 1) * (n + 1));
            for (int j = 0; j <= n; j++)
            for (int i = 0; i <= n; i++)
            {
                verts.Add(new Vector3(x0 + size.x * i / n, 0, z0 + size.z * j / n));
                normals.Add(Vector3.up);
            }
            var tris = new int[n * n * 6];
            int k = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int a = j * (n + 1) + i, b = a + n + 1;
                tris[k++] = a; tris[k++] = b; tris[k++] = b + 1;
                tris[k++] = a; tris[k++] = b + 1; tris[k++] = a + 1;
            }
            var mesh = new Mesh { name = "PW_Water", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.up * 4f);
            created.Add(mesh);

            var go = new GameObject("Eau");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0, level, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        public static GameObject BuildMotes(BiomeTheme t, Camera cam, List<Object> created)
        {
            var fs = t.foliage;
            if (!fs.motes || fs.moteCount <= 0 || cam == null) return null;
            var shader = Shader.Find("ProcWorlds/Particle");
            if (shader == null) return null;
            var mat = new Material(shader) { name = "PW_Motes" };
            mat.SetFloat("_Intensity", 2.2f);
            created.Add(mat);

            var go = new GameObject("Particules d'ambiance");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 25f);
            created.Add(go);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(fs.moteSize * 0.5f, fs.moteSize * 1.4f);
            main.startColor = fs.moteColor;
            main.maxParticles = fs.moteCount;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = fs.moteFall;

            var em = ps.emission;
            em.rateOverTime = fs.moteCount / 9f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(90f, 35f, 90f);

            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = 0.6f;
            nz.frequency = 0.15f;
            nz.scrollSpeed = 0.15f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return go;
        }
    }
}
