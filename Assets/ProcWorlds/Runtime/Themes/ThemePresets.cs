using UnityEngine;

namespace ProcWorlds
{
    /// <summary>
    /// Les 5 thèmes de départ. Règles de palette « look RoR2 » appliquées partout :
    ///  - sol (top) saturé et clair, falaises (side) plus sombres et désaturées, teintées vers le bleu/violet ;
    ///  - ombres froides (shadowTint), lumière chaude (soleil, split toning) ;
    ///  - UNE couleur néon (glow) par biome, complémentaire de la dominante ;
    ///  - brouillard = couleur de l'horizon du ciel, pour fondre le lointain.
    /// </summary>
    public static class ThemePresets
    {
        public static BiomeTheme[] All() => new[] { Plains(), Desert(), Snow(), Void(), Mushroom() };

        static Color C(string hex, float a = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = a;
            return c;
        }

        /// <summary>Chemins Resources des modèles CC0 (Quaternius, Ultimate Stylized Nature).</summary>
        static string[] N(params string[] names)
        {
            var r = new string[names.Length];
            for (int i = 0; i < names.Length; i++) r[i] = "Nature/" + names[i];
            return r;
        }

        static void AddRule(BiomeTheme t, ModelRule r) => t.models.Add(r);

        /// <summary>Chemins Resources des ruines CC0 (Quaternius, Ultimate Modular Ruins).</summary>
        static string[] N2(params string[] names)
        {
            var r = new string[names.Length];
            for (int i = 0; i < names.Length; i++) r[i] = "Ruins/" + names[i];
            return r;
        }

        static void Ruins(BiomeTheme t, string stone, string moss, float groundDensity)
        {
            t.islandRuins.barkTint = C(stone);
            t.islandRuins.leafTint = C(moss);
            if (groundDensity > 0)
                AddRule(t, new ModelRule("Ruines", ModelCategory.Ruin, groundDensity, 4f, 6.5f,
                    N2("Wall_Overgrown", "Wall_ArchRound_Overgrown", "Wall_ArchRound_Overgrown_Broken", "Curve_1_Overgrown", "Column_Round", "Arch_Gothic", "Stairs")).Bark(C(stone)).Leaves(C(moss)).Cluster(60, 0.55f));
        }

        static BiomeTheme New(string id, string display)
        {
            var t = ScriptableObject.CreateInstance<BiomeTheme>();
            t.name = id;
            t.displayName = display;
            return t;
        }

