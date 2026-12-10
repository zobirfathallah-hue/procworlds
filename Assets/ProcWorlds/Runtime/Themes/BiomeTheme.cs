using System.Collections.Generic;
using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Un thème = forme du terrain + palette + ciel/brouillard + post-process + règles de props.
    /// Créez-en avec le menu ProcWorlds, ou Assets > Create > ProcWorlds > Biome Theme.
    /// </summary>
    [CreateAssetMenu(menuName = "ProcWorlds/Biome Theme", fileName = "NewBiome")]
    public class BiomeTheme : ScriptableObject
    {
        public string displayName = "Biome";
        public TerrainSettings terrain = new TerrainSettings();
        public Palette palette = new Palette();
        public SkyFog sky = new SkyFog();
        public PostSettings post = new PostSettings();
        public FoliageSettings foliage = new FoliageSettings();
        public List<PropRule> props = new List<PropRule>();
        [Tooltip("Modèles 3D (packs CC0 dans Resources/Nature) : arbres, buissons, fleurs, rochers")]
        public List<ModelRule> models = new List<ModelRule>();
        [Tooltip("Teintes des ruines CC0 posées sur les îles (barkTint = pierre, leafTint = mousse)")]
        public ModelRule islandRuins = new ModelRule("Ruines des îles", ModelCategory.Ruin, 0f, 4f, 6f);
    }

    public enum ModelCategory { Tree, Bush, Flower, Rock, Ruin }

    /// <summary>Placement de modèles importés (FBX dans un dossier Resources).</summary>
    [System.Serializable]
    public class ModelRule
    {
        public string name = "Modèle";
        public ModelCategory category = ModelCategory.Tree;
        [Tooltip("Chemins Resources, ex. Nature/PineTree_1")]
        public string[] models = new string[0];
        [Tooltip("Instances pour 1000 m² de sol éligible")]
        public float density = 1f;
        [Tooltip("Hauteur cible en mètres (min, max)")]
        public Vector2 height = new Vector2(6f, 10f);
        public float minSpacing = 4f;
        [Range(0, 90)] public float maxSlope = 30f;
        public Vector2 heightRange = new Vector2(0f, 1f);
        [Tooltip("> 0 : regroupe en bosquets (taille en mètres)")]
        public float clusterScale = 0f;
        [Range(0, 1)] public float clusterThreshold = 0.5f;
        [Tooltip("Enfoncement dans le sol, en fraction de la hauteur")]
        public float sink = 0.02f;
        public Color leafTint = Color.white;
        public Color barkTint = new Color(0.55f, 0.42f, 0.33f);
        [Tooltip("Ces props procéduraux ne sont plus générés quand cette règle existe")]
        public PropKind[] replaces = new PropKind[0];

        public ModelRule() { }
        public ModelRule(string name, ModelCategory cat, float density, float hMin, float hMax, params string[] models)
        {
            this.name = name; category = cat; this.density = density; height = new Vector2(hMin, hMax); this.models = models;
            switch (cat)
            {
                case ModelCategory.Tree: minSpacing = 5f; maxSlope = 28f; break;
                case ModelCategory.Bush: minSpacing = 2.2f; maxSlope = 32f; break;
                case ModelCategory.Flower: minSpacing = 0.9f; maxSlope = 30f; break;
                case ModelCategory.Rock: minSpacing = 3f; maxSlope = 50f; sink = 0.15f; break;
                case ModelCategory.Ruin: minSpacing = 14f; maxSlope = 14f; sink = 0.04f; break;
            }
        }
        public ModelRule Cluster(float scale, float threshold) { clusterScale = scale; clusterThreshold = threshold; return this; }
        public ModelRule Spacing(float s) { minSpacing = s; return this; }
        public ModelRule Slope(float s) { maxSlope = s; return this; }
        public ModelRule Leaves(Color c) { leafTint = c; return this; }
        public ModelRule Bark(Color c) { barkTint = c; return this; }
        public ModelRule Replaces(params PropKind[] k) { replaces = k; return this; }
        public ModelRule Height(float a, float b) { heightRange = new Vector2(a, b); return this; }
    }

    [System.Serializable]
    public class TerrainSettings
    {
        [Header("Heightmap (fBm + domain warping)")]
        public float baseHeight = 10f;
        public float heightScale = 30f;
        public float frequency = 0.009f;
        [Range(1, 8)] public int octaves = 5;
        [Range(0, 1)] public float ridgedMix = 0.25f;
        public float warpMeters = 30f;
        public float warpFrequency = 0.004f;
        [Header("Plateaux en terrasses (mesas)")]
        public int terraceSteps = 0;
        [Range(0, 1)] public float terraceAmount = 0f;
        [Header("Surplombs 3D")]
        public float overhangStrength = 4f;
        public float overhangFrequency = 0.03f;
        [Header("Murs d'enceinte (verticalité)")]
        public float wallHeight = 45f;
        [Range(0, 1)] public float wallStart = 0.7f;
        [Header("Îles flottantes")]
        [Range(0, 1)] public float islandAmount = 0.25f;
        public Vector2 islandBand = new Vector2(0.55f, 0.85f);
        public float islandFrequency = 0.02f;
        [Header("Îles célestes dessinées (plateau, dessous rocheux, structure)")]
        public int skyIslands = 0;
        public IslandStructure islandStructure = IslandStructure.Ruins;
        [Header("Grottes spaghetti")]
        [Range(0, 0.2f)] public float spaghettiWidth = 0.06f;
        public float spaghettiFrequency = 0.02f;
        [Header("Grottes automate cellulaire 3D")]
        [Range(0, 0.7f)] public float caveFill = 0f;
        public int caveIterations = 5;
        public float caveMinDepth = 8f;
        [Header("Érosion hydraulique (Sebastian Lague, MIT)")]
        public ErosionSettings erosion = new ErosionSettings();
        [Header("Structures SDF")]
        public int spires = 3;
        public int arches = 2;
        public int bridges = 1;
        public float structureJitter = 1.5f;
    }

    [System.Serializable]
    public class Palette
    {
        [Header("Terrain")]
        public Color topColor = new Color(0.45f, 0.7f, 0.45f);
        public Color sideColor = new Color(0.55f, 0.56f, 0.65f);
        public Color strataColor = new Color(0.47f, 0.48f, 0.58f);
        [Tooltip("Multiplicateur (<= 1) pour les grandes taches de couleur")]
        public Color patchTint = new Color(0.85f, 1f, 0.7f);
        [Tooltip("Multiplicateur (<= 1) dans les grottes")]
        public Color caveTint = new Color(0.5f, 0.5f, 0.75f);
        public float strataScale = 0.3f;
        [Range(0, 1)] public float topThreshold = 0.68f;
        [Range(0.001f, 0.5f)] public float topBlend = 0.05f;
        [Header("Props")]
        public Color propMain = new Color(0.6f, 0.62f, 0.72f);
        public Color propAccent = new Color(0.3f, 0.55f, 0.42f);
        public Color glow = new Color(0.5f, 1f, 0.85f);
        public float emission = 3f;
        [Header("Éclairage stylisé")]
        [Tooltip("Teinte des ombres (multiplie l'ambiante), souvent froide/violette")]
        public Color shadowTint = new Color(0.8f, 0.8f, 1f);
        [Tooltip("rgb = couleur, a = intensité")]
        public Color rimColor = new Color(1f, 0.95f, 0.85f, 0.25f);
        [Range(0.05f, 1f)] public float rimWidth = 0.35f;
        [Range(0.001f, 1f)] public float rampSoftness = 0.08f;
    }

    [System.Serializable]
    public class SkyFog
    {
        [Header("Ciel")]
        public Color skyTop = new Color(0.24f, 0.43f, 0.69f);
        public Color skyHorizon = new Color(0.95f, 0.79f, 0.63f);
        public Color skyBottom = new Color(0.55f, 0.5f, 0.66f);
        public float skyGlow = 0.4f;
        [Header("Soleil")]
        public Color sunColor = new Color(1f, 0.94f, 0.82f);
        public float sunIntensity = 1.4f;
        public float sunPitch = 35f;
        public float sunYaw = 30f;
        [Range(0.0005f, 0.05f)] public float sunSize = 0.01f;
        [Header("Ambiante tri-couleur")]
        public Color ambSky = new Color(0.62f, 0.72f, 0.88f);
        public Color ambEquator = new Color(0.78f, 0.7f, 0.62f);
        public Color ambGround = new Color(0.42f, 0.39f, 0.31f);
        [Header("Brouillard de distance")]
        public Color fogColor = new Color(0.85f, 0.77f, 0.7f);
        public float fogStart = 30f;
        public float fogEnd = 300f;
        [Header("Brouillard de hauteur (dans les creux)")]
        public Color heightFogColor = new Color(0.79f, 0.84f, 0.91f);
        public float heightFogBase = 8f;
        public float heightFogFalloff = 0.07f;
        [Range(0, 1)] public float heightFogMax = 0.55f;
        public float heightFogDistance = 40f;
    }

    [System.Serializable]
    public class PostSettings
    {
        public float exposure = 0.1f;
        [Range(-100, 100)] public float contrast = 15f;
        [Range(-100, 100)] public float saturation = 20f;
        public Color colorFilter = Color.white;
        [Range(-100, 100)] public float temperature = 0f;
        public Color splitShadows = new Color(0.3f, 0.35f, 0.65f);
        public Color splitHighlights = new Color(1f, 0.85f, 0.65f);
        [Range(-100, 100)] public float splitBalance = 0f;
        public float bloomIntensity = 0.8f;
        public float bloomThreshold = 0.95f;
        [Range(0, 1)] public float bloomScatter = 0.7f;
        public Color bloomTint = Color.white;
        [Range(0, 1)] public float vignette = 0.25f;
    }

    /// <summary>Herbe animée, eau, particules d'ambiance.</summary>
    [System.Serializable]
    public class FoliageSettings
    {
        [Header("Herbe (brins animés par le vent)")]
        public bool grass = true;
        [Tooltip("Brins par m² au cœur des touffes")] public float grassDensity = 7f;
        [Range(0, 1)] public float grassCoverage = 0.65f;
        public Vector2 grassHeight = new Vector2(0.45f, 1.1f);
        public Color grassBase = new Color(0.22f, 0.45f, 0.3f);
        public Color grassTip = new Color(0.75f, 0.9f, 0.55f);
        public float wind = 1f;
        [Header("Eau (remplit les creux du relief)")]
        public bool water = true;
        [Tooltip("Fraction du terrain sous l'eau (percentile des hauteurs)")]
        [Range(0, 0.6f)] public float waterLevel = 0.18f;
        public Color waterShallow = new Color(0.35f, 0.8f, 0.85f, 0.55f);
        public Color waterDeep = new Color(0.08f, 0.25f, 0.45f, 0.92f);
        public Color waterFoam = new Color(0.92f, 1f, 1f, 1f);
        [Tooltip("Hauteur de la houle (m)")] public float waveHeight = 0.18f;
        [Tooltip("Troncs et débris flottants (physique)")] public int floaters = 10;
        public Color floaterTint = new Color(0.5f, 0.38f, 0.28f);
        [Header("Particules d'ambiance (lucioles, poussière, neige)")]
        public bool motes = true;
        public int moteCount = 350;
        public Color moteColor = new Color(1f, 0.95f, 0.7f, 1f);
        public float moteSize = 0.25f;
        public float moteFall = 0f;
    }

    public enum PropKind
    {
        Rock, Spire, Arch, Mushroom, Crystal, Pine, BlobTree, DeadTree,
        Monolith, RuinRing, Grass, Stalactite, FloatingRock, Coral
    }

    public enum PropSurface { Ground, Wall, Ceiling, Air }
    public enum CaveFilter { Anywhere, Outside, InCaves }

    [System.Serializable]
    public class PropRule
    {
        public string name = "Prop";
        public PropKind kind = PropKind.Rock;
        [Tooltip("Si renseigné, remplace le mesh procédural")]
        public GameObject prefab;
        public PropSurface surface = PropSurface.Ground;
        public CaveFilter cave = CaveFilter.Anywhere;
        [Tooltip("Instances pour 1000 m² de surface éligible")]
        public float density = 2f;
        [Tooltip("> 0 : nombre exact (landmarks)")]
        public int fixedCount = 0;
        public float minSpacing = 4f;
        [Tooltip("Rayon réservé : les autres props ne s'y posent pas")]
        public float footprint = 0f;
        public Vector2 scale = new Vector2(0.8f, 1.3f);
        [Tooltip("Hauteur normalisée 0 (bas de la grille) à 1 (haut)")]
        public Vector2 heightRange = new Vector2(0f, 1f);
        [Range(0, 90)] public float maxSlope = 30f;
        [Range(0, 1)] public float alignToNormal = 0.3f;
        public float sink = 0.15f;
        [Tooltip("> 0 : regroupe les props en bosquets (taille en mètres)")]
        public float clusterScale = 0f;
        [Range(0, 1)] public float clusterThreshold = 0.5f;
        public Color tint = Color.white;
        [Tooltip("alpha 0 = utiliser palette.glow")]
        public Color glow = new Color(0, 0, 0, 0);
        public int variants = 4;
        public bool collider = true;
        public bool castShadows = true;

        public PropRule() { }
        public PropRule(string name, PropKind kind, float density, float spacing, float sMin, float sMax)
        {
            this.name = name; this.kind = kind; this.density = density; minSpacing = spacing;
            scale = new Vector2(sMin, sMax);
        }

        // API fluide pour les presets
        public PropRule Fixed(int n) { fixedCount = n; return this; }
        public PropRule On(PropSurface s) { surface = s; return this; }
        public PropRule Caves(CaveFilter f) { cave = f; return this; }
        public PropRule Slope(float deg) { maxSlope = deg; return this; }
        public PropRule Height(float a, float b) { heightRange = new Vector2(a, b); return this; }
        public PropRule Align(float a) { alignToNormal = a; return this; }
        public PropRule Cluster(float size, float threshold) { clusterScale = size; clusterThreshold = threshold; return this; }
        public PropRule Foot(float r) { footprint = r; return this; }
        public PropRule Tint(Color c) { tint = c; return this; }
        public PropRule Glow(Color c) { glow = new Color(c.r, c.g, c.b, 1); return this; }
        public PropRule Sink(float s) { sink = s; return this; }
        public PropRule Decor() { collider = false; castShadows = false; return this; }
    }
}
