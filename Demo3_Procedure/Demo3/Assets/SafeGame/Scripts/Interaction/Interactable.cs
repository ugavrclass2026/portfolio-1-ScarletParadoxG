using UnityEngine;

/// <summary>
/// Base class for anything a hand can use: buttons and grabbable objects.
/// The HandController finds the closest enabled Interactable and highlights it.
/// Disable the component to make the object unusable (for example a locked door).
/// </summary>
[RequireComponent(typeof(Highlight))]
public abstract class Interactable : MonoBehaviour
{
    public Highlight Highlight { get; private set; }

    protected virtual void Awake()
    {
        Highlight = GetComponent<Highlight>();
    }
}