        // ------------------------------------------------------------------ PLAINES
        public static BiomeTheme Plains()
        {
            var t = New("Plains", "Prairies alien");
            var g = t.terrain;
            g.erosion.droplets = 45000;
            g.baseHeight = 10; g.heightScale = 28; g.frequency = 0.009f; g.ridgedMix = 0.25f;
            g.warpMeters = 30; g.overhangStrength = 4; g.wallHeight = 45; g.wallStart = 0.7f;
            g.islandAmount = 0f; g.islandBand = new Vector2(0.55f, 0.85f); g.skyIslands = 6; g.islandStructure = IslandStructure.Ruins;
            g.spaghettiWidth = 0.06f; g.caveFill = 0f;
            g.spires = 3; g.arches = 2; g.bridges = 1;

            var p = t.palette;
            p.topColor = C("#62b87e"); p.sideColor = C("#8a90ab"); p.strataColor = C("#747a96");
            p.patchTint = C("#d8f0a0"); p.caveTint = C("#6a70a8");
            p.propMain = C("#9aa0bc"); p.propAccent = C("#4f9a72"); p.glow = C("#6fffd2");
            p.shadowTint = C("#c4c6ff"); p.rimColor = C("#fff1d0", 0.25f);

            var s = t.sky;
            s.skyTop = C("#3d6fb0"); s.skyHorizon = C("#f2c9a0"); s.skyBottom = C("#8d7fa8");
            s.sunColor = C("#fff0d0"); s.sunIntensity = 1.4f; s.sunPitch = 35; s.sunYaw = 30;
            s.ambSky = C("#9fb8e0"); s.ambEquator = C("#c7b39d"); s.ambGround = C("#6b6450");
            s.fogColor = C("#dcc6b4"); s.fogStart = 30; s.fogEnd = 300;
            s.heightFogColor = C("#c9d6e8"); s.heightFogBase = 8; s.heightFogFalloff = 0.07f; s.heightFogMax = 0.55f;

            var f = t.post;
            f.saturation = 20; f.contrast = 15; f.temperature = 5; f.colorFilter = C("#fff8f0");
            f.splitShadows = C("#3f4fa0"); f.splitHighlights = C("#ffd7a0");
            f.bloomIntensity = 0.8f; f.bloomThreshold = 0.95f;

            t.props.Add(new PropRule("Anneau en ruine", PropKind.RuinRing, 0, 60, 1f, 1.2f).Fixed(2).Slope(12).Foot(14).Height(0, 0.45f).Caves(CaveFilter.Outside).Sink(0.6f));
            t.props.Add(new PropRule("Monolithe", PropKind.Monolith, 0, 35, 1f, 1.5f).Fixed(5).Slope(25).Foot(4).Caves(CaveFilter.Outside));
            t.props.Add(new PropRule("Aiguille", PropKind.Spire, 0, 30, 1f, 1.7f).Fixed(6).Slope(35).Foot(5).Sink(0.8f));
            t.props.Add(new PropRule("Arbre bulle", PropKind.BlobTree, 1.4f, 9, 0.8f, 1.6f).Slope(25).Cluster(45, 0.5f).Foot(2).Caves(CaveFilter.Outside));
            t.props.Add(new PropRule("Rocher", PropKind.Rock, 3, 5, 0.6f, 1.4f).Slope(50).Align(0.7f).Sink(0.4f));
            t.props.Add(new PropRule("Herbe", PropKind.Grass, 30, 1.6f, 0.7f, 1.3f).Slope(30).Align(0.6f).Caves(CaveFilter.Outside).Decor());
            t.props.Add(new PropRule("Cristal de grotte", PropKind.Crystal, 6, 4, 0.6f, 1.2f).Slope(60).Align(0.8f).Caves(CaveFilter.InCaves));
            t.props.Add(new PropRule("Stalactite", PropKind.Stalactite, 8, 3, 0.6f, 1.3f).On(PropSurface.Ceiling).Slope(45).Align(1f));
            var fo = t.foliage;
            fo.grassDensity = 8f; fo.grassCoverage = 0.7f; fo.grassHeight = new Vector2(0.5f, 1.25f);
            fo.grassBase = C("#2f6b48"); fo.grassTip = C("#c4e884"); fo.wind = 1f;
            fo.waterLevel = 0.2f; fo.waterShallow = C("#6fe0d0", 0.5f); fo.waterDeep = C("#1d4f7a", 0.92f);
            fo.moteColor = C("#fff2b0"); fo.moteCount = 300; fo.moteSize = 0.22f;
            Ruins(t, "#c9c4b8", "#9fd47a", 0.12f);
            AddRule(t, new ModelRule("Feuillus", ModelCategory.Tree, 1.6f, 7f, 12f, N("NormalTree_1", "NormalTree_2", "NormalTree_3")).Cluster(45, 0.48f).Spacing(6f).Leaves(C("#d8ffb0")).Bark(C("#7a5c48")).Replaces(PropKind.BlobTree, PropKind.Pine, PropKind.DeadTree));
            AddRule(t, new ModelRule("Bouleaux", ModelCategory.Tree, 0.6f, 7f, 11f, N("BirchTree_1", "BirchTree_2")).Cluster(35, 0.55f).Leaves(C("#f0ffb8")).Bark(C("#e8e4da")));
            AddRule(t, new ModelRule("Pins", ModelCategory.Tree, 0.5f, 8f, 13f, N("PineTree_1", "PineTree_2", "PineTree_3")).Cluster(40, 0.6f).Height(0.3f, 1f).Bark(C("#6a4e3c")));
            AddRule(t, new ModelRule("Buissons", ModelCategory.Bush, 4f, 1.2f, 2.2f, N("Bush", "Bush_Large", "Bush_Flowers", "Bush_Large_Flowers")).Cluster(30, 0.45f).Leaves(C("#d8ffb0")));
            AddRule(t, new ModelRule("Fleurs", ModelCategory.Flower, 9f, 0.5f, 0.9f, N("Flower_1_Clump", "Flower_2_Clump", "Flower_3_Clump", "Plant_Flowers", "Plant_1", "Grass_Large")).Cluster(22, 0.5f).Leaves(C("#e8ffd0")));
            AddRule(t, new ModelRule("Rochers", ModelCategory.Rock, 1.6f, 0.8f, 3.5f, N("Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5")).Leaves(C("#c8c8d8")).Replaces(PropKind.Rock));
            return t;
        }

