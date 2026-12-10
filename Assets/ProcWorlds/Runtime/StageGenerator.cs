using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Orchestrateur. Pipeline :
    ///   1. Terrain   : heightmap fBm + warp + terrasses + murs -> densité 3D (+ surplombs, îles flottantes)
    ///   2. Grottes   : spaghetti + automate cellulaire 3D
    ///   3. Structures: aiguilles, arches, ponts (SDF)
    ///   4. Lissage + fermeture des bords
    ///   5. Maillage  : Marching Cubes lisse par chunks, normales du gradient, couleurs par sommet, colliders
    ///   6. Props     : placement sur les triangles (sol / murs / plafonds) + dans le vide
    ///   7. Ambiance  : soleil, ciel, brouillards, post-process
    /// L'interface (HUD) et la caméra (ViewController) pilotent la génération.
    /// </summary>
    public class StageGenerator : MonoBehaviour
    {
        [Header("Thèmes (vide = 5 thèmes intégrés)")]
        public BiomeTheme[] themes;
        public int themeIndex;

        [Header("Graine")]
        public int seed = 1234;
        public bool randomSeedOnStart = true;

        [Header("Grille de densité")]
        [Tooltip("x et z doivent être égaux")]
        public Vector3Int cells = new Vector3Int(150, 64, 150);
        public float cellSize = 1.7f;
        [Tooltip("Sur téléphone, grille plus grossière (même taille de monde)")]
        public bool lighterOnMobile = true;
        [Range(8, 32)] public int chunkCells = 16;
        [Range(0, 1)] public float smoothing = 0.6f;
        [Range(1, 4)] public int smoothingPasses = 2;
        [Header("Herbe")]
        public int maxGrassBlades = 90000;
        public int maxGrassBladesMobile = 30000;

        [Header("Scène")]
        public Light sun;
        public Camera cam;
        public bool generateOnStart = true;

        public bool IsGenerating { get; private set; }
        public string Status { get; private set; } = "";
        public string LastStats { get; private set; } = "";
        public event System.Action Generated;

        public DensityField Field { get; private set; }
        public BiomeTheme Theme => themes[Mathf.Clamp(themeIndex, 0, themes.Length - 1)];
        public readonly List<SurfaceSample> Samples = new List<SurfaceSample>();

        Transform root;
        Noise noise;
        float[] heights;
        int triCount;
        /// <summary>Niveau de l'eau (-infini s'il n'y en a pas).</summary>
        public float WaterLevel = float.NegativeInfinity;
        Material terrainMat, propMat, skyMat;
        readonly List<Object> created = new List<Object>();

        void Awake()
        {
            if (themes == null || themes.Length == 0) themes = ThemePresets.All();
        }

        void Start()
        {
            if (randomSeedOnStart) seed = Random.Range(1, 999999);
            if (generateOnStart) GenerateAsync();
        }

        public void NewSeed() { seed = Random.Range(1, 999999); GenerateAsync(); }
        public void SetTheme(int i) { themeIndex = Mathf.Clamp(i, 0, themes.Length - 1); GenerateAsync(); }

        /// <summary>Génère sur plusieurs images (l'écran de chargement reste affiché, surtout en WebGL).</summary>
        public void GenerateAsync()
        {
            if (IsGenerating) return;
            if (!Application.isPlaying) { Generate(); return; }
            StartCoroutine(Safe(GenerateRoutine()));
        }

        IEnumerator Safe(IEnumerator inner)
        {
            while (true)
            {
                bool more;
                try { more = inner.MoveNext(); }
                catch (System.Exception ex)
                {
                    Debug.LogException(ex);
                    Status = "Erreur de génération : " + ex.Message;
                    IsGenerating = false;
                    yield break;
                }
                if (!more) yield break;
                yield return inner.Current;
            }
        }

        [ContextMenu("Générer")]
        public void Generate()
        {
            var e = GenerateRoutine();
            while (e.MoveNext()) { }
        }

        IEnumerator GenerateRoutine()
        {
            IsGenerating = true;
            if (themes == null || themes.Length == 0) themes = ThemePresets.All();
            var t = Theme;
            Status = $"{t.displayName} : terrain et érosion…";
            yield return null; yield return null;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Clear();

            Vector3Int grid = cells;
            float cs = cellSize;
            grid.z = grid.x;
            if (lighterOnMobile && Application.isMobilePlatform)
            {
                float k = 0.62f;
                grid = new Vector3Int(Mathf.RoundToInt(grid.x * k), Mathf.RoundToInt(grid.y * k), Mathf.RoundToInt(grid.x * k));
                cs /= k;
            }

            root = new GameObject($"Stage_{t.name}_{seed}").transform;
            root.SetParent(transform, false);
            noise = new Noise(seed);

            var origin = new Vector3(-(grid.x - 1) * cs * 0.5f, 0f, -(grid.z - 1) * cs * 0.5f);
            Field = new DensityField(grid.x, grid.y, grid.z, cs, origin);

            TerrainPass.Fill(Field, t.terrain, noise, seed, out heights);
            Status = $"{t.displayName} : grottes et structures…";
            yield return null;
            CavePass.Spaghetti(Field, t.terrain, noise);
            CavePass.Cellular(Field, t.terrain, heights, seed);
            StructurePass.Build(Field, t.terrain, noise, heights, seed);
            var islands = SkyIslandPass.Build(Field, t.terrain, noise, heights, seed);
            if (smoothing > 0) for (int k = 0; k < smoothingPasses; k++) Field.Smooth(smoothing);
            Field.CloseBorders();
            long msField = sw.ElapsedMilliseconds;
            Status = $"{t.displayName} : maillage…";
            yield return null;

            BuildMaterials(t);
            BuildTerrainMeshes();
            long msMesh = sw.ElapsedMilliseconds;
            Status = $"{t.displayName} : décor…";
            yield return null;

            AmbientFX.BuildWater(t, Field, heights, root, created, out WaterLevel);
            var dry = new List<SurfaceSample>(Samples.Count);
            foreach (var smp in Samples) if (smp.pos.y > WaterLevel + 0.15f) dry.Add(smp);

            var factory = new PropFactory(t.palette, seed);
            var propRoot = new GameObject("Props").transform;
            propRoot.SetParent(root, false);
            int placed = PropScatter.Scatter(t, Field, dry, noise, factory, propMat, propRoot, seed);
            var natureRoot = new GameObject("Nature").transform;
            natureRoot.SetParent(root, false);
            placed += ModelScatter.Scatter(t, Field, dry, noise, natureRoot, seed, Application.isMobilePlatform, created);
            placed += IslandDecor.Place(t, Field, islands, natureRoot, seed, ModelScatter.Begin(created, Application.isMobilePlatform));

            Status = $"{t.displayName} : herbe et ambiance…";
            yield return null;
            int blades = 0;
            var grassShader = Shader.Find("ProcWorlds/Grass");
            if (grassShader != null)
            {
                var fol = t.foliage;
                var grassMat = Track(new Material(grassShader) { name = "PW_Grass" });
                grassMat.SetColor("_BaseColor", fol.grassBase);
                grassMat.SetColor("_TipColor", fol.grassTip);
                grassMat.SetFloat("_Wind", fol.wind);
                grassMat.SetFloat("_RampSoftness", Mathf.Max(0.15f, t.palette.rampSoftness));
                int maxB = Application.isMobilePlatform ? maxGrassBladesMobile : maxGrassBlades;
                blades = GrassField.Build(t, Field, dry, noise, seed, grassMat, root, maxB, created);
            }
            created.AddRange(factory.created);
            if (Application.isPlaying) StaticBatchingUtility.Combine(propRoot.gameObject);
            long msProps = sw.ElapsedMilliseconds;

            EnsureSceneObjects();
            Atmosphere.Apply(t, sun, cam, skyMat);
            AmbientFX.BuildMotes(t, cam, created);
            WaterFX.Setup(t, root, created);
            WaterFX.BuildFloaters(t, Field, heights, WaterLevel, root, created, seed);

            LastStats = $"{t.displayName} · graine {seed} · {Field.nx}x{Field.ny}x{Field.nz} · {triCount / 1000}k tris · {placed} props · {blades / 1000}k brins · {sw.ElapsedMilliseconds} ms";
            Debug.Log($"[ProcWorlds] {t.displayName} (graine {seed}) : densité {msField} ms, maillage {msMesh - msField} ms, " +
                      $"{placed} props {msProps - msMesh} ms, total {sw.ElapsedMilliseconds} ms");
            Status = "";
            IsGenerating = false;
            Generated?.Invoke();
        }

        /// <summary>Point d'apparition : sol plat, hors grotte, le plus près possible du centre.</summary>
        public Vector3 GetSpawnPoint()
        {
            if (Samples.Count == 0) return Vector3.up * 20f;
            Vector3 best = Samples[0].pos; float bestScore = float.MaxValue;
            for (int i = 0; i < Samples.Count; i += 3)
            {
                var s = Samples[i];
                if (s.cave || s.normal.y < 0.85f || s.pos.y < WaterLevel + 0.5f) continue;
                float score = new Vector2(s.pos.x, s.pos.z).sqrMagnitude;
                // éviter les sommets d'aiguilles : il faut de l'espace libre au-dessus
                if (Field.SampleWorld(s.pos + Vector3.up * 6f) > 0) continue;
                // pas sur une île céleste : rester au niveau du relief
                if (s.pos.y > GroundHeight(s.pos) + 4f) continue;
                if (score < bestScore) { bestScore = score; best = s.pos; }
            }
            return best + Vector3.up * 1.2f;
        }

        /// <summary>Altitude du sol (heightmap) au point monde donné.</summary>
        public float GroundHeight(Vector3 w)
        {
            if (Field == null || heights == null) return 0f;
            int x = Mathf.Clamp(Mathf.RoundToInt((w.x - Field.origin.x) / Field.cell), 0, Field.nx - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((w.z - Field.origin.z) / Field.cell), 0, Field.nz - 1);
            return heights[z * Field.nx + x];
        }

        void BuildMaterials(BiomeTheme t)
        {
            var toon = Shader.Find("ProcWorlds/Toon");
            var sky = Shader.Find("ProcWorlds/Sky");
            if (toon == null || sky == null)
            {
                Debug.LogError("[ProcWorlds] Shaders introuvables : le projet doit utiliser URP et contenir Assets/ProcWorlds/Resources.");
                toon = toon != null ? toon : Shader.Find("Universal Render Pipeline/Lit");
            }
            var p = t.palette;

            terrainMat = Track(new Material(toon) { name = "PW_Terrain" });
            terrainMat.SetFloat("_Terrain", 1f);
            terrainMat.SetColor("_TopColor", p.topColor);
            terrainMat.SetColor("_SideColor", p.sideColor);
            terrainMat.SetColor("_StrataColor", p.strataColor);
            terrainMat.SetFloat("_StrataScale", p.strataScale);
            terrainMat.SetFloat("_TopThreshold", p.topThreshold);
            terrainMat.SetFloat("_TopBlend", p.topBlend);
            terrainMat.SetFloat("_RampSoftness", p.rampSoftness);
            terrainMat.SetFloat("_EmissionStrength", p.emission);
            var detail = Resources.Load<Texture2D>("PW_Detail");
            if (detail != null) terrainMat.SetTexture("_DetailTex", detail);

            propMat = Track(new Material(toon) { name = "PW_Props", enableInstancing = true });
            propMat.SetFloat("_Terrain", 0f);
            propMat.SetFloat("_RampSoftness", p.rampSoftness);
            propMat.SetFloat("_EmissionStrength", p.emission);

            if (sky != null) skyMat = Track(new Material(sky) { name = "PW_Sky" });
        }

        void BuildTerrainMeshes()
        {
            Samples.Clear();
            var origins = new List<Vector3Int>();
            for (int z = 0; z < Field.nz - 1; z += chunkCells)
            for (int y = 0; y < Field.ny - 1; y += chunkCells)
            for (int x = 0; x < Field.nx - 1; x += chunkCells)
                origins.Add(new Vector3Int(x, y, z));

            var results = new SurfaceMesher.Chunk[origins.Count];
            ShadeFn shade = Shade;
            Par.For(origins.Count, i => results[i] = SurfaceMesher.Build(Field, origins[i], chunkCells, shade));

            triCount = 0;
            var terrainRoot = new GameObject("Terrain").transform;
            terrainRoot.SetParent(root, false);
            foreach (var ch in results)
            {
                if (ch == null || ch.verts.Count == 0) continue;
                var mesh = new Mesh { name = $"PW_Chunk_{ch.min.x}_{ch.min.y}_{ch.min.z}" };
                if (ch.verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(ch.verts);
                mesh.SetNormals(ch.normals);
                mesh.SetColors(ch.colors);
                mesh.SetTriangles(ch.indices, 0);
                mesh.RecalculateBounds();
                triCount += ch.indices.Count / 3;
                Track(mesh);

                var go = new GameObject(mesh.name);
                go.transform.SetParent(terrainRoot, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = terrainMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                go.isStatic = true;
                Samples.AddRange(ch.samples);
            }
        }

        /// <summary>Couleur d'une facette : occlusion ambiante, grotte, grandes taches, légère variation.</summary>
        Color Shade(Vector3 p, Vector3 n, out bool cave)
        {
            var pal = Theme.palette;
            float c = Field.cell;

            // AO : densité le long de la normale (positive = roche proche -> creux).
            float o1 = Field.SampleWorld(p + n * (c * 1.2f));
            float o2 = Field.SampleWorld(p + n * (c * 2.6f));
            float occ = Mathf.Clamp01((o1 + c) / (2f * c)) * 0.5f + Mathf.Clamp01((o2 + c) / (2f * c)) * 0.5f;

            // Grotte : de la roche au-dessus.
            int above = 0;
            for (int k = 1; k <= 4; k++)
                if (Field.SampleWorld(p + Vector3.up * (c * 2.5f * k)) > 0) above++;
            cave = above >= 2;
            float caveF = above / 4f;

            float patch = Mathf.Clamp01(noise.Fbm(p.x * 0.012f, 3.7f, p.z * 0.012f, 3) * 1.6f + 0.5f);
            Color col = Color.Lerp(Color.white, pal.patchTint, patch * 0.7f);
            float k2 = (1f - occ * 0.55f) * (0.94f + 0.12f * Noise.Hash(p));
            col = new Color(col.r * k2, col.g * k2, col.b * k2, 1f);
            Color caveCol = new Color(col.r * pal.caveTint.r, col.g * pal.caveTint.g, col.b * pal.caveTint.b, 1f);
            col = Color.Lerp(col, caveCol, caveF);
            col.a = 1f;
            return col;
        }

        void EnsureSceneObjects()
        {
            if (cam == null) cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            if (sun == null)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
                if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
            }
        }

        T Track<T>(T o) where T : Object { created.Add(o); return o; }

        public void Clear()
        {
            foreach (var o in created) SafeDestroy(o);
            created.Clear();
            if (root != null) SafeDestroy(root.gameObject);
            for (int i = transform.childCount - 1; i >= 0; i--) SafeDestroy(transform.GetChild(i).gameObject);
            Samples.Clear();
        }

        static void SafeDestroy(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
