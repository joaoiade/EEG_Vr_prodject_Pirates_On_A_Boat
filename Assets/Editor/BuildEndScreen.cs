using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class BuildEndScreen
{
    const string ScenePath = "Assets/Scenes/End.unity";
    const string RetryScene = "Level1";
    const int UILayer = 5;
    static readonly string[] OldMenus = { "MainMenu (1)", "Canvas" };

    [MenuItem("Tools/Pirates/Build End Screen")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Build End Screen", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (!EditorUtility.DisplayDialog("Build End Screen",
                "This opens the End scene and:\n" +
                "- adds a 'You won!' panel with Retry and Exit buttons over a black layer (15% opacity) that covers your whole view\n" +
                $"- Retry loads {RetryScene}, Exit closes the experience\n" +
                "- adds the gaze ray to OVRCameraRig so the buttons work by looking\n" +
                "- switches off the old menu panels and removes components whose scripts no longer exist\n\n" +
                "An existing WinPanel is replaced.",
                "Build", "Cancel"))
            return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        var rig = all.FirstOrDefault(t => t.name == "OVRCameraRig");
        var head = all.FirstOrDefault(t => t.name == "CenterEyeAnchor");
        if (rig == null || head == null)
        {
            Debug.LogError("[End] Couldn't find OVRCameraRig and its CenterEyeAnchor in the End scene.");
            return;
        }

        int missing = all
            .Where(t => !PrefabUtility.IsPartOfPrefabInstance(t.gameObject))
            .Sum(t => GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject));

        int hidden = 0;
        foreach (var t in all.Where(t => OldMenus.Contains(t.name) && t.GetComponent<Canvas>() != null))
        {
            t.gameObject.SetActive(false);
            hidden++;
        }

        foreach (var old in all.Where(t => t.name == "WinPanel").ToList())
            Object.DestroyImmediate(old.gameObject);

        SetUpGaze(rig.gameObject, head);
        BuildPanel(head);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log($"[End] Built the win panel in {ScenePath}. Retry loads '{RetryScene}', Exit quits. " +
                  $"Switched off {hidden} old menu panel(s), removed {missing} missing-script component(s).");
    }

    static void SetUpGaze(GameObject rig, Transform head)
    {
        var gaze = rig.GetComponent<GazeAnimatorTrigger>();
        if (gaze == null) gaze = rig.AddComponent<GazeAnimatorTrigger>();

        var so = new SerializedObject(gaze);
        so.FindProperty("gazeOrigin").objectReferenceValue = head;
        so.FindProperty("layers").intValue = 1 << UILayer;
        so.FindProperty("buttonsNeedFocus").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void BuildPanel(Transform head)
    {
        var panel = new GameObject("WinPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                                   typeof(GraphicRaycaster), typeof(MenuButtons), typeof(PlaceInFrontOfView), typeof(ScreenDim));
        panel.layer = UILayer;

        var canvas = panel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = head.GetComponent<Camera>();

        var rect = (RectTransform)panel.transform;
        rect.sizeDelta = new Vector2(800f, 500f);
        rect.localScale = Vector3.one * 0.002f;
        rect.position = head.position + Vector3.forward * 2f;

        var dim = new SerializedObject(panel.GetComponent<ScreenDim>());
        dim.FindProperty("head").objectReferenceValue = head;
        dim.FindProperty("color").colorValue = new Color(0f, 0f, 0f, 0.15f);
        dim.ApplyModifiedPropertiesWithoutUndo();

        var menu = panel.GetComponent<MenuButtons>();
        var menuSo = new SerializedObject(menu);
        menuSo.FindProperty("sceneToLoad").stringValue = RetryScene;
        menuSo.ApplyModifiedPropertiesWithoutUndo();

        var place = new SerializedObject(panel.GetComponent<PlaceInFrontOfView>());
        place.FindProperty("head").objectReferenceValue = head;
        place.ApplyModifiedPropertiesWithoutUndo();

        AddText(panel.transform, "Title", "You won!", 96, FontStyles.Bold, new Vector2(0f, 140f), new Vector2(760f, 130f));
        AddText(panel.transform, "Subtitle", "Every pirate is hard at work.\nThanks for playing!", 40, FontStyles.Normal,
                new Vector2(0f, 20f), new Vector2(760f, 120f));

        var retry = AddButton(panel.transform, "RetryButton", "Retry", new Vector2(-180f, -150f));
        var exit = AddButton(panel.transform, "ExitButton", "Exit", new Vector2(180f, -150f));
        UnityEventTools.AddVoidPersistentListener(retry.onClick, menu.StartGame);
        UnityEventTools.AddVoidPersistentListener(exit.onClick, menu.ExitGame);
    }

    static TextMeshProUGUI AddText(Transform parent, string name, string text, float size, FontStyles style,
                                   Vector2 position, Vector2 box)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = UILayer;
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = box;

        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        return tmp;
    }

    static Button AddButton(Transform parent, string name, string label, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = UILayer;
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(300f, 100f);

        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.65f, 0.85f, 1f);
        colors.pressedColor = new Color(0.4f, 0.75f, 1f);
        button.colors = colors;

        var text = AddText(go.transform, "Text", label, 44, FontStyles.Bold, Vector2.zero, rect.sizeDelta);
        text.color = new Color(0.1f, 0.1f, 0.1f);
        return button;
    }
}
