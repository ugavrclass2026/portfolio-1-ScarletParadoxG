using UnityEngine;

/// <summary>
/// All materials, made in code from four template materials in Assets/Orchard/Resources
/// (keeping the templates in Resources makes sure their shaders are included in the build).
/// Colors are chosen to sit together: warm wood, deep hedge greens, soft stone, and red only for apples
/// and the things pretending to be apples.
/// </summary>
public static class Palette
{
    // Shared materials. Each is made once, the first time it is used.
    public static Material Hedge => hedge ??= Lit(Color.white, Textures.Hedge, 0.05f);
    public static Material Grass => grass ??= Lit(Color.white, Textures.Grass, 0.05f);
    public static Material Meadow => meadow ??= Lit(Color.white, Textures.Meadow, 0.05f);
    public static Material OutsideGrass => outsideGrass ??= Lit(Color.white, Textures.OutsideGrass, 0f);
    public static Material Gravel => gravel ??= Lit(Color.white, Textures.Gravel, 0.1f);
    public static Material Flagstone => flagstone ??= Lit(Color.white, Textures.Flagstone, 0.15f);
    public static Material Marble => marble ??= Lit(Color.white, Textures.Marble, 0.5f);
    public static Material FloorPlanks => floorPlanks ??= Lit(Color.white, Textures.Planks, 0.25f);
    public static Material Wood => wood ??= Lit(new Color(0.85f, 0.75f, 0.65f), Textures.Planks, 0.2f);
    public static Material DarkWood => darkWood ??= Lit(new Color(0.5f, 0.4f, 0.35f), Textures.Planks, 0.2f);
    public static Material Bark => bark ??= Lit(Color.white, Textures.Bark, 0.05f);
    public static Material Leaves => leaves ??= Lit(new Color(0.75f, 0.9f, 0.7f), Textures.Hedge, 0.05f);
    public static Material Stone => stone ??= Lit(Color.white, Textures.Stone, 0.1f);
    public static Material Iron => iron ??= Lit(new Color(0.18f, 0.18f, 0.2f), null, 0.5f, 0.8f);
    public static Material Silver => silver ??= Lit(new Color(0.85f, 0.87f, 0.9f), null, 0.85f, 1f);
    public static Material Gold => gold ??= Lit(new Color(1f, 0.75f, 0.25f), null, 0.85f, 1f);
    public static Material Paper => paper ??= Lit(new Color(0.95f, 0.9f, 0.78f), null, 0.1f);
    public static Material RedBarn => redBarn ??= Lit(new Color(0.6f, 0.16f, 0.12f), Textures.Planks, 0.1f);
    public static Material WhitePaint => whitePaint ??= Lit(new Color(0.92f, 0.9f, 0.85f), null, 0.2f);
    public static Material Roof => roof ??= Lit(new Color(0.3f, 0.28f, 0.3f), Textures.Planks, 0.1f);
    public static Material Blossom => blossom ??= Lit(new Color(1f, 0.85f, 0.9f), Textures.Hedge, 0.05f);
    public static Material Shadow => shadow ??= Transparent(new Color(0f, 0f, 0f, 0.45f), Textures.Soft, false, 2550);

    // Apples and the fakes.
    public static Material AppleSkin => appleSkin ??= Lit(Color.white, Textures.AppleSkin, 0.55f);
    public static Material Stem => stem ??= Lit(new Color(0.3f, 0.2f, 0.1f), null, 0.1f);
    public static Material LeafGreen => leafGreen ??= Lit(new Color(0.25f, 0.55f, 0.15f), null, 0.3f);

    static Material hedge, grass, meadow, outsideGrass, gravel, flagstone, marble, floorPlanks, wood, darkWood, bark, leaves;
    static Material stone, iron, silver, gold, paper, redBarn, whitePaint, roof, blossom, shadow, appleSkin, stem, leafGreen;

    // ---------------------------------------------------------------- making materials

    /// <summary>A normal lit material (URP Lit). Smoothness makes it shiny, metallic makes it look like metal.</summary>
    public static Material Lit(Color color, Texture texture = null, float smoothness = 0.2f, float metallic = 0f)
    {
        var material = new Material(Resources.Load<Material>("LitTemplate"));
        material.SetColor("_BaseColor", color);
        if (texture != null)
            material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        return Keep(material);
    }

    /// <summary>Ignores lighting: always shows exactly this color. Used for glowing things, screens and maps.</summary>
    public static Material Unlit(Color color, Texture texture = null)
    {
        var material = new Material(Resources.Load<Material>("UnlitTemplate"));
        material.SetColor("_BaseColor", color);
        if (texture != null)
            material.SetTexture("_BaseMap", texture);
        return Keep(material);
    }

    /// <summary>
    /// See-through and unlit. With "onTop" it draws over everything (HUD, menu, fade); without it,
    /// walls still hide it (soft shadows). "queue" sets the drawing order: higher draws later, on top.
    /// </summary>
    public static Material Transparent(Color color, Texture texture, bool onTop, int queue)
    {
        var material = new Material(Resources.Load<Material>("TransparentTemplate"));
        material.SetColor("_Color", color);
        material.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
        material.SetFloat("_ZTest", onTop ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
        material.renderQueue = queue;
        return Keep(material);
    }

    /// <summary>The material for text that draws on top of everything (HUD and menu).</summary>
    public static Material TextOnTop(int queue)
    {
        var material = new Material(Resources.Load<Material>("TextOverlay"));
        material.renderQueue = queue;
        return Keep(material);
    }

    // Materials made in code would normally be thrown away when the scene reloads; these are reused instead.
    static Material Keep(Material material)
    {
        material.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return material;
    }
}
