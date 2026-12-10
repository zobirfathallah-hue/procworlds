using UnityEditor;
using UnityEngine;

namespace ProcWorlds.EditorTools
{
    /// <summary>
    /// Réglages d'import des modèles CC0 de Resources/Nature : pas d'animation, de caméra ni de lumière,
    /// matériaux créés depuis le FBX (leur nom sert à choisir texture et teinte), textures limitées à 512 px.
    /// </summary>
    public class NatureImporter : AssetPostprocessor
    {
        static bool IsNature(string path) => path.Replace('\\', '/').Contains("/ProcWorlds/Resources/Nature/");

        void OnPreprocessModel()
        {
            if (!IsNature(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.meshCompression = ModelImporterMeshCompression.Low;
            mi.importNormals = ModelImporterNormals.Import;
        }

        void OnPreprocessTexture()
        {
            if (!IsNature(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 512;
            ti.mipmapEnabled = true;
            ti.alphaIsTransparency = ti.DoesSourceTextureHaveAlpha();
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.sRGBTexture = true;
        }
    }
}
