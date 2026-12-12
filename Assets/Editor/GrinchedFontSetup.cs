using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace FontTools.Editor
{
    /// <summary>
    /// Tools > Cybercafe > Apply Grinched Font
    /// Makes every text in the game use the Grinched font:
    ///  - builds a Dynamic TMP font asset from GrinchedRegular.otf (fallback: LiberationSans SDF,
    ///    so missing symbols still render),
    ///  - makes it the TMP default font (texts created from code use it),
    ///  - swaps the font on every TMP text, UI Text and 3D TextMesh in all prefabs and scenes.
    /// Run it from the menu. Safe to run again.
    /// </summary>
    public static class GrinchedFontSetup
    {
        public const string SourceFontPath = "Assets/Text/grinched/GrinchedRegular.otf";
        private const string FontAssetPath = "Assets/Text/grinched/Grinched SDF.asset";
        private const string LiberationPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        /// <summary>Loads the Grinched legacy Font (for TextMesh / UI Text). Null if missing.</summary>
        public static Font LoadLegacyFont() => AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);

        [MenuItem("Tools/Apply Grinched Font")]
        public static void Apply()
        {
            var tmpFont = GetOrCreateFontAsset();
            var legacyFont = LoadLegacyFont();
            if (tmpFont == null || legacyFont == null) return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.LogWarning("[Font] Cancelled: open scenes were not saved.");
                return;
            }

            int changed = 0;

            // Prefabs
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/TextMesh Pro")) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int n = SwapFonts(root, tmpFont, legacyFont, false);
                    if (n > 0)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        changed += n;
                        Debug.Log($"[Font] {path}: {n} text(s)");
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            // Scenes
            var setup = EditorSceneManager.GetSceneManagerSetup();
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith("Assets/TextMesh Pro")) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var root in scene.GetRootGameObjects()) n += SwapFonts(root, tmpFont, legacyFont, true);
                if (n > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    changed += n;
                    Debug.Log($"[Font] {path}: {n} text(s)");
                }
            }
            if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);

            // Default font for texts made from code.
            var so = new SerializedObject(TMP_Settings.instance);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = tmpFont;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(TMP_Settings.instance);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Font] Grinched applied: {changed} text(s) changed, TMP default font is now Grinched SDF.", tmpFont);
        }

        private static TMP_FontAsset GetOrCreateFontAsset()
        {
            var font = LoadLegacyFont();
            if (font == null)
            {
                Debug.LogError($"[Font] {SourceFontPath} not found.");
                return null;
            }

            var g = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (g == null)
            {
                g = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, true);
                if (g == null)
                {
                    Debug.LogError("[Font] Could not create a font asset from " + SourceFontPath);
                    return null;
                }
                g.name = "Grinched SDF";
                AssetDatabase.CreateAsset(g, FontAssetPath);

                // Atlas texture and material must live inside the asset or they are lost on reload.
                var atlas = g.atlasTextures[0];
                atlas.name = "Grinched SDF Atlas";
                AssetDatabase.AddObjectToAsset(atlas, g);
                g.material.name = "Grinched SDF Material";
                AssetDatabase.AddObjectToAsset(g.material, g);
            }

            // Missing glyphs fall back to LiberationSans.
            var liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LiberationPath);
            if (g.fallbackFontAssetTable == null) g.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (liberation != null && !g.fallbackFontAssetTable.Contains(liberation))
                g.fallbackFontAssetTable.Add(liberation);

            EditorUtility.SetDirty(g);
            AssetDatabase.SaveAssets();
            return g;
        }

        private static int SwapFonts(GameObject root, TMP_FontAsset tmpFont, Font legacyFont, bool inScene)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.font == tmpFont) continue;
                t.font = tmpFont;
                t.fontSharedMaterial = tmpFont.material;
                MarkChanged(t, inScene);
                n++;
            }
            foreach (var t in root.GetComponentsInChildren<Text>(true))
            {
                if (t.font == legacyFont) continue;
                t.font = legacyFont;
                MarkChanged(t, inScene);
                n++;
            }
            foreach (var t in root.GetComponentsInChildren<TextMesh>(true))
            {
                if (t.font == legacyFont) continue;
                t.font = legacyFont;
                MarkChanged(t, inScene);
                var r = t.GetComponent<MeshRenderer>();
                if (r != null)
                {
                    r.sharedMaterial = legacyFont.material;
                    MarkChanged(r, inScene);
                }
                n++;
            }
            return n;
        }

        private static void MarkChanged(Object o, bool inScene)
        {
            EditorUtility.SetDirty(o);
            if (inScene && PrefabUtility.IsPartOfPrefabInstance(o))
                PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }
}
