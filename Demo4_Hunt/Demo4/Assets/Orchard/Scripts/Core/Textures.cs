using UnityEngine;

/// <summary>
/// Every texture in the game is painted here in code, pixel by pixel, so the project needs no image files.
/// Most of them tile (the right edge matches the left edge) so they can repeat along hedges and floors.
/// </summary>
public static class Textures
{
    public static Texture2D Hedge => hedge ??= MakeHedge();
    public static Texture2D Grass => grass ??= MakeGrass(new Color(0.36f, 0.52f, 0.2f), new Color(0.5f, 0.42f, 0.25f), 0.25f, 11);
    public static Texture2D Meadow => meadow ??= MakeGrass(new Color(0.4f, 0.6f, 0.22f), new Color(0.95f, 0.9f, 0.5f), 0.06f, 12);
    public static Texture2D OutsideGrass => outsideGrass ??= MakeGrass(new Color(0.33f, 0.5f, 0.2f), new Color(0.42f, 0.55f, 0.24f), 0.5f, 13);
    public static Texture2D Gravel => gravel ??= MakeGravel();
    public static Texture2D Flagstone => flagstone ??= MakeTiles(new Color(0.62f, 0.6f, 0.55f), 2, 0.05f, 21);
    public static Texture2D Marble => marble ??= MakeMarble();
    public static Texture2D Planks => planks ??= MakePlanks(new Color(0.55f, 0.38f, 0.22f), 31);
    public static Texture2D Bark => bark ??= MakeBark();
    public static Texture2D AppleSkin => appleSkin ??= MakeAppleSkin();
    public static Texture2D Stripe => stripe ??= MakeStripe();
    public static Texture2D Dots => dots ??= MakeDots();
    public static Texture2D Stone => stone ??= MakeStone();
    public static Texture2D Soft => soft ??= MakeSoftCircle();
    public static Texture2D Vignette => vignette ??= MakeVignette();

    static Texture2D hedge, grass, meadow, outsideGrass, gravel, flagstone, marble, planks, bark;
    static Texture2D appleSkin, stripe, dots, stone, soft, vignette;

    // ---------------------------------------------------------------- the textures

    // Overlapping leaves of slightly different greens over a dark gap color.
    static Texture2D MakeHedge()
    {
        const int size = 128;
        var random = new System.Random(5);
        Color[] pixels = Fill(size, new Color(0.08f, 0.17f, 0.07f));

        for (int i = 0; i < 900; i++)
        {
            float cx = (float)random.NextDouble() * size;
            float cy = (float)random.NextDouble() * size;
            float radius = 2.5f + (float)random.NextDouble() * 3.5f;
            float shade = (float)random.NextDouble();
            Color leaf = Color.Lerp(new Color(0.13f, 0.3f, 0.1f), new Color(0.32f, 0.52f, 0.2f), shade);
            DrawLeaf(pixels, size, cx, cy, radius, (float)random.NextDouble() * Mathf.PI, leaf);
        }
        return Make("Hedge", size, pixels, true);
    }

    static Texture2D MakeGrass(Color baseColor, Color speckColor, float speckAmount, int seed)
    {
        const int size = 128;
        var random = new System.Random(seed);
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = TileNoise(x, y, size, 16, seed) * 0.6f + TileNoise(x, y, size, 4, seed + 1) * 0.4f;
                Color c = baseColor * (0.8f + 0.35f * n);
                if (random.NextDouble() < speckAmount * 0.15f)
                    c = Color.Lerp(c, speckColor, 0.7f);
                // short dark and light streaks read as blades of grass
                if (random.NextDouble() < 0.08)
                    c *= 0.75f;
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Grass", size, pixels, true);
    }

    static Texture2D MakeGravel()
    {
        const int size = 128;
        var random = new System.Random(7);
        Color[] pixels = Fill(size, new Color(0.55f, 0.5f, 0.42f));
        for (int i = 0; i < 1400; i++)
        {
            float cx = (float)random.NextDouble() * size;
            float cy = (float)random.NextDouble() * size;
            float shade = 0.6f + (float)random.NextDouble() * 0.6f;
            DrawCircle(pixels, size, cx, cy, 1f + (float)random.NextDouble() * 1.8f, new Color(0.62f, 0.58f, 0.5f) * shade);
        }
        return Make("Gravel", size, pixels, true);
    }

