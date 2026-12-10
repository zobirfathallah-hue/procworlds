using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Houle de l'eau, calculée à l'identique ici (physique : nage, flottaison) et dans PW_Water.shader (rendu).
    /// Somme de 3 sinusoïdes directionnelles ; _Time.y côté shader = Time.timeSinceLevelLoad côté C#.
    /// </summary>
    public static class WaterWaves
    {
        public static float Level = float.NegativeInfinity;
        public static float Amplitude = 0.18f;

        public static bool Active => !float.IsNegativeInfinity(Level);

        public static float Wave(float x, float z, float t)
        {
            float a = Amplitude;
            return a * (0.55f * Mathf.Sin(x * 0.21f + z * 0.07f + t * 1.1f)
                      + 0.30f * Mathf.Sin(-x * 0.09f + z * 0.27f + t * 1.6f)
                      + 0.15f * Mathf.Sin(x * 0.45f - z * 0.38f + t * 2.3f));
        }

        public static float SurfaceAt(Vector3 p) => Active ? Level + Wave(p.x, p.z, Time.timeSinceLevelLoad) : float.NegativeInfinity;

        public static void PushGlobals()
        {
            Shader.SetGlobalFloat("_PW_WaveAmp", Amplitude);
        }
    }
}
