using System;
using UnityEngine;

/// <summary>
/// The small pictures used on the HUD and the map boards, painted in code.
/// Each shape is described by a "distance" function: negative inside the shape, positive outside.
/// Painting a shape colors every pixel whose distance is below zero, with a soft one-pixel edge.
/// </summary>
public static class Icons
{
    public static Texture2D AppleFull => appleFull ??= MakeApple(true);
    public static Texture2D AppleEmpty => appleEmpty ??= MakeApple(false);
    public static Texture2D SilverKey => silverKey ??= MakeKey(new Color(0.85f, 0.87f, 0.92f));
    public static Texture2D GoldKey => goldKey ??= MakeKey(new Color(1f, 0.78f, 0.25f));
    public static Texture2D Radar => radar ??= MakeRadar();
    public static Texture2D Scanner => scanner ??= MakeScanner();
    public static Texture2D Star => star ??= MakeStar();
    public static Texture2D Panel => panel ??= MakeRoundedRect(300, 60, 14);
    public static Texture2D SquarePanel => squarePanel ??= MakeRoundedRect(64, 64, 12);

    static Texture2D appleFull, appleEmpty, silverKey, goldKey, radar, scanner, star, panel, squarePanel;

    public static Texture2D ForItem(ItemType type)
    {
        switch (type)
        {
            case ItemType.SilverKey: return SilverKey;
            case ItemType.GoldKey: return GoldKey;
            case ItemType.AppleRadar: return Radar;
            case ItemType.AppleScanner: return Scanner;
            default: return null;
        }
    }

    // ---------------------------------------------------------------- the icons (coordinates run 0..1, y up)

    static Texture2D MakeApple(bool full)
    {
        var canvas = new Canvas(64);
        Color skin = full ? new Color(0.85f, 0.1f, 0.08f) : new Color(0.62f, 0.64f, 0.6f, 0.8f);
        Color stem = full ? new Color(0.35f, 0.22f, 0.1f) : new Color(0.62f, 0.64f, 0.6f, 0.8f);
        Color leaf = full ? new Color(0.3f, 0.65f, 0.2f) : new Color(0.7f, 0.72f, 0.68f, 0.8f);

        // Two overlapping circles make the apple's dip at the top.
        canvas.Paint(p => Mathf.Min(Circle(p, new Vector2(0.38f, 0.44f), 0.29f), Circle(p, new Vector2(0.62f, 0.44f), 0.29f)), skin);
        canvas.Paint(p => Segment(p, new Vector2(0.5f, 0.66f), new Vector2(0.54f, 0.88f), 0.03f), stem);
        canvas.Paint(p => Ellipse(p, new Vector2(0.67f, 0.8f), new Vector2(0.12f, 0.06f)), leaf);
        if (full)
            canvas.Paint(p => Circle(p, new Vector2(0.36f, 0.56f), 0.06f), new Color(1f, 0.7f, 0.65f, 0.7f));
        return canvas.ToTexture("Apple");
    }

    static Texture2D MakeKey(Color metal)
    {
        var canvas = new Canvas(64);
        canvas.Paint(p => Mathf.Abs(Circle(p, new Vector2(0.28f, 0.62f), 0.16f)) - 0.05f, metal);  // the ring
        canvas.Paint(p => Box(p, new Vector2(0.6f, 0.5f), new Vector2(0.28f, 0.045f)), metal);     // the shaft
        canvas.Paint(p => Box(p, new Vector2(0.78f, 0.4f), new Vector2(0.035f, 0.08f)), metal);    // teeth
        canvas.Paint(p => Box(p, new Vector2(0.65f, 0.41f), new Vector2(0.035f, 0.06f)), metal);
        return canvas.ToTexture("Key");
    }

    static Texture2D MakeRadar()
    {
        var canvas = new Canvas(64);
        Color line = new Color(0.5f, 1f, 0.55f);
        Vector2 center = new Vector2(0.5f, 0.5f);
        canvas.Paint(p => Circle(p, center, 0.44f), new Color(0.05f, 0.2f, 0.08f));
        canvas.Paint(p => Mathf.Abs(Circle(p, center, 0.42f)) - 0.02f, line);
        canvas.Paint(p => Mathf.Abs(Circle(p, center, 0.27f)) - 0.015f, line * 0.8f);
        canvas.Paint(p => Mathf.Abs(Circle(p, center, 0.12f)) - 0.015f, line * 0.8f);
        canvas.Paint(p => Segment(p, center, new Vector2(0.78f, 0.75f), 0.02f), line);
        canvas.Paint(p => Circle(p, new Vector2(0.67f, 0.32f), 0.05f), new Color(1f, 0.25f, 0.2f));
        return canvas.ToTexture("Radar");
    }

