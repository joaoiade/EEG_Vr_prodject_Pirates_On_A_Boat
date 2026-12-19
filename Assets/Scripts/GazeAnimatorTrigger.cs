using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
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

    struct Running
    {
        public float stopAt;
        public int owner;
    }

    static readonly IComparer<RaycastHit> ByDistance =
        Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

    readonly Dictionary<Animator, Running> running = new Dictionary<Animator, Running>();
    readonly Dictionary<Animator, bool> drivable = new Dictionary<Animator, bool>();
    readonly HashSet<Animator> warned = new HashSet<Animator>();
    readonly List<Animator> scratch = new List<Animator>();
    readonly RaycastHit[] hits = new RaycastHit[16];

    Component target;
    float progress;
    bool fired;
    int boolHash;
    int currentOwner = -1;

    LineRenderer line, ringBack, ringFill;
    GameObject ring;
    Vector3[] unitCircle, backPositions;

    void Awake()
    {
        boolHash = Animator.StringToHash(boolName);
        if (gazeOrigin == null) Debug.LogError("[Gaze] Gaze Origin is empty. Drag CenterEyeAnchor into it.", this);

        if (showRay)
        {
            line = CreateLine("GazeRay", transform, false, 3100);
            line.startWidth = line.endWidth = rayWidth;
        }
        if (showRing) CreateRing();
    }

    void Start()
    {
        if (addCollidersToUIButtons) PrepareUIButtons();
    }

    void OnEnable()
    {
        if (line != null) line.enabled = true;
    }

    void OnDisable()
    {
        SetTarget(null);
        if (line != null) line.enabled = false;
        if (ring != null) ring.SetActive(false);
    }

    void Update()
    {
        if (gazeOrigin == null) return;

        Vector3 start = gazeOrigin.position;
        Vector3 dir = gazeOrigin.forward;
        Vector3 end = start + dir * maxDistance;
        float distance = maxDistance;

        if (Cast(start, dir, out var info, out var hit))
        {
            end = info.point;
            distance = info.distance > 0f ? info.distance : Vector3.Distance(start, end);
        }
        if (hit != target) SetTarget(hit);

        bool isButton = target is Button || target is GazeButton;
        bool usable = target != null && CanUse(target);
        bool ready = usable && (EmotivMentalCommandListener.IsFocused || (isButton && !buttonsNeedFocus));

        if (usable && !fired)
        {
            float delay = Mathf.Max(0.0001f, isButton ? buttonDelay : selectDelay);
            progress = Mathf.Clamp01(progress + (ready ? Time.deltaTime : -Time.deltaTime) / delay);
            if (progress >= 1f)
            {
                Fire(target);
                fired = true;
            }
        }

        if (fired && ready && target is Animator looked) KeepAlive(looked);
        StopExpired();

        Color c = !usable ? rayNothing : ready ? rayFocused : rayLooking;
        Debug.DrawLine(start, end, c);
        if (line != null)
        {
            line.SetPosition(0, start + dir * 0.1f);
            line.SetPosition(1, end);
            line.startColor = line.endColor = c;
        }
        DrawRing(usable && !fired, end, dir, distance);
    }

    public void SetOwner(int owner)
    {
        if (owner == currentOwner) return;
        currentOwner = owner;

        int background = 0;
        foreach (var pair in running)
        {
            if (pair.Value.owner == owner) scratch.Add(pair.Key);
            else background++;
        }
        foreach (var a in scratch) KeepAlive(a);
        scratch.Clear();

        if (background > 0) Log($"{background} animation(s) from other characters keep running in the background.");
    }

    void KeepAlive(Animator a) =>
        running[a] = new Running { stopAt = Time.time + keepAlive, owner = currentOwner };

    void StopExpired()
    {
        if (running.Count == 0) return;

        float now = Time.time;
        foreach (var pair in running)
            if (pair.Value.owner == currentOwner && now >= pair.Value.stopAt) scratch.Add(pair.Key);

        foreach (var a in scratch)
        {
            running.Remove(a);
            if (a == null) continue;
            a.SetBool(boolHash, false);
            Log("Stop " + a.name);
        }
        scratch.Clear();
    }

    bool Cast(Vector3 start, Vector3 dir, out RaycastHit best, out Component found)
    {
        int n = Physics.RaycastNonAlloc(start, dir, hits, maxDistance, layers, QueryTriggerInteraction.Collide);
        if (n == 0) n = Physics.SphereCastNonAlloc(start, radius, dir, hits, maxDistance, layers, QueryTriggerInteraction.Collide);

        best = default;
        found = null;
        if (n == 0) return false;
        if (n > 1) System.Array.Sort(hits, 0, n, ByDistance);

        best = hits[0];
        float limit = hits[0].distance + panelDepth;
        for (int i = 0; i < n && hits[i].distance <= limit; i++)
        {
            var t = Resolve(hits[i].collider);
            if (t == null) continue;

            if (t is Animator)
            {
                if (found == null) { found = t; best = hits[i]; }
                continue;
            }

            found = t;
            best = hits[i];
            break;
        }
        return true;
    }

    Component Resolve(Collider col)
    {
        var button = col.GetComponentInParent<Button>();
        if (button != null) return button;

        var gazeButton = col.GetComponentInParent<GazeButton>();
        if (gazeButton != null) return gazeButton;

        if (col.GetComponentInParent<Canvas>() != null) return null;

        var a = col.GetComponentInParent<Animator>();
        return a != null && gazeOrigin.IsChildOf(a.transform) ? null : a;
    }

    void SetTarget(Component next)
    {
        Log("Looking at: " + (next != null ? next.name : "nothing"));

        if (target is Button oldButton) SendPointer(oldButton, ExecuteEvents.pointerExitHandler);
        target = next;
        progress = 0f;
        fired = target is Animator a && running.ContainsKey(a);
        if (target is Button newButton) SendPointer(newButton, ExecuteEvents.pointerEnterHandler);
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
                Log("Start " + a.name);
                KeepAlive(a);
                a.SetBool(boolHash, true);
                break;

            case Button b:
                Log("Press button " + b.name);
                if (EventSystem.current != null)
                    ExecuteEvents.Execute(b.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                else
                    b.onClick.Invoke();
                break;

            case GazeButton g:
                Log("Press button " + g.name);
                g.Press();
                break;
        }
    }

    static void SendPointer<T>(Button b, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
    {
        if (b != null && EventSystem.current != null)
            ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current), handler);
    }

    bool CanDrive(Animator a)
    {
        if (!a.isActiveAndEnabled) return Refuse(a, "its Animator component is disabled");
        if (a.runtimeAnimatorController == null) return Refuse(a, "its Animator has no Controller assigned");
        if (drivable.TryGetValue(a, out bool ok)) return ok || Refuse(a, null);

        var parameters = a.parameters;
        var match = System.Array.Find(parameters, p => p.nameHash == boolHash);
        string problem = null;
        if (match == null)
        {
            var names = System.Array.ConvertAll(parameters, p => $"{p.name} ({p.type})");
            problem = $"its controller has no Bool called '{boolName}'. Parameters it has: " +
                      (names.Length > 0 ? string.Join(", ", names) : "none");
        }
        else if (match.type != AnimatorControllerParameterType.Bool)
        {
            problem = $"parameter '{boolName}' is a {match.type}, it must be a Bool";
        }

        drivable[a] = problem == null;
        return problem == null || Refuse(a, problem);
    }

    bool Refuse(Animator a, string problem)
    {
        if (problem != null && warned.Add(a))
            Debug.LogError($"[Gaze] Can't animate '{a.name}': {problem}.", a);
        return false;
    }

    void PrepareUIButtons()
    {
#if UNITY_2023_1_OR_NEWER
        var buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        var buttons = FindObjectsOfType<Button>(true);
#endif
        var canvases = new HashSet<Canvas>();
        foreach (var b in buttons)
        {
            var canvas = b.GetComponentInParent<Canvas>(true);
            if (canvas == null) continue;
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                Debug.LogWarning($"[Gaze] Button '{b.name}' skipped: Canvas '{canvas.name}' must be 'World Space'.", b);
                continue;
            }

            if (rayStopsAtCanvas && canvases.Add(canvas) && canvas.GetComponent<Collider>() == null)
                AddPanelCollider(canvas.gameObject, 1f, "Canvas");

            var col = b.GetComponent<Collider>();
            if (col == null)
            {
                AddPanelCollider(b.gameObject, 10f, "Button");
            }
            else
            {
                if (!col.enabled)
                {
                    col.enabled = true;
                    Log($"Button '{b.name}' had a disabled collider, switched it on.");
                }
                WarnIfLayerIgnored(b.gameObject, "Button");
            }
        }
    }

    void AddPanelCollider(GameObject go, float depth, string kind)
    {
        var rect = ((RectTransform)go.transform).rect;
        var box = go.AddComponent<BoxCollider>();
        box.center = rect.center;
        box.size = new Vector3(rect.width, rect.height, depth);
        box.isTrigger = true;
        WarnIfLayerIgnored(go, kind);
    }

    void WarnIfLayerIgnored(GameObject go, string kind)
    {
        if ((layers.value & (1 << go.layer)) == 0)
            Debug.LogWarning($"[Gaze] {kind} '{go.name}' is on layer '{LayerMask.LayerToName(go.layer)}', " +
                             "which isn't in Layers on GazeAnimatorTrigger, so the ray will ignore it.", go);
    }

    void CreateRing()
    {
        ring = new GameObject("GazeRing");
        ring.transform.SetParent(transform, false);

        ringBack = CreateLine("Background", ring.transform, true, 3101);
        ringBack.loop = true;
        ringBack.startColor = ringBack.endColor = ringBackground;
        ringBack.positionCount = ringSegments;

        ringFill = CreateLine("Fill", ring.transform, true, 3102);
        ringFill.startColor = ringFill.endColor = ringColor;
        ringFill.sortingOrder = 1;

        unitCircle = new Vector3[ringSegments + 1];
        for (int i = 0; i <= ringSegments; i++)
        {
            float a = Mathf.PI * 0.5f - Mathf.PI * 2f * i / ringSegments;
            unitCircle[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
        }
        backPositions = new Vector3[ringSegments];

        ring.SetActive(false);
    }

    void DrawRing(bool visible, Vector3 point, Vector3 dir, float distance)
    {
        if (ring == null) return;
        if (ring.activeSelf != visible) ring.SetActive(visible);
        if (!visible) return;

        ring.transform.SetPositionAndRotation(point - dir * 0.02f, Quaternion.LookRotation(dir));
        float r = ringSize * distance;
        float w = ringThickness * distance;

        for (int i = 0; i < ringSegments; i++) backPositions[i] = unitCircle[i] * r;
        ringBack.SetPositions(backPositions);
        ringBack.startWidth = ringBack.endWidth = w;

        ringFill.enabled = progress > 0.001f;
        if (!ringFill.enabled) return;

        int count = Mathf.Max(2, Mathf.CeilToInt(ringSegments * progress) + 1);
        float span = progress * Mathf.PI * 2f;
        ringFill.positionCount = count;
        ringFill.startWidth = ringFill.endWidth = w;
        for (int i = 0; i < count; i++)
        {
            float a = Mathf.PI * 0.5f - span * i / (count - 1);
            ringFill.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
        }
    }

    void Log(string message)
    {
        if (logChanges) Debug.Log("[Gaze] " + message);
    }

    static LineRenderer CreateLine(string name, Transform parent, bool local, int renderQueue)
    {
        var lr = new GameObject(name).AddComponent<LineRenderer>();
        lr.transform.SetParent(parent, false);
        lr.useWorldSpace = !local;
        lr.positionCount = 2;
        lr.numCapVertices = 2;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;

        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
        if (shader != null) lr.material = new Material(shader) { renderQueue = renderQueue };
        return lr;
    }
}
