using UnityEngine;
using UnityEngine.Rendering;

public class ScreenDim : MonoBehaviour
{
    [Tooltip("CenterEyeAnchor. The dim layer is attached to it so it always covers your whole view.")]
    [SerializeField] Transform head;
    [SerializeField] Color color = new Color(0f, 0f, 0f, 0.15f);

    GameObject quad;
    Material material;

    void Start()
    {
        if (head == null)
        {
            Debug.LogError("[ScreenDim] Head is empty. Drag CenterEyeAnchor into it.", this);
            return;
        }

        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return;

        quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "ScreenDim";
        quad.layer = 2;
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(head, false);
        quad.transform.localPosition = new Vector3(0f, 0f, 0.3f);
        quad.transform.localScale = new Vector3(3f, 3f, 1f);

        material = new Material(shader) { renderQueue = 2990, color = color };
        var r = quad.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        quad.SetActive(enabled);
    }

    void OnEnable()
    {
        if (quad != null) quad.SetActive(true);
    }

    void OnDisable()
    {
        if (quad != null) quad.SetActive(false);
    }

    void OnDestroy()
    {
        if (quad != null) Destroy(quad);
        if (material != null) Destroy(material);
    }
}
