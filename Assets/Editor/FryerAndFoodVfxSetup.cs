using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Editor setup tool: Tools > Food > Rebuild Fryer Prefab & Setup Food VFX.
/// 1. Generates procedural particle textures and URP Particles/Unlit materials in Assets/3DModels/Materials/Particles/.
/// 2. Creates Assets/Prefeb/Food Prefab/VFX/OilDripVfx.prefab.
/// 3. Rebuilds Assets/Prefeb/Kitchen Tools Prefab/Fryer Prefab.prefab using frier.prefab as Model,
///    fitted Colliders, fitted Oil trigger/visual, and FryerVfx (splash, steam, boiling bubbles, drip ref).
/// 4. Adds BatteringPowderVfx to Assets/Prefeb/Kitchen Tools Prefab/Bowl Prefab.prefab.
/// Safe to run multiple times; preserves Fryer Prefab's GUID and existing validRecipes.
/// </summary>
public static class FryerAndFoodVfxSetup
{
    private const string FlagFile = "RunFoodVfxAndFryerSetup.flag";
    private const string RelinkChickenFlag = "RunRelinkChickenFoodData.flag";
    private const string HoldPosesAndBananasFlag = "RunHoldPosesAndBananas.flag";
    private const string FixSceneBananaKnifeFlag = "RunFixSceneBananaKnife.flag";
    private const string DiagOutputPath = "Temp/BananaKnifeDiag.txt";
    private static bool pendingRelinkAfterPlayMode;
    private static bool pendingHoldPosesAfterPlayMode;
    private static bool pendingFixSceneBananaKnifeAfterPlayMode;

    private const string ParticleFolder = "Assets/3DModels/Materials/Particles";
    private const string FlourTexPath = ParticleFolder + "/FlourPuffTex.png";
    private const string OilDropTexPath = ParticleFolder + "/OilDropTex.png";
    private const string OilBubbleTexPath = ParticleFolder + "/OilBubbleTex.png";

    private const string FlourMatPath = ParticleFolder + "/FlourPowder.mat";
    private const string OilDropMatPath = ParticleFolder + "/OilDroplet.mat";
    private const string OilBubbleMatPath = ParticleFolder + "/OilBubble.mat";

    private const string VfxPrefabFolder = "Assets/Prefeb/Food Prefab/VFX";
    private const string OilDripPrefabPath = VfxPrefabFolder + "/OilDripVfx.prefab";

    private const string FryerPrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Fryer Prefab.prefab";
    private const string FrierModelPrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/frier.prefab";
    private const string FrierFbxPath = "Assets/3DModels/Kitchen/frier.fbx";
    private const string FryerOilMatPath = "Assets/3DModels/Materials/FoodMaterials/FryerOilMaterial.mat";
    private const string CookChickenRecipePath = "Assets/Scripts/Food/Recipes/Cook Chicken.asset";
    private const string OvercookChickenRecipePath = "Assets/Scripts/Food/Recipes/Overcook Chicken.asset";

    private const string BowlPrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Bowl Prefab.prefab";

    private const float OrigFbxGlobalScale = 0.0027f;

    [InitializeOnLoadMethod]
    private static void AutoRun()
    {
        if (File.Exists(FlagFile))
        {
            File.Delete(FlagFile);
            Debug.Log("[FoodVfxSetup] Flag found, running setup after editor load...");
            EditorApplication.delayCall += RunAll;
        }

        if (File.Exists(RelinkChickenFlag))
        {
            File.Delete(RelinkChickenFlag);
            Debug.Log("[FoodVfxSetup] Chicken relink flag found, running after editor load...");
            EditorApplication.delayCall += RelinkChickenFoodDataOrDefer;
        }

        if (File.Exists(HoldPosesAndBananasFlag))
        {
            File.Delete(HoldPosesAndBananasFlag);
            Debug.Log("[FoodVfxSetup] Hold poses & banana knife flag found, running after editor load...");
            EditorApplication.delayCall += SetupHoldPosesAndBananasOrDefer;
        }

        if (File.Exists(FixSceneBananaKnifeFlag))
        {
            File.Delete(FixSceneBananaKnifeFlag);
            Debug.Log("[FoodVfxSetup] Fix scene banana & knife flag found, running after editor load...");
            EditorApplication.delayCall += FixOpenSceneBananaAndKnifeOrDefer;
        }
    }