        // ------------------------------------------------------------------ DÉSERT
        public static BiomeTheme Desert()
        {
            var t = New("Desert", "Canyon des arches");
            var g = t.terrain;
            g.erosion.droplets = 18000; g.erosion.erodeSpeed = 0.2f;
            g.baseHeight = 6; g.heightScale = 36; g.frequency = 0.007f; g.ridgedMix = 0.1f;
            g.warpMeters = 40; g.terraceSteps = 6; g.terraceAmount = 0.85f;
            g.overhangStrength = 3; g.wallHeight = 55; g.wallStart = 0.68f;
            g.islandAmount = 0f; g.spaghettiWidth = 0.05f; g.caveFill = 0f; g.skyIslands = 3; g.islandStructure = IslandStructure.Arch;
            g.spires = 6; g.arches = 4; g.bridges = 2;

            var p = t.palette;
            p.topColor = C("#eaa95e"); p.sideColor = C("#c4643f"); p.strataColor = C("#a54e35");
            p.patchTint = C("#fff0c0"); p.caveTint = C("#8a4a5a");
            p.strataScale = 0.35f; p.topThreshold = 0.75f;
            p.propMain = C("#b85a3a"); p.propAccent = C("#e0b070"); p.glow = C("#ffb347");
            p.shadowTint = C("#d0a8d8"); p.rimColor = C("#fff0c0", 0.3f);

            var s = t.sky;
            s.skyTop = C("#4a7fc0"); s.skyHorizon = C("#ffc48a"); s.skyBottom = C("#c98a6a");
            s.sunColor = C("#ffe0b0"); s.sunIntensity = 1.6f; s.sunPitch = 28; s.sunYaw = 60;
            s.ambSky = C("#a7bde0"); s.ambEquator = C("#e0b08a"); s.ambGround = C("#8a5a40");
            s.fogColor = C("#f0bc90"); s.fogStart = 50; s.fogEnd = 360;
            s.heightFogColor = C("#f4cca4"); s.heightFogBase = 4; s.heightFogFalloff = 0.06f; s.heightFogMax = 0.45f;

            var f = t.post;
            f.saturation = 25; f.contrast = 18; f.temperature = 15;
            f.splitShadows = C("#6a3a8a"); f.splitHighlights = C("#ffcf8a");
            f.bloomIntensity = 0.7f;

            t.props.Add(new PropRule("Arche", PropKind.Arch, 0, 60, 1.2f, 1.8f).Fixed(3).Slope(15).Foot(12).Caves(CaveFilter.Outside).Sink(0.5f));
            t.props.Add(new PropRule("Hoodoo", PropKind.Spire, 0, 25, 0.9f, 1.5f).Fixed(10).Slope(30).Foot(4).Sink(0.8f));
            t.props.Add(new PropRule("Monolithe", PropKind.Monolith, 0, 40, 1f, 1.4f).Fixed(6).Slope(20).Foot(4));
            t.props.Add(new PropRule("Arbre mort", PropKind.DeadTree, 0.4f, 12, 0.8f, 1.4f).Slope(25).Caves(CaveFilter.Outside).Foot(1.5f));
            t.props.Add(new PropRule("Rocher", PropKind.Rock, 4, 5, 0.6f, 1.6f).Slope(55).Align(0.7f).Sink(0.4f));
            t.props.Add(new PropRule("Herbe sèche", PropKind.Grass, 4, 3, 0.6f, 1f).Tint(C("#c9a060")).Caves(CaveFilter.Outside).Decor());
            t.props.Add(new PropRule("Cristal ambre", PropKind.Crystal, 5, 4, 0.6f, 1.2f).Slope(60).Align(0.8f).Caves(CaveFilter.InCaves));
            t.props.Add(new PropRule("Stalactite", PropKind.Stalactite, 8, 3, 0.6f, 1.3f).On(PropSurface.Ceiling).Slope(45).Align(1f));
            var fo = t.foliage;
            fo.grassDensity = 4f; fo.grassCoverage = 0.3f; fo.grassHeight = new Vector2(0.3f, 0.75f);
            fo.grassBase = C("#7a5a34"); fo.grassTip = C("#f0d498"); fo.wind = 0.7f;
            fo.waterLevel = 0.07f; fo.waterShallow = C("#7ff0e0", 0.55f); fo.waterDeep = C("#17707a", 0.9f);
            fo.moteColor = C("#ffe2b8", 0.7f); fo.moteCount = 250; fo.moteSize = 0.12f;
            Ruins(t, "#e0b48a", "#b8b060", 0.08f);
            AddRule(t, new ModelRule("Palmiers", ModelCategory.Tree, 0.35f, 7f, 11f, N("PalmTree_1", "PalmTree_2")).Cluster(50, 0.62f).Spacing(5f).Leaves(C("#e8ffa8")).Bark(C("#b08a62")).Height(0f, 0.45f));
            AddRule(t, new ModelRule("Arbres morts", ModelCategory.Tree, 0.3f, 4f, 7f, N("DeadTree_1", "DeadTree_2")).Bark(C("#8a6a50")).Replaces(PropKind.DeadTree));
            AddRule(t, new ModelRule("Buissons secs", ModelCategory.Bush, 1.2f, 0.8f, 1.5f, N("Bush", "Bush_Large")).Cluster(30, 0.55f).Leaves(C("#e0c080")));
            AddRule(t, new ModelRule("Rochers", ModelCategory.Rock, 2.2f, 0.8f, 4f, N("Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5")).Leaves(C("#f0c8a0")).Replaces(PropKind.Rock));
            return t;
        }

