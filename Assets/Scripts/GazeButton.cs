using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class GazeButton : MonoBehaviour
{
    public UnityEvent OnPressed;

    [SerializeField] bool punchOnPress = true;

    Vector3 baseScale;
    Coroutine punch;

    void Awake() => baseScale = transform.localScale;

    void OnDisable()
    {
        punch = null;
        transform.localScale = baseScale;
    }

    public void Press()
    {
        OnPressed.Invoke();
        if (!punchOnPress) return;
        if (punch != null) StopCoroutine(punch);
        punch = StartCoroutine(Punch());
    }

    IEnumerator Punch()
    {
        transform.localScale = baseScale * 0.9f;
        yield return new WaitForSeconds(0.15f);
        transform.localScale = baseScale;
        punch = null;
    }
}
