using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the hedge maze from MazeLayout when the scene starts:
/// - one mesh for all hedge walls (only the sides you can see from a path are made),
/// - one mesh per floor type, plus soft shadow strips where floor meets hedge,
/// - box colliders for the hedges. They reach 20 m high, so the teleport ball can never be thrown over a hedge,
/// - the hidden holes and the barred windows.
/// </summary>
public class MazeBuilder : MonoBehaviour
{
    // The hidden holes: big enough for the ball, too small for a person.
    public const float HoleWidth = 0.6f, HoleBottom = 0.85f, HoleTop = 1.45f;
    public const float WindowWidth = 0.8f, WindowBottom = 0.9f, WindowTop = 2.05f;
    const float ColliderHeight = 20f;
    const float ShadowWidth = 0.45f;

    // The four neighbours of a cell: north, east, south, west (y grows to the south).
    static readonly Vector2Int[] Directions = { new Vector2Int(0, -1), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0) };

    MeshBuilder walls, shadows;

    void Awake()
    {
        walls = new MeshBuilder();
        shadows = new MeshBuilder();

        BuildGround();
        BuildFloors();
        BuildWalls();
        BuildHedgeColliders();
        BuildHoleDetails();
        BuildWindowDetails();

        walls.ToObject("Hedge Walls", transform, Palette.Hedge);
        shadows.ToObject("Hedge Shadows", transform, Palette.Shadow);
    }

    // ---------------------------------------------------------------- ground and floors

    // A large field of grass around everything, plus the one collider the player stands on.
    void BuildGround()
    {
        var field = new MeshBuilder();
        float y = -0.02f;
        Vector3 min = new Vector3(-170f, y, -230f), max = new Vector3(230f, y, 170f);
        field.AddFlatQuad(new Vector3(min.x, y, min.z), new Vector3(min.x, y, max.z), new Vector3(max.x, y, max.z), new Vector3(max.x, y, min.z));
        field.ToObject("Field", transform, Palette.OutsideGrass);

        var ground = new GameObject("Ground Collider");
        ground.transform.SetParent(transform, false);
        ground.layer = Layers.Ground;
        var box = ground.AddComponent<BoxCollider>();
        box.center = new Vector3(30f, -0.5f, -30f);
        box.size = new Vector3(400f, 1f, 400f);
    }

    // One flat square per open cell, grouped by floor type so each type is one mesh.
    void BuildFloors()
    {
        var floors = new Dictionary<FloorType, MeshBuilder>();
        for (int x = 0; x < MazeLayout.Width; x++)
            for (int y = 0; y < MazeLayout.Height; y++)
            {
                if (!MazeLayout.IsOpen(x, y))
                    continue;

                FloorType type = MazeLayout.FloorAt(x, y);
                if (!floors.ContainsKey(type))
                    floors[type] = new MeshBuilder();

                const float h = 0.005f;
                Vector3 southWest = new Vector3(x, h, -(y + 1));
                floors[type].AddFlatQuad(southWest, southWest + Vector3.forward, southWest + new Vector3(1f, 0f, 1f), southWest + Vector3.right);
            }

        foreach (var pair in floors)
            pair.Value.ToObject("Floor " + pair.Key, transform, FloorMaterial(pair.Key));
    }

    static Material FloorMaterial(FloorType type)
    {
        switch (type)
        {
            case FloorType.Gravel: return Palette.Gravel;
            case FloorType.Stone: return Palette.Flagstone;
            case FloorType.Wood: return Palette.FloorPlanks;
            case FloorType.Marble: return Palette.Marble;
            case FloorType.Meadow: return Palette.Meadow;
            default: return Palette.Grass;
        }
    }

    // ---------------------------------------------------------------- hedge walls

    // Walks every open cell and adds a wall on each side that touches hedge.
    void BuildWalls()
    {
        for (int x = 0; x < MazeLayout.Width; x++)
            for (int y = 0; y < MazeLayout.Height; y++)
            {
                if (!MazeLayout.IsOpen(x, y))
                    continue;

                foreach (Vector2Int direction in Directions)
                {
                    CellType neighbour = MazeLayout.CellAt(x + direction.x, y + direction.y);
                    if (MazeLayout.IsOpen(x + direction.x, y + direction.y))
                        continue;

                    // The edge between this cell and its neighbour, and the direction facing back into this cell.
                    Vector3 toNeighbour = new Vector3(direction.x, 0f, -direction.y);
                    Vector3 middle = MazeLayout.CellCenter(new Vector2Int(x, y)) + toNeighbour * 0.5f;
                    Vector3 facing = -toNeighbour;

                    if (neighbour == CellType.Hole)
                        AddWallWithOpening(middle, facing, HoleWidth, HoleBottom, HoleTop);
                    else if (neighbour == CellType.Window)
                        AddWallWithOpening(middle, facing, WindowWidth, WindowBottom, WindowTop);
                    else
                        AddHedgeWall(middle, facing);

                    AddShadowStrip(middle, facing);
                }
            }
    }

    // A 1 m wide hedge wall, bent outward a little in the middle and with a bumpy top, so it looks grown, not built.
    void AddHedgeWall(Vector3 middle, Vector3 facing)
    {
        Vector3 right = Vector3.Cross(Vector3.up, -facing);
        Vector3 start = middle - right * 0.5f;

        const int columns = 5;
        var points = new Vector3[columns, 3];
        for (int c = 0; c < columns; c++)
        {
            float t = c / (float)(columns - 1);
            Vector3 ground = start + right * t;
            float bend = Mathf.Sin(t * Mathf.PI) * Mathf.PerlinNoise(ground.x * 1.3f + 5f, ground.z * 1.3f + 5f);

            points[c, 0] = ground;
            points[c, 1] = ground + Vector3.up * 1.5f + facing * bend * 0.12f;
            points[c, 2] = ground + Vector3.up * TopHeight(ground) + facing * bend * 0.06f;
        }
        walls.AddGrid(points);
    }

    // A flat wall with a rectangular gap (for holes and windows). The parts left, right, below and above the gap.
    void AddWallWithOpening(Vector3 middle, Vector3 facing, float width, float bottom, float top)
    {
        Vector3 right = Vector3.Cross(Vector3.up, -facing);
        Vector3 a = middle - right * 0.5f;           // wall's left end
        Vector3 b = middle - right * (width / 2f);   // gap's left side
        Vector3 c = middle + right * (width / 2f);   // gap's right side
        Vector3 d = middle + right * 0.5f;           // wall's right end
        Vector3 up = Vector3.up;

        walls.AddWallQuad(a, a + up * TopHeight(a), b + up * TopHeight(b), b);
        walls.AddWallQuad(c, c + up * TopHeight(c), d + up * TopHeight(d), d);
        walls.AddWallQuad(b, b + up * bottom, c + up * bottom, c);
        walls.AddWallQuad(b + up * top, b + up * TopHeight(b), c + up * TopHeight(c), c + up * top);
    }

    // A dark fading strip on the floor along the bottom of a hedge (a cheap stand-in for real shadows).
    void AddShadowStrip(Vector3 middle, Vector3 facing)
    {
        Vector3 right = Vector3.Cross(Vector3.up, -facing);
        Vector3 lift = Vector3.up * 0.012f;
        Vector3 wallLeft = middle - right * 0.5f + lift, wallRight = middle + right * 0.5f + lift;
        Vector3 innerLeft = wallLeft + facing * ShadowWidth, innerRight = wallRight + facing * ShadowWidth;

        // The soft circle texture is darkest in the middle (v = 0.5) and clear at the edge (v = 1).
        shadows.AddQuad(innerLeft, wallLeft, wallRight, innerRight,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f));
    }

    /// <summary>Hedge height at a point: about 3 m, gently rising and falling so the tops are not a ruler-straight line.</summary>
    static float TopHeight(Vector3 point)
    {
        float big = Mathf.PerlinNoise(point.x * 0.35f, point.z * 0.35f) - 0.5f;
        float small = Mathf.PerlinNoise(point.x * 1.7f + 20f, point.z * 1.7f + 20f) - 0.5f;
        return MazeLayout.HedgeHeight + big * 0.4f + small * 0.16f;
    }

    // ---------------------------------------------------------------- colliders

    // Plain hedge cells are merged into as few boxes as possible: grow each box to the east, then to the south.
    void BuildHedgeColliders()
    {
        var parent = Shapes.Group("Hedge Colliders", transform, Vector3.zero);
        var used = new bool[MazeLayout.Width, MazeLayout.Height];

        for (int y = 0; y < MazeLayout.Height; y++)
            for (int x = 0; x < MazeLayout.Width; x++)
            {
                if (used[x, y] || !IsPlainHedge(x, y))
                    continue;

                int x1 = x;
                while (x1 + 1 < MazeLayout.Width && !used[x1 + 1, y] && IsPlainHedge(x1 + 1, y))
                    x1++;

                int y1 = y;
                while (y1 + 1 < MazeLayout.Height && RowIsFree(x, x1, y1 + 1, used))
                    y1++;

                for (int fx = x; fx <= x1; fx++)
                    for (int fy = y; fy <= y1; fy++)
                        used[fx, fy] = true;

                float width = x1 - x + 1, depth = y1 - y + 1;
                AddBoxCollider(parent, new Vector3(x + width / 2f, ColliderHeight / 2f, -(y + depth / 2f)), new Vector3(width, ColliderHeight, depth));
            }
    }

    bool RowIsFree(int x0, int x1, int y, bool[,] used)
    {
        for (int x = x0; x <= x1; x++)
            if (used[x, y] || !IsPlainHedge(x, y))
                return false;
        return true;
    }

    static bool IsPlainHedge(int x, int y) => MazeLayout.CellAt(x, y) == CellType.Hedge;

    static void AddBoxCollider(Transform parent, Vector3 center, Vector3 size)
    {
        var go = new GameObject("Hedge");
        go.transform.SetParent(parent, false);
        go.layer = Layers.Solid;
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
    }

    // ---------------------------------------------------------------- holes and windows

    // Each hole is a short tunnel through the hedge. Its colliders surround the tunnel, so only small things pass.
    // A few hanging leaves half cover each end, so the hole is easy to walk past without noticing.
    void BuildHoleDetails()
    {
        var parent = Shapes.Group("Holes", transform, Vector3.zero);
        foreach (Vector2Int cell in MazeLayout.Holes)
        {
            Vector3 along = TunnelDirection(cell);
            AddTunnel(cell, along, HoleWidth, HoleBottom, HoleTop, parent);

            foreach (float end in new[] { -0.5f, 0.5f })
            {
                Vector3 mouth = MazeLayout.CellCenter(cell) + along * end;
                Vector3 side = Vector3.Cross(Vector3.up, along);
                Vector3 outward = along * Mathf.Sign(end) * 0.06f;
                // Leaves around the edges leave a gap of about 30 x 40 cm in the lower middle.
                Shapes.Blob("Leaves", parent, mouth + outward + side * -0.2f + Vector3.up * 1.4f, new Vector3(0.32f, 0.32f, 0.18f), Palette.Leaves);
                Shapes.Blob("Leaves", parent, mouth + outward + side * 0.05f + Vector3.up * 1.46f, new Vector3(0.36f, 0.28f, 0.16f), Palette.Leaves);
                Shapes.Blob("Leaves", parent, mouth + outward + side * 0.24f + Vector3.up * 1.36f, new Vector3(0.26f, 0.34f, 0.18f), Palette.Leaves);
                Shapes.Blob("Leaves", parent, mouth + outward + side * -0.27f + Vector3.up * 1.05f, new Vector3(0.2f, 0.48f, 0.16f), Palette.Leaves);
                Shapes.Blob("Leaves", parent, mouth + outward + side * 0.28f + Vector3.up * 1.0f, new Vector3(0.18f, 0.42f, 0.16f), Palette.Leaves);
            }
        }
    }

    // Each window cell has an opening with iron bars and a stone sill. One solid collider fills it.
    void BuildWindowDetails()
    {
        var parent = Shapes.Group("Windows", transform, Vector3.zero);
        foreach (Vector2Int cell in MazeLayout.Windows)
        {
            Vector3 along = TunnelDirection(cell);
            Vector3 side = Vector3.Cross(Vector3.up, along);
            Vector3 center = MazeLayout.CellCenter(cell);
            AddTunnelFaces(cell, along, WindowWidth, WindowBottom, WindowTop);

            Vector3 colliderSize = WorldSize(along, 1f, ColliderHeight, 1f);
            AddBoxCollider(parent, center + Vector3.up * ColliderHeight / 2f, colliderSize);

            // Sill
            Shapes.Box("Sill", parent, center + Vector3.up * (WindowBottom - 0.03f), WorldSize(along, WindowWidth + 0.1f, 0.08f, 1.04f), Palette.Stone);
            // Bars, upright, across the middle of the opening
            const int bars = 6;
            float barHeight = WindowTop - WindowBottom;
            for (int i = 0; i < bars; i++)
            {
                float offset = Mathf.Lerp(-WindowWidth / 2f + 0.07f, WindowWidth / 2f - 0.07f, i / (float)(bars - 1));
                Shapes.Cylinder("Bar", parent, center + side * offset + Vector3.up * (WindowBottom + barHeight / 2f), 0.025f, barHeight, Palette.Iron);
            }
            Shapes.Box("Crossbar", parent, center + Vector3.up * (WindowBottom + barHeight * 0.55f), WorldSize(along, WindowWidth, 0.03f, 0.03f), Palette.Iron);
            Shapes.Box("Lintel", parent, center + Vector3.up * (WindowTop + 0.04f), WorldSize(along, WindowWidth + 0.1f, 0.08f, 1.04f), Palette.DarkWood);
        }
    }

    // A hole or window runs between the two open cells on either side of it.
    static Vector3 TunnelDirection(Vector2Int cell)
    {
        bool northSouth = MazeLayout.IsOpen(cell.x, cell.y - 1) || MazeLayout.IsOpen(cell.x, cell.y + 1);
        return northSouth ? Vector3.forward : Vector3.right;
    }

    void AddTunnel(Vector2Int cell, Vector3 along, float width, float bottom, float top, Transform parent)
    {
        AddTunnelFaces(cell, along, width, bottom, top);

        // Colliders around the tunnel: below it, above it, and both sides.
        Vector3 center = MazeLayout.CellCenter(cell);
        Vector3 side = Vector3.Cross(Vector3.up, along);
        float sideThickness = (1f - width) / 2f;
        AddBoxCollider(parent, center + Vector3.up * bottom / 2f, WorldSize(along, 1f, bottom, 1f));
        AddBoxCollider(parent, center + Vector3.up * (top + ColliderHeight) / 2f, WorldSize(along, 1f, ColliderHeight - top, 1f));
        AddBoxCollider(parent, center - side * (width / 2f + sideThickness / 2f) + Vector3.up * ColliderHeight / 2f, WorldSize(along, sideThickness, ColliderHeight, 1f));
        AddBoxCollider(parent, center + side * (width / 2f + sideThickness / 2f) + Vector3.up * ColliderHeight / 2f, WorldSize(along, sideThickness, ColliderHeight, 1f));
    }

    // The four inside faces of a tunnel through one cell: left, right, floor and ceiling.
    void AddTunnelFaces(Vector2Int cell, Vector3 along, float width, float bottom, float top)
    {
        Vector3 center = MazeLayout.CellCenter(cell);
        Vector3 side = Vector3.Cross(Vector3.up, along);
        Vector3 up = Vector3.up;
        float height = top - bottom;

        Vector3 leftStart = center - side * width / 2f - along * 0.5f + up * bottom;
        walls.AddWallQuad(leftStart, leftStart + up * height, leftStart + along + up * height, leftStart + along);

        Vector3 rightStart = center + side * width / 2f + along * 0.5f + up * bottom;
        walls.AddWallQuad(rightStart, rightStart + up * height, rightStart - along + up * height, rightStart - along);

        Vector3 floorStart = leftStart;
        walls.AddFlatQuad(floorStart, floorStart + along, floorStart + along + side * width, floorStart + side * width);

        Vector3 ceilingStart = center + side * width / 2f - along * 0.5f + up * top;
        walls.AddFlatQuad(ceilingStart, ceilingStart + along, ceilingStart + along - side * width, ceilingStart - side * width);
    }

    /// <summary>Turns a size given as (across the tunnel, height, along the tunnel) into a world-space box size.</summary>
    static Vector3 WorldSize(Vector3 along, float across, float height, float alongLength)
    {
        return along == Vector3.forward ? new Vector3(across, height, alongLength) : new Vector3(alongLength, height, across);
    }
}