        // ------------------------------------------------------------------ NEIGE
        public static BiomeTheme Snow()
        {
            var t = New("Snow", "Toundra cryo");
            var g = t.terrain;
            g.erosion.droplets = 40000;
            g.baseHeight = 8; g.heightScale = 45; g.frequency = 0.008f; g.ridgedMix = 0.6f;
            g.warpMeters = 25; g.overhangStrength = 5; g.wallHeight = 60; g.wallStart = 0.68f;
            g.islandAmount = 0f; g.spaghettiWidth = 0.07f; g.skyIslands = 4; g.islandStructure = IslandStructure.IceSpires;
            g.caveFill = 0.5f; g.caveIterations = 5;
            g.spires = 4; g.arches = 1; g.bridges = 2;

            var p = t.palette;
            p.topColor = C("#eef3fa"); p.sideColor = C("#4c5a78"); p.strataColor = C("#3e4a66");
            p.patchTint = C("#d0e2ff"); p.caveTint = C("#5a7ab0");
            p.topThreshold = 0.6f;
            p.propMain = C("#5a6888"); p.propAccent = C("#2f6a5a"); p.glow = C("#5ff0ff");
            p.shadowTint = C("#a9b8ff"); p.rimColor = C("#e0f4ff", 0.35f);

            var s = t.sky;
            s.skyTop = C("#2b4a7a"); s.skyHorizon = C("#c9d8ea"); s.skyBottom = C("#6a7a9a");
            s.sunColor = C("#fff4e8"); s.sunIntensity = 1.2f; s.sunPitch = 20; s.sunYaw = 140;
            s.ambSky = C("#9ab4e0"); s.ambEquator = C("#b8c8dc"); s.ambGround = C("#5a6680");
            s.fogColor = C("#c4d2e4"); s.fogStart = 20; s.fogEnd = 260;
            s.heightFogColor = C("#e4ecf6"); s.heightFogBase = 10; s.heightFogFalloff = 0.05f; s.heightFogMax = 0.6f;

            var f = t.post;
            f.saturation = 10; f.contrast = 20; f.temperature = -15;
            f.splitShadows = C("#2a4a9a"); f.splitHighlights = C("#fff0e0");
            f.bloomIntensity = 1f;

            t.props.Add(new PropRule("Aiguille de glace", PropKind.Spire, 0, 30, 1f, 1.6f).Fixed(5).Slope(35).Foot(5).Sink(0.8f));
            t.props.Add(new PropRule("Monolithe", PropKind.Monolith, 0, 45, 1f, 1.3f).Fixed(4).Slope(20).Foot(4));
            t.props.Add(new PropRule("Sapin", PropKind.Pine, 3.5f, 5, 0.8f, 1.6f).Slope(35).Cluster(35, 0.45f).Foot(1.5f).Caves(CaveFilter.Outside));
            t.props.Add(new PropRule("Rocher", PropKind.Rock, 3, 5, 0.6f, 1.5f).Slope(55).Align(0.7f).Sink(0.4f));
            t.props.Add(new PropRule("Cristal cryo", PropKind.Crystal, 0, 18, 1f, 1.8f).Fixed(10).Slope(40).Align(0.5f).Foot(2));
            t.props.Add(new PropRule("Cristal de grotte", PropKind.Crystal, 8, 4, 0.6f, 1.2f).Slope(60).Align(0.8f).Caves(CaveFilter.InCaves));
            t.props.Add(new PropRule("Stalactite de glace", PropKind.Stalactite, 10, 3, 0.6f, 1.5f).On(PropSurface.Ceiling).Slope(45).Align(1f));
            var fo = t.foliage;
            fo.grassDensity = 4f; fo.grassCoverage = 0.25f; fo.grassHeight = new Vector2(0.25f, 0.6f);
            fo.grassBase = C("#47666e"); fo.grassTip = C("#d6ecef"); fo.wind = 0.8f;
            fo.waterLevel = 0.12f; fo.waterShallow = C("#c8f0ff", 0.6f); fo.waterDeep = C("#3d6f9a", 0.93f);
            fo.moteColor = C("#ffffff", 0.9f); fo.moteCount = 700; fo.moteSize = 0.16f; fo.moteFall = 0.025f;
            Ruins(t, "#b8c4d4", "#a8d8c8", 0.05f);
            AddRule(t, new ModelRule("Sapins", ModelCategory.Tree, 2.2f, 7f, 13f, N("PineTree_1", "PineTree_2", "PineTree_3")).Cluster(35, 0.45f).Spacing(4.5f).Leaves(C("#c8e8f0")).Bark(C("#5c4a44")).Replaces(PropKind.Pine));
            AddRule(t, new ModelRule("Arbres morts", ModelCategory.Tree, 0.3f, 5f, 8f, N("DeadTree_1", "DeadTree_2")).Bark(C("#9aa0b0")));
            AddRule(t, new ModelRule("Buissons gelés", ModelCategory.Bush, 1f, 0.8f, 1.5f, N("Bush", "Bush_Large")).Cluster(30, 0.55f).Leaves(C("#b8e0ea")));
            AddRule(t, new ModelRule("Rochers", ModelCategory.Rock, 1.8f, 0.8f, 3.5f, N("Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5")).Leaves(C("#d8e4f4")).Replaces(PropKind.Rock));
            return t;
        }

