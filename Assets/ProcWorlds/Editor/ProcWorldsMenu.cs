using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProcWorlds.EditorTools
{
    public static class ProcWorldsMenu
    {
        const string Root = "Assets/ProcWorlds";
        const string ThemeDir = Root + "/Themes";

        [MenuItem("ProcWorlds/1. Créer les 5 thèmes (assets modifiables)")]
        public static BiomeTheme[] CreateThemes()
        {
            if (!AssetDatabase.IsValidFolder(ThemeDir)) AssetDatabase.CreateFolder(Root, "Themes");
            var list = new List<BiomeTheme>();
            foreach (var t in ThemePresets.All())
            {
                string path = $"{ThemeDir}/{t.name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<BiomeTheme>(path);
                if (existing != null)
                {
                    list.Add(existing);
                    Object.DestroyImmediate(t);
                    continue;
                }
                AssetDatabase.CreateAsset(t, path);
                list.Add(t);
            }
            AssetDatabase.SaveAssets();
            return list.ToArray();
        }

        [MenuItem("ProcWorlds/2. Ouvrir / recréer la scène principale")]
        public static void CreateDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ProjectSetup.EnsureURP();
            ProjectSetup.EnsureScene(open: true);
            Debug.Log("[ProcWorlds] Scène prête : appuyez sur Play. Interface en haut à gauche, modes Orbite / Marche / Vol en haut à droite.");
        }

        [MenuItem("ProcWorlds/3. Générer dans l'éditeur (objet sélectionné)")]
        public static void GenerateInEditor()
        {
            var gen = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponent<StageGenerator>() : null;
            if (gen == null) gen = Object.FindFirstObjectByType<StageGenerator>();
            if (gen == null) { Debug.LogWarning("[ProcWorlds] Aucun StageGenerator dans la scène."); return; }
            gen.Generate();
        }
    }
}
