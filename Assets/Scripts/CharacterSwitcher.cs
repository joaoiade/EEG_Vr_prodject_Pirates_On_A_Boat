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
    [Tooltip("Off: the rig keeps its own facing, so the switch panel stays to the side. On: wherever you are looking becomes the new facing.")]
    [SerializeField] bool turnToHeadDirection = false;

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

    Transform CurrentAnchor => Current >= 0 ? characters[Current].viewAnchor : null;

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
        if (!HasAnchor(first)) yield break;

        Take(first);
        MoveTo(characters[first].viewAnchor);
    }

    void LateUpdate()
    {
        if (!followAnchor || IsSwitching) return;
        var anchor = CurrentAnchor;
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
        if (!HasAnchor(index)) return;
        StartCoroutine(SwitchRoutine(index));
    }

    public void SwitchNext()
    {
        if (characters.Count > 0) SwitchTo((Current + 1) % characters.Count);
    }

    IEnumerator SwitchRoutine(int next)
    {
        IsSwitching = true;
        yield return null;

        if (logChanges) Debug.Log($"[Switch] {NameOf(Current)} -> {NameOf(next)}");
        SetGaze(false);

        yield return Fade(1f);
        Release(Current);
        Take(next);
        MoveTo(characters[next].viewAnchor);
        yield return Fade(0f);

        SetGaze(true);
        IsSwitching = false;
        Switched?.Invoke(next);
    }

    bool HasAnchor(int i)
    {
        if (characters[i].viewAnchor != null) return true;
        Debug.LogError($"[Switch] '{characters[i].name}' has no View Anchor.", this);
        return false;
    }

    void Take(int i)
    {
        Current = i;
        if (gazeTrigger != null) gazeTrigger.SetOwner(i);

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

    void MoveTo(Transform anchor)
    {
        float current = turnToHeadDirection ? Yaw(head.forward) : Yaw(rig.forward);
        rig.RotateAround(head.position, Vector3.up, Mathf.DeltaAngle(current, Yaw(anchor.forward)));
        rig.position += anchor.position - head.position;
        lastAnchorPos = anchor.position;
    }

    static float Yaw(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    string NameOf(int i) => i >= 0 && i < characters.Count ? characters[i].name : "nobody";

    void SetGaze(bool on)
    {
        if (switchPanel != null) switchPanel.SetActive(on);
        if (gazeTrigger != null) gazeTrigger.enabled = on;
    }

    void CreateFade()
    {
        var shader = fadeShader != null ? fadeShader : Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[Switch] No fade shader found, switching without a fade.", this);
            return;
        }

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "SwitchFade";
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
