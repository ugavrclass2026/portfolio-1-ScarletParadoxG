using TMPro;
using UnityEngine;

public enum FakeKind { Tomato, Ornament, ToyBall, Toadstool, Pomegranate, RedRock }

/// <summary>
/// Builds every prop from simple shapes: the apples and the red things pretending to be apples,
/// the items, and the furniture (stumps, benches, signs, the tree, the statue...).
/// Each function puts the prop's bottom at "position" and returns its root.
/// </summary>
public static class Props
{
    // ---------------------------------------------------------------- apples and fakes (all about 9 cm across)

    /// <summary>A real apple: streaky red skin, a stem and one leaf.</summary>
    public static Transform AppleModel(Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Apple", parent, position);
        Shapes.Sphere("Skin", root, new Vector3(0f, 0.042f, 0f), new Vector3(0.09f, 0.084f, 0.09f), Palette.AppleSkin);
        Shapes.Cylinder("Stem", root, new Vector3(0f, 0.09f, 0f), 0.007f, 0.03f, Palette.Stem);
        GameObject leaf = Shapes.Sphere("Leaf", root, new Vector3(0.016f, 0.095f, 0f), new Vector3(0.035f, 0.004f, 0.017f), Palette.LeafGreen);
        leaf.transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
        return root;
    }