    private static void FixOpenSceneBananaAndKnifeOrDefer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!pendingFixSceneBananaKnifeAfterPlayMode)
            {
                pendingFixSceneBananaKnifeAfterPlayMode = true;
                EditorApplication.playModeStateChanged += OnFixSceneBananaKnifePlayModeChanged;
                Debug.Log("[FoodVfxSetup] Play Mode is active; will inspect & fix open scene Banana/Knife when Play Mode stops.");
            }
            return;
        }

        FixOpenSceneBananaAndKnife();
    }

    private static void OnFixSceneBananaKnifePlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnFixSceneBananaKnifePlayModeChanged;
        pendingFixSceneBananaKnifeAfterPlayMode = false;
        EditorApplication.delayCall += FixOpenSceneBananaAndKnife;
    }

    [MenuItem("Tools/Food/Fix Open Scene Banana & Knife")]
    public static void FixOpenSceneBananaAndKnife()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FoodVfxSetup] Stop Play mode before running Fix Open Scene Banana & Knife.");
            return;
        }

        const string bananaDataPath = "Assets/Scripts/Food/Food Data/Banana.asset";
        const string openBananaDataPath = "Assets/Scripts/Food/Food Data/Open Banana.asset";
        const string cutBananaDataPath = "Assets/Scripts/Food/Food Data/Cut Banana.asset";
        const string openBananaRecipePath = "Assets/Scripts/Food/Recipes/Open Banana.asset";
        const string cutBananaRecipePath = "Assets/Scripts/Food/Recipes/Cut Banana.asset";
        const string openBananaPrefabPath = "Assets/Prefeb/Food Prefab/Open Banana Prefab.prefab";
        const string cutBananaPrefabPath = "Assets/Prefeb/Food Prefab/Cut Banana Prefab.prefab";
        const string knifePrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Knife Prefab.prefab";

        FoodData bananaData = AssetDatabase.LoadAssetAtPath<FoodData>(bananaDataPath);
        FoodData openBananaData = AssetDatabase.LoadAssetAtPath<FoodData>(openBananaDataPath);
        FoodData cutBananaData = AssetDatabase.LoadAssetAtPath<FoodData>(cutBananaDataPath);
        RecipeData openBananaRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>(openBananaRecipePath);
        RecipeData cutBananaRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>(cutBananaRecipePath);
        GameObject openBananaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(openBananaPrefabPath);
        GameObject cutBananaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(cutBananaPrefabPath);
        GameObject knifePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(knifePrefabPath);

        int interactablesLayer = LayerMask.NameToLayer("Interactables");
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"=== Banana & Knife Diagnostic ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) ===");
        sb.AppendLine($"InteractablesLayer={interactablesLayer}");

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            sb.AppendLine($"LoadedScene[{i}]: name='{s.name}', path='{s.path}', isLoaded={s.isLoaded}, isDirty={s.isDirty}");
        }

        KnifeScript[] sceneKnives = UnityEngine.Object.FindObjectsByType<KnifeScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<FoodScript> sceneBananas = FindSceneBananaFoods();

        sb.AppendLine("--- BEFORE Assets ---");
        AppendAssetSummary(sb, bananaData, openBananaData, cutBananaData, openBananaRecipe, cutBananaRecipe, openBananaPrefab, cutBananaPrefab, knifePrefab);

        sb.AppendLine("--- BEFORE Scene State ---");
        AppendSceneState(sb, sceneKnives, sceneBananas);

        bool assetsDirty = false;
        assetsDirty |= EnsureFoodDataPrefab(openBananaData, openBananaPrefab, sb);
        assetsDirty |= EnsureFoodDataPrefab(cutBananaData, cutBananaPrefab, sb);
        assetsDirty |= EnsureRecipeLinks(openBananaRecipe, bananaData, openBananaData, 1, sb);
        assetsDirty |= EnsureRecipeLinks(cutBananaRecipe, openBananaData, cutBananaData, 3, sb);

        if (openBananaPrefab != null && openBananaData != null)
        {
            EnsurePrefabFoodSetup(openBananaPrefabPath, openBananaData, interactablesLayer, sb);
        }

        if (cutBananaPrefab != null && cutBananaData != null)
        {
            EnsurePrefabFoodSetup(cutBananaPrefabPath, cutBananaData, interactablesLayer, sb);
        }

        // Preserve user's HoldPose/Transform tweaks on Knife Prefab — only ensure cutRecipes, tag, and layer
        EnsureKnifePrefabRecipesOnly(knifePrefabPath, openBananaRecipe, cutBananaRecipe, interactablesLayer, sb);

        int sceneChanges = 0;
        foreach (KnifeScript knife in sceneKnives)
        {
            if (knife == null) continue;
            if (FixSceneKnife(knife, openBananaRecipe, cutBananaRecipe, interactablesLayer, sb))
            {
                sceneChanges++;
            }
        }

        foreach (FoodScript food in sceneBananas)
        {
            if (food == null) continue;
            bool isOpenBanana = (openBananaPrefab != null && PrefabUtility.GetCorrespondingObjectFromSource(food.gameObject) == openBananaPrefab) ||
                                food.name.IndexOf("Open Banana", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                (food.foodData != null && food.foodData == openBananaData);
            if (!isOpenBanana || openBananaData == null) continue;

            if (FixSceneOpenBanana(food, openBananaData, interactablesLayer, sb))
            {
                sceneChanges++;
            }
        }

        AssetDatabase.SaveAssets();

        sceneKnives = UnityEngine.Object.FindObjectsByType<KnifeScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        sceneBananas = FindSceneBananaFoods();

        sb.AppendLine("--- AFTER Assets ---");
        AppendAssetSummary(sb, bananaData, openBananaData, cutBananaData, openBananaRecipe, cutBananaRecipe, openBananaPrefab, cutBananaPrefab, knifePrefab);

        sb.AppendLine("--- AFTER Scene State ---");
        AppendSceneState(sb, sceneKnives, sceneBananas);
        sb.AppendLine($"Summary: sceneChanges={sceneChanges}");

        try
        {
            string dir = Path.GetDirectoryName(DiagOutputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(DiagOutputPath, sb.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[FoodVfxSetup] Could not write diagnostic file: " + ex.Message);
        }

        Debug.Log($"[FoodVfxSetup] Banana & Knife check complete (sceneChanges={sceneChanges}). Report saved to {DiagOutputPath}.");
    }

    private static List<FoodScript> FindSceneBananaFoods()
    {
        List<FoodScript> list = new List<FoodScript>();
        foreach (FoodScript fs in UnityEngine.Object.FindObjectsByType<FoodScript>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (fs == null) continue;
            bool matchName = fs.name.IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0;
            bool matchData = fs.foodData != null && fs.foodData.name.IndexOf("Banana", StringComparison.OrdinalIgnoreCase) >= 0;
            if (matchName || matchData) list.Add(fs);
        }
        return list;
    }

    private static bool EnsureFoodDataPrefab(FoodData data, GameObject expectedPrefab, StringBuilder sb)
    {
        if (data == null || expectedPrefab == null || data.prefab == expectedPrefab) return false;
        data.prefab = expectedPrefab;
        EditorUtility.SetDirty(data);
        sb.AppendLine($"FIX: Set {data.name}.prefab -> {expectedPrefab.name}");
        return true;
    }

    private static bool EnsureRecipeLinks(RecipeData recipe, FoodData expectedInput, FoodData expectedOutput, int minCount, StringBuilder sb)
    {
        if (recipe == null) return false;
        bool changed = false;
        if (expectedInput != null && recipe.inputFood != expectedInput)
        {
            recipe.inputFood = expectedInput;
            changed = true;
            sb.AppendLine($"FIX: Set Recipe '{recipe.name}'.inputFood -> {expectedInput.name}");
        }
        if (expectedOutput != null && recipe.outputFood != expectedOutput)
        {
            recipe.outputFood = expectedOutput;
            changed = true;
            sb.AppendLine($"FIX: Set Recipe '{recipe.name}'.outputFood -> {expectedOutput.name}");
        }
        if (recipe.outputCount < minCount)
        {
            recipe.outputCount = minCount;
            changed = true;
            sb.AppendLine($"FIX: Set Recipe '{recipe.name}'.outputCount -> {minCount}");
        }
        if (changed) EditorUtility.SetDirty(recipe);
        return changed;
    }

    private static void EnsurePrefabFoodSetup(string prefabPath, FoodData expectedData, int interactablesLayer, StringBuilder sb)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return;
        try
        {
            bool changed = false;
            if (root.tag != "Food")
            {
                root.tag = "Food";
                changed = true;
                sb.AppendLine($"FIX: Set prefab '{root.name}' tag -> Food");
            }
            if (interactablesLayer >= 0 && root.layer != interactablesLayer)
            {
                root.layer = interactablesLayer;
                changed = true;
                sb.AppendLine($"FIX: Set prefab '{root.name}' layer -> {interactablesLayer}");
            }
            FoodScript fs = root.GetComponent<FoodScript>();
            if (fs != null && fs.foodData != expectedData)
            {
                fs.foodData = expectedData;
                EditorUtility.SetDirty(fs);
                changed = true;
                sb.AppendLine($"FIX: Set prefab '{root.name}' foodData -> {expectedData.name}");
            }
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void EnsureKnifePrefabRecipesOnly(string knifePrefabPath, RecipeData openBananaRecipe, RecipeData cutBananaRecipe, int interactablesLayer, StringBuilder sb)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(knifePrefabPath);
        if (root == null) return;
        try
        {
            bool changed = false;
            if (root.tag != "Tool")
            {
                root.tag = "Tool";
                changed = true;
                sb.AppendLine("FIX: Set Knife Prefab tag -> Tool");
            }
            if (interactablesLayer >= 0 && root.layer != interactablesLayer)
            {
                root.layer = interactablesLayer;
                changed = true;
                sb.AppendLine($"FIX: Set Knife Prefab layer -> {interactablesLayer}");
            }

            KnifeScript knife = root.GetComponent<KnifeScript>();
            if (knife != null && EnsureKnifeHasBananaRecipes(knife, openBananaRecipe, cutBananaRecipe))
            {
                EditorUtility.SetDirty(knife);
                changed = true;
                sb.AppendLine("FIX: Updated Knife Prefab asset cutRecipes");
            }

            if (changed) PrefabUtility.SaveAsPrefabAsset(root, knifePrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool FixSceneKnife(KnifeScript knife, RecipeData openBananaRecipe, RecipeData cutBananaRecipe, int interactablesLayer, StringBuilder sb)
    {
        bool changed = false;

        if (PrefabUtility.IsPartOfPrefabInstance(knife) && HasCutRecipesOverride(knife))
        {
            SerializedObject so = new SerializedObject(knife);
            SerializedProperty cutRecipesProp = so.FindProperty("cutRecipes");
            if (cutRecipesProp != null)
            {
                PrefabUtility.RevertPropertyOverride(cutRecipesProp, InteractionMode.AutomatedAction);
                so.Update();
                changed = true;
                sb.AppendLine($"FIX: Reverted scene Prefab Override on '{knife.name}'.cutRecipes");
            }
        }

        if (EnsureKnifeHasBananaRecipes(knife, openBananaRecipe, cutBananaRecipe))
        {
            EditorUtility.SetDirty(knife);
            changed = true;
            sb.AppendLine($"FIX: Updated scene '{knife.name}'.cutRecipes directly");
        }

        if (knife.gameObject.tag != "Tool")
        {
            knife.gameObject.tag = "Tool";
            EditorUtility.SetDirty(knife.gameObject);
            changed = true;
            sb.AppendLine($"FIX: Set scene '{knife.name}' tag -> Tool");
        }

        if (interactablesLayer >= 0 && knife.gameObject.layer != interactablesLayer)
        {
            knife.gameObject.layer = interactablesLayer;
            EditorUtility.SetDirty(knife.gameObject);
            changed = true;
            sb.AppendLine($"FIX: Set scene '{knife.name}' layer -> {interactablesLayer}");
        }

        if (changed && knife.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(knife.gameObject.scene);
        }

        return changed;
    }

    private static bool FixSceneOpenBanana(FoodScript food, FoodData openBananaData, int interactablesLayer, StringBuilder sb)
    {
        bool changed = false;

        if (food.foodData != openBananaData)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(food))
            {
                SerializedObject so = new SerializedObject(food);
                SerializedProperty dataProp = so.FindProperty("foodData");
                if (dataProp != null && dataProp.prefabOverride)
                {
                    PrefabUtility.RevertPropertyOverride(dataProp, InteractionMode.AutomatedAction);
                    so.Update();
                    changed = true;
                    sb.AppendLine($"FIX: Reverted scene Prefab Override on '{food.name}'.foodData");
                }
            }

            if (food.foodData != openBananaData)
            {
                food.foodData = openBananaData;
                EditorUtility.SetDirty(food);
                changed = true;
                sb.AppendLine($"FIX: Set scene '{food.name}'.foodData -> {openBananaData.name}");
            }
        }

        if (food.gameObject.tag != "Food")
        {
            food.gameObject.tag = "Food";
            EditorUtility.SetDirty(food.gameObject);
            changed = true;
            sb.AppendLine($"FIX: Set scene '{food.name}' tag -> Food");
        }

        if (interactablesLayer >= 0 && food.gameObject.layer != interactablesLayer)
        {
            food.gameObject.layer = interactablesLayer;
            EditorUtility.SetDirty(food.gameObject);
            changed = true;
            sb.AppendLine($"FIX: Set scene '{food.name}' layer -> {interactablesLayer}");
        }

        if (changed && food.gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(food.gameObject.scene);
        }

        return changed;
    }

    private static bool EnsureKnifeHasBananaRecipes(KnifeScript knife, RecipeData openBananaRecipe, RecipeData cutBananaRecipe)
    {
        List<RecipeData> desired = new List<RecipeData>();
        if (openBananaRecipe != null) desired.Add(openBananaRecipe);
        if (cutBananaRecipe != null && !desired.Contains(cutBananaRecipe)) desired.Add(cutBananaRecipe);

        bool hadNullOrDiff = knife.cutRecipes == null;
        if (knife.cutRecipes != null)
        {
            foreach (RecipeData r in knife.cutRecipes)
            {
                if (r == null) { hadNullOrDiff = true; continue; }
                if (!desired.Contains(r)) desired.Add(r);
            }
        }

        if (!hadNullOrDiff && knife.cutRecipes.Length == desired.Count)
        {
            bool identical = true;
            for (int i = 0; i < desired.Count; i++)
            {
                if (knife.cutRecipes[i] != desired[i]) { identical = false; break; }
            }
            if (identical) return false;
        }

        knife.cutRecipes = desired.ToArray();
        return true;
    }

    private static bool HasCutRecipesOverride(KnifeScript knife)
    {
        if (knife == null || !PrefabUtility.IsPartOfPrefabInstance(knife)) return false;

        PropertyModification[] mods = PrefabUtility.GetPropertyModifications(knife);
        if (mods != null)
        {
            foreach (PropertyModification m in mods)
            {
                if (m.propertyPath != null && m.propertyPath.StartsWith("cutRecipes", StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        SerializedObject so = new SerializedObject(knife);
        SerializedProperty prop = so.FindProperty("cutRecipes");
        return prop != null && prop.prefabOverride;
    }

    private static void AppendAssetSummary(
        StringBuilder sb,
        FoodData bananaData,
        FoodData openBananaData,
        FoodData cutBananaData,
        RecipeData openBananaRecipe,
        RecipeData cutBananaRecipe,
        GameObject openBananaPrefab,
        GameObject cutBananaPrefab,
        GameObject knifePrefab)
    {
        sb.AppendLine($"FoodData.Banana={(bananaData ? bananaData.name : "NULL")} prefab={(bananaData && bananaData.prefab ? bananaData.prefab.name : "NULL")}");
        sb.AppendLine($"FoodData.OpenBanana={(openBananaData ? openBananaData.name : "NULL")} prefab={(openBananaData && openBananaData.prefab ? openBananaData.prefab.name : "NULL")}");
        sb.AppendLine($"FoodData.CutBanana={(cutBananaData ? cutBananaData.name : "NULL")} prefab={(cutBananaData && cutBananaData.prefab ? cutBananaData.prefab.name : "NULL")}");

        sb.AppendLine($"Recipe.OpenBanana: in={(openBananaRecipe && openBananaRecipe.inputFood ? openBananaRecipe.inputFood.name : "NULL")} -> out={(openBananaRecipe && openBananaRecipe.outputFood ? openBananaRecipe.outputFood.name : "NULL")} (outPrefab={(openBananaRecipe && openBananaRecipe.outputFood && openBananaRecipe.outputFood.prefab ? openBananaRecipe.outputFood.prefab.name : "NULL")}, count={(openBananaRecipe ? openBananaRecipe.outputCount : 0)})");
        sb.AppendLine($"Recipe.CutBanana: in={(cutBananaRecipe && cutBananaRecipe.inputFood ? cutBananaRecipe.inputFood.name : "NULL")} -> out={(cutBananaRecipe && cutBananaRecipe.outputFood ? cutBananaRecipe.outputFood.name : "NULL")} (outPrefab={(cutBananaRecipe && cutBananaRecipe.outputFood && cutBananaRecipe.outputFood.prefab ? cutBananaRecipe.outputFood.prefab.name : "NULL")}, count={(cutBananaRecipe ? cutBananaRecipe.outputCount : 0)})");

        AppendPrefabFoodInfo(sb, "OpenBananaPrefab", openBananaPrefab);
        AppendPrefabFoodInfo(sb, "CutBananaPrefab", cutBananaPrefab);

        if (knifePrefab != null)
        {
            KnifeScript ks = knifePrefab.GetComponent<KnifeScript>();
            HoldPose hp = knifePrefab.GetComponent<HoldPose>();
            sb.AppendLine($"KnifePrefab: tag='{knifePrefab.tag}', layer={knifePrefab.layer} ({LayerMask.LayerToName(knifePrefab.layer)}), recipes={FormatRecipes(ks != null ? ks.cutRecipes : null)}, holdPos={(hp ? hp.localPosition.ToString() : "NONE")}");
        }
    }

    private static void AppendPrefabFoodInfo(StringBuilder sb, string label, GameObject prefab)
    {
        if (prefab == null) { sb.AppendLine($"{label}: NULL"); return; }
        FoodScript fs = prefab.GetComponent<FoodScript>();
        Collider[] cols = prefab.GetComponentsInChildren<Collider>(true);
        sb.AppendLine($"{label}: name='{prefab.name}', tag='{prefab.tag}', layer={prefab.layer} ({LayerMask.LayerToName(prefab.layer)}), foodData={(fs && fs.foodData ? fs.foodData.name : "NULL")}, canRuin={(fs ? fs.canRuinOnFloor.ToString() : "?")}, colliders={cols.Length}");
    }

    private static void AppendSceneState(StringBuilder sb, KnifeScript[] knives, List<FoodScript> bananas)
    {
        sb.AppendLine($"SceneKnives={knives.Length}");
        foreach (KnifeScript k in knives)
        {
            if (k == null) continue;
            bool propOverride = HasCutRecipesOverride(k);
            HoldPose hp = k.GetComponent<HoldPose>();
            sb.AppendLine($"  Knife '{k.name}' scene='{k.gameObject.scene.path}' active={k.gameObject.activeInHierarchy} tag='{k.tag}' layer={k.gameObject.layer} ({LayerMask.LayerToName(k.gameObject.layer)}) isPrefabInst={PrefabUtility.IsPartOfPrefabInstance(k)} cutRecipesOverride={propOverride} recipes={FormatRecipes(k.cutRecipes)} holdPos={(hp ? hp.localPosition.ToString() : "NONE")}");
        }

        sb.AppendLine($"SceneBananas={bananas.Count}");
        foreach (FoodScript b in bananas)
        {
            if (b == null) continue;
            Collider[] cols = b.GetComponentsInChildren<Collider>(true);
            string colDesc = cols.Length > 0 ? $"enabled={cols[0].enabled},trigger={cols[0].isTrigger},objLayer={cols[0].gameObject.layer},objTag='{cols[0].gameObject.tag}'" : "NO_COLLIDER";
            string canCutResults = "";
            foreach (KnifeScript k in knives)
            {
                if (k == null) continue;
                bool canCut = false;
                string err = "";
                try { canCut = k.CanCut(b.gameObject); }
                catch (Exception ex) { err = ex.GetType().Name; }
                canCutResults += $" [{k.name}:{(string.IsNullOrEmpty(err) ? canCut.ToString() : err)}]";
            }
            sb.AppendLine($"  Food '{b.name}' scene='{b.gameObject.scene.path}' active={b.gameObject.activeInHierarchy} tag='{b.tag}' layer={b.gameObject.layer} ({LayerMask.LayerToName(b.gameObject.layer)}) foodData={(b.foodData ? b.foodData.name : "NULL")} canRuin={b.canRuinOnFloor} colCount={cols.Length} ({colDesc}) pos={b.transform.position} CanCut=>{canCutResults}");
        }
    }

    private static string FormatRecipes(RecipeData[] recipes)
    {
        if (recipes == null) return "NULL";
        string[] parts = new string[recipes.Length];
        for (int i = 0; i < recipes.Length; i++)
        {
            RecipeData r = recipes[i];
            if (r == null) parts[i] = "NULL";
            else parts[i] = $"{r.name}({(r.inputFood ? r.inputFood.name : "null")}->{(r.outputFood ? r.outputFood.name : "null")})";
        }
        return "[" + string.Join(", ", parts) + "]";
    }

    private static void SetupHoldPosesAndBananasOrDefer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!pendingHoldPosesAfterPlayMode)
            {
                pendingHoldPosesAfterPlayMode = true;
                EditorApplication.playModeStateChanged += OnHoldPosesPlayModeChanged;
                Debug.Log("[FoodVfxSetup] Play Mode is active; will setup HoldPoses & banana recipes automatically when Play Mode stops.");
            }
            return;
        }

        SetupHoldPosesAndBananas();
    }

    private static void OnHoldPosesPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnHoldPosesPlayModeChanged;
        pendingHoldPosesAfterPlayMode = false;
        EditorApplication.delayCall += SetupHoldPosesAndBananas;
    }

    [MenuItem("Tools/Food/Setup Hold Poses & Fix Banana Knife")]
    public static void SetupHoldPosesAndBananas()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FoodVfxSetup] Stop Play mode before running Setup Hold Poses & Fix Banana Knife.");
            return;
        }

        FixBananaKnifeRecipes();
        SetupKnifeHoldPoseAndRecipes();
        SetupChickenHoldPose();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FoodVfxSetup] Hold poses (Knife & Chicken) and Banana knife recipes updated!");
    }

    private static void RelinkChickenFoodDataOrDefer()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (!pendingRelinkAfterPlayMode)
            {
                pendingRelinkAfterPlayMode = true;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                Debug.Log("[FoodVfxSetup] Play Mode is active; will relink Chicken FoodData prefabs automatically when Play Mode stops.");
            }
            return;
        }

        RelinkChickenFoodData();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        pendingRelinkAfterPlayMode = false;
        EditorApplication.delayCall += RelinkChickenFoodData;
    }

    [MenuItem("Tools/Food/Relink Chicken FoodData Prefabs")]
    public static void RelinkChickenFoodData()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FoodVfxSetup] Stop Play mode before relinking Chicken FoodData prefabs.");
            return;
        }

        (string dataPath, string prefabPath)[] mappings =
        {
            ("Assets/Scripts/Food/Food Data/Raw Chicken Drumstick.asset", "Assets/Prefeb/Food Prefab/Raw Chicken Drumstick Prefab 1.prefab"),
            ("Assets/Scripts/Food/Food Data/Battered Chicken.asset",      "Assets/Prefeb/Food Prefab/Battered Chicken Drumstick Prefab.prefab"),
            ("Assets/Scripts/Food/Food Data/Cooked Chicken.asset",        "Assets/Prefeb/Food Prefab/Chicken Drumstick Prefab.prefab"),
            ("Assets/Scripts/Food/Food Data/Overcooked Chicken.asset",    "Assets/Prefeb/Food Prefab/Burnt Chicken Drumstick Prefab.prefab"),
        };

        int updated = 0;
        foreach (var entry in mappings)
        {
            FoodData data = AssetDatabase.LoadAssetAtPath<FoodData>(entry.dataPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.prefabPath);

            if (data == null)
            {
                Debug.LogError("[FoodVfxSetup] FoodData not found: " + entry.dataPath);
                continue;
            }
            if (prefab == null)
            {
                Debug.LogError("[FoodVfxSetup] Prefab not found: " + entry.prefabPath);
                continue;
            }

            if (data.prefab != prefab)
            {
                data.prefab = prefab;
                EditorUtility.SetDirty(data);
                updated++;
                Debug.Log($"[FoodVfxSetup] Relinked {data.name}.prefab -> {prefab.name}", data);
            }
        }

        if (updated > 0)
        {
            AssetDatabase.SaveAssets();
        }
        Debug.Log($"[FoodVfxSetup] Chicken FoodData relink check complete ({updated} updated).");
    }

    [MenuItem("Tools/Food/Rebuild Fryer Prefab & Setup Food VFX")]
    public static void RunAll()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[FoodVfxSetup] Stop Play mode before running setup.");
            return;
        }

        EnsureFolder(ParticleFolder);
        EnsureFolder(VfxPrefabFolder);

        Texture2D flourTex = EnsureTexture(FlourTexPath, CreateFlourPuffTexture);
        Texture2D oilDropTex = EnsureTexture(OilDropTexPath, CreateOilDropTexture);
        Texture2D oilBubbleTex = EnsureTexture(OilBubbleTexPath, CreateOilBubbleTexture);

        Material flourMat = EnsureParticleMaterial(FlourMatPath, "FlourPowder", flourTex);
        Material oilDropMat = EnsureParticleMaterial(OilDropMatPath, "OilDroplet", oilDropTex);
        Material oilBubbleMat = EnsureParticleMaterial(OilBubbleMatPath, "OilBubble", oilBubbleTex);

        ParticleSystem oilDripPrefab = CreateOrUpdateOilDripPrefab(oilDropMat);
        RebuildFryerPrefab(flourMat, oilDropMat, oilBubbleMat, oilDripPrefab);
        UpdateBowlPrefab(flourMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[FoodVfxSetup] Complete! Fryer Prefab rebuilt with frier.prefab + VFX, and Bowl Prefab updated with BatteringPowderVfx.");
    }

    // ---------- 1. Procedural Particle Textures & Materials ----------

    private static Texture2D EnsureTexture(string path, Func<Texture2D> generator)
    {
        bool created = !File.Exists(path);
        Texture2D generated = generator();
        byte[] png = generated.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(generated);
        File.WriteAllBytes(path, png);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (created) Debug.Log("[FoodVfxSetup] Created texture: " + path, tex);
        return tex;
    }

    private static Texture2D CreateFlourPuffTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);

                float noise = Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.4f);
                float radial = Mathf.Clamp01(1f - dist);
                float alpha = Mathf.Pow(radial, 1.6f) * Mathf.Lerp(0.65f, 1.1f, noise);
                alpha = Mathf.Clamp01(alpha);

                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateOilDropTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = Mathf.SmoothStep(1f, 0.55f, dist);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Texture2D CreateOilBubbleTexture()
    {
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - half) / half;
                float ny = (y - half) / half;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);

                float outerFade = Mathf.SmoothStep(0.98f, 0.78f, dist);
                float rim = Mathf.SmoothStep(0.35f, 0.78f, dist) * outerFade;

                // Small specular highlight near top-left
                float hx = nx + 0.28f;
                float hy = ny - 0.28f;
                float highlight = Mathf.SmoothStep(0.32f, 0.05f, Mathf.Sqrt(hx * hx + hy * hy));

                float alpha = Mathf.Clamp01(outerFade * 0.25f + rim * 0.65f + highlight * 0.85f);
                float bright = Mathf.Clamp01(0.88f + highlight * 0.12f);
                tex.SetPixel(x, y, new Color(bright, bright, bright, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    private static Material EnsureParticleMaterial(string path, string matName, Texture2D tex)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            mat = new Material(shader) { name = matName };
        }

        if (tex != null) mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f); // Transparent
        mat.SetFloat("_Blend", 0f);   // Alpha
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- 2. OilDripVfx Prefab ----------

    private static ParticleSystem CreateOrUpdateOilDripPrefab(Material oilDropMat)
    {
        GameObject root = new GameObject("OilDripVfx");
        try
        {
            int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreLayer >= 0) root.layer = ignoreLayer;

            ParticleSystem ps = root.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.036f);
            main.startColor = new Color(0.95f, 0.70f, 0.18f, 0.92f);
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(OilFadeGradient(0.95f));

            ParticleSystem.CollisionModule collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.dampen = 0.85f;
            collision.bounce = 0.05f;
            collision.lifetimeLoss = 0.9f;
            collision.radiusScale = 0.35f;
            collision.collidesWith = Physics.AllLayers & ~(1 << LayerMask.NameToLayer("Ignore Raycast"));

            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.03f;
            r.lengthScale = 1.15f;
            r.sharedMaterial = oilDropMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            PrefabUtility.SaveAsPrefabAsset(root, OilDripPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }

        GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(OilDripPrefabPath);
        return saved != null ? saved.GetComponent<ParticleSystem>() : null;
    }

    // ---------- 3. Rebuild Fryer Prefab ----------

    private static void RebuildFryerPrefab(Material flourMat, Material oilDropMat, Material oilBubbleMat, ParticleSystem oilDripPrefab)
    {
        GameObject frierModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FrierModelPrefabPath);
        if (frierModelPrefab == null)
        {
            Debug.LogError("[FoodVfxSetup] Missing frier model prefab at: " + FrierModelPrefabPath);
            return;
        }

        RecipeData[] preservedRecipes = ReadExistingFryerRecipes();
        Material fryerOilMat = AssetDatabase.LoadAssetAtPath<Material>(FryerOilMatPath);

        int wallsLayer = LayerMask.NameToLayer("Walls");
        int ignoreRayLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (wallsLayer < 0) wallsLayer = 0;
        if (ignoreRayLayer < 0) ignoreRayLayer = 2;

        GameObject root = new GameObject("Fryer Prefab");
        try
        {
            root.tag = "Machineries";
            root.layer = wallsLayer;

            // 1. Model child (from frier.prefab)
            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(frierModelPrefab, root.transform);
            modelInst.name = "Model";
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            foreach (Collider c in modelInst.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(c);
            }

            ModelImporter fbxImporter = AssetImporter.GetAtPath(FrierFbxPath) as ModelImporter;
            float currentGlobalScale = fbxImporter != null ? fbxImporter.globalScale : 0.4f;
            Vector3 s = modelInst.transform.localScale * (currentGlobalScale / OrigFbxGlobalScale);

            Bounds modelBounds = ComputeLocalBounds(root.transform, modelInst.transform);
            Debug.Log($"[FoodVfxSetup] frier.prefab local bounds: center={modelBounds.center}, size={modelBounds.size}, scaleFromNov25={s}");

            // 2. Colliders child
            GameObject collidersGo = new GameObject("Colliders");
            collidersGo.transform.SetParent(root.transform, false);
            collidersGo.layer = wallsLayer;
            collidersGo.tag = "Untagged";

            // Exact 1:1 scale of the Nov-25 Fryer Prefab colliders relative to frier.fbx (globalScale 0.0027 -> current)
            AddScaledCollider(collidersGo.transform, "Base",      new Vector3( 0.0159f, -0.5864f,  0.0224f), new Vector3(2.5438569f, 1.7456079f,  2.3192368f),  Vector3.zero,                                         Vector3.one,                                      s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "Back",      new Vector3(-0.9307f,  0.8091f,  0.0019f), new Vector3(0.7002f,    0.30345145f, 2.5095115f),  new Vector3(0f, -0.886599f, 0f),                      new Vector3(1f, 2.773199f, 1f),                   s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "BackBoard", new Vector3(-1.3669f,  1.0722f, -0.0028f), new Vector3(0.1560922f, 0.82907754f, 2.5090477f),  Vector3.zero,                                         Vector3.one,                                      s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "Center",    new Vector3( 0.09f,    0.6239f,  0f),      new Vector3(1.3304f,    0.68549746f, 0.22066095f), new Vector3(-0.009473841f, -0.00517745f, -0.019357279f), new Vector3(1.04302f, 1.0247983f, 1.1633848f),    s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "Left",      new Vector3( 0.09f,    0.6239f, -1.146f),  new Vector3(1.3304f,    0.68549746f, 0.22066095f), new Vector3(0f, 0.0124094635f, 0f),                   new Vector3(1f, 1.0599722f, 1f),                  s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "Right",     new Vector3( 0.0904f,  0.6239f,  1.147f),  new Vector3(1.3304f,    0.68549746f, 0.22066095f), new Vector3(0f, -0.0062726405f, 0f),                  new Vector3(1f, 1.1008255f, 1f),                  s, wallsLayer);
            AddScaledCollider(collidersGo.transform, "Front",     new Vector3( 0.827f,   0.563f,  -0.003f),  new Vector3(0.1560922f, 0.82907754f, 2.5090477f),  Vector3.zero,                                         Vector3.one,                                      s, wallsLayer);

            // 3. Oil trigger & visual child (snugly fitted inside vat walls)
            Vector3 oilCenter = Vector3.Scale(new Vector3(0.085f, 0.54f, 0f), s);
            Vector3 oilSize = Vector3.Scale(new Vector3(1.31f, 0.52f, 2.06f), s);

            GameObject oilGo = new GameObject("Oil");
            oilGo.transform.SetParent(root.transform, false);
            oilGo.transform.localPosition = oilCenter;
            oilGo.transform.localScale = oilSize;
            oilGo.layer = ignoreRayLayer;
            oilGo.tag = "Machineries";

            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh cubeMesh = tempCube.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(tempCube);

            oilGo.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
            MeshRenderer oilMr = oilGo.AddComponent<MeshRenderer>();
            if (fryerOilMat != null) oilMr.sharedMaterial = fryerOilMat;

            BoxCollider oilBox = oilGo.AddComponent<BoxCollider>();
            oilBox.isTrigger = true;
            oilBox.center = Vector3.zero;
            oilBox.size = Vector3.one;

            FryerScript fryerScript = oilGo.AddComponent<FryerScript>();
            SerializedObject fryerSo = new SerializedObject(fryerScript);
            SerializedProperty recipesProp = fryerSo.FindProperty("validRecipes");
            recipesProp.arraySize = preservedRecipes.Length;
            for (int i = 0; i < preservedRecipes.Length; i++)
            {
                recipesProp.GetArrayElementAtIndex(i).objectReferenceValue = preservedRecipes[i];
            }
            fryerSo.FindProperty("displayName").stringValue = "Fryer";
            fryerSo.FindProperty("oilVisual").objectReferenceValue = oilMr;
            fryerSo.ApplyModifiedPropertiesWithoutUndo();

            // 4. VFX child
            GameObject vfxRoot = new GameObject("VFX");
            vfxRoot.transform.SetParent(root.transform, false);
            vfxRoot.layer = ignoreRayLayer;

            float avgScale = (oilSize.x + oilSize.z) * 0.5f;
            ParticleSystem splashPs = CreateOilSplashSystem(vfxRoot.transform, oilDropMat, ignoreRayLayer, avgScale);
            ParticleSystem splashSteamPs = CreateOilSplashSteamSystem(vfxRoot.transform, flourMat, ignoreRayLayer, avgScale);

            Vector3 leftBubbleCenter = Vector3.Scale(new Vector3(0.085f, 0.805f, -0.575f), s);
            Vector3 rightBubbleCenter = Vector3.Scale(new Vector3(0.085f, 0.805f, 0.575f), s);
            Vector3 bubbleBoxSize = Vector3.Scale(new Vector3(1.18f, 0.01f, 0.84f), s);

            ParticleSystem bubblesLeft = CreateBoilingBubblesSystem(vfxRoot.transform, "BoilingBubblesLeft", leftBubbleCenter, bubbleBoxSize, oilBubbleMat, ignoreRayLayer);
            ParticleSystem bubblesRight = CreateBoilingBubblesSystem(vfxRoot.transform, "BoilingBubblesRight", rightBubbleCenter, bubbleBoxSize, oilBubbleMat, ignoreRayLayer);

            FryerVfx fryerVfx = vfxRoot.AddComponent<FryerVfx>();
            SerializedObject vfxSo = new SerializedObject(fryerVfx);
            vfxSo.FindProperty("fryer").objectReferenceValue = fryerScript;
            vfxSo.FindProperty("oilSplashParticles").objectReferenceValue = splashPs;
            vfxSo.FindProperty("oilSplashSteamParticles").objectReferenceValue = splashSteamPs;
            SerializedProperty bubblesProp = vfxSo.FindProperty("boilingBubbleSystems");
            bubblesProp.arraySize = 2;
            bubblesProp.GetArrayElementAtIndex(0).objectReferenceValue = bubblesLeft;
            bubblesProp.GetArrayElementAtIndex(1).objectReferenceValue = bubblesRight;
            vfxSo.FindProperty("oilDripPrefab").objectReferenceValue = oilDripPrefab;
            vfxSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, FryerPrefabPath);
            Debug.Log("[FoodVfxSetup] Saved rebuilt Fryer Prefab at: " + FryerPrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static RecipeData[] ReadExistingFryerRecipes()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(FryerPrefabPath);
        if (existing != null)
        {
            FryerScript fs = existing.GetComponentInChildren<FryerScript>(true);
            if (fs != null && fs.validRecipes != null && fs.validRecipes.Length > 0)
            {
                return fs.validRecipes;
            }
        }

        List<RecipeData> fallback = new List<RecipeData>();
        RecipeData cookChicken = AssetDatabase.LoadAssetAtPath<RecipeData>(CookChickenRecipePath);
        RecipeData overcookChicken = AssetDatabase.LoadAssetAtPath<RecipeData>(OvercookChickenRecipePath);
        if (cookChicken != null) fallback.Add(cookChicken);
        if (overcookChicken != null) fallback.Add(overcookChicken);
        return fallback.ToArray();
    }

    private static Bounds ComputeLocalBounds(Transform root, Transform target)
    {
        MeshFilter[] filters = target.GetComponentsInChildren<MeshFilter>(true);
        Bounds bounds = default;
        bool hasAny = false;
        Matrix4x4 rootInv = root.worldToLocalMatrix;

        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = rootInv * mf.transform.localToWorldMatrix;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(
                    mb.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 localPt = toRoot.MultiplyPoint3x4(corner);
                if (!hasAny)
                {
                    bounds = new Bounds(localPt, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    bounds.Encapsulate(localPt);
                }
            }
        }

        if (!hasAny)
        {
            bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 1f));
        }
        return bounds;
    }

    private static void AddScaledCollider(
        Transform parent,
        string partName,
        Vector3 origPos,
        Vector3 origScale,
        Vector3 origBoxCenter,
        Vector3 origBoxSize,
        Vector3 scaleFromNov25,
        int layer)
    {
        GameObject go = new GameObject(partName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.Scale(origPos, scaleFromNov25);
        go.transform.localScale = Vector3.Scale(origScale, scaleFromNov25);
        go.layer = layer;
        go.tag = "Machineries";

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = origBoxCenter;
        box.size = origBoxSize;
    }

    private static ParticleSystem CreateOilSplashSystem(Transform parent, Material oilDropMat, int layer, float scaleHint)
    {
        GameObject go = new GameObject("OilSplash");
        go.transform.SetParent(parent, false);
        go.layer = layer;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 0.8f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.036f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.98f, 0.78f, 0.25f, 0.95f), new Color(0.88f, 0.56f, 0.12f, 0.90f));
        main.gravityModifier = 1.1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = Mathf.Clamp(scaleHint * 0.12f, 0.03f, 0.12f);
        shape.rotation = new Vector3(-90f, 0f, 0f); // upward

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(OilFadeGradient(0.95f));

        ParticleSystem.CollisionModule collision = ps.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.dampen = 0.65f;
        collision.bounce = 0.2f;
        collision.lifetimeLoss = 0.45f;
        collision.radiusScale = 0.4f;
        collision.collidesWith = Physics.AllLayers & ~(1 << layer);

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 1.3f;
        r.sharedMaterial = oilDropMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        return ps;
    }

    private static ParticleSystem CreateOilSplashSteamSystem(Transform parent, Material flourMat, int layer, float scaleHint)
    {
        GameObject go = new GameObject("OilSplashSteam");
        go.transform.SetParent(parent, false);
        go.layer = layer;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.96f, 0.93f, 0.85f, 0.35f);
        main.gravityModifier = -0.08f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = Mathf.Clamp(scaleHint * 0.1f, 0.03f, 0.1f);
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(SoftPuffAlphaGradient());

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = flourMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        return ps;
    }

    private static ParticleSystem CreateBoilingBubblesSystem(
        Transform parent, string objName, Vector3 localPos, Vector3 boxSize, Material bubbleMat, int layer)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.layer = layer;

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.09f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.042f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.50f, 0.78f), new Color(0.98f, 0.76f, 0.28f, 0.68f));
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 160;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 28f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Mathf.Max(0.05f, boxSize.x), 0.01f, Mathf.Max(0.05f, boxSize.z));

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        AnimationCurve swellPop = new AnimationCurve(
            new Keyframe(0f, 0.25f),
            new Keyframe(0.7f, 1.0f),
            new Keyframe(0.92f, 1.15f),
            new Keyframe(1f, 0f));
        size.size = new ParticleSystem.MinMaxCurve(1f, swellPop);

        ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(BubbleAlphaGradient());

        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = bubbleMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        return ps;
    }

    // ---------- 4. Update Bowl Prefab ----------

    private static void UpdateBowlPrefab(Material flourMat)
    {
        GameObject bowlRoot = PrefabUtility.LoadPrefabContents(BowlPrefabPath);
        if (bowlRoot == null)
        {
            Debug.LogError("[FoodVfxSetup] Could not load Bowl Prefab at: " + BowlPrefabPath);
            return;
        }

        try
        {
            FoodInteractablesScript station = bowlRoot.GetComponent<FoodInteractablesScript>();
            int ignoreRayLayer = LayerMask.NameToLayer("Ignore Raycast");
            if (ignoreRayLayer < 0) ignoreRayLayer = 2;

            Transform vfxT = bowlRoot.transform.Find("BatteringPowderVfx");
            if (vfxT == null)
            {
                GameObject go = new GameObject("BatteringPowderVfx");
                vfxT = go.transform;
                vfxT.SetParent(bowlRoot.transform, false);
            }

            vfxT.localPosition = new Vector3(0f, 0.32f, 0f);
            vfxT.localRotation = Quaternion.identity;
            vfxT.localScale = Vector3.one;
            vfxT.gameObject.layer = ignoreRayLayer;

            ParticleSystem ps = vfxT.GetComponent<ParticleSystem>();
            if (ps == null) ps = vfxT.gameObject.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.duration = 1.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.96f, 0.94f, 0.90f, 0.7f);
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.32f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.LimitVelocityOverLifetimeModule limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.08f;
            limitVel.limit = 0.35f;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(SoftPuffAlphaGradient());

            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = flourMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            BatteringPowderVfx powderVfx = vfxT.GetComponent<BatteringPowderVfx>();
            if (powderVfx == null) powderVfx = vfxT.gameObject.AddComponent<BatteringPowderVfx>();

            SerializedObject so = new SerializedObject(powderVfx);
            so.FindProperty("station").objectReferenceValue = station;
            so.FindProperty("powderParticles").objectReferenceValue = ps;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(bowlRoot, BowlPrefabPath);
            Debug.Log("[FoodVfxSetup] Updated Bowl Prefab with BatteringPowderVfx.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(bowlRoot);
        }
    }

    // ---------- Gradients & Helpers ----------

    private static Gradient OilFadeGradient(float startAlpha)
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.85f, 0.35f), 0f),
                new GradientColorKey(new Color(0.90f, 0.55f, 0.12f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(startAlpha, 0f),
                new GradientAlphaKey(startAlpha, 0.65f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    private static Gradient SoftPuffAlphaGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.85f, 0.15f),
                new GradientAlphaKey(0.55f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    private static Gradient BubbleAlphaGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.2f),
                new GradientAlphaKey(0.9f, 0.85f),
                new GradientAlphaKey(0f, 1f)
            });
        return g;
    }

    // ---------- 5. Hold Poses & Banana Knife Recipes ----------

    private static void FixBananaKnifeRecipes()
    {
        const string openBananaDataPath = "Assets/Scripts/Food/Food Data/Open Banana.asset";
        const string cutBananaRecipePath = "Assets/Scripts/Food/Recipes/Cut Banana.asset";
        const string openBananaPrefabPath = "Assets/Prefeb/Food Prefab/Open Banana Prefab.prefab";

        FoodData openBananaData = AssetDatabase.LoadAssetAtPath<FoodData>(openBananaDataPath);
        RecipeData cutBananaRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>(cutBananaRecipePath);

        if (openBananaData == null)
        {
            Debug.LogError("[FoodVfxSetup] Missing FoodData: " + openBananaDataPath);
            return;
        }

        GameObject openBananaRoot = PrefabUtility.LoadPrefabContents(openBananaPrefabPath);
        if (openBananaRoot != null)
        {
            try
            {
                FoodScript fs = openBananaRoot.GetComponent<FoodScript>();
                if (fs != null && fs.foodData != openBananaData)
                {
                    fs.foodData = openBananaData;
                    EditorUtility.SetDirty(fs);
                    PrefabUtility.SaveAsPrefabAsset(openBananaRoot, openBananaPrefabPath);
                    Debug.Log("[FoodVfxSetup] Set Open Banana Prefab FoodData -> Open Banana.asset");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(openBananaRoot);
            }
        }

        if (cutBananaRecipe != null && cutBananaRecipe.inputFood != openBananaData)
        {
            cutBananaRecipe.inputFood = openBananaData;
            EditorUtility.SetDirty(cutBananaRecipe);
            Debug.Log("[FoodVfxSetup] Set Cut Banana recipe inputFood -> Open Banana.asset");
        }
    }

    private static void SetupKnifeHoldPoseAndRecipes()
    {
        const string knifePrefabPath = "Assets/Prefeb/Kitchen Tools Prefab/Knife Prefab.prefab";
        const string openBananaRecipePath = "Assets/Scripts/Food/Recipes/Open Banana.asset";
        const string cutBananaRecipePath = "Assets/Scripts/Food/Recipes/Cut Banana.asset";

        RecipeData openBananaRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>(openBananaRecipePath);
        RecipeData cutBananaRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>(cutBananaRecipePath);

        GameObject knifeRoot = PrefabUtility.LoadPrefabContents(knifePrefabPath);
        if (knifeRoot == null)
        {
            Debug.LogError("[FoodVfxSetup] Missing Knife Prefab: " + knifePrefabPath);
            return;
        }

        try
        {
            // 1. Ensure KnifeScript has both Open Banana and Cut Banana recipes
            KnifeScript knifeScript = knifeRoot.GetComponent<KnifeScript>();
            if (knifeScript != null)
            {
                List<RecipeData> desired = new List<RecipeData>();
                if (openBananaRecipe != null) desired.Add(openBananaRecipe);
                if (cutBananaRecipe != null) desired.Add(cutBananaRecipe);

                // Keep any other non-banana cut recipes already assigned
                if (knifeScript.cutRecipes != null)
                {
                    foreach (RecipeData r in knifeScript.cutRecipes)
                    {
                        if (r != null && !desired.Contains(r)) desired.Add(r);
                    }
                }

                knifeScript.cutRecipes = desired.ToArray();
                EditorUtility.SetDirty(knifeScript);
                Debug.Log($"[FoodVfxSetup] Updated Knife Prefab cutRecipes ({desired.Count} recipes).");
            }

            // 2. Measure blade vs handle in HoldPoint space (respecting root scale)
            Vector3 rootPos = knifeRoot.transform.position;
            Quaternion rootRot = knifeRoot.transform.rotation;
            knifeRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            MeshFilter[] filters = knifeRoot.GetComponentsInChildren<MeshFilter>(true);
            List<(MeshFilter mf, Bounds bounds)> parts = new List<(MeshFilter, Bounds)>();
            Bounds totalBounds = default;
            bool hasTotal = false;

            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                MeshRenderer mr = mf.GetComponent<Renderer>() as MeshRenderer;
                if (mr != null && !mr.enabled) continue; // skip disabled placeholder cube on root

                Bounds b = TransformMeshBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix);
                parts.Add((mf, b));
                if (!hasTotal)
                {
                    totalBounds = b;
                    hasTotal = true;
                }
                else
                {
                    totalBounds.Encapsulate(b);
                }
            }

            Vector3 bladeForward = Vector3.right;
            Vector3 spineUp = Vector3.up;
            Vector3 handleCenter = Vector3.zero;

            if (hasTotal)
            {
                int longAxis = LongestAxis(totalBounds.size);
                int crossA = (longAxis + 1) % 3;
                int crossB = (longAxis + 2) % 3;

                if (parts.Count >= 2)
                {
                    int bladeIdx = 0;
                    float bestRatio = -1f;
                    for (int i = 0; i < parts.Count; i++)
                    {
                        Vector3 sz = parts[i].bounds.size;
                        float len = sz[longAxis];
                        float thin = Mathf.Max(0.0001f, Mathf.Min(sz[crossA], sz[crossB]));
                        float ratio = len / thin;
                        string n = parts[i].mf.gameObject.name.ToLowerInvariant();
                        if (n.Contains("blade")) ratio += 1000f;
                        if (ratio > bestRatio)
                        {
                            bestRatio = ratio;
                            bladeIdx = i;
                        }
                    }

                    Bounds bladeB = parts[bladeIdx].bounds;
                    Bounds handleB = parts[bladeIdx == 0 ? 1 : 0].bounds;
                    for (int i = 0; i < parts.Count; i++)
                    {
                        if (i == bladeIdx) continue;
                        if (parts[i].bounds.size[longAxis] > handleB.size[longAxis] && parts[i].mf.gameObject.name.ToLowerInvariant().Contains("handle"))
                            handleB = parts[i].bounds;
                    }

                    float dir = bladeB.center[longAxis] >= handleB.center[longAxis] ? 1f : -1f;
                    bladeForward = AxisUnit(longAxis) * dir;

                    int heightAxis = bladeB.size[crossA] >= bladeB.size[crossB] ? crossA : crossB;
                    float stickPos = bladeB.max[heightAxis] - handleB.max[heightAxis];
                    float stickNeg = handleB.min[heightAxis] - bladeB.min[heightAxis];
                    float upSign = stickNeg >= stickPos ? 1f : -1f;
                    spineUp = AxisUnit(heightAxis) * upSign;

                    handleCenter = handleB.center;
                    Debug.Log($"[FoodVfxSetup] Knife measured: bladeCenter={bladeB.center}, handleCenter={handleB.center}, longAxis={longAxis}, heightAxis={heightAxis}, stickPos={stickPos:F3}, stickNeg={stickNeg:F3}");
                }
                else
                {
                    bladeForward = AxisUnit(longAxis);
                    int heightAxis = totalBounds.size[crossA] >= totalBounds.size[crossB] ? crossA : crossB;
                    spineUp = AxisUnit(heightAxis);
                    handleCenter = totalBounds.center;
                }
            }

            knifeRoot.transform.SetPositionAndRotation(rootPos, rootRot);

            Quaternion holdRot = Quaternion.Inverse(Quaternion.LookRotation(bladeForward, spineUp));
            Vector3 holdPos = -(holdRot * handleCenter);

            HoldPose pose = knifeRoot.GetComponent<HoldPose>();
            if (pose == null) pose = knifeRoot.AddComponent<HoldPose>();
            pose.localPosition = holdPos;
            pose.localEulerAngles = holdRot.eulerAngles;
            EditorUtility.SetDirty(pose);

            PrefabUtility.SaveAsPrefabAsset(knifeRoot, knifePrefabPath);
            Debug.Log($"[FoodVfxSetup] Knife HoldPose set: localPos={pose.localPosition}, localEuler={pose.localEulerAngles}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(knifeRoot);
        }
    }

    private static void SetupChickenHoldPose()
    {
        const string rawDrumstickPrefabPath = "Assets/Prefeb/Food Prefab/Raw Chicken Drumstick Prefab 1.prefab";

        GameObject chickenRoot = PrefabUtility.LoadPrefabContents(rawDrumstickPrefabPath);
        if (chickenRoot == null)
        {
            Debug.LogError("[FoodVfxSetup] Missing Raw Chicken Drumstick Prefab: " + rawDrumstickPrefabPath);
            return;
        }

        try
        {
            Vector3 rootPos = chickenRoot.transform.position;
            Quaternion rootRot = chickenRoot.transform.rotation;
            chickenRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            MeshFilter[] filters = chickenRoot.GetComponentsInChildren<MeshFilter>(true);
            List<Vector3> pts = new List<Vector3>();
            Bounds totalBounds = default;
            bool hasBounds = false;

            foreach (MeshFilter mf in filters)
            {
                if (mf.sharedMesh == null) continue;
                Matrix4x4 mat = mf.transform.localToWorldMatrix;

                if (mf.sharedMesh.isReadable)
                {
                    foreach (Vector3 v in mf.sharedMesh.vertices)
                    {
                        Vector3 p = mat.MultiplyPoint3x4(v);
                        pts.Add(p);
                        if (!hasBounds) { totalBounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                        else totalBounds.Encapsulate(p);
                    }
                }
                else
                {
                    Bounds b = TransformMeshBounds(mf.sharedMesh.bounds, mat);
                    if (!hasBounds) { totalBounds = b; hasBounds = true; }
                    else totalBounds.Encapsulate(b);
                }
            }

            Vector3 meatUp = Vector3.right;
            Vector3 gripPoint = hasBounds ? totalBounds.center : Vector3.zero;
            int longAxis = hasBounds ? LongestAxis(totalBounds.size) : 0;

            if (pts.Count > 0 && hasBounds)
            {
                float minA = totalBounds.min[longAxis];
                float maxA = totalBounds.max[longAxis];
                float span = Mathf.Max(0.0001f, maxA - minA);
                float lowCut = minA + span * 0.35f;
                float highCut = maxA - span * 0.35f;

                int crossA = (longAxis + 1) % 3;
                int crossB = (longAxis + 2) % 3;
                float cA = totalBounds.center[crossA];
                float cB = totalBounds.center[crossB];

                float negRadSum = 0f;
                int negCount = 0;
                float posRadSum = 0f;
                int posCount = 0;

                foreach (Vector3 p in pts)
                {
                    float a = p[longAxis];
                    float dA = p[crossA] - cA;
                    float dB = p[crossB] - cB;
                    float rad = Mathf.Sqrt(dA * dA + dB * dB);

                    if (a <= lowCut) { negRadSum += rad; negCount++; }
                    else if (a >= highCut) { posRadSum += rad; posCount++; }
                }

                float negAvg = negCount > 0 ? negRadSum / negCount : 0f;
                float posAvg = posCount > 0 ? posRadSum / posCount : 0f;
                float meatDir = posAvg >= negAvg ? 1f : -1f;
                meatUp = AxisUnit(longAxis) * meatDir;

                // Shift grip slightly toward the bone end (opposite meatUp) so the bone sits in hand with meat facing up
                Vector3 boneEnd = totalBounds.center - meatUp * (span * 0.30f);
                gripPoint = boneEnd;

                Debug.Log($"[FoodVfxSetup] Chicken measured: longAxis={longAxis}, negRadius={negAvg:F4}, posRadius={posAvg:F4}, meatDir={meatDir}, grip={gripPoint}");
            }

            chickenRoot.transform.SetPositionAndRotation(rootPos, rootRot);

            Vector3 fwdRef = longAxis == 2 ? Vector3.right : Vector3.forward;
            Quaternion holdRot = Quaternion.Inverse(Quaternion.LookRotation(fwdRef, meatUp));
            Vector3 holdPos = -(holdRot * gripPoint);

            HoldPose pose = chickenRoot.GetComponent<HoldPose>();
            if (pose == null) pose = chickenRoot.AddComponent<HoldPose>();
            pose.localPosition = holdPos;
            pose.localEulerAngles = holdRot.eulerAngles;
            EditorUtility.SetDirty(pose);

            PrefabUtility.SaveAsPrefabAsset(chickenRoot, rawDrumstickPrefabPath);
            Debug.Log($"[FoodVfxSetup] Raw Chicken Drumstick HoldPose set (inherited by Battered/Cooked/Burnt): localPos={pose.localPosition}, localEuler={pose.localEulerAngles}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(chickenRoot);
        }
    }

    private static Bounds TransformMeshBounds(Bounds mb, Matrix4x4 matrix)
    {
        Bounds result = default;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = mb.center + Vector3.Scale(
                mb.extents,
                new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            Vector3 worldPt = matrix.MultiplyPoint3x4(corner);
            if (i == 0) result = new Bounds(worldPt, Vector3.zero);
            else result.Encapsulate(worldPt);
        }
        return result;
    }

    private static int LongestAxis(Vector3 size)
    {
        if (size.y >= size.x && size.y >= size.z) return 1;
        if (size.z >= size.x && size.z >= size.y) return 2;
        return 0;
    }

    private static Vector3 AxisUnit(int axis)
    {
        if (axis == 1) return Vector3.up;
        if (axis == 2) return Vector3.forward;
        return Vector3.right;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
