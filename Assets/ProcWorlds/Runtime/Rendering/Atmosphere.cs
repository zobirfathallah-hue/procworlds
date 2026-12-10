using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ProcWorlds
{
    /// <summary>
    /// Applique l'ambiance d'un thème : soleil, ambiante tri-couleur, ciel, brouillards,
    /// globaux du shader toon et Volume de post-process URP (étalonnage fort + bloom).
    /// </summary>
    public static class Atmosphere
    {
        static Volume volume;
        static VolumeProfile profile;

        public static void Apply(BiomeTheme t, Light sun, Camera cam, Material skyMat)
        {
            var s = t.sky;
            var p = t.palette;
            var post = t.post;

            // Soleil
            sun.type = LightType.Directional;
            sun.color = s.sunColor;
            sun.intensity = s.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(s.sunPitch, s.sunYaw, 0);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;

            // Ciel
            if (skyMat != null)
            {
                skyMat.SetColor("_Top", s.skyTop);
                skyMat.SetColor("_Horizon", s.skyHorizon);
                skyMat.SetColor("_Bottom", s.skyBottom);
                skyMat.SetColor("_SunColor", s.sunColor);
                skyMat.SetVector("_SunDir", -sun.transform.forward);
                skyMat.SetFloat("_SunSize", s.sunSize);
                skyMat.SetFloat("_Glow", s.skyGlow);
                RenderSettings.skybox = skyMat;
            }

            // Ambiante (aussi utile aux autres shaders URP de la scène)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = s.ambSky;
            RenderSettings.ambientEquatorColor = s.ambEquator;
            RenderSettings.ambientGroundColor = s.ambGround;

            // Brouillard de distance (URP lit RenderSettings)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = s.fogColor;
            RenderSettings.fogStartDistance = s.fogStart;
            RenderSettings.fogEndDistance = s.fogEnd;

            // Globaux du shader toon
            Shader.SetGlobalColor("_PW_ShadowTint", p.shadowTint);
            Shader.SetGlobalColor("_PW_RimColor", p.rimColor);
            Shader.SetGlobalFloat("_PW_RimWidth", p.rimWidth);
            Shader.SetGlobalColor("_PW_AmbSky", s.ambSky);
            Shader.SetGlobalColor("_PW_AmbEquator", s.ambEquator);
            Shader.SetGlobalColor("_PW_AmbGround", s.ambGround);
            Shader.SetGlobalColor("_PW_HeightFogColor", s.heightFogColor);
            Shader.SetGlobalVector("_PW_HeightFog", new Vector4(s.heightFogBase, s.heightFogFalloff, s.heightFogMax, s.heightFogDistance));

            // Caméra
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, s.fogEnd + 200f);
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }

            // Ombres lointaines : les silhouettes portent des ombres visibles de loin.
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && urp.shadowDistance < 220f)
                urp.shadowDistance = 220f;

            // Post-process
            if (volume == null)
            {
                var existing = GameObject.Find("PW_PostVolume");
                var go = existing != null ? existing : new GameObject("PW_PostVolume");
                volume = go.GetComponent<Volume>();
                if (volume == null) volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10;
            }
            if (volume.sharedProfile == null)
                volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile = volume.sharedProfile;

            Get<Tonemapping>().mode.Override(TonemappingMode.Neutral);

            var ca = Get<ColorAdjustments>();
            ca.postExposure.Override(post.exposure);
            ca.contrast.Override(post.contrast);
            ca.saturation.Override(post.saturation);
            ca.colorFilter.Override(post.colorFilter);

            Get<WhiteBalance>().temperature.Override(post.temperature);

            var st = Get<SplitToning>();
            st.shadows.Override(post.splitShadows);
            st.highlights.Override(post.splitHighlights);
            st.balance.Override(post.splitBalance);

            var bloom = Get<Bloom>();
            bloom.intensity.Override(post.bloomIntensity);
            bloom.threshold.Override(post.bloomThreshold);
            bloom.scatter.Override(post.bloomScatter);
            bloom.tint.Override(post.bloomTint);

            var vig = Get<Vignette>();
            vig.intensity.Override(post.vignette);
            vig.smoothness.Override(0.45f);
            vig.color.Override(Color.black);
        }

        static T Get<T>() where T : VolumeComponent
        {
            if (!profile.TryGet(out T c)) c = profile.Add<T>(true);
            c.active = true;
            return c;
        }
    }
}
