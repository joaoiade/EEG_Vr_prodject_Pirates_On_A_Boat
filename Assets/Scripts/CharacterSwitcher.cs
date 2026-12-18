using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class CharacterSwitcher : MonoBehaviour
{
    [Serializable]
    public class Character
    {
        public string name = "Character";
        [Tooltip("Empty object where your eyes go when you control this character. Blue (Z) arrow = facing.")]
        public Transform viewAnchor;
        [Tooltip("Optional: the gaze button that switches to this character. Greyed out while you already are them.")]
        public Button switchButton;
        [Tooltip("Hidden while you control this character, e.g. its head mesh so you don't see inside it.")]
        public Renderer[] hideWhileControlled;
        [Tooltip("Runs when you take control, e.g. stop its background routine.")]
        public UnityEvent onControlled;
        [Tooltip("Runs when you switch away, e.g. set an Animator Bool so it keeps doing something on its own.")]
        public UnityEvent onReleased;
    }

    [SerializeField] Transform rig;
    [SerializeField] Transform head;
    [SerializeField] GazeAnimatorTrigger gazeTrigger;
    [SerializeField] List<Character> characters = new List<Character>();
    [SerializeField] int startCharacter = 0;
    [Tooltip("The rig follows the View Anchor when it moves (e.g. the anchor is a child of a walking character). Position only.")]
    [SerializeField] bool followAnchor = true;

    [Header("Switch panel")]
    [Tooltip("Optional: the canvas with the switch buttons. Hidden during the switch.")]
    [SerializeField] GameObject switchPanel;

    [Header("Transition")]
    [Tooltip("Seconds to fade to black, and again to fade back in.")]
    [SerializeField] float fadeTime = 0.35f;
    [Tooltip("Leave empty to use Sprites/Default.")]
    [SerializeField] Shader fadeShader;
    [SerializeField] bool logChanges = true;

    public int Current { get; private set; } = -1;
    public bool IsSwitching { get; private set; }
    public event Action<int> Switched;

    Material fadeMat;
    MeshRenderer fadeRenderer;
    Vector3 lastAnchorPos;
    readonly List<LineRenderer> hiddenLines = new List<LineRenderer>();

    void Awake()
    {
        if (rig == null) rig = transform;
        if (gazeTrigger == null) gazeTrigger = GetComponent<GazeAnimatorTrigger>();
        if (head == null) Debug.LogError("[Switch] Head is empty. Drag CenterEyeAnchor into it.", this);
        else CreateFade();
    }

    IEnumerator Start()
    {
        yield return null;
        yield return null;
        if (head == null) yield break;
        if (characters.Count == 0) { Debug.LogError("[Switch] The Characters list is empty.", this); yield break; }

        int first = Mathf.Clamp(startCharacter, 0, characters.Count - 1);
        var anchor = characters[first].viewAnchor;
        if (anchor == null) { Debug.LogError($"[Switch] '{characters[first].name}' has no View Anchor.", this); yield break; }

        Take(first);
        PlaceEyes(anchor.position, Yaw(anchor.forward));
        lastAnchorPos = anchor.position;
    }

    void LateUpdate()
    {
        if (!followAnchor || IsSwitching || Current < 0) return;
        var anchor = characters[Current].viewAnchor;
        if (anchor == null) return;
        rig.position += anchor.position - lastAnchorPos;
        lastAnchorPos = anchor.position;
    }

    void OnDestroy()
    {
        if (fadeMat != null) Destroy(fadeMat);
    }

    public void SwitchTo(int index)
    {
        if (IsSwitching || head == null || index == Current || index < 0 || index >= characters.Count) return;
        if (characters[index].viewAnchor == null)
        {
            Debug.LogError($"[Switch] '{characters[index].name}' has no View Anchor.", this);
            return;
        }
        IsSwitching = true;
        StartCoroutine(SwitchRoutine(index));
    }

    public void SwitchNext()
    {
        if (characters.Count > 0) SwitchTo((Current + 1) % characters.Count);
    }

    IEnumerator SwitchRoutine(int next)
    {
        yield return null;

        if (logChanges) Debug.Log($"[Switch] {NameOf(Current)} -> {NameOf(next)}");
        PauseGaze(true);
        if (switchPanel != null) switchPanel.SetActive(false);

        var to = characters[next];
        yield return Fade(1f);

        Release(Current);
        Take(next);
        PlaceEyes(to.viewAnchor.position, Yaw(to.viewAnchor.forward));
        lastAnchorPos = to.viewAnchor.position;
        yield return Fade(0f);

        if (switchPanel != null) switchPanel.SetActive(true);
        PauseGaze(false);
        IsSwitching = false;
        Switched?.Invoke(next);
    }

    void Take(int i)
    {
        Current = i;
        var c = characters[i];
        SetVisible(c, false);
        c.onControlled?.Invoke();
        for (int k = 0; k < characters.Count; k++)
            if (characters[k].switchButton != null) characters[k].switchButton.interactable = k != Current;
    }

    void Release(int i)
    {
        if (i < 0) return;
        var c = characters[i];
        SetVisible(c, true);
        c.onReleased?.Invoke();
    }

    static void SetVisible(Character c, bool visible)
    {
        if (c.hideWhileControlled == null) return;
        foreach (var r in c.hideWhileControlled)
            if (r != null) r.enabled = visible;
    }

    void PlaceEyes(Vector3 eyes, float yaw)
    {
        rig.RotateAround(head.position, Vector3.up, Mathf.DeltaAngle(Yaw(head.forward), yaw));
        rig.position += eyes - head.position;
    }

    static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    string NameOf(int i) => i >= 0 && i < characters.Count ? characters[i].name : "nobody";

    void PauseGaze(bool pause)
    {
        if (gazeTrigger == null) return;
        if (pause)
        {
            gazeTrigger.enabled = false;
            hiddenLines.Clear();
            foreach (var lr in gazeTrigger.GetComponentsInChildren<LineRenderer>())
                if (lr.enabled) { lr.enabled = false; hiddenLines.Add(lr); }
        }
        else
        {
            foreach (var lr in hiddenLines)
                if (lr != null) lr.enabled = true;
            hiddenLines.Clear();
            gazeTrigger.enabled = true;
        }
    }

    void CreateFade()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "SwitchFade";
        go.layer = 2;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        go.transform.localScale = Vector3.one * 2f;

        var shader = fadeShader != null ? fadeShader : Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[Switch] No fade shader found, switching without a fade.", this);
            Destroy(go);
            return;
        }
        fadeMat = new Material(shader) { renderQueue = 5000 };
        fadeRenderer = go.GetComponent<MeshRenderer>();
        fadeRenderer.sharedMaterial = fadeMat;
        fadeRenderer.shadowCastingMode = ShadowCastingMode.Off;
        fadeRenderer.receiveShadows = false;
        SetFade(0f);
    }

    void SetFade(float alpha)
    {
        if (fadeMat == null) return;
        fadeMat.color = new Color(0f, 0f, 0f, alpha);
        fadeRenderer.enabled = alpha > 0.001f;
    }

    IEnumerator Fade(float to)
    {
        if (fadeMat == null) yield break;
        float from = fadeMat.color.a;
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / fadeTime));
            yield return null;
        }
        SetFade(to);
    }
}