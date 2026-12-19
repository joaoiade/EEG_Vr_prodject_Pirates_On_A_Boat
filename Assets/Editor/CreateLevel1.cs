using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CreateLevel1
{
    const string SourcePath = "Assets/Scenes/Level2.unity";
    const string TargetPath = "Assets/Scenes/Level1.unity";
    const string StartPath = "Assets/Scenes/Start.unity";
    const string TargetName = "Level1";
    const string NextScene = "Level2";
    static readonly string[] OldStartTargets = { "Game", "Level2" };
    const string KeepCharacter = "Captain";
    const string RemoveCharacter = "Carpenter";

    [MenuItem("Tools/Pirates/Create Level 1 (Captain only)")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Create Level 1", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        bool exists = AssetDatabase.LoadAssetAtPath<SceneAsset>(TargetPath) != null;
        if (!EditorUtility.DisplayDialog("Create Level 1",
                (exists ? "Level1 already exists and will be REPLACED.\n\n" : "") +
                "This will:\n" +
                "- copy the Level2 scene into a new scene, Level1\n" +
                "- in Level1 only: delete the Carpenter, his pirates and the switch panel, keep the Captain\n" +
                "- add a LevelGoal: all 3 Captain pirates animating together for 3 s loads Level2\n" +
                "- add Level1 to the build list after Start\n" +
                "- make the Start button load Level1\n\n" +
                "The Level2 scene itself is not changed.",
                "Create", "Cancel"))
            return;

        if (exists) AssetDatabase.DeleteAsset(TargetPath);
        if (!AssetDatabase.CopyAsset(SourcePath, TargetPath))
        {
            Debug.LogError($"[Level1] Couldn't copy {SourcePath} to {TargetPath}.");
            return;
        }

        var scene = EditorSceneManager.OpenScene(TargetPath, OpenSceneMode.Single);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        var captain = all.FirstOrDefault(t => t.name == KeepCharacter);
        if (captain == null)
        {
            Debug.LogError($"[Level1] No object called '{KeepCharacter}' in the copied scene. Level1 was created but not set up.");
            return;
        }

        var switcher = all.Select(t => t.GetComponent<CharacterSwitcher>()).FirstOrDefault(c => c != null);
        var gaze = all.Select(t => t.GetComponent<GazeAnimatorTrigger>()).FirstOrDefault(c => c != null);
        Transform head = null;

        if (switcher != null)
        {
            var so = new SerializedObject(switcher);
            head = so.FindProperty("head").objectReferenceValue as Transform;

            var characters = so.FindProperty("characters");
            for (int i = characters.arraySize - 1; i >= 0; i--)
            {
                var entry = characters.GetArrayElementAtIndex(i);
                var anchor = entry.FindPropertyRelative("viewAnchor").objectReferenceValue as Transform;
                if (anchor != null && anchor.IsChildOf(captain))
                    entry.FindPropertyRelative("switchButton").objectReferenceValue = null;
                else
                    characters.DeleteArrayElementAtIndex(i);
            }
            so.FindProperty("startCharacter").intValue = 0;

            var panelProp = so.FindProperty("switchPanel");
            var panel = panelProp.objectReferenceValue as GameObject;
            panelProp.objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (panel != null) Remove(panel, "switch panel");
        }
        else
        {
            Debug.LogWarning("[Level1] No CharacterSwitcher found; you may need to place the camera rig at the Captain yourself.");
        }

        if (head == null && gaze != null)
            head = new SerializedObject(gaze).FindProperty("gazeOrigin").objectReferenceValue as Transform;

        var carpenter = all.FirstOrDefault(t => t != null && t.name == RemoveCharacter);
        if (carpenter != null) Remove(carpenter.gameObject, RemoveCharacter);

        var pirates = captain.Cast<Transform>()
            .Select(t => t.GetComponent<Animator>())
            .Where(a => a != null)
            .ToArray();

        var goalObject = new GameObject("LevelGoal");
        SceneManager.MoveGameObjectToScene(goalObject, scene);
        var goal = new SerializedObject(goalObject.AddComponent<LevelGoal>());
        var list = goal.FindProperty("pirates");
        list.arraySize = pirates.Length;
        for (int i = 0; i < pirates.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = pirates[i];
        goal.FindProperty("head").objectReferenceValue = head;
        goal.FindProperty("nextScene").stringValue = NextScene;
        goal.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        var build = EditorBuildSettings.scenes.Where(s => s.path != TargetPath).ToList();
        int startIndex = build.FindIndex(s => s.path == StartPath);
        build.Insert(startIndex + 1, new EditorBuildSettingsScene(TargetPath, true));
        EditorBuildSettings.scenes = build.ToArray();

        int startButtons = 0;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(StartPath) != null)
        {
            var start = EditorSceneManager.OpenScene(StartPath, OpenSceneMode.Additive);
            foreach (var menu in start.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MenuButtons>(true)))
            {
                var mso = new SerializedObject(menu);
                var target = mso.FindProperty("sceneToLoad");
                if (System.Array.IndexOf(OldStartTargets, target.stringValue) < 0) continue;
                target.stringValue = TargetName;
                mso.ApplyModifiedPropertiesWithoutUndo();
                startButtons++;
            }
            if (startButtons > 0) EditorSceneManager.SaveScene(start);
            EditorSceneManager.CloseScene(start, true);
        }

        Debug.Log($"[Level1] Created {TargetPath}: {pirates.Length} Captain pirate(s) in the goal " +
                  $"({string.Join(", ", pirates.Select(p => p.name))}), head '{(head != null ? head.name : "MISSING")}'. " +
                  $"Build order: {string.Join(" > ", build.Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)))}. " +
                  $"Start buttons now loading {TargetName}: {startButtons}.");

        if (pirates.Length != 3)
            Debug.LogWarning($"[Level1] Expected 3 pirates under '{KeepCharacter}', found {pirates.Length}. Check the LevelGoal's Pirates list.");
    }

    static void Remove(GameObject go, string label)
    {
        bool lockedByPrefab = PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsAddedGameObjectOverride(go)
                              && !PrefabUtility.IsOutermostPrefabInstanceRoot(go);
        if (!lockedByPrefab)
        {
            Object.DestroyImmediate(go);
            return;
        }
        go.SetActive(false);
        Debug.LogWarning($"[Level1] Couldn't delete the {label} (it's part of a prefab), so it was switched off instead.", go);
    }
}
