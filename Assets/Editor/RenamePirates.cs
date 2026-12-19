using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RenamePirates
{
    static readonly string[] Owners = { "Captain", "Carpenter" };

    [MenuItem("Tools/Pirates/Rename Pirates (Captain_Pirate1...)")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Rename Pirates", "Stop Play mode first.", "OK");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Rename pirates");
        int undoGroup = Undo.GetCurrentGroup();

        var report = new System.Text.StringBuilder();
        int renamed = 0;

        foreach (var ownerName in Owners)
        {
            var owner = all.FirstOrDefault(t => t.name == ownerName);
            if (owner == null)
            {
                Debug.LogWarning($"[Pirates] No object called '{ownerName}' in scene '{scene.name}'.");
                continue;
            }

            int number = 0;
            foreach (Transform child in owner)
            {
                if (child.GetComponent<Animator>() == null) continue;

                string newName = $"{ownerName}_Pirate{++number}";
                report.AppendLine($"  {child.name}  ->  {newName}");
                if (child.name == newName) continue;

                Undo.RecordObject(child.gameObject, "Rename pirate");
                child.gameObject.name = newName;
                renamed++;
            }
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[Pirates] Renamed {renamed} pirate(s):\n{report}Save the scene to keep it (Ctrl+S).");
    }
}
