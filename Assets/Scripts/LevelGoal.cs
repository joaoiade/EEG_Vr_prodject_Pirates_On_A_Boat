using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public class LevelGoal : MonoBehaviour
{
    [Tooltip("The pirates that must all be animating at the same time.")]
    [SerializeField] Animator[] pirates;
    [Tooltip("Must match the Bool parameter name in the Animator window exactly.")]
    [SerializeField] string boolName = "Active";
    [Tooltip("Seconds all pirates must keep animating together to win.")]
    [SerializeField] float holdSeconds = 3f;

    [Header("After winning")]
    [Tooltip("Scene to load. It must be in File > Build Profiles.")]
    [SerializeField] string nextScene = "Level2";
    [Tooltip("Seconds the 'Level complete' message stays before the fade.")]
    [SerializeField] float messageSeconds = 3f;
    [SerializeField] float fadeTime = 0.5f;

    [Header("Text in front of you")]
    [Tooltip("CenterEyeAnchor. The texts are placed in front of it.")]
    [SerializeField] Transform head;
    [SerializeField] bool showProgress = true;
    [SerializeField] Color textColor = Color.white;

    public bool Won { get; private set; }

    int boolHash;
    int lastActive = -1;
    float heldFor;
    TextMeshPro progressText, messageText;
    Material fadeMat;
    MeshRenderer fadeRenderer;

    void Awake()
    {
        boolHash = Animator.StringToHash(boolName);
        if (pirates == null || pirates.Length == 0) Debug.LogError("[Level] The Pirates list is empty.", this);
        if (head == null)
        {
            Debug.LogError("[Level] Head is empty. Drag CenterEyeAnchor into it.", this);
            return;
        }

        if (showProgress) progressText = CreateText("LevelProgress", new Vector3(0f, -0.3f, 1.2f), 0.35f);
        messageText = CreateText("LevelMessage", new Vector3(0f, 0.05f, 1.2f), 1f);
        CreateFade();
    }

    void OnDestroy()
    {
        if (fadeMat != null) Destroy(fadeMat);
    }

    void Update()
    {
        if (Won || pirates == null || pirates.Length == 0) return;

        int active = 0;
        foreach (var p in pirates)
            if (p != null && p.isActiveAndEnabled && p.GetBool(boolHash)) active++;

        bool all = active == pirates.Length;
        heldFor = all ? heldFor + Time.deltaTime : 0f;

        if (active != lastActive)
        {
            lastActive = active;
            Debug.Log($"[Level] Pirates working: {active}/{pirates.Length}");
        }

        if (progressText != null)
            progressText.text = all
                ? $"All pirates working! Keep it up... {Mathf.CeilToInt(Mathf.Max(0f, holdSeconds - heldFor))}"
                : $"Pirates working: {active}/{pirates.Length}";

        if (heldFor >= holdSeconds) StartCoroutine(Win());
    }

    IEnumerator Win()
    {
        Won = true;
        Debug.Log($"[Level] Complete! Loading '{nextScene}'.");

        if (progressText != null) progressText.text = "";
        if (messageText != null) messageText.text = "Level complete!";

        yield return new WaitForSeconds(messageSeconds);

        if (fadeMat != null)
        {
            for (float t = 0f; t < fadeTime; t += Time.deltaTime)
            {
                SetFade(t / fadeTime);
                yield return null;
            }
            SetFade(1f);
        }

        SceneManager.LoadScene(nextScene);
    }

    TextMeshPro CreateText(string name, Vector3 localPosition, float fontSize)
    {
        var go = new GameObject(name);
        go.transform.SetParent(head, false);
        go.transform.localPosition = localPosition;

        var tmp = go.AddComponent<TextMeshPro>();
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = textColor;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
        tmp.text = "";
        return tmp;
    }

    void CreateFade()
    {
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "LevelFade";
        go.layer = 2;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        go.transform.localScale = Vector3.one * 2f;

        fadeMat = new Material(shader) { renderQueue = 5000 };
        fadeRenderer = go.GetComponent<MeshRenderer>();
        fadeRenderer.sharedMaterial = fadeMat;
        fadeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        fadeRenderer.receiveShadows = false;
        SetFade(0f);
    }

    void SetFade(float alpha)
    {
        fadeMat.color = new Color(0f, 0f, 0f, alpha);
        fadeRenderer.enabled = alpha > 0.001f;
    }
}
