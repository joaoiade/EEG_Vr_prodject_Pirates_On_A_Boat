using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AddLevel2Goal
{
    const string ScenePath = "Assets/Scenes/Level2.unity";
    const string NextScene = "End";
    static readonly string[] Owners = { "Captain", "Carpenter" };

    [MenuItem("Tools/Pirates/Add Win Condition to Level 2")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Add Win Condition to Level 2", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (!EditorUtility.DisplayDialog("Add Win Condition to Level 2",
                "This opens Level2 and adds a LevelGoal: all pirates of the Captain AND the Carpenter " +
                $"animating together for 3 s shows 'Level complete' and loads {NextScene}.\n\n" +
                "An existing LevelGoal in Level2 is replaced.",
                "Add", "Cancel"))
            return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        foreach (var old in all.Where(t => t.GetComponent<LevelGoal>() != null).ToList())
            Object.DestroyImmediate(old.gameObject);

        var pirates = Owners
            .Select(name => all.FirstOrDefault(t => t != null && t.name == name))
            .Where(owner => owner != null)
            .SelectMany(owner => owner.Cast<Transform>())
            .Select(t => t.GetComponent<Animator>())
            .Where(a => a != null)
            .ToArray();

        Transform head = null;
        var switcher = all.Where(t => t != null).Select(t => t.GetComponent<CharacterSwitcher>()).FirstOrDefault(c => c != null);
        if (switcher != null) head = new SerializedObject(switcher).FindProperty("head").objectReferenceValue as Transform;

        var goalObject = new GameObject("LevelGoal");
        var goal = new SerializedObject(goalObject.AddComponent<LevelGoal>());
        var list = goal.FindProperty("pirates");
        list.arraySize = pirates.Length;
        for (int i = 0; i < pirates.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = pirates[i];
        goal.FindProperty("head").objectReferenceValue = head;
        goal.FindProperty("nextScene").stringValue = NextScene;
        goal.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[Level2] Added a LevelGoal with {pirates.Length} pirate(s): {string.Join(", ", pirates.Select(p => p.name))}. " +
                  $"Head '{(head != null ? head.name : "MISSING")}', next scene '{NextScene}'.");
        if (head == null) Debug.LogWarning("[Level2] Drag CenterEyeAnchor into the LevelGoal's Head slot.", goalObject);
    }
}
