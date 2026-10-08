using TMPro;
using UnityEngine;

/// <summary>
/// A map of the maze on a wooden board, drawn from MazeLayout so it always matches the real maze.
/// Room labels, gates and fakes are never shown. The two boards differ in what else they mark:
/// - Map room 1 (M1): the hidden holes (purple) and pictures of the keys next to K1 and K2.
/// - Map room 2 (M2): where the real apples are.
/// Both mark "you are here" with a star and show which landmark is on each side of the maze.
/// </summary>
public static class MapBoard
{
    const int PixelsPerCell = 8;
    const float MapSize = 1.3f; // meters
    const float Bottom = 0.75f;

    static readonly Color HedgeColor = new Color(0.17f, 0.32f, 0.15f);
    static readonly Color PathColor = new Color(0.9f, 0.84f, 0.66f);
    static readonly Color HoleColor = new Color(0.7f, 0.25f, 0.9f);

    public static void Create(Transform parent, Vector2 spot, Vector3 facing, bool showHolesAndKeys, bool showApples)
    {
        Vector3 position = MazeLayout.ToWorld(spot);
        Transform root = Shapes.Group("Map Board", parent, position);
        root.rotation = Quaternion.LookRotation(-facing, Vector3.up); // the front (local -z) faces the reader
        float centerY = Bottom + MapSize / 2f;

        // Board (with room around the map for the writing) and its legs
        Shapes.Box("Board", root, new Vector3(0f, centerY - 0.05f, 0.03f), new Vector3(MapSize + 0.4f, MapSize + 0.5f, 0.05f), Palette.Wood, true);
        foreach (float x in new[] { -(MapSize / 2f + 0.12f), MapSize / 2f + 0.12f })
            Shapes.Box("Leg", root, new Vector3(x, Bottom / 2f, 0.03f), new Vector3(0.08f, Bottom, 0.08f), Palette.DarkWood, true);

        // The map picture, slightly in front of the board
        Material picture = Palette.Unlit(Color.white, Paint(showHolesAndKeys));
        Shapes.Quad("Map", root, new Vector3(0f, centerY, -0.001f), new Vector2(MapSize, MapSize), picture);

        // Pictures laid on top of the map
        Vector3 here = MapPoint(spot, centerY);
        Icon(root, Icons.Star, here, 0.07f);
        if (showHolesAndKeys)
        {
            Icon(root, Icons.SilverKey, MapPoint(MazeLayout.SilverKeySpot + new Vector2(4.5f, 0f), centerY), 0.08f);
            Icon(root, Icons.GoldKey, MapPoint(MazeLayout.GoldKeySpot + new Vector2(5f, -4f), centerY), 0.08f);
        }
        if (showApples)
            foreach (Vector2 apple in MazeLayout.RealApples)
                Icon(root, Icons.AppleFull, MapPoint(apple, centerY), 0.055f);

        // Title and landmark names around the edge
        Color ink = new Color(0.2f, 0.12f, 0.05f);
        Labels.Create("Title", root, new Vector3(0f, centerY + MapSize / 2f + 0.1f, -0.01f), "<b>THE ORCHARD MAZE</b>     <size=75%>North: Windmill</size>", 0.8f, MapSize + 0.3f, ink);
        Labels.Create("Legend", root, new Vector3(0f, centerY - MapSize / 2f - 0.15f, -0.01f), Legend(showHolesAndKeys, showApples), 0.5f, MapSize + 0.3f, ink);
        TextMeshPro east = Labels.Create("East", root, new Vector3(MapSize / 2f + 0.1f, centerY, -0.01f), "East: Silo", 0.6f, 0.9f, ink);
        east.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
        TextMeshPro west = Labels.Create("West", root, new Vector3(-MapSize / 2f - 0.1f, centerY, -0.01f), "West: Poplars", 0.6f, 0.9f, ink);
        west.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Shapes.ShadowUnder(root, Vector3.zero, MapSize + 0.4f);
    }

    static string Legend(bool holes, bool apples)
    {
        string text = "<color=#c07000><b>*</b></color> You are here";
        if (holes)
            text += "      <color=#9b3fd0><b>|</b></color> Hidden hole: throw the ball through";
        if (apples)
            text += "      <color=#d01010><b>Red</b></color> = real apples";
        return text + "\nSouth: Barn";
    }

    // A point on the map quad (board space) for a spot in grid meters. The map's top is north.
    static Vector3 MapPoint(Vector2 grid, float centerY)
    {
        float x = (grid.x / MazeLayout.Width - 0.5f) * MapSize;
        float y = (0.5f - grid.y / MazeLayout.Height) * MapSize;
        return new Vector3(x, centerY + y, -0.003f);
    }

    static void Icon(Transform parent, Texture2D texture, Vector3 position, float size)
    {
        Shapes.Quad("Icon", parent, position, new Vector2(size, size), Palette.Transparent(Color.white, texture, false, 2700));
    }

    // Paints the grid: paths and rooms light, hedges dark, and (if asked) the holes in purple.
    static Texture2D Paint(bool showHoles)
    {
        int size = MazeLayout.Width * PixelsPerCell;
        var pixels = new Color[size * size];
        for (int cy = 0; cy < MazeLayout.Height; cy++)
            for (int cx = 0; cx < MazeLayout.Width; cx++)
            {
                // A hole is a purple square in the hedge between the two open cells it joins.
                Color color = MazeLayout.IsOpen(cx, cy) ? PathColor : HedgeColor;
                if (MazeLayout.CellAt(cx, cy) == CellType.Hole && showHoles)
                    color = HoleColor;

                for (int py = 0; py < PixelsPerCell; py++)
                    for (int px = 0; px < PixelsPerCell; px++)
                    {
                        // Texture rows start at the bottom, map rows (y) start at the top.
                        int x = cx * PixelsPerCell + px;
                        int y = size - 1 - (cy * PixelsPerCell + py);
                        pixels[y * size + x] = color;
                    }
            }
        return Textures.Make("Map", size, pixels, false);
    }
}
