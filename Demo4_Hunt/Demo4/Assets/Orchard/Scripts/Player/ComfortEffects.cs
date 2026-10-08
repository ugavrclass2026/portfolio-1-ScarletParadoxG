using System.Collections;
using UnityEngine;

/// <summary>
/// Screen effects that make moving more comfortable. Sits on the camera.
/// - Fade: a black sheet in front of the eyes, used to hide the jump of a teleport.
/// - Vignette: while driving, the edges of the view (the side vision, where motion causes the most sickness)
///   close in to dark within a fifth of a second. The bottom of the view stays clear so the floor is always visible.
/// - Hedge check: if the player physically leans their head into a hedge or gate, the view goes black almost at once
///   instead of showing the inside of the wall.
/// </summary>
public class ComfortEffects : MonoBehaviour
{
    public static ComfortEffects Instance { get; private set; }

    // The vignette is a large sheet 1 m in front of the eyes. Being 1 m away (not right at the eyes) means both eyes
    // see it in nearly the same place. At full strength it is clear in the middle and black from about 39 degrees out.
    const float VignetteDistance = 1f;
    const float VignetteSize = 6f;
    const float VignetteDarkness = 1f;   // fully black at the outer edge
    const float VignetteInSpeed = 6f;   // full strength in about 0.17 s
    const float VignetteOutSpeed = 3f;

    const float HeadRadius = 0.15f;
    const float HedgeFadeInSpeed = 15f; // black in under 0.07 s
    const float HedgeFadeOutSpeed = 4f;

    Material fadeMaterial, vignetteMaterial;
    Transform vignetteSheet;
    float fade;            // 0 = clear, 1 = black (teleport fade)
    float hedgeFade;       // same, for a head inside a hedge
    float vignette, vignetteTarget;

    void Awake()
    {
        Instance = this;

        // Both sheets are children of the camera, so they always cover the view.
        // They draw on top of everything; the fade even covers the HUD, the vignette does not.
        vignetteMaterial = Palette.Transparent(Color.clear, Textures.Vignette, true, 3990);
        vignetteSheet = Shapes.Quad("Vignette", transform, new Vector3(0f, 0f, VignetteDistance), Vector2.one * VignetteSize, vignetteMaterial).transform;

        fadeMaterial = Palette.Transparent(Color.clear, null, true, 4100);
        Shapes.Quad("Fade", transform, new Vector3(0f, 0f, 0.1f), new Vector2(1f, 1f), fadeMaterial);
    }

    void LateUpdate()
    {
        bool headInHedge = Physics.CheckSphere(transform.position, HeadRadius, 1 << Layers.Solid, QueryTriggerInteraction.Ignore);
        hedgeFade = Mathf.MoveTowards(hedgeFade, headInHedge ? 1f : 0f, Time.deltaTime * (headInHedge ? HedgeFadeInSpeed : HedgeFadeOutSpeed));
        fadeMaterial.color = new Color(0f, 0f, 0f, Mathf.Max(fade, hedgeFade));

        float speed = vignetteTarget > vignette ? VignetteInSpeed : VignetteOutSpeed;
        vignette = Mathf.MoveTowards(vignette, vignetteTarget, Time.deltaTime * speed);
        vignetteMaterial.color = new Color(1f, 1f, 1f, vignette * VignetteDarkness);
        // While it grows, the sheet also shrinks from 1.6x to its normal size, so the dark edge sweeps inward.
        vignetteSheet.localScale = new Vector3(VignetteSize, VignetteSize, 1f) * Mathf.Lerp(1.6f, 1f, vignette);
    }

    /// <summary>0 = no vignette, 1 = full vignette. Called every frame by drive locomotion.</summary>
    public void SetVignette(float amount)
    {
        vignetteTarget = amount;
    }

    /// <summary>Fades the teleport sheet to "target" (0 clear, 1 black) over "seconds".</summary>
    public IEnumerator FadeTo(float target, float seconds)
    {
        float start = fade;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            fade = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }
        fade = target;
    }
}