    /// <summary>
    /// Something red and round that looks like an apple from a distance but obviously is not one up close.
    /// Fakes have no script: they cannot be picked up.
    /// </summary>
    public static Transform Fake(FakeKind kind, Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Fake " + kind, parent, position);
        switch (kind)
        {
            case FakeKind.Tomato:
                // Shiny and smooth, squashed flat, with a green star of leaves on top.
                Shapes.Sphere("Body", root, new Vector3(0f, 0.035f, 0f), new Vector3(0.09f, 0.068f, 0.09f), TomatoRed);
                for (int i = 0; i < 5; i++)
                {
                    GameObject sepal = Shapes.Box("Sepal", root, new Vector3(0f, 0.069f, 0f), new Vector3(0.008f, 0.004f, 0.045f), Palette.LeafGreen);
                    sepal.transform.localRotation = Quaternion.Euler(0f, i * 72f, 0f);
                }
                break;

            case FakeKind.Ornament:
                // A glossy Christmas bauble with a silver cap and hanging loop.
                Shapes.Sphere("Ball", root, new Vector3(0f, 0.043f, 0f), Vector3.one * 0.085f, OrnamentRed);
                Shapes.Cylinder("Cap", root, new Vector3(0f, 0.09f, 0f), 0.022f, 0.016f, Palette.Silver);
                GameObject loop = Shapes.Sphere("Loop", root, new Vector3(0f, 0.104f, 0f), new Vector3(0.016f, 0.016f, 0.004f), Palette.Silver);
                loop.transform.localScale = new Vector3(0.016f, 0.02f, 0.004f);
                break;

            case FakeKind.ToyBall:
                // A rubber ball with a white stripe around the middle.
                Shapes.Sphere("Ball", root, new Vector3(0f, 0.043f, 0f), Vector3.one * 0.086f, ToyBallMaterial);
                break;

            case FakeKind.Toadstool:
                // A red mushroom cap with white spots on a pale stem.
                Shapes.Cylinder("Stem", root, new Vector3(0f, 0.035f, 0f), 0.03f, 0.07f, Palette.WhitePaint);
                Shapes.Sphere("Cap", root, new Vector3(0f, 0.075f, 0f), new Vector3(0.11f, 0.055f, 0.11f), ToadstoolCap);
                break;

            case FakeKind.Pomegranate:
                // Darker red and dull, with a little crown on top.
                Shapes.Sphere("Body", root, new Vector3(0f, 0.042f, 0f), new Vector3(0.09f, 0.084f, 0.09f), PomegranateRed);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    Shapes.Box("Crown", root, new Vector3(Mathf.Cos(a) * 0.012f, 0.09f, Mathf.Sin(a) * 0.012f), new Vector3(0.008f, 0.018f, 0.008f), PomegranateRed);
                }
                break;

            case FakeKind.RedRock:
                // A faceted stone painted red, with a grey chip showing.
                Shapes.Blob("Rock", root, new Vector3(0f, 0.035f, 0f), new Vector3(0.1f, 0.07f, 0.085f), PaintedRock);
                Shapes.Blob("Chip", root, new Vector3(0.03f, 0.05f, -0.02f), new Vector3(0.035f, 0.025f, 0.03f), Palette.Stone);
                break;
        }
        return root;
    }

    static Material tomatoRed, ornamentRed, toyBall, toadstoolCap, pomegranateRed, paintedRock;
    static Material TomatoRed => tomatoRed ??= Palette.Lit(new Color(0.95f, 0.18f, 0.08f), null, 0.75f);
    static Material OrnamentRed => ornamentRed ??= Palette.Lit(new Color(0.75f, 0.03f, 0.05f), null, 0.95f, 0.7f);
    static Material ToyBallMaterial => toyBall ??= Palette.Lit(Color.white, Textures.Stripe, 0.6f);
    static Material ToadstoolCap => toadstoolCap ??= Palette.Lit(Color.white, Textures.Dots, 0.4f);
    static Material PomegranateRed => pomegranateRed ??= Palette.Lit(new Color(0.5f, 0.05f, 0.08f), null, 0.3f);
    static Material PaintedRock => paintedRock ??= Palette.Lit(new Color(0.72f, 0.12f, 0.1f), null, 0.15f);

    // ---------------------------------------------------------------- items

    /// <summary>The model of an item, standing about 5 cm above "position", with a soft glow under it.</summary>
    public static Transform ItemModel(ItemType type, Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group(type.ToString(), parent, position);
        root.localScale = Vector3.one * 1.4f; // a bit larger than life, so items are easy to spot
        GameObject halo = Shapes.Quad("Glow", root, new Vector3(0f, 0.01f, 0f), new Vector2(0.3f, 0.3f), HaloMaterial);
        halo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

        switch (type)
        {
            case ItemType.SilverKey:
            case ItemType.GoldKey:
                Material metal = type == ItemType.SilverKey ? Palette.Silver : Palette.Gold;
                // An upright key: a ring of beads at the top, a shaft down, two teeth sticking out.
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Shapes.Sphere("Bow", root, new Vector3(Mathf.Cos(a) * 0.035f, 0.21f + Mathf.Sin(a) * 0.035f, 0f), Vector3.one * 0.018f, metal);
                }
                Shapes.Box("Shaft", root, new Vector3(0f, 0.115f, 0f), new Vector3(0.014f, 0.13f, 0.01f), metal);
                Shapes.Box("Tooth", root, new Vector3(0.018f, 0.065f, 0f), new Vector3(0.024f, 0.016f, 0.01f), metal);
                Shapes.Box("Tooth", root, new Vector3(0.015f, 0.09f, 0f), new Vector3(0.018f, 0.014f, 0.01f), metal);
                break;

            case ItemType.AppleRadar:
                // A little handheld radar: green case, round screen, antenna.
                Transform radar = Shapes.Group("Body", root, new Vector3(0f, 0.12f, 0f));
                radar.localRotation = Quaternion.Euler(-20f, 0f, 0f);
                Shapes.Box("Case", radar, Vector3.zero, new Vector3(0.13f, 0.15f, 0.035f), Palette.Lit(new Color(0.2f, 0.35f, 0.22f), null, 0.4f));
                Shapes.Quad("Screen", radar, new Vector3(0f, 0.015f, -0.0181f), new Vector2(0.1f, 0.1f), Palette.Transparent(Color.white, Icons.Radar, false, 2600));
                Shapes.Cylinder("Antenna", radar, new Vector3(0.045f, 0.12f, 0f), 0.006f, 0.1f, Palette.Iron);
                Shapes.Sphere("Tip", radar, new Vector3(0.045f, 0.17f, 0f), Vector3.one * 0.016f, Palette.Unlit(new Color(1f, 0.3f, 0.25f)));
                break;

            case ItemType.AppleScanner:
                // A wand: dark handle, round brass head with a green light.
                Transform scanner = Shapes.Group("Body", root, new Vector3(0f, 0.06f, 0f));
                scanner.localRotation = Quaternion.Euler(0f, 0f, 25f);
                Shapes.Cylinder("Handle", scanner, new Vector3(0f, 0.06f, 0f), 0.03f, 0.13f, Palette.Iron);
                GameObject head = Shapes.Cylinder("Head", scanner, new Vector3(0f, 0.15f, 0f), 0.1f, 0.025f, Palette.Gold);
                head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Shapes.Sphere("Light", scanner, new Vector3(0f, 0.15f, -0.014f), Vector3.one * 0.03f, Palette.Unlit(new Color(0.3f, 1f, 0.45f)));
                break;
        }
        return root;
    }

    static Material halo;
    static Material HaloMaterial => halo ??= Palette.Transparent(new Color(1f, 0.9f, 0.5f, 0.5f), Textures.Soft, false, 2600);

    // ---------------------------------------------------------------- furniture

    /// <summary>A tree stump to show small things on. Returns the height of its top.</summary>
    public static float Stump(Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Stump", parent, position);
        Shapes.Cylinder("Trunk", root, new Vector3(0f, 0.22f, 0f), 0.42f, 0.44f, Palette.Bark, true);
        Shapes.Cylinder("Rings", root, new Vector3(0f, 0.445f, 0f), 0.38f, 0.01f, Palette.Wood);
        Shapes.ShadowUnder(root, Vector3.zero, 0.8f);
        return 0.45f;
    }

    /// <summary>A wooden crate. Returns the height of its top.</summary>
    public static float Crate(Transform parent, Vector3 position, float size)
    {
        Transform root = Shapes.Group("Crate", parent, position);
        Shapes.Box("Box", root, new Vector3(0f, size / 2f, 0f), Vector3.one * size, Palette.Wood, true);
        foreach (float y in new[] { 0.02f, size - 0.02f })
            Shapes.Box("Band", root, new Vector3(0f, y, 0f), new Vector3(size + 0.01f, 0.03f, size + 0.01f), Palette.DarkWood);
        Shapes.ShadowUnder(root, Vector3.zero, size * 1.8f);
        return size;
    }

    /// <summary>A stone column for keys to float above. Returns the height of its top.</summary>
    public static float Pedestal(Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Pedestal", parent, position);
        Shapes.Box("Foot", root, new Vector3(0f, 0.06f, 0f), new Vector3(0.5f, 0.12f, 0.5f), Palette.Marble, true);
        Shapes.Cylinder("Column", root, new Vector3(0f, 0.5f, 0f), 0.3f, 0.8f, Palette.Marble, true);
        Shapes.Box("Top", root, new Vector3(0f, 0.93f, 0f), new Vector3(0.42f, 0.06f, 0.42f), Palette.Marble, true);
        Shapes.ShadowUnder(root, Vector3.zero, 1f);
        return 0.96f;
    }

    /// <summary>A small round table. Returns the height of its top.</summary>
    public static float Table(Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Table", parent, position);
        Shapes.Cylinder("Top", root, new Vector3(0f, 0.74f, 0f), 0.7f, 0.04f, Palette.Wood, true);
        Shapes.Cylinder("Leg", root, new Vector3(0f, 0.37f, 0f), 0.08f, 0.72f, Palette.DarkWood, true);
        Shapes.Cylinder("Foot", root, new Vector3(0f, 0.02f, 0f), 0.4f, 0.04f, Palette.DarkWood);
        Shapes.ShadowUnder(root, Vector3.zero, 1f);
        return 0.76f;
    }

    /// <summary>A wooden bench "length" long, along its local x. Seat top is 0.45 m high.</summary>
    public static void Bench(Transform parent, Vector3 position, float yaw, float length)
    {
        Transform root = Shapes.Group("Bench", parent, position, yaw);
        Shapes.Box("Seat", root, new Vector3(0f, 0.42f, 0f), new Vector3(length, 0.06f, 0.42f), Palette.Wood, true);
        Shapes.Box("Back", root, new Vector3(0f, 0.7f, 0.19f), new Vector3(length, 0.22f, 0.04f), Palette.Wood, true);
        foreach (float x in new[] { -length / 2f + 0.15f, length / 2f - 0.15f })
            Shapes.Box("Leg", root, new Vector3(x, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.36f), Palette.Iron);
        Shapes.ShadowUnder(root, Vector3.zero, length + 0.3f);
    }

    /// <summary>
    /// A wooden board on two posts with writing on its front. The front faces "toward" (usually the viewer).
    /// </summary>
    public static void SignBoard(Transform parent, Vector3 position, Vector3 toward, Vector2 size, float bottom, string text, float fontSize)
    {
        Transform root = Shapes.Group("Sign", parent, position);
        root.rotation = Quaternion.LookRotation(-Flat(toward), Vector3.up);

        float centerY = bottom + size.y / 2f;
        foreach (float x in new[] { -size.x / 2f + 0.05f, size.x / 2f - 0.05f })
            Shapes.Box("Post", root, new Vector3(x, centerY / 2f + 0.1f, 0.03f), new Vector3(0.07f, centerY + 0.2f, 0.07f), Palette.DarkWood, true);
        Shapes.Box("Board", root, new Vector3(0f, centerY, 0f), new Vector3(size.x, size.y, 0.04f), Palette.DarkWood, true);
        Shapes.Box("Roof", root, new Vector3(0f, bottom + size.y + 0.03f, 0f), new Vector3(size.x + 0.1f, 0.05f, 0.12f), Palette.DarkWood);
        Shapes.Quad("Paper", root, new Vector3(0f, centerY, -0.021f), new Vector2(size.x - 0.08f, size.y - 0.08f), Palette.Paper);

        TextMeshPro label = Labels.Create("Text", root, new Vector3(0f, centerY, -0.024f), text, fontSize, size.x - 0.14f, new Color(0.18f, 0.11f, 0.05f));
        label.rectTransform.sizeDelta = new Vector2(size.x - 0.14f, size.y - 0.12f);
        label.alignment = TextAlignmentOptions.Center;
        Shapes.ShadowUnder(root, Vector3.zero, size.x + 0.2f);
    }

    /// <summary>A signpost with an arrow-shaped board pointing along "direction", labelled on both sides.</summary>
    public static void ArrowSign(Transform parent, Vector3 position, Vector3 direction, string text)
    {
        Transform root = Shapes.Group("Arrow Sign", parent, position);
        // Local +x is the way the arrow points.
        root.rotation = Quaternion.LookRotation(Vector3.Cross(Flat(direction), Vector3.up), Vector3.up);

        Shapes.Box("Post", root, new Vector3(0f, 1.1f, 0f), new Vector3(0.08f, 2.2f, 0.08f), Palette.DarkWood, true);
        Shapes.Box("Board", root, new Vector3(0.3f, 1.95f, 0f), new Vector3(0.7f, 0.28f, 0.04f), Palette.Paper);
        GameObject tip = Shapes.Box("Tip", root, new Vector3(0.65f, 1.95f, 0f), new Vector3(0.198f, 0.198f, 0.04f), Palette.Paper);
        tip.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Color ink = new Color(0.25f, 0.15f, 0.08f);
        Labels.Create("Front", root, new Vector3(0.32f, 1.95f, -0.022f), "<b>" + text, 1f, 0.65f, ink);
        TextMeshPro back = Labels.Create("Back", root, new Vector3(0.32f, 1.95f, 0.022f), "<b>" + text, 1f, 0.65f, ink);
        back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Shapes.ShadowUnder(root, Vector3.zero, 0.5f);
    }

    /// <summary>The tree in room T: thick trunk, two branches and a leafy crown.</summary>
    public static void Tree(Transform parent, Vector3 position)
    {
        Transform root = Shapes.Group("Tree", parent, position);
        Shapes.Cylinder("Trunk", root, new Vector3(0f, 1.05f, 0f), 0.36f, 2.1f, Palette.Bark, true);
        GameObject branchA = Shapes.Cylinder("Branch", root, new Vector3(-0.35f, 1.9f, 0.25f), 0.14f, 1.1f, Palette.Bark);
        branchA.transform.localRotation = Quaternion.Euler(30f, 0f, 35f);
        GameObject branchB = Shapes.Cylinder("Branch", root, new Vector3(0.35f, 1.95f, 0.3f), 0.12f, 1f, Palette.Bark);
        branchB.transform.localRotation = Quaternion.Euler(30f, 0f, -40f);

        Shapes.Blob("Crown", root, new Vector3(0f, 2.75f, 0.2f), new Vector3(2.4f, 1.5f, 2.3f), Palette.Leaves);
        Shapes.Blob("Crown", root, new Vector3(-0.7f, 2.45f, 0.6f), new Vector3(1.5f, 1.1f, 1.4f), Palette.Leaves);
        Shapes.Blob("Crown", root, new Vector3(0.75f, 2.5f, 0.7f), new Vector3(1.4f, 1.1f, 1.5f), Palette.Leaves);
        Shapes.Blob("Crown", root, new Vector3(0.1f, 2.4f, 1.0f), new Vector3(1.4f, 0.9f, 1.2f), Palette.Leaves);
        Shapes.ShadowUnder(root, new Vector3(0f, 0f, 0.4f), 3.2f);
    }

    /// <summary>Hangs a prop from a thin stalk, so it looks like it grows on (or hangs from) the tree above.</summary>
    public static void Hanger(Transform parent, Vector3 position, float length)
    {
        Shapes.Cylinder("Stalk", parent, position + Vector3.up * length / 2f, 0.006f, length, Palette.Stem);
    }

    /// <summary>
    /// The statue in room R: a stone gardener on a wide base, facing "toward", holding one arm out.
    /// Returns the point in its open hand (something red sits there).
    /// </summary>
    public static Vector3 Statue(Transform parent, Vector3 position, Vector3 toward)
    {
        Transform root = Shapes.Group("Statue", parent, position);
        root.rotation = Quaternion.LookRotation(Flat(toward), Vector3.up);

        Shapes.Box("Base", root, new Vector3(0f, 0.3f, 0f), new Vector3(1.3f, 0.6f, 1.3f), Palette.Stone, true);
        Shapes.Box("Base Trim", root, new Vector3(0f, 0.61f, 0f), new Vector3(1.36f, 0.04f, 1.36f), Palette.Marble);
        Transform figure = Shapes.Group("Gardener", root, new Vector3(0f, 0.63f, -0.15f));
        Shapes.Cylinder("Legs", figure, new Vector3(0f, 0.4f, 0f), 0.34f, 0.8f, Palette.Stone, true);
        Shapes.Blob("Body", figure, new Vector3(0f, 1.05f, 0f), new Vector3(0.5f, 0.75f, 0.36f), Palette.Stone);
        Shapes.Sphere("Head", figure, new Vector3(0f, 1.58f, 0f), Vector3.one * 0.27f, Palette.Stone);
        Shapes.Cylinder("Hat", figure, new Vector3(0f, 1.7f, 0f), 0.46f, 0.03f, Palette.Stone);
        Shapes.Cylinder("Hat Top", figure, new Vector3(0f, 1.76f, 0f), 0.24f, 0.12f, Palette.Stone);
        GameObject armOut = Shapes.Cylinder("Arm", figure, new Vector3(0.2f, 1.15f, 0.25f), 0.1f, 0.55f, Palette.Stone);
        armOut.transform.localRotation = Quaternion.Euler(70f, 0f, 0f);
        GameObject armDown = Shapes.Cylinder("Arm", figure, new Vector3(-0.3f, 0.95f, 0f), 0.1f, 0.55f, Palette.Stone);
        armDown.transform.localRotation = Quaternion.Euler(0f, 0f, -12f);
        Shapes.Sphere("Hand", figure, new Vector3(0.2f, 1.22f, 0.5f), new Vector3(0.12f, 0.06f, 0.12f), Palette.Stone);
        Shapes.ShadowUnder(root, Vector3.zero, 2f);
        return figure.TransformPoint(new Vector3(0.2f, 1.25f, 0.5f));
    }

    /// <summary>A round leafy bush, sometimes with pale blossoms.</summary>
    public static void Bush(Transform parent, Vector3 position, float size, bool blossoms)
    {
        Transform root = Shapes.Group("Bush", parent, position);
        Shapes.Blob("Leaves", root, new Vector3(0f, size * 0.4f, 0f), new Vector3(size, size * 0.8f, size), Palette.Leaves);
        if (blossoms)
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Shapes.Blob("Blossom", root, new Vector3(Mathf.Cos(a) * size * 0.38f, size * (0.45f + 0.15f * (i % 2)), Mathf.Sin(a) * size * 0.38f), Vector3.one * size * 0.16f, Palette.Blossom);
            }
        Shapes.ShadowUnder(root, Vector3.zero, size * 1.4f);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.normalized;
    }
}
