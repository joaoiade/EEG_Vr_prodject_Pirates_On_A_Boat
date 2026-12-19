using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ReplaceCubesWithPirates
{
    static readonly string[] PirateNames = { "Eve By J.Gonzales", "Kachujin G Rosales", "Knight D Pelegrini" };
    const string CubeMarker = "_CubeToTrigger";

    class Spot
    {
        public GameObject cube;
        public readonly List<GameObject> duplicates = new List<GameObject>();
    }

    [MenuItem("Tools/Pirates/Replace Cubes With Pirates")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Replace Cubes With Pirates", "Stop Play mode first.", "OK");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        var all = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Select(t => t.gameObject)
            .ToList();

        var cubes = all.Where(g => g.name.Contains(CubeMarker)).ToList();
        var pirates = PirateNames.Select(n => all.FirstOrDefault(g => g.name == n)).ToList();

        var missing = PirateNames.Where((n, i) => pirates[i] == null).ToList();
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Replace Cubes With Pirates",
                "Can't find these pirates in the open scene:\n" + string.Join("\n", missing), "OK");
            return;
        }
        if (cubes.Count == 0)
        {
            EditorUtility.DisplayDialog("Replace Cubes With Pirates",
                $"No objects with '{CubeMarker}' in their name in scene '{scene.name}'.", "OK");
            return;
        }

        var spots = new List<Spot>();
        foreach (var cube in cubes)
        {
            var same = spots.FirstOrDefault(s =>
                s.cube.transform.parent == cube.transform.parent &&
                (s.cube.transform.localPosition - cube.transform.localPosition).sqrMagnitude < 0.0001f);
            if (same != null) same.duplicates.Add(cube);
            else spots.Add(new Spot { cube = cube });
        }

        int dupes = spots.Sum(s => s.duplicates.Count);
        if (!EditorUtility.DisplayDialog("Replace Cubes With Pirates",
                $"Found {cubes.Count} cubes on {spots.Count} spots ({dupes} duplicate(s) will be removed).\n\n" +
                $"Eve, Kachujin and Knight move onto the first 3 spots, and copies fill the other {Mathf.Max(0, spots.Count - pirates.Count)}.\n" +
                "Every reference to a cube (character switch events etc.) is pointed at its pirate, then the cubes are deleted.\n\n" +
                "You can undo it all with Ctrl+Z.",
                "Replace", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Replace cubes with pirates");
        int undoGroup = Undo.GetCurrentGroup();

        var cubeToPirate = new Dictionary<GameObject, GameObject>();
        var report = new List<string>();

        for (int i = 0; i < spots.Count; i++)
        {
            var source = pirates[i % pirates.Count];
            var pirate = i < pirates.Count ? source : Duplicate(source, $"{source.name} ({i / pirates.Count})");

            Place(pirate, spots[i].cube);

            cubeToPirate[spots[i].cube] = pirate;
            foreach (var d in spots[i].duplicates) cubeToPirate[d] = pirate;
            report.Add($"  {spots[i].cube.name}  ->  {pirate.name}");
        }

        int refs = RemapReferences(scene, cubeToPirate);

        foreach (var cube in cubes)
            if (cube != null) Undo.DestroyObjectImmediate(cube);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[Pirates] Replaced {cubes.Count} cubes with {spots.Count} pirates, re-pointed {refs} reference(s):\n" +
                  string.Join("\n", report) + "\nSave the scene to keep it (Ctrl+S).");
    }

    static GameObject Duplicate(GameObject source, string newName)
    {
        Selection.activeGameObject = source;
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        var copy = Selection.activeGameObject;

        if (copy == null || copy == source)
        {
            copy = Object.Instantiate(source, source.transform.parent);
            Undo.RegisterCreatedObjectUndo(copy, "Duplicate pirate");
        }

        Undo.RecordObject(copy, "Rename pirate");
        copy.name = newName;
        return copy;
    }

    static void Place(GameObject pirate, GameObject cube)
    {
        var ct = cube.transform;
        var renderer = cube.GetComponent<Renderer>();
        float floorY = renderer != null ? renderer.bounds.min.y : ct.position.y;

        Undo.SetTransformParent(pirate.transform, ct.parent, "Move pirate");
        Undo.RecordObject(pirate.transform, "Move pirate");
        pirate.transform.position = new Vector3(ct.position.x, floorY, ct.position.z);
        pirate.transform.rotation = FacingFor(pirate.transform.position, ct);

        Undo.RecordObject(pirate, "Pirate layer");
        pirate.layer = cube.layer;

        if (pirate.GetComponentInChildren<Collider>(true) == null)
        {
            var box = Undo.AddComponent<BoxCollider>(pirate);
            FitCollider(box, pirate);
        }

        var animator = pirate.GetComponent<Animator>();
        if (animator == null || animator.runtimeAnimatorController == null)
            Debug.LogWarning($"[Pirates] '{pirate.name}' has no Animator with a controller, so it won't animate.", pirate);
    }

    static Quaternion FacingFor(Vector3 pirateWorld, Transform cube)
    {
        Transform anchor = null;
        if (cube.parent != null)
            foreach (Transform sibling in cube.parent)
                if (sibling != cube && sibling.name.Contains("View")) { anchor = sibling; break; }

        if (anchor != null)
        {
            var flat = anchor.position - pirateWorld;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.0001f) return Quaternion.LookRotation(flat, Vector3.up);
        }
        return Quaternion.Euler(0f, cube.eulerAngles.y, 0f);
    }

    static void FitCollider(BoxCollider box, GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        var t = go.transform;
        box.center = t.InverseTransformPoint(b.center);
        var s = t.lossyScale;
        box.size = new Vector3(b.size.x / Mathf.Max(s.x, 0.0001f), b.size.y / Mathf.Max(s.y, 0.0001f), b.size.z / Mathf.Max(s.z, 0.0001f));
    }

    static int RemapReferences(Scene scene, Dictionary<GameObject, GameObject> cubeToPirate)
    {
        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var comp in root.GetComponentsInChildren<Component>(true))
        {
            if (comp == null || cubeToPirate.ContainsKey(comp.gameObject)) continue;

            var so = new SerializedObject(comp);
            var it = so.GetIterator();
            bool changed = false;
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var obj = it.objectReferenceValue;
                if (obj == null) continue;

                var go = obj as GameObject;
                if (go == null && obj is Component c) go = c.gameObject;
                if (go == null || !cubeToPirate.TryGetValue(go, out var pirate)) continue;

                Object replacement = obj is GameObject ? pirate : pirate.GetComponent(obj.GetType());
                if (replacement == null)
                    Debug.LogWarning($"[Pirates] '{comp.name}' ({comp.GetType().Name}) referenced a {obj.GetType().Name} on '{go.name}', " +
                                     $"but '{pirate.name}' has none. That slot is now empty.", comp);

                it.objectReferenceValue = replacement;
                changed = true;
                count++;
            }
            if (changed) so.ApplyModifiedProperties();
        }
        return count;
    }
}