    // A square grid of stone slabs, each a slightly different shade, with mortar lines between them.
    static Texture2D MakeTiles(Color baseColor, int tilesAcross, float shadeRange, int seed)
    {
        const int size = 128;
        var random = new System.Random(seed);
        int tile = size / tilesAcross;
        float[] shades = new float[tilesAcross * tilesAcross];
        for (int i = 0; i < shades.Length; i++)
            shades[i] = 1f + ((float)random.NextDouble() - 0.5f) * 2f * shadeRange * 3f;

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int tx = x / tile, ty = y / tile;
                bool mortar = x % tile < 2 || y % tile < 2;
                float n = TileNoise(x, y, size, 8, seed);
                Color c = mortar ? baseColor * 0.55f : baseColor * shades[ty * tilesAcross + tx] * (0.88f + 0.2f * n);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Tiles", size, pixels, true);
    }

    static Texture2D MakeMarble()
    {
        const int size = 128;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = TileNoise(x, y, size, 4, 41) + 0.5f * TileNoise(x, y, size, 16, 42);
                float vein = Mathf.Abs(Mathf.Sin((x / (float)size + n * 0.7f) * Mathf.PI * 4f));
                float darkness = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(vein * 6f)) * 0.25f;
                Color c = new Color(0.9f, 0.88f, 0.84f) * (1f - darkness);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Marble", size, pixels, true);
    }

    // Planks run along the texture's x direction.
    static Texture2D MakePlanks(Color wood, int seed)
    {
        const int size = 128;
        const int plankWidth = 32;
        var random = new System.Random(seed);
        float[] shades = { 1f, 0.85f, 1.1f, 0.92f };
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int plank = y / plankWidth;
                float grain = Mathf.Sin((y + TileNoise(x, y, size, 8, seed) * 12f) * 0.9f) * 0.08f;
                bool gap = y % plankWidth < 2;
                Color c = wood * (shades[plank % shades.Length] + grain);
                if (gap)
                    c *= 0.45f;
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Planks", size, pixels, true);
    }

    static Texture2D MakeBark()
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float ridges = TileNoise(x, y / 4, size, 16, 51) * 0.7f + TileNoise(x, y, size, 8, 52) * 0.3f;
                Color c = Color.Lerp(new Color(0.22f, 0.14f, 0.08f), new Color(0.45f, 0.32f, 0.2f), ridges);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Bark", size, pixels, true);
    }

    // Deep red with faint yellow streaks running from top to bottom (sphere UVs: v goes pole to pole).
    static Texture2D MakeAppleSkin()
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float streak = TileNoise(x * 4, y / 4, size, 16, 61);
                Color c = Color.Lerp(new Color(0.62f, 0.04f, 0.04f), new Color(0.88f, 0.42f, 0.12f), streak * streak * 0.6f);
                // a lighter blush toward the top
                c = Color.Lerp(c, new Color(0.9f, 0.15f, 0.1f), Mathf.Clamp01((y / (float)size - 0.5f) * 0.8f));
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("AppleSkin", size, pixels, true);
    }

    // White band around the middle of a sphere (toy ball).
    static Texture2D MakeStripe()
    {
        const int size = 32;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = y / (float)size;
                pixels[y * size + x] = Mathf.Abs(v - 0.5f) < 0.09f ? Color.white : new Color(0.85f, 0.08f, 0.08f);
            }
        return Make("Stripe", size, pixels, true);
    }

    // White spots on red (toadstool cap).
    static Texture2D MakeDots()
    {
        const int size = 64;
        var random = new System.Random(71);
        Color[] pixels = Fill(size, new Color(0.8f, 0.06f, 0.05f));
        for (int i = 0; i < 14; i++)
            DrawCircle(pixels, size, (float)random.NextDouble() * size, size * 0.5f + (float)random.NextDouble() * size * 0.45f,
                2.5f + (float)random.NextDouble() * 2f, new Color(0.97f, 0.95f, 0.9f));
        return Make("Dots", size, pixels, true);
    }

    static Texture2D MakeStone()
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float n = TileNoise(x, y, size, 8, 81) * 0.6f + TileNoise(x, y, size, 32, 82) * 0.4f;
                Color c = new Color(0.6f, 0.6f, 0.58f) * (0.75f + 0.4f * n);
                c.a = 1f;
                pixels[y * size + x] = c;
            }
        return Make("Stone", size, pixels, true);
    }

    // White in the middle fading to clear at the edge. Used for soft shadows under props.
    static Texture2D MakeSoftCircle()
    {
        const int size = 64;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f)) / (size / 2f);
                float a = 1f - Mathf.SmoothStep(0.2f, 1f, d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        return Make("Soft", size, pixels, false);
    }

    // Clear in the middle, dark around it. On the 6 m sheet 1 m from the eyes (see ComfortEffects) the dark ring starts
    // about 20 degrees from the middle of the view and is complete by about 39 degrees. Below the middle it starts
    // much further out (past the bottom of the view), so the floor ahead is never covered.
    static Texture2D MakeVignette()
    {
        const int size = 256;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                if (dy < 0f)
                    dy *= 0.35f; // below the middle: squashed, so the dark edge starts much further down
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // The square root darkens the soft band between clear and black without moving where it starts or ends.
                float a = Mathf.Sqrt(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.27f, r)));
                pixels[y * size + x] = new Color(0f, 0f, 0f, a);
            }
        return Make("Vignette", size, pixels, false);
    }

    // ---------------------------------------------------------------- painting helpers

    public static Texture2D Make(string name, int size, Color[] pixels, bool repeat) => Make(name, size, size, pixels, repeat);

    /// <summary>Turns a grid of pixel colors (row by row, starting at the bottom) into a finished texture.</summary>
    public static Texture2D Make(string name, int width, int height, Color[] pixels, bool repeat)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, true);
        texture.name = name;
        texture.hideFlags = HideFlags.DontUnloadUnusedAsset; // kept when the scene reloads
        texture.SetPixels(pixels);
        texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Trilinear;
        texture.anisoLevel = 4;
        texture.Apply(true, true); // build mipmaps, then free the CPU copy
        return texture;
    }

    public static Color[] Fill(int size, Color color)
    {
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = color;
        return pixels;
    }

    /// <summary>Paints a filled circle. Parts past an edge wrap around to the other side, so the texture still tiles.</summary>
    public static void DrawCircle(Color[] pixels, int size, float cx, float cy, float radius, Color color)
    {
        int r = Mathf.CeilToInt(radius);
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                if (x * x + y * y > radius * radius)
                    continue;
                int px = Wrap((int)cx + x, size), py = Wrap((int)cy + y, size);
                pixels[py * size + px] = color;
            }
    }

    // An oval leaf, rotated, with a slightly darker edge.
    static void DrawLeaf(Color[] pixels, int size, float cx, float cy, float radius, float angle, Color color)
    {
        int r = Mathf.CeilToInt(radius * 1.6f);
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
        for (int y = -r; y <= r; y++)
            for (int x = -r; x <= r; x++)
            {
                float u = (x * cos + y * sin) / (radius * 1.6f);
                float v = (-x * sin + y * cos) / radius;
                float d = u * u + v * v;
                if (d > 1f)
                    continue;
                int px = Wrap((int)cx + x, size), py = Wrap((int)cy + y, size);
                pixels[py * size + px] = d > 0.7f ? color * 0.8f : color;
            }
    }

    static int Wrap(int value, int size) => ((value % size) + size) % size;

    /// <summary>
    /// Smooth random values between 0 and 1 that repeat every "size" pixels.
    /// "cells" is how many bumps fit across the texture (more cells = finer detail).
    /// </summary>
    public static float TileNoise(int x, int y, int size, int cells, int seed)
    {
        float fx = x / (float)size * cells, fy = y / (float)size * cells;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = Smooth(fx - x0), ty = Smooth(fy - y0);
        float a = Lattice(x0, y0, cells, seed), b = Lattice(x0 + 1, y0, cells, seed);
        float c = Lattice(x0, y0 + 1, cells, seed), d = Lattice(x0 + 1, y0 + 1, cells, seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);

    // A fixed random number for each corner of the noise grid (corners wrap so the noise tiles).
    static float Lattice(int x, int y, int cells, int seed)
    {
        x = Wrap(x, cells);
        y = Wrap(y, cells);
        int h = x * 374761393 + y * 668265263 + seed * 982451653;
        h = (h ^ (h >> 13)) * 1274126177;
        return ((h ^ (h >> 16)) & 0xffff) / 65535f;
    }
}
