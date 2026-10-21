using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Read-only survey of unsaved state before shutdown. Lives outside Assets/ so Unity never imports it.
/// </summary>
public static class ProjectSafety
{
    public static string Survey()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=== UNSAVED STATE SURVEY ===");

        int dirtyScenes = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isDirty)
            {
                dirtyScenes++;
                sb.AppendLine("dirty scene : " + s.path);
            }
        }
        if (dirtyScenes == 0)
            sb.AppendLine("dirty scene : none");

        // Unsaved prefab stages / other asset edits show up as dirty objects.
        int dirtyAssets = 0;
        var sample = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("", new[] { "Assets", "ProjectSettings" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) continue;
            Object o = AssetDatabase.LoadMainAssetAtPath(path);
            if (o == null) continue;
            if (EditorUtility.IsDirty(o))
            {
                dirtyAssets++;
                if (sample.Count < 12) sample.Add(path);
            }
        }
        sb.AppendLine("dirty assets: " + dirtyAssets);
        for (int i = 0; i < sample.Count; i++)
            sb.AppendLine("   * " + sample[i]);

        sb.AppendLine("prefab stage: " + (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null
            ? UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage().prefabAssetPath
            : "none"));
        sb.AppendLine("is playing  : " + EditorApplication.isPlayingOrWillChangePlaymode);
        sb.AppendLine("is compiling: " + EditorApplication.isCompiling);
        sb.AppendLine("edit-mode   : " + (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode));
        return sb.ToString();
    }
}
