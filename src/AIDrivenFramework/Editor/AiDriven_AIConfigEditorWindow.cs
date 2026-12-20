using UnityEditor;
using UnityEngine;
using AIDrivenFW.Config;

public class AiDriven_AIConfigEditorWindow : EditorWindow
{
    private const string StartupLanguageProperty = "_defaultLanguage";
    private static readonly string[] LanguageNames = { "System", "English", "日本語" };
    private AIDrivenConfig config;
    private SerializedObject serializedConfig;
    private Vector2 scrollPosition;

    [MenuItem("Tools/AIDrivenFW/Settings")]
    public static void Open()
    {
        GetWindow<AiDriven_AIConfigEditorWindow>("AI Config");
    }

    void OnEnable()
    {
        SelectConfig(AIDrivenConfig.Instance);
    }

    private void SelectConfig(AIDrivenConfig selected)
    {
        config = selected;
        serializedConfig = config != null ? new SerializedObject(config) : null;
    }

    void OnGUI()
    {
        var selected = (AIDrivenConfig)EditorGUILayout.ObjectField("Config", config, typeof(AIDrivenConfig), false);
        if (selected != config)
            SelectConfig(selected);

        if (config == null)
        {
            EditorGUILayout.HelpBox("Config not found", MessageType.Warning);
            return;
        }

        serializedConfig.Update();
        var language = serializedConfig.FindProperty(StartupLanguageProperty);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.PrefixLabel("Default Language");
        language.enumValueIndex = GUILayout.Toolbar(language.enumValueIndex, LanguageNames);
        EditorGUILayout.EndHorizontal();
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
        EditorGUILayout.LabelField("AI Settings", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedConfig.FindProperty("m_Script"));
        var property = serializedConfig.GetIterator();
        for (bool visible = property.NextVisible(true); visible; visible = property.NextVisible(false))
        {
            if (property.name == "m_Script" || property.name == StartupLanguageProperty)
                continue;
            EditorGUILayout.PropertyField(property, includeChildren: true);
        }
        EditorGUILayout.EndScrollView();
        serializedConfig.ApplyModifiedProperties();
        GUILayout.Space(10);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Save"))
        {
            SaveConfig();
        }

        if (GUILayout.Button("Reset to Defaults"))
        {
            if (EditorUtility.DisplayDialog("Reset Defaults", "Reset config to default values?", "Reset", "Cancel"))
            {
                Undo.RecordObject(config, "Reset AI Config");
                config.ResetToDefaults();
                serializedConfig.Update();
                SaveConfig();
            }
        }
        EditorGUILayout.EndHorizontal();
    }

    void SaveConfig()
    {
        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("AI Config saved.");
        // Show confirmation dialog in English after saving
        EditorUtility.DisplayDialog("Save Complete", "AI Config has been saved.", "OK");
    }
}

// Run after imports have settled, never from a ScriptableObject constructor or OnValidate.
[InitializeOnLoad]
internal static class AIDrivenConfigUpgrade
{
    static AIDrivenConfigUpgrade()
    {
        Schedule();
    }

    internal static void Schedule()
    {
        if (Application.isBatchMode) return;
        EditorApplication.update -= CheckWhenReady;
        EditorApplication.update += CheckWhenReady;
    }

    private static void CheckWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
            return;

        EditorApplication.update -= CheckWhenReady;
        // Do not use Instance: checking for an upgrade must not create an asset.
        foreach (string guid in AssetDatabase.FindAssets("t:AIDrivenConfig", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var config = AssetDatabase.LoadAssetAtPath<AIDrivenConfig>(path);
            if (config == null || EditorUtility.IsDirty(config)) continue;
            // A read-only asset cannot persist the decision; wait for a later reload/import.
            if (!AssetDatabase.IsOpenForEdit(path)) continue;

            if (config.UpgradeConfigFormat())
            {
                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssetIfDirty(config);
            }

            if (!config.HasPendingRecommendedModelsUpdate) continue;
            bool updateModels = EditorUtility.DisplayDialog(
                "AIDrivenFW: Update Recommended Models",
                $"{path}\n\n" +
                "Update the recommended models for Ollama and llama.cpp?\n\n" +
                "Light: Qwen3 0.6B\nBalanced: Qwen3 1.7B\nPowerful: Qwen3 4B\n\n" +
                "This replaces both model lists, including any custom model names, URLs, and VRAM settings. " +
                "Other settings, such as file paths, will be preserved. No models will be downloaded.\n\n" +
                "This prompt will not appear again for this update, regardless of your choice.",
                "Update Model Lists", "Keep Current Lists");

            config.ReviewRecommendedModelsUpdate(updateModels);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssetIfDirty(config);
        }
    }
}

internal class AIDrivenConfigUpgradePostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        foreach (string path in importedAssets)
        {
            if (!path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase)) continue;
            AIDrivenConfigUpgrade.Schedule();
            break;
        }
    }
}