    static Texture2D MakeScanner()
    {
        var canvas = new Canvas(64);
        Color body = new Color(0.95f, 0.75f, 0.3f);
        canvas.Paint(p => Segment(p, new Vector2(0.3f, 0.18f), new Vector2(0.45f, 0.48f), 0.07f), new Color(0.35f, 0.3f, 0.28f)); // handle
        canvas.Paint(p => Circle(p, new Vector2(0.5f, 0.58f), 0.15f), body);                                                    // head
        canvas.Paint(p => Circle(p, new Vector2(0.5f, 0.58f), 0.06f), new Color(0.2f, 0.9f, 0.4f));                            // light
        // Sound waves coming off the head
        canvas.Paint(p => Arc(p, new Vector2(0.5f, 0.58f), 0.27f, 0.02f), body);
        canvas.Paint(p => Arc(p, new Vector2(0.5f, 0.58f), 0.37f, 0.02f), body * 0.85f);
        return canvas.ToTexture("Scanner");
    }

    static Texture2D MakeStar()
    {
        var canvas = new Canvas(64);
        canvas.Paint(p => StarShape(p, new Vector2(0.5f, 0.5f), 0.45f, 0.2f), new Color(1f, 0.85f, 0.2f));
        canvas.Paint(p => StarShape(p, new Vector2(0.5f, 0.5f), 0.32f, 0.13f), new Color(1f, 0.55f, 0.1f));
        return canvas.ToTexture("Star");
    }

    // White rounded rectangle (tinted by the material). Used as the background of panels and buttons.
    // Works in pixels: a box shrunk by the corner radius, then grown back by it, has rounded corners.
    static Texture2D MakeRoundedRect(int width, int height, float radius)
    {
        var pixels = new Color[width * height];
        Vector2 half = new Vector2(width / 2f, height / 2f);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float d = Box(new Vector2(x + 0.5f, y + 0.5f), half, half - Vector2.one * radius) - radius;
                pixels[y * width + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
        return Textures.Make("RoundedRect", width, height, pixels, false);
    }

    // ---------------------------------------------------------------- distance functions

    static float Circle(Vector2 p, Vector2 center, float radius) => Vector2.Distance(p, center) - radius;

    static float Ellipse(Vector2 p, Vector2 center, Vector2 radii)
    {
        Vector2 d = new Vector2((p.x - center.x) / radii.x, (p.y - center.y) / radii.y);
        return (d.magnitude - 1f) * Mathf.Min(radii.x, radii.y);
    }

    static float Box(Vector2 p, Vector2 center, Vector2 half)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half;
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
    }

    // A line with round ends, "width" thick on each side.
    static float Segment(Vector2 p, Vector2 a, Vector2 b, float width)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t) - width;
    }

    // Part of a ring above the center (between 30 and 150 degrees).
    static float Arc(Vector2 p, Vector2 center, float radius, float width)
    {
        Vector2 d = p - center;
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        if (angle < 35f || angle > 145f)
            return 1f;
        return Mathf.Abs(d.magnitude - radius) - width;
    }

    // A five-pointed star: the outline moves between the outer and inner radius around the circle.
    static float StarShape(Vector2 p, Vector2 center, float outer, float inner)
    {
        Vector2 d = p - center;
        float angle = Mathf.Atan2(d.x, d.y);
        float sector = Mathf.PI * 2f / 5f;
        float a = Mathf.Abs(Mathf.Repeat(angle, sector) - sector / 2f) / (sector / 2f); // 1 at a point, 0 at an inner corner
        float edge = Mathf.Lerp(inner, outer, a);
        return d.magnitude - edge;
    }

    /// <summary>A square of pixels that shapes are painted onto, starting fully see-through.</summary>
    class Canvas
    {
        readonly int size;
        readonly Color[] pixels;

        public Canvas(int size)
        {
            this.size = size;
            pixels = new Color[size * size];
        }

        public void Paint(Func<Vector2, float> distance, Color color)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float coverage = Mathf.Clamp01(0.5f - distance(p) * size) * color.a;
                    if (coverage <= 0f)
                        continue;
                    // Lay the new color over what is already there (standard "over" blending).
                    Color below = pixels[y * size + x];
                    float alpha = coverage + below.a * (1f - coverage);
                    Color mixed = (color * coverage + below * below.a * (1f - coverage)) / alpha;
                    mixed.a = alpha;
                    pixels[y * size + x] = mixed;
                }
        }

        public Texture2D ToTexture(string name)
        {
            return Textures.Make(name, size, pixels, false);
        }
    }
}