        // ------------------------------------------------------------------ NÉANT
        public static BiomeTheme Void()
        {
            var t = New("Void", "Champs du néant");
            var g = t.terrain;
            g.erosion.droplets = 10000;
            g.baseHeight = 4; g.heightScale = 20; g.frequency = 0.012f; g.ridgedMix = 0.8f;
            g.warpMeters = 50; g.overhangStrength = 8; g.overhangFrequency = 0.04f;
            g.wallHeight = 30; g.wallStart = 0.75f;
            g.islandAmount = 0f; g.islandBand = new Vector2(0.45f, 0.88f); g.skyIslands = 9; g.islandStructure = IslandStructure.Obelisks;
            g.spaghettiWidth = 0.09f; g.caveFill = 0.45f;
            g.spires = 8; g.arches = 3; g.bridges = 4;

            var p = t.palette;
            p.topColor = C("#4a2a70"); p.sideColor = C("#1d1634"); p.strataColor = C("#2c1f4c");
            p.patchTint = C("#d080ff"); p.caveTint = C("#7050b0");
            p.propMain = C("#2a2045"); p.propAccent = C("#4a3270"); p.glow = C("#ff3fd8");
            p.emission = 4f;
            p.shadowTint = C("#b080ff"); p.rimColor = C("#ff7af0", 0.5f); p.rimWidth = 0.4f;

            var s = t.sky;
            s.skyTop = C("#070512"); s.skyHorizon = C("#5a1a6a"); s.skyBottom = C("#12061e"); s.skyGlow = 0.8f;
            s.sunColor = C("#ff9af0"); s.sunIntensity = 0.9f; s.sunPitch = 50; s.sunYaw = 200;
            s.ambSky = C("#6a4aa0"); s.ambEquator = C("#8a3a8a"); s.ambGround = C("#20102a");
            s.fogColor = C("#3a1450"); s.fogStart = 15; s.fogEnd = 220;
            s.heightFogColor = C("#7a2a9a"); s.heightFogBase = 12; s.heightFogFalloff = 0.05f; s.heightFogMax = 0.7f;

            var f = t.post;
            f.exposure = 0.2f; f.saturation = 30; f.contrast = 25;
            f.splitShadows = C("#1a0a4a"); f.splitHighlights = C("#ff7ad0");
            f.bloomIntensity = 1.4f; f.bloomThreshold = 0.8f; f.bloomTint = C("#ffb0ff"); f.vignette = 0.35f;

            t.props.Add(new PropRule("Obélisque", PropKind.Monolith, 0, 30, 1.2f, 2f).Fixed(6).Slope(25).Foot(4));
            t.props.Add(new PropRule("Épine", PropKind.Spire, 0, 22, 0.8f, 1.6f).Fixed(10).Slope(40).Foot(4).Sink(0.8f));
            t.props.Add(new PropRule("Corail du néant", PropKind.Coral, 3, 6, 0.7f, 1.5f).Slope(45).Align(0.6f).Cluster(30, 0.5f));
            t.props.Add(new PropRule("Cristal cyan", PropKind.Crystal, 2, 8, 0.7f, 1.4f).Slope(50).Align(0.6f).Glow(C("#3ff6ff")));
            t.props.Add(new PropRule("Cristal de grotte", PropKind.Crystal, 8, 4, 0.6f, 1.2f).Slope(60).Align(0.8f).Caves(CaveFilter.InCaves));
            t.props.Add(new PropRule("Rocher", PropKind.Rock, 2, 6, 0.6f, 1.4f).Slope(55).Align(0.7f).Sink(0.4f));
            t.props.Add(new PropRule("Stalactite", PropKind.Stalactite, 10, 3, 0.6f, 1.5f).On(PropSurface.Ceiling).Slope(45).Align(1f));
            var fo = t.foliage;
            fo.grassDensity = 6f; fo.grassCoverage = 0.45f; fo.grassHeight = new Vector2(0.4f, 1.1f);
            fo.grassBase = C("#2c1450"); fo.grassTip = C("#d27cff"); fo.wind = 1.3f;
            fo.waterLevel = 0.2f; fo.waterShallow = C("#c070ff", 0.6f); fo.waterDeep = C("#1a0838", 0.95f); fo.waterFoam = C("#ffb8ff");
            fo.moteColor = C("#ff8af2"); fo.moteCount = 450; fo.moteSize = 0.2f;
            Ruins(t, "#4a3a66", "#c070ff", 0.1f);
            AddRule(t, new ModelRule("Érables du néant", ModelCategory.Tree, 0.9f, 6f, 11f, N("MapleTree_1", "MapleTree_2")).Cluster(40, 0.5f).Leaves(C("#d890ff")).Bark(C("#3a2850")));
            AddRule(t, new ModelRule("Arbres morts", ModelCategory.Tree, 0.4f, 5f, 9f, N("DeadTree_1", "DeadTree_2")).Bark(C("#4a3868")));
            AddRule(t, new ModelRule("Fleurs du néant", ModelCategory.Flower, 5f, 0.5f, 0.9f, N("Flower_1_Clump", "Flower_2_Clump", "Flower_3_Clump", "Plant_Flowers")).Cluster(22, 0.5f).Leaves(C("#ffa8ff")));
            AddRule(t, new ModelRule("Rochers", ModelCategory.Rock, 1.4f, 0.8f, 3.5f, N("Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5")).Leaves(C("#a890c8")).Replaces(PropKind.Rock));
            return t;
        }

