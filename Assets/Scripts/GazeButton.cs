using UnityEngine;
using UnityEngine.Events;

public class GazeButton : MonoBehaviour
{
    public UnityEvent OnPressed;
    
    [SerializeField] bool punchOnPress =  true;

    private Vector3 baseScale;
    private float punchUntil;
    
    void Awake() => baseScale = transform.localScale;

    public void Press()
    {
        OnPressed.Invoke();
        if (punchOnPress) punchUntil = Time.time + 0.15f;
    }

    void Update()
    {
        if (!punchOnPress) return;
        transform.localScale = Time.time < punchUntil ? baseScale * 0.9f: baseScale;
    }
}
