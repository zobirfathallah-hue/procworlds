using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Pose des modèles importés (packs CC0 : arbres, buissons, fleurs, rochers) sur le sol sec.
    /// Chaque modèle est chargé depuis Resources, mis à l'échelle vers une hauteur cible, tourné au hasard,
    /// et ses matériaux sont remplacés par ProcWorlds/Foliage (teinte par biome, vent, découpe alpha).
    /// Les matériaux sont reconnus par leur nom dans le FBX : *_Leaves, *Flowers*, *_Bark / *_Trunk, Rock, Grass.
    /// </summary>
    public static class ModelScatter
    {
        public static float densityScale = 1f;

        internal struct Measure { public float height, minY; public Vector3 size, center; }

        /// <summary>Contexte partagé (shader, caches) pour poser des modèles un par un (ex. décor des îles).</summary>
        public sealed class Session
        {
            internal Shader shader;
            internal bool mobile;
            internal List<Object> created;
            internal readonly Dictionary<GameObject, Measure> measures = new Dictionary<GameObject, Measure>();
            internal readonly Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
            internal readonly Dictionary<ModelRule, Dictionary<string, Material>> mats = new Dictionary<ModelRule, Dictionary<string, Material>>();
            internal readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        }

        public static Session Begin(List<Object> created, bool mobile)
        {
            var shader = Shader.Find("ProcWorlds/Foliage");
            if (shader == null) { Debug.LogWarning("[ProcWorlds] Shader ProcWorlds/Foliage introuvable"); return null; }
            return new Session { shader = shader, mobile = mobile, created = created };
        }

        /// <summary>Pose un modèle (chemin Resources) à une hauteur cible, base au point p, orienté selon yaw (degrés).</summary>
        public static GameObject PlaceOne(Session s, ModelRule rule, string path, float targetH, Vector3 p, float yaw, Transform group)
        {
            if (s == null) return null;
            if (!s.prefabs.TryGetValue(path, out var prefab))
            {
                prefab = Resources.Load<GameObject>(path);
                if (prefab == null) Debug.LogWarning($"[ProcWorlds] Modèle introuvable : Resources/{path}");
                s.prefabs[path] = prefab;
            }
            if (prefab == null) return null;
            if (!s.mats.TryGetValue(rule, out var mats)) s.mats[rule] = mats = new Dictionary<string, Material>();
            return Spawn(rule, prefab, targetH, p, yaw, group, s.shader, mats, s.tex, s.measures, s.created, s.mobile);
        }

        public static int Scatter(BiomeTheme theme, DensityField f, List<SurfaceSample> samples, Noise noise,
                                  Transform parent, int seed, bool mobile, List<Object> created)
        {
            if (theme.models == null || theme.models.Count == 0) return 0;
            var shader = Shader.Find("ProcWorlds/Foliage");
            if (shader == null) { Debug.LogWarning("[ProcWorlds] Shader ProcWorlds/Foliage introuvable"); return 0; }

            var rng = new System.Random(seed * 3571 + 101);
            var measures = new Dictionary<GameObject, Measure>();
            var texCache = new Dictionary<string, Texture2D>();
            int total = 0;
            for (int r = 0; r < theme.models.Count; r++)
            {
                var rule = theme.models[r];
                if (rule == null || rule.models == null || rule.models.Length == 0) continue;
                var prefabs = new List<GameObject>();
                foreach (var path in rule.models)
                {
                    var go = Resources.Load<GameObject>(path);
                    if (go != null) prefabs.Add(go);
                    else Debug.LogWarning($"[ProcWorlds] Modèle introuvable : Resources/{path}");
                }
                if (prefabs.Count == 0) continue;
                var mats = new Dictionary<string, Material>();
                total += PlaceRule(rule, prefabs, f, samples, noise, rng, parent, mobile, shader, mats, texCache, measures, created);
            }
            return total;
        }

        static int Cap(ModelCategory c, bool mobile)
        {
            int n = c == ModelCategory.Tree ? 160 : c == ModelCategory.Bush ? 300 : c == ModelCategory.Flower ? 500 : c == ModelCategory.Ruin ? 40 : 140;
            return mobile ? n / 2 : n;
        }

        static int PlaceRule(ModelRule rule, List<GameObject> prefabs, DensityField f, List<SurfaceSample> samples, Noise noise,
                             System.Random rng, Transform parent, bool mobile, Shader shader, Dictionary<string, Material> mats,
                             Dictionary<string, Texture2D> texCache, Dictionary<GameObject, Measure> measures, List<Object> created)
        {
            var elig = new List<int>();
            var cum = new List<float>();
            float acc = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                if (s.cave) continue;
                float slope = Mathf.Acos(Mathf.Clamp(s.normal.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (slope > rule.maxSlope) continue;
                float h01 = (s.pos.y - f.origin.y) / f.Height;
                if (h01 < rule.heightRange.x || h01 > rule.heightRange.y) continue;
                acc += s.area;
                elig.Add(i);
                cum.Add(acc);
            }
            if (acc <= 0) return 0;

            int target = Mathf.RoundToInt(acc / 1000f * rule.density * densityScale * (mobile ? 0.5f : 1f));
            target = Mathf.Min(target, Cap(rule.category, mobile));
            var placedPts = new List<Vector3>();
            float cell = Mathf.Max(1f, rule.minSpacing);
            var grid = new Dictionary<Vector2Int, List<Vector3>>();
            int placed = 0, attempts = target * 12 + 20;

            var group = new GameObject(rule.name).transform;
            group.SetParent(parent, false);

            while (placed < target && attempts-- > 0)
            {
                float pick = rng.F01() * acc;
                int k = cum.BinarySearch(pick);
                if (k < 0) k = ~k;
                k = Mathf.Min(k, elig.Count - 1);
                var s = samples[elig[k]];

                Vector3 tan = Vector3.Cross(s.normal, Vector3.right);
                if (tan.sqrMagnitude < 0.01f) tan = Vector3.Cross(s.normal, Vector3.forward);
                tan.Normalize();
                Vector3 bit = Vector3.Cross(s.normal, tan);
                float jr = Mathf.Sqrt(s.area) * 0.35f;
                Vector3 p = s.pos + tan * rng.F(-jr, jr) + bit * rng.F(-jr, jr);

                if (rule.clusterScale > 0)
                {
                    float c = noise.Fbm(p.x / rule.clusterScale, 77.7f + (int)rule.category * 13f, p.z / rule.clusterScale, 2) + 0.5f;
                    if (c < rule.clusterThreshold) continue;
                }
                var key = new Vector2Int(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell));
                if (TooClose(grid, key, p, rule.minSpacing)) continue;

                var prefab = prefabs[rng.Next(prefabs.Count)];
                float targetH = rng.F(rule.height.x, rule.height.y);
                if (rule.category == ModelCategory.Ruin)
                {
                    // Une ruine a besoin d'un sol assez plat sur toute son emprise, sinon elle flotte ou s'enterre.
                    if (!Footprint(f, p, targetH * 0.55f, out float fy)) continue;
                    p.y = fy;
                }
                Spawn(rule, prefab, targetH, p, rng.F(0, 360), group, shader, mats, texCache, measures, created, mobile);
                if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<Vector3>();
                list.Add(p);
                placed++;
            }
            return placed;
        }

        /// <summary>Surface la plus haute sous (x, z) entre yTop et yBottom (NaN si rien ou si yTop est dans la roche).</summary>
        internal static float SurfaceY(DensityField f, float x, float z, float yTop, float yBottom)
        {
            float step = f.cell * 0.5f;
            float prev = f.SampleWorld(new Vector3(x, yTop, z));
            if (prev > 0) return float.NaN;
            for (float y = yTop - step; y >= yBottom; y -= step)
            {
                float d = f.SampleWorld(new Vector3(x, y, z));
                if (d > 0) return y + step - prev / (prev - d) * step;
                prev = d;
            }
            return float.NaN;
        }

        /// <summary>
        /// Sonde le sol au centre et sur un cercle de rayon r. Faux si un point manque ou si le dénivelé est trop fort ;
        /// sinon y = point le plus bas (la pièce est posée sans dépasser dans le vide).
        /// </summary>
        internal static bool Footprint(DensityField f, Vector3 p, float r, out float y)
        {
            y = p.y;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int k = -1; k < 6; k++)
            {
                float x = p.x, z = p.z;
                if (k >= 0) { float a = k * Mathf.PI / 3f; x += Mathf.Cos(a) * r; z += Mathf.Sin(a) * r; }
                float sy = SurfaceY(f, x, z, p.y + r + 3f, p.y - r - 3f);
                if (float.IsNaN(sy)) return false;
                lo = Mathf.Min(lo, sy); hi = Mathf.Max(hi, sy);
            }
            if (hi - lo > 0.3f * r + 0.5f) return false;
            y = lo;
            return true;
        }

        static bool TooClose(Dictionary<Vector2Int, List<Vector3>> grid, Vector2Int key, Vector3 p, float spacing)
        {
            float sq = spacing * spacing;
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                if (!grid.TryGetValue(new Vector2Int(key.x + x, key.y + z), out var list)) continue;
                foreach (var q in list)
                {
                    float dx = q.x - p.x, dz = q.z - p.z;
                    if (dx * dx + dz * dz < sq) return true;
                }
            }
            return false;
        }

        static GameObject Spawn(ModelRule rule, GameObject prefab, float targetH, Vector3 p, float yaw, Transform group,
                          Shader shader, Dictionary<string, Material> mats, Dictionary<string, Texture2D> texCache,
                          Dictionary<GameObject, Measure> measures, List<Object> created, bool mobile)
        {
            var wrapper = new GameObject(prefab.name).transform;
            wrapper.SetParent(group, false);
            var inst = Object.Instantiate(prefab, wrapper, false);

            if (!measures.TryGetValue(prefab, out var m))
            {
                var rends = inst.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0) { if (Application.isPlaying) Object.Destroy(wrapper.gameObject); else Object.DestroyImmediate(wrapper.gameObject); return null; }
                var b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                Vector3 off = group.position; // bounds en monde : le groupe est à l'origine du stage
                m = new Measure { height = Mathf.Max(0.01f, b.size.y), minY = b.min.y - off.y, size = b.size, center = b.center - off };
                measures[prefab] = m;
            }

            float sc = targetH / m.height;
            bool recentre = rule.category == ModelCategory.Ruin || rule.category == ModelCategory.Rock;
            // Pièces modulaires : pivot souvent dans un coin -> on recentre l'emprise sur le point visé.
            if (recentre) inst.transform.localPosition = new Vector3(-m.center.x, 0f, -m.center.z);
            wrapper.localScale = Vector3.one * sc;
            wrapper.rotation = Quaternion.Euler(0, yaw, 0);
            wrapper.position = new Vector3(p.x, p.y - m.minY * sc - rule.sink * targetH, p.z);

            bool shadows = rule.category == ModelCategory.Tree || rule.category == ModelCategory.Rock || rule.category == ModelCategory.Ruin
                           || (rule.category == ModelCategory.Bush && !mobile);
            foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var src = r.sharedMaterials;
                var dst = new Material[src.Length];
                for (int i = 0; i < src.Length; i++)
                    dst[i] = GetMaterial(rule, src[i] != null ? src[i].name : "", shader, mats, texCache, created);
                r.sharedMaterials = dst;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = true;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            // Collisions : tronc pour les arbres, boîte pour les rochers.
            if (rule.category == ModelCategory.Tree)
            {
                var cap = wrapper.gameObject.AddComponent<CapsuleCollider>();
                float rad = Mathf.Clamp(targetH * 0.035f, 0.2f, 0.6f) / sc;
                cap.radius = rad;
                cap.height = m.height * 0.6f;
                cap.center = new Vector3(0, m.minY + m.height * 0.3f, 0);
            }
            else if ((rule.category == ModelCategory.Rock && targetH > 0.8f)
                     || (rule.category == ModelCategory.Ruin && targetH > 1.2f && !prefab.name.Contains("Arch")))
            {
                var box = wrapper.gameObject.AddComponent<BoxCollider>();
                box.size = m.size * 0.85f;
                box.center = recentre ? new Vector3(0f, m.center.y, 0f) : m.center;
            }
            return wrapper.gameObject;
        }

        static Texture2D Tex(string name, Dictionary<string, Texture2D> cache)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            t = Resources.Load<Texture2D>("Nature/" + name);
            cache[name] = t;
            return t;
        }

        static Material GetMaterial(ModelRule rule, string srcName, Shader shader, Dictionary<string, Material> mats,
                                    Dictionary<string, Texture2D> texCache, List<Object> created)
        {
            string n = srcName.Replace(" (Instance)", "").Trim();
            if (mats.TryGetValue(n, out var mat)) return mat;
            string low = n.ToLowerInvariant();

            mat = new Material(shader) { name = "PW_Foliage_" + rule.name + "_" + n, enableInstancing = true };
            float meanH = (rule.height.x + rule.height.y) * 0.5f;
            Texture2D tex = null;
            Color tint = rule.leafTint;
            bool cutout = false, leafy = false;

            if (rule.category == ModelCategory.Ruin)
            {
                Color stone = rule.barkTint;
                if (low.Contains("leaf")) { tex = Tex("Leaf_Texture", texCache); tint = rule.leafTint; cutout = leafy = true; }
                else if (low.Contains("green")) { tint = rule.leafTint * 0.75f; leafy = true; }
                else if (low.Contains("highlight")) tint = stone * 1.15f;
                else if (low.Contains("black")) tint = stone * 0.35f;
                else if (low.Contains("metal")) tint = new Color(0.3f, 0.3f, 0.34f);
                else if (low.Contains("pot_main")) tint = new Color(0.78f, 0.48f, 0.34f);
                else if (low.Contains("pot")) tint = stone * 0.9f;
                else tint = stone;
                tint.a = 1f;
            }
            else if (low.Contains("leaves") || low.Contains("leaf"))
            {
                tex = Tex(n, texCache);
                if (tex == null) tex = Tex(rule.category == ModelCategory.Tree ? "NormalTree_Leaves" : "Bush_Leaves", texCache);
                cutout = leafy = true;
            }
            else if (low.Contains("flower"))
            {
                tex = Tex("Flowers", texCache);
                cutout = leafy = true;
            }
            else if (low.Contains("bark") || low.Contains("trunk") || low.Contains("wood"))
            {
                tint = rule.barkTint;
            }
            else if (low.Contains("rock") || low.Contains("stone") || rule.category == ModelCategory.Rock)
            {
                tex = Tex("Rocks", texCache);
            }
            else
            {
                tex = Tex("Grass", texCache);
                leafy = true;
            }

            if (tex != null) mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Cutoff", cutout ? 0.45f : 0f);
            mat.SetFloat("_Cull", cutout || leafy ? (float)CullMode.Off : (float)CullMode.Back);
            mat.SetFloat("_UpNormal", leafy ? 0.45f : 0.1f);
            mat.SetFloat("_Translucency", leafy ? 0.45f : 0f);

            switch (rule.category)
            {
                case ModelCategory.Tree:
                    mat.SetFloat("_Wind", 0.22f);
                    mat.SetFloat("_WindHeight", meanH);
                    mat.SetFloat("_Flutter", leafy ? 0.035f : 0f);
                    break;
                case ModelCategory.Bush:
                    mat.SetFloat("_Wind", 0.07f);
                    mat.SetFloat("_WindHeight", meanH);
                    mat.SetFloat("_Flutter", 0.02f);
                    break;
                case ModelCategory.Flower:
                    mat.SetFloat("_Wind", 0.09f);
                    mat.SetFloat("_WindHeight", meanH);
                    mat.SetFloat("_Flutter", 0.015f);
                    break;
                default:
                    mat.SetFloat("_Wind", 0f);
                    break;
            }
            mats[n] = mat;
            created.Add(mat);
            return mat;
        }
    }
}
