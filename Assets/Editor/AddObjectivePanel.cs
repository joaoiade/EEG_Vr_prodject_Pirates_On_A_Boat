using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class AddObjectivePanel
{
    const string ScenePath = "Assets/Scenes/Start.unity";
    const string MenuName = "MainMenu";
    const string PanelName = "ObjectivePanel";

    const string Objective =
        "<size=24><b>Your mission</b></size>\n\n" +
        "You are the Captain of a pirate crew, and your mind gives the orders.\n\n" +
        "<b>Look</b> at a pirate and <b>focus</b> to put them to work. They keep working for a few seconds after you look away.\n\n" +
        "<b>Level 1:</b> keep all 3 of the Captain's pirates working at the same time.\n\n" +
        "<b>Level 2:</b> switch between the Captain and the Carpenter and keep all 6 pirates working together.\n\n" +
        "To press a button, look at it until the circle fills.";

    [MenuItem("Tools/Pirates/Add Objective Panel to Start")]
    static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Add Objective Panel", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();

        var menu = all.FirstOrDefault(t => t.name == MenuName && t.GetComponent<Canvas>() != null);
        if (menu == null)
        {
            Debug.LogError($"[Start] No canvas called '{MenuName}' in the Start scene.");
            return;
        }

        foreach (var old in all.Where(t => t != null && t.name == PanelName).ToList())
            Object.DestroyImmediate(old.gameObject);

        var menuRect = (RectTransform)menu;
        var size = new Vector2(260f, 330f);

        var panel = new GameObject(PanelName, typeof(RectTransform), typeof(Image));
        panel.layer = menu.gameObject.layer;
        panel.transform.SetParent(menu, false);
        var rect = (RectTransform)panel.transform;
        rect.sizeDelta = size;
        rect.anchoredPosition = new Vector2(menuRect.rect.width / 2f + 20f + size.x / 2f, 0f);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);

        var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = panel.layer;
        textObject.transform.SetParent(panel.transform, false);
        var textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16f, 16f);
        textRect.offsetMax = new Vector2(-16f, -16f);

        var text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = Objective;
        text.fontSize = 14f;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        panel.GetComponent<Image>().raycastTarget = false;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = panel;

        Debug.Log($"[Start] Added '{PanelName}' to the right of '{MenuName}'. Edit its text on {PanelName} > Text.");
    }
}
