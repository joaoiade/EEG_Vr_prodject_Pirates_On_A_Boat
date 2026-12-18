using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class GazeAnimatorTrigger : MonoBehaviour
{
    [SerializeField] Transform gazeOrigin;
    [SerializeField] float maxDistance = 10f;
    [Tooltip("Used only when the thin centre ray misses. Lower it if buttons sit close together.")]
    [SerializeField] float radius = 0.1f;
    [Tooltip("Must include the layers of your animated objects AND your buttons (UI is layer 5).")]
    [SerializeField] LayerMask layers = ~0;
    [SerializeField] float keepAlive = 15f;

    [Header("Dwell times (length of the loading ring)")]
    [Tooltip("Seconds of looking + focus before an Animator starts.")]
    [SerializeField] float selectDelay = 1f;
    [Tooltip("Seconds of looking before a button is pressed.")]
    [SerializeField] float buttonDelay = 1f;
    [SerializeField] bool buttonsNeedFocus = true;

    [Header("Animator")]
    [Tooltip("Must match the Bool parameter name in the Animator window exactly.")]
    [SerializeField] string boolName = "Active";

    [Header("UI buttons")]
    [Tooltip("Adds a BoxCollider to every Button on a world-space canvas, so the ray can hit it.")]
    [SerializeField] bool addCollidersToUIButtons = true;
    [Tooltip("Adds a thin collider to each world-space canvas with buttons, so the ray stops at the panel instead of passing through it.")]
    [SerializeField] bool rayStopsAtCanvas = true;
    [Tooltip("A button up to this far (m) behind the first thing the ray hits still counts, so buttons win over their own panel.")]
    [SerializeField] float panelDepth = 0.05f;

    [Header("Loading ring")]
    [SerializeField] bool showRing = true;
    [Tooltip("Ring radius as a fraction of the distance, so it looks the same size near or far.")]
    [SerializeField] float ringSize = 0.025f;
    [SerializeField] float ringThickness = 0.004f;
    [SerializeField] Color ringColor = new Color(0.2f, 0.9f, 1f, 1f);
    [SerializeField] Color ringBackground = new Color(1f, 1f, 1f, 0.25f);
    [SerializeField, Range(8, 128)] int ringSegments = 64;

    [Header("Ray visual")]
    [SerializeField] bool showRay = true;
    [SerializeField] float rayWidth = 0.005f;
    [SerializeField] Color rayNothing = Color.white;
    [SerializeField] Color rayLooking = Color.yellow;
    [SerializeField] Color rayFocused = Color.green;
    [SerializeField] bool logChanges = true;

    readonly Dictionary<Animator, float> stopAt = new Dictionary<Animator, float>();
    readonly List<Animator> expired = new List<Animator>();
    readonly HashSet<Animator> warned = new HashSet<Animator>();

    readonly RaycastHit[] hits = new RaycastHit[16];
    Collider lastCollider;
    Component target;
    float progress;
    bool fired;
    int boolHash;

    LineRenderer line;
    GameObject ringRoot;
    LineRenderer ringBack, ringFill;

    void Awake()
    {
        boolHash = Animator.StringToHash(boolName);
        if (gazeOrigin == null) Debug.LogError("[Gaze] Gaze Origin is empty. Drag CenterEyeAnchor into it.", this);
        if (showRay) line = CreateLine("GazeRay", transform, rayWidth, false, 3100);
        if (showRing) CreateRing();
    }

    void Start()
    {
        Debug.Log($"[Gaze] Running on '{name}'. Layers: {LayersToText(layers)}. Add colliders: {addCollidersToUIButtons}");
        if (addCollidersToUIButtons) AddUIButtonColliders();
    }

    void OnDisable()
    {
        SetTarget(null);
        if (ringRoot != null) ringRoot.SetActive(false);
    }

    void Update()
    {
        if (gazeOrigin == null) return;
        float dt = Time.deltaTime;

        Vector3 start = gazeOrigin.position;
        Vector3 dir = gazeOrigin.forward;
        Vector3 end = start + dir * maxDistance;
        Component hit = null;
        float hitDistance = maxDistance;

        if (Cast(start, dir, out RaycastHit info, out hit))
        {
            if (info.collider != lastCollider && logChanges)
                Debug.Log($"[Gaze] Ray hits collider '{info.collider.name}' (layer {LayerMask.LayerToName(info.collider.gameObject.layer)})");
            lastCollider = info.collider;
            end = info.point;
            hitDistance = info.distance > 0f ? info.distance : Vector3.Distance(start, info.point);
        }
        else lastCollider = null;

        if (hit != target) SetTarget(hit);

        bool focused = EmotivMentalCommandListener.IsFocused;
        bool isButton = target is Button || target is GazeButton;
        bool usable = target != null && CanUse(target);
        bool ready = usable && (focused || (isButton && !buttonsNeedFocus));
        float delay = Mathf.Max(0.0001f, isButton ? buttonDelay : selectDelay);

        if (usable && !fired)
        {
            progress = Mathf.Clamp01(progress + (ready ? dt : -dt) / delay);
            if (progress >= 1f)
            {
                Fire(target);
                fired = true;
            }
        }

        if (fired && ready && target is Animator running)
            stopAt[running] = Time.time + keepAlive;

        foreach (var pair in stopAt)
            if (Time.time >= pair.Value) expired.Add(pair.Key);
        foreach (var a in expired)
        {
            if (a != null)
            {
                a.SetBool(boolHash, false);
                if (logChanges) Debug.Log("[Gaze] Stop " + a.name);
            }
            stopAt.Remove(a);
        }
        expired.Clear();

        Color c = !usable ? rayNothing : (ready ? rayFocused : rayLooking);
        Debug.DrawLine(start, end, c);
        if (line != null)
        {
            line.SetPosition(0, start + dir * 0.1f);
            line.SetPosition(1, end);
            line.startColor = line.endColor = c;
        }

        DrawRing(usable && !fired, end, dir, hitDistance, progress);
    }

    bool Cast(Vector3 start, Vector3 dir, out RaycastHit best, out Component found)
    {
        int n = Physics.RaycastNonAlloc(start, dir, hits, maxDistance, layers, QueryTriggerInteraction.Collide);
        if (n == 0) n = Physics.SphereCastNonAlloc(start, radius, dir, hits, maxDistance, layers, QueryTriggerInteraction.Collide);

        best = default;
        found = null;
        if (n == 0) return false;

        System.Array.Sort(hits, 0, n, ByDistance);
        best = hits[0];

        float limit = hits[0].distance + panelDepth;
        for (int i = 0; i < n && hits[i].distance <= limit; i++)
        {
            var t = Resolve(hits[i].collider);
            if (t == null) continue;
            best = hits[i];
            found = t;
            break;
        }
        return true;
    }

    static readonly IComparer<RaycastHit> ByDistance =
        Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

    static Component Resolve(Collider col)
    {
        var ui = col.GetComponentInParent<Button>();
        if (ui != null) return ui;
        var gb = col.GetComponentInParent<GazeButton>();
        if (gb != null) return gb;
        return col.GetComponentInParent<Animator>();
    }

    void SetTarget(Component next)
    {
        if (logChanges)
            Debug.Log("[Gaze] Looking at: " + (next != null ? next.name : "nothing"));

        if (target is Button oldButton) PointerEvent(oldButton, ExecuteEvents.pointerExitHandler);
        target = next;
        progress = 0f;

        fired = target is Animator a && stopAt.ContainsKey(a);

        if (target is Button newButton) PointerEvent(newButton, ExecuteEvents.pointerEnterHandler);
    }

    bool CanUse(Component t)
    {
        switch (t)
        {
            case Button b: return b.isActiveAndEnabled && b.IsInteractable();
            case GazeButton g: return g.isActiveAndEnabled;
            case Animator a: return CanDrive(a);
            default: return false;
        }
    }

    void Fire(Component t)
    {
        switch (t)
        {
            case Animator a:
                if (logChanges) Debug.Log("[Gaze] Start " + a.name);
                stopAt[a] = Time.time + keepAlive;
                a.SetBool(boolHash, true);
                break;

            case Button b:
                if (logChanges) Debug.Log("[Gaze] Press button " + b.name);
                if (EventSystem.current != null)
                    ExecuteEvents.Execute(b.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                else
                    b.onClick.Invoke();
                break;

            case GazeButton g:
                if (logChanges) Debug.Log("[Gaze] Press button " + g.name);
                g.Press();
                break;
        }
    }

    static void PointerEvent<T>(Button b, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
    {
        if (b == null || EventSystem.current == null) return;
        ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current), handler);
    }

    bool CanDrive(Animator a)
    {
        string problem = null;
        if (!a.isActiveAndEnabled) problem = "its Animator component is disabled";
        else if (a.runtimeAnimatorController == null) problem = "its Animator has no Controller assigned";
        else
        {
            bool found = false;
            foreach (var p in a.parameters)
            {
                if (p.nameHash != boolHash) continue;
                found = true;
                if (p.type != AnimatorControllerParameterType.Bool)
                    problem = $"parameter '{boolName}' is a {p.type}, it must be a Bool";
            }
            if (!found)
            {
                var names = new List<string>();
                foreach (var p in a.parameters) names.Add($"{p.name} ({p.type})");
                problem = $"its controller has no Bool called '{boolName}'. Parameters it has: " +
                          (names.Count > 0 ? string.Join(", ", names) : "none");
            }
        }

        if (problem != null && warned.Add(a))
            Debug.LogError($"[Gaze] Can't animate '{a.name}': {problem}.", a);
        return problem == null;
    }

    void AddUIButtonColliders()
    {
#if UNITY_2023_1_OR_NEWER
        var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        var buttons = FindObjectsOfType<Button>(true);
#endif
        Debug.Log($"[Gaze] Found {buttons.Length} UI Button(s).");
        var blockedCanvases = new HashSet<Canvas>();
        foreach (var b in buttons)
        {
            var canvas = b.GetComponentInParent<Canvas>(true);
            if (canvas == null)
            {
                Debug.LogWarning($"[Gaze] Button '{b.name}' skipped: it isn't inside a Canvas.", b);
                continue;
            }
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                Debug.LogWarning($"[Gaze] Button '{b.name}' skipped: Canvas '{canvas.name}' is '{canvas.renderMode}', it must be 'World Space'.", b);
                continue;
            }

            if (rayStopsAtCanvas && blockedCanvases.Add(canvas)) AddCanvasCollider(canvas);

            var rect = ((RectTransform)b.transform).rect;
            var box = b.GetComponent<BoxCollider>();
            string action = "already had a Box Collider";
            if (box == null && b.GetComponent<Collider>() == null)
            {
                box = b.gameObject.AddComponent<BoxCollider>();
                box.center = rect.center;
                box.size = new Vector3(rect.width, rect.height, 10f);
                box.isTrigger = true;
                action = "added a Box Collider";
            }

            Vector3 world = box != null ? Vector3.Scale(box.size, b.transform.lossyScale) : Vector3.zero;
            Debug.Log($"[Gaze] Button '{b.name}': {action}, layer '{LayerMask.LayerToName(b.gameObject.layer)}', " +
                      $"size {world.x:0.###} x {world.y:0.###} m, active {b.gameObject.activeInHierarchy}.", b);

            if ((layers.value & (1 << b.gameObject.layer)) == 0)
                Debug.LogWarning($"[Gaze] Button '{b.name}' is on layer '{LayerMask.LayerToName(b.gameObject.layer)}', " +
                                 "which isn't in Layers on GazeAnimatorTrigger, so the ray will ignore it.", b);
        }
    }

    void AddCanvasCollider(Canvas canvas)
    {
        if (canvas.GetComponent<Collider>() != null) return;
        var rect = ((RectTransform)canvas.transform).rect;
        var box = canvas.gameObject.AddComponent<BoxCollider>();
        box.center = rect.center;
        box.size = new Vector3(rect.width, rect.height, 1f);
        box.isTrigger = true;
        Debug.Log($"[Gaze] Canvas '{canvas.name}': added a Box Collider so the ray stops at the panel.", canvas);

        if ((layers.value & (1 << canvas.gameObject.layer)) == 0)
            Debug.LogWarning($"[Gaze] Canvas '{canvas.name}' is on layer '{LayerMask.LayerToName(canvas.gameObject.layer)}', " +
                             "which isn't in Layers on GazeAnimatorTrigger, so the ray will still pass through it.", canvas);
    }

    static string LayersToText(LayerMask mask)
    {
        if (mask.value == ~0) return "Everything";
        if (mask.value == 0) return "Nothing";
        var names = new List<string>();
        for (int i = 0; i < 32; i++)
            if ((mask.value & (1 << i)) != 0)
            {
                string n = LayerMask.LayerToName(i);
                names.Add(string.IsNullOrEmpty(n) ? i.ToString() : n);
            }
        return string.Join(", ", names);
    }

    void CreateRing()
    {
        ringRoot = new GameObject("GazeRing");
        ringRoot.transform.SetParent(transform, false);
        ringBack = CreateLine("Background", ringRoot.transform, 0f, true, 3101);
        ringFill = CreateLine("Fill", ringRoot.transform, 0f, true, 3102);
        ringBack.loop = true;
        ringBack.startColor = ringBack.endColor = ringBackground;
        ringFill.startColor = ringFill.endColor = ringColor;
        ringFill.sortingOrder = 1;
        ringRoot.SetActive(false);
    }

    void DrawRing(bool visible, Vector3 point, Vector3 viewDir, float distance, float fill)
    {
        if (ringRoot == null) return;
        if (ringRoot.activeSelf != visible) ringRoot.SetActive(visible);
        if (!visible) return;

        ringRoot.transform.SetPositionAndRotation(point - viewDir * 0.02f, Quaternion.LookRotation(viewDir));
        float r = ringSize * distance;
        float w = ringThickness * distance;
        SetArc(ringBack, 1f, r, w, false);
        SetArc(ringFill, fill, r, w, true);
        ringFill.enabled = fill > 0.001f;
    }

    void SetArc(LineRenderer lr, float fill, float r, float w, bool open)
    {
        int count = open ? Mathf.Max(2, Mathf.CeilToInt(ringSegments * fill) + 1) : ringSegments;
        lr.positionCount = count;
        lr.startWidth = lr.endWidth = w;
        float span = open ? fill * Mathf.PI * 2f : Mathf.PI * 2f * (count - 1) / count;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.PI * 0.5f - span * i / (count - 1);
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
    }

    static LineRenderer CreateLine(string name, Transform parent, float width, bool local, int renderQueue)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = !local;
        lr.startWidth = lr.endWidth = width;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null)
        {
            lr.material = new Material(shader);
            lr.material.renderQueue = renderQueue;
        }
        return lr;
    }
}