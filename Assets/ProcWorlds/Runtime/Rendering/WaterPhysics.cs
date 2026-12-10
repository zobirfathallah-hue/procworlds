using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProcWorlds
{
    /// <summary>
    /// Flottaison d'un Rigidbody : poussée d'Archimède appliquée à plusieurs points (le corps tangue et roule
    /// avec la houle), freinage dans l'eau, léger courant.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Floater : MonoBehaviour
    {
        public Vector3[] points = { Vector3.zero };
        [Tooltip("Profondeur (m) à laquelle un point fournit sa poussée maximale")] public float fullDepth = 0.5f;
        [Tooltip("Poussée max totale en multiples du poids")] public float buoyancy = 2f;
        public float waterDrag = 1.5f;
        public float waterAngularDrag = 1.2f;
        public Vector3 current = new Vector3(0.25f, 0f, 0.1f);
        bool wasIn;
        Rigidbody rb;

        void Awake() { rb = GetComponent<Rigidbody>(); }

        void FixedUpdate()
        {
            if (!WaterWaves.Active || rb == null) return;
            float per = rb.mass * -Physics.gravity.y * buoyancy / points.Length;
            int under = 0;
            foreach (var lp in points)
            {
                Vector3 wp = transform.TransformPoint(lp);
                float depth = WaterWaves.SurfaceAt(wp) - wp.y;
                if (depth <= 0f) continue;
                under++;
                rb.AddForceAtPosition(Vector3.up * per * Mathf.Clamp01(depth / fullDepth), wp, ForceMode.Force);
            }
            if (under > 0)
            {
                float k = (float)under / points.Length;
                rb.AddForce(-rb.linearVelocity * waterDrag * k * rb.mass, ForceMode.Force);
                rb.AddTorque(-rb.angularVelocity * waterAngularDrag * k * rb.mass, ForceMode.Force);
                rb.AddForce(current * k * rb.mass, ForceMode.Force);
                if (!wasIn && rb.linearVelocity.y < -3f) WaterFX.Splash(transform.position, Mathf.Clamp01(-rb.linearVelocity.y / 10f));
            }
            wasIn = under > 0;
        }
    }

    /// <summary>Le joueur (CharacterController) pousse les objets physiques qu'il touche.</summary>
    public class PlayerPush : MonoBehaviour
    {
        public float strength = 2.5f;

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var rb = hit.collider.attachedRigidbody;
            if (rb == null || rb.isKinematic || hit.moveDirection.y < -0.3f) return;
            Vector3 dir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
            rb.AddForceAtPosition(dir * strength * Mathf.Max(1f, rb.mass * 0.05f), hit.point, ForceMode.Impulse);
        }
    }

    /// <summary>Éclaboussures (gerbe de gouttes + anneau d'écume), un seul système de particules partagé.</summary>
    public static class WaterFX
    {
        static ParticleSystem ps;
        static Color tint = Color.white;

        public static void Setup(BiomeTheme t, Transform parent, List<Object> created)
        {
            ps = null;
            var shader = Shader.Find("ProcWorlds/Particle");
            if (shader == null) return;
            tint = Color.Lerp(t.foliage.waterFoam, t.foliage.waterShallow, 0.3f);
            var mat = new Material(shader) { name = "PW_Splash" };
            mat.SetFloat("_Intensity", 1.2f);
            created.Add(mat);

            var go = new GameObject("Éclaboussures");
            go.transform.SetParent(parent, false);
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.gravityModifier = 1.2f;
            main.maxParticles = 600;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 35f;
            sh.radius = 0.4f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>strength 0..1 : petite vaguelette (sillage) à grosse gerbe (plongeon).</summary>
        public static void Splash(Vector3 at, float strength)
        {
            if (ps == null || !WaterWaves.Active) return;
            at.y = WaterWaves.SurfaceAt(at) + 0.05f;
            var ep = new ParticleSystem.EmitParams
            {
                position = at,
                applyShapeToPosition = true,
                startColor = tint,
            };
            int count = Mathf.RoundToInt(Mathf.Lerp(4f, 70f, strength));
            for (int i = 0; i < count; i++)
            {
                Vector2 d = Random.insideUnitCircle;
                float up = Mathf.Lerp(1.5f, 7f, strength) * Random.Range(0.5f, 1f);
                ep.velocity = new Vector3(d.x * 2.2f, up, d.y * 2.2f);
                ep.startSize = Random.Range(0.1f, 0.3f) * Mathf.Lerp(0.8f, 1.6f, strength);
                ep.startLifetime = Random.Range(0.5f, 1.1f);
                ps.Emit(ep, 1);
            }
        }

        /// <summary>Troncs flottants poussés par la houle et le courant ; le joueur peut les bousculer.</summary>
        public static int BuildFloaters(BiomeTheme t, DensityField f, float[] heights, float level, Transform parent,
                                        List<Object> created, int seed)
        {
            var fs = t.foliage;
            if (float.IsNegativeInfinity(level) || fs.floaters <= 0) return 0;
            var shader = Shader.Find("ProcWorlds/Foliage");
            if (shader == null) return 0;
            var mat = new Material(shader) { name = "PW_Log", enableInstancing = true };
            mat.SetColor("_Tint", fs.floaterTint);
            mat.SetFloat("_Cutoff", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off); // double face : pas de souci de sens des triangles
            mat.SetFloat("_UpNormal", 0.15f);
            created.Add(mat);
            var mesh = LogMesh();
            created.Add(mesh);

            var rng = new System.Random(seed * 131 + 17);
            var group = new GameObject("Débris flottants").transform;
            group.SetParent(parent, false);
            int placed = 0, tries = fs.floaters * 40;
            int count = Application.isMobilePlatform ? Mathf.Max(1, fs.floaters / 2) : fs.floaters;
            while (placed < count && tries-- > 0)
            {
                int ix = rng.Next(2, f.nx - 2), iz = rng.Next(2, f.nz - 2);
                if (heights[iz * f.nx + ix] > level - 1.2f) continue;
                Vector3 p = f.Pos(ix, 0, iz);
                p.y = level + 0.2f;
                float len = rng.F(2.2f, 4.5f), rad = rng.F(0.22f, 0.38f);

                var go = new GameObject("Tronc flottant");
                go.transform.SetParent(group, false);
                go.transform.SetPositionAndRotation(p, Quaternion.Euler(0, rng.F(0, 360), 0));
                go.transform.localScale = new Vector3(len, rad * 2f, rad * 2f);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                var cap = go.AddComponent<CapsuleCollider>();
                cap.direction = 0;
                cap.radius = 0.5f;
                cap.height = 1f;
                var rb = go.AddComponent<Rigidbody>();
                rb.mass = len * 25f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                var fl = go.AddComponent<Floater>();
                fl.points = new[] { new Vector3(-0.45f, 0, 0.3f), new Vector3(-0.45f, 0, -0.3f), new Vector3(0.45f, 0, 0.3f), new Vector3(0.45f, 0, -0.3f) };
                fl.fullDepth = rad * 1.6f;
                fl.current = new Vector3(rng.F(-0.4f, 0.4f), 0f, rng.F(-0.4f, 0.4f));
                placed++;
            }
            return placed;
        }

        /// <summary>Cylindre lisse de longueur 1 (axe X) et diamètre 1, extrémités fermées, avec anneaux d'écorce.</summary>
        static Mesh LogMesh()
        {
            const int seg = 10, rings = 4;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float x = -0.5f + (float)r / rings;
                for (int s = 0; s <= seg; s++)
                {
                    float a = Mathf.PI * 2f * s / seg;
                    float bump = 1f + 0.06f * Mathf.Sin(a * 3f + r * 1.7f);
                    var dir = new Vector3(0, Mathf.Cos(a), Mathf.Sin(a));
                    v.Add(new Vector3(x, 0, 0) + dir * 0.5f * bump);
                    n.Add(dir);
                    uv.Add(new Vector2((float)s / seg, (float)r / rings));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < seg; s++)
            {
                int a = r * (seg + 1) + s, b = a + seg + 1;
                tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
            }
            for (int e = 0; e < 2; e++)
            {
                float x = e == 0 ? -0.5f : 0.5f;
                var nn = new Vector3(e == 0 ? -1 : 1, 0, 0);
                int c = v.Count;
                v.Add(new Vector3(x, 0, 0)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s <= seg; s++)
                {
                    float a = Mathf.PI * 2f * s / seg;
                    v.Add(new Vector3(x, Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
                }
                for (int s = 0; s < seg; s++)
                {
                    if (e == 0) tri.AddRange(new[] { c, c + 1 + s, c + 2 + s });
                    else tri.AddRange(new[] { c, c + 2 + s, c + 1 + s });
                }
            }
            var m = new Mesh { name = "PW_Log" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
