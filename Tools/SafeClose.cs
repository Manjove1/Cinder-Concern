using System.Diagnostics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

/// <summary>
/// Saves every open scene and all assets, verifies nothing is left dirty, then quits the editor.
/// The quit is deferred so the MCP response can be flushed first. Lives outside Assets/.
/// </summary>
public static class SafeClose
{
    static Stopwatch _clock;
    static bool _verifiedClean;
    static string _report = "";

    public static string Execute()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== SAVE + CLOSE ===");

        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return "ABORTED: editor is in or entering play mode. Stop play first.";

        // 1. Save every loaded scene, not just the active one.
        int saved = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (!s.isDirty) continue;
            if (string.IsNullOrEmpty(s.path))
            {
                sb.AppendLine("SKIPPED unsaved-untitled scene: " + s.name);
                continue;
            }
            bool ok = EditorSceneManager.SaveScene(s);
            sb.AppendLine((ok ? "saved scene  : " : "FAILED scene : ") + s.path);
            if (ok) saved++;
        }
        if (saved == 0) sb.AppendLine("saved scene  : nothing dirty");

        // 2. Flush serialized assets and the asset database to disk.
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        sb.AppendLine("assets       : SaveAssets + Refresh done");

        // 3. Verify nothing is still dirty before we quit.
        _verifiedClean = true;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isDirty) { _verifiedClean = false; sb.AppendLine("STILL DIRTY  : " + s.path); }
        }
        if (PrefabStageUtility.GetCurrentPrefabStage() != null)
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

        sb.AppendLine("clean        : " + _verifiedClean);

        // 4. Defer the quit so this response reaches the client first.
        _clock = Stopwatch.StartNew();
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        sb.AppendLine("quit         : scheduled in ~1.0 s");

        _report = sb.ToString();
        return _report;
    }

    static void Tick()
    {
        if (_clock.Elapsed.TotalSeconds < 1.0) return;
        EditorApplication.update -= Tick;
        Debug.Log("[SafeClose] quitting editor. clean=" + _verifiedClean);
        EditorApplication.Exit(0);
    }
}
