using UnityEngine;

public class AnimatorBoolSwitch : MonoBehaviour
{
    [SerializeField] Animator animator;
    [Tooltip("Must match the Bool parameter name in the Animator window exactly.")]
    [SerializeField] string boolName = "Active";

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator == null) Debug.LogError("[AnimatorBoolSwitch] No Animator found. Drag one into the Animator slot.", this);
    }

    public void SetBool(bool value)
    {
        if (animator != null) animator.SetBool(boolName, value);
    }

    public void TurnOn() => SetBool(true);

    public void TurnOff() => SetBool(false);
}