        // ------------------------------------------------------------------ CHAMPIGNONS
        public static BiomeTheme Mushroom()
        {
            var t = New("Mushroom", "Forêt fongique");
            var g = t.terrain;
            g.erosion.droplets = 30000;
            g.baseHeight = 8; g.heightScale = 30; g.frequency = 0.01f; g.ridgedMix = 0.3f;
            g.warpMeters = 35; g.terraceSteps = 3; g.terraceAmount = 0.3f;
            g.overhangStrength = 6; g.wallHeight = 50; g.wallStart = 0.7f;
            g.islandAmount = 0f; g.spaghettiWidth = 0.08f; g.caveFill = 0.5f; g.skyIslands = 5; g.islandStructure = IslandStructure.Mushroom;
            g.spires = 2; g.arches = 2; g.bridges = 3;

            var p = t.palette;
            p.topColor = C("#5fbf8f"); p.sideColor = C("#6a5a7a"); p.strataColor = C("#574a68");
            p.patchTint = C("#c0f0a0"); p.caveTint = C("#4a8080");
            p.propMain = C("#e8dcc8"); p.propAccent = C("#3fb8a8"); p.glow = C("#7dffcf");
            p.shadowTint = C("#a0c0ff"); p.rimColor = C("#c0ffe8", 0.3f);

            var s = t.sky;
            s.skyTop = C("#1e4a5a"); s.skyHorizon = C("#8fd0b8"); s.skyBottom = C("#2a4a4a");
            s.sunColor = C("#e8ffe0"); s.sunIntensity = 1.0f; s.sunPitch = 45; s.sunYaw = 10;
            s.ambSky = C("#7ab0b0"); s.ambEquator = C("#6a9a8a"); s.ambGround = C("#3a4a3a");
            s.fogColor = C("#7ab8a8"); s.fogStart = 15; s.fogEnd = 220;
            s.heightFogColor = C("#a8e8d0"); s.heightFogBase = 10; s.heightFogFalloff = 0.06f;
            s.heightFogMax = 0.7f; s.heightFogDistance = 30;

            var f = t.post;
            f.saturation = 25; f.contrast = 15; f.temperature = -5;
            f.splitShadows = C("#1a3a5a"); f.splitHighlights = C("#d0ffb0");
            f.bloomIntensity = 1.1f; f.bloomThreshold = 0.85f;

            t.props.Add(new PropRule("Champignon géant", PropKind.Mushroom, 0, 22, 2f, 3.4f).Fixed(14).Slope(25).Foot(6).Caves(CaveFilter.Outside).Sink(0.3f));
            t.props.Add(new PropRule("Champignon", PropKind.Mushroom, 4, 4, 0.35f, 0.9f).Slope(35).Cluster(25, 0.45f).Decor());
            t.props.Add(new PropRule("Arbre bulle", PropKind.BlobTree, 0.6f, 10, 0.8f, 1.3f).Slope(25).Foot(2).Tint(C("#b0ffe0")));
            t.props.Add(new PropRule("Mousse", PropKind.Grass, 20, 1.6f, 0.6f, 1.2f).Slope(35).Align(0.6f).Decor());
            t.props.Add(new PropRule("Rocher", PropKind.Rock, 2, 6, 0.6f, 1.4f).Slope(55).Align(0.7f).Sink(0.4f));
            t.props.Add(new PropRule("Cristal de grotte", PropKind.Crystal, 6, 4, 0.6f, 1.2f).Slope(60).Align(0.8f).Caves(CaveFilter.InCaves));
            t.props.Add(new PropRule("Stalactite", PropKind.Stalactite, 8, 3, 0.6f, 1.3f).On(PropSurface.Ceiling).Slope(45).Align(1f));
            var fo = t.foliage;
            fo.grassDensity = 7f; fo.grassCoverage = 0.6f; fo.grassHeight = new Vector2(0.4f, 1f);
            fo.grassBase = C("#1d4a46"); fo.grassTip = C("#86f2c8"); fo.wind = 0.9f;
            fo.waterLevel = 0.22f; fo.waterShallow = C("#60e8c0", 0.55f); fo.waterDeep = C("#0d3b46", 0.93f);
            fo.moteColor = C("#a8ffde"); fo.moteCount = 550; fo.moteSize = 0.2f;
            Ruins(t, "#8a9a90", "#70f0c0", 0.06f);
            AddRule(t, new ModelRule("Buissons lumineux", ModelCategory.Bush, 4f, 1.2f, 2.4f, N("Bush", "Bush_Large", "Bush_Flowers", "Bush_Large_Flowers")).Cluster(28, 0.45f).Leaves(C("#90ffe0")).Replaces(PropKind.BlobTree));
            AddRule(t, new ModelRule("Fleurs", ModelCategory.Flower, 8f, 0.5f, 1f, N("Flower_1_Clump", "Flower_2_Clump", "Flower_3_Clump", "Plant_1", "Plant_2", "Plant_Flowers")).Cluster(20, 0.45f).Leaves(C("#b8ffe8")));
            AddRule(t, new ModelRule("Rochers", ModelCategory.Rock, 1.4f, 0.8f, 3f, N("Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5")).Leaves(C("#a8d0d0")).Replaces(PropKind.Rock));
            return t;
        }
    }
}
