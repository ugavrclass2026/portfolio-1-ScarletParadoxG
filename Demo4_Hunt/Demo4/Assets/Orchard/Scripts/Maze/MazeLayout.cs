using System.Collections.Generic;
using UnityEngine;

public enum CellType { Hedge, Path, Room, Gate, Hole, Window }
public enum FloorType { Grass, Gravel, Stone, Wood, Marble, Meadow }
public enum GateKind { Silver, Gold }

/// <summary>A gate across a 2-cell-wide path. "First" and "Second" are its two cells.</summary>
public class GateSpot
{
    public GateKind Kind;
    public Vector2Int First, Second;
}

/// <summary>
/// The whole maze as a grid of 1 m x 1 m cells, taken from the hand-drawn map.
/// Column x grows to the east, row y grows to the south (like reading the map on paper).
/// Every other system reads this one description: the builder makes hedges around the open cells,
/// the map boards draw it, and the teleport ball checks it before letting the player land.
///
/// Paths are 2 cells wide and every hedge is at least 1 cell thick.
/// </summary>
public static class MazeLayout
{
    public const int Width = 66;
    public const int Height = 66;
    public const float HedgeHeight = 3f;

    static readonly CellType[,] cells = new CellType[Width, Height];
    static readonly FloorType[,] floors = new FloorType[Width, Height];
    static readonly string[,] roomNames = new string[Width, Height];

    public static readonly List<GateSpot> Gates = new List<GateSpot>();
    public static readonly List<Vector2Int> Holes = new List<Vector2Int>();
    public static readonly List<Vector2Int> Windows = new List<Vector2Int>();

    // Where things are, in grid meters (x east, y south). WorldDresser puts the objects here and the maps read them.
    public static readonly Vector2 Start = new Vector2(27f, 36.2f);
    public static readonly Vector2 SilverKeySpot = new Vector2(45f, 62f);   // room K1
    public static readonly Vector2 GoldKeySpot = new Vector2(4f, 31.5f);    // room K2
    public static readonly Vector2 M1MapSpot = new Vector2(26.5f, 39.2f);   // map board on M1's north wall
    public static readonly Vector2 M2MapSpot = new Vector2(29.2f, 3.5f);    // map board on M2's west wall
    public static readonly Vector2[] RealApples =
    {
        new Vector2(33f, 1.9f),     // M2, on a table
        new Vector2(19f, 17.9f),    // T, hanging on the tree
        new Vector2(55.5f, 34.5f),  // the path behind H's barred windows
        new Vector2(54.6f, 45f),    // the dead end east of B
        new Vector2(21.5f, 48.5f),  // the path below M1, behind the gold gate
    };

    static MazeLayout()
    {
        // ---------------- Rooms
        AddRoom("M2", 29, 1, 34, 5, FloorType.Wood);
        AddRoom("T", 15, 15, 20, 22, FloorType.Meadow);
        AddRoom("R", 22, 15, 29, 22, FloorType.Stone);
        AddRoom("V", 31, 18, 34, 21, FloorType.Stone);
        AddRoom("H", 53, 11, 57, 32, FloorType.Gravel);
        AddRoom("B", 46, 36, 49, 42, FloorType.Gravel);
        AddRoom("M1", 23, 39, 29, 45, FloorType.Wood);
        AddRoundRoom("S", 27f, 35f, 2.6f, FloorType.Stone);
        AddRoundRoom("K2", 4f, 31.5f, 2.6f, FloorType.Marble);
        AddRoundRoom("K1", 45f, 62f, 2.6f, FloorType.Marble);

        // ---------------- North: M2, the statue room's north door, and the loop to H
        AddPath(36, 3, 37, 13);    // path past M2's hidden hole
        AddPath(38, 5, 41, 6);     // dead end east of it
        AddPath(40, 3, 41, 4);
        AddPath(26, 7, 35, 8);     // path under M2
        AddPath(26, 9, 27, 14);    // down into R's north door
        AddPath(38, 12, 47, 13);
        AddPath(46, 14, 47, 17);
        AddPath(48, 16, 52, 17);   // into H's west side
        AddPath(41, 14, 42, 29);   // long north-south path (silver gate)
        AddPath(50, 7, 51, 13);    // dead end
        AddPath(50, 5, 55, 6);
        AddPath(54, 7, 55, 10);    // into H's north end

        // East of H
        AddPath(58, 19, 64, 20);
        AddPath(63, 12, 64, 18);
        AddPath(60, 12, 62, 13);
        AddPath(60, 14, 61, 16);   // dead end
        AddPath(58, 30, 60, 31);   // H's east door, lower
        AddPath(61, 26, 62, 33);
        AddPath(52, 34, 62, 35);   // path behind H's south windows (apple)

        // V and the paths between V and H
        AddPath(35, 19, 50, 20);
        AddPath(49, 21, 50, 25);
        AddPath(45, 22, 46, 25);   // dead end
        AddPath(47, 24, 52, 25);   // into H's west side, lower

        // ---------------- West: T, K2 and the long west path
        AddPath(17, 10, 18, 14);   // T's north door
        AddPath(9, 10, 16, 11);    // dead end
        AddPath(11, 18, 14, 19);   // T's west door
        AddPath(9, 18, 10, 48);    // long west path (silver gate, then gold gate)
        AddPath(5, 23, 8, 24);     // to K2
        AddPath(3, 23, 4, 28);
        AddPath(11, 26, 15, 27);
        AddPath(14, 28, 15, 40);   // dead end at the bottom
        AddPath(16, 35, 20, 36);
        AddPath(21, 30, 22, 36);
        AddPath(18, 25, 19, 29);   // dead end beside T
        AddPath(20, 25, 23, 26);
        AddPath(11, 42, 22, 43);   // M1's west door
        AddPath(11, 47, 27, 48);   // path below M1 (apple), ends at M1's hidden hole

        // ---------------- Middle: the start, the statue room's south gate, B
        AddPath(18, 30, 48, 31);   // the long path just north of S
        AddPath(26, 23, 27, 29);   // R's south door (silver gate)
        AddPath(34, 32, 35, 35);   // dead end ending at a hidden hole
        AddPath(34, 36, 41, 37);
        AddPath(47, 32, 48, 35);   // into B's north end
        AddPath(37, 39, 45, 40);   // B's west door
        AddPath(30, 42, 36, 43);   // M1's east door
        AddPath(50, 39, 62, 40);   // B's east door
        AddPath(61, 41, 62, 50);
        AddPath(54, 44, 60, 45);   // dead end with an apple

        // ---------------- South: the small maze around K1
        AddPath(37, 41, 38, 57);
        AddPath(39, 46, 48, 47);
        AddPath(47, 48, 48, 50);
        AddPath(44, 49, 60, 50);
        AddPath(44, 51, 45, 53);
        AddPath(39, 53, 52, 54);
        AddPath(51, 55, 52, 55);
        AddPath(39, 56, 55, 57);
        AddPath(54, 51, 55, 55);
        AddPath(44, 58, 45, 58);   // into K1

        // ---------------- Gates (purely shortcuts with the silver key; the gold key is needed in drive mode)
        AddGate(GateKind.Silver, 26, 26, 27, 26);  // S -> R (the scanner is visible through it)
        AddGate(GateKind.Silver, 41, 16, 42, 16);
        AddGate(GateKind.Silver, 9, 36, 10, 36);
        AddGate(GateKind.Gold, 31, 6, 32, 6);      // M2's door
        AddGate(GateKind.Gold, 9, 45, 10, 45);     // to the apple below M1

        // ---------------- Hidden holes (only the teleport ball fits through)
        AddHole(21, 18);   // T -> R, behind the tree
        AddHole(35, 3);    // into M2
        AddHole(37, 38);   // dead end -> path south of B's west door
        AddHole(27, 46);   // M1 -> the apple below it

        // ---------------- Barred windows
        AddWindow(30, 19); // V looks into R
        AddWindow(30, 20);
        AddWindow(54, 33); // H's south wall looks at the apple behind it
        AddWindow(55, 33);
        AddWindow(56, 33);
    }

    // ---------------------------------------------------------------- questions other scripts ask

    public static bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public static CellType CellAt(int x, int y) => InBounds(x, y) ? cells[x, y] : CellType.Hedge;

    /// <summary>True for cells the player can stand in: paths, rooms and gateways.</summary>
    public static bool IsOpen(int x, int y)
    {
        CellType type = CellAt(x, y);
        return type == CellType.Path || type == CellType.Room || type == CellType.Gate;
    }

    public static FloorType FloorAt(int x, int y) => floors[x, y];

    /// <summary>The room a cell belongs to ("S", "T", ...), or null for paths and hedges.</summary>
    public static string RoomAt(int x, int y) => InBounds(x, y) ? roomNames[x, y] : null;

    /// <summary>Converts grid meters (x east, y south) to a world position at the given height.</summary>
    public static Vector3 ToWorld(Vector2 grid, float height = 0f) => new Vector3(grid.x, height, -grid.y);

    public static Vector3 ToWorld(float x, float y, float height = 0f) => new Vector3(x, height, -y);

    /// <summary>The world position of the middle of a cell, on the floor.</summary>
    public static Vector3 CellCenter(Vector2Int cell) => ToWorld(cell.x + 0.5f, cell.y + 0.5f);

    /// <summary>The cell a world position is in.</summary>
    public static Vector2Int CellOf(Vector3 world) => new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(-world.z));

    public static bool IsOpen(Vector3 world)
    {
        Vector2Int cell = CellOf(world);
        return IsOpen(cell.x, cell.y);
    }

    public static string RoomAt(Vector3 world)
    {
        Vector2Int cell = CellOf(world);
        return RoomAt(cell.x, cell.y);
    }

    // ---------------------------------------------------------------- building the grid

    static void AddRoom(string name, int x0, int y0, int x1, int y1, FloorType floor)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                SetRoomCell(x, y, name, floor);
    }

    // Round rooms (S, K1, K2): every cell whose middle is within the radius.
    static void AddRoundRoom(string name, float centerX, float centerY, float radius, FloorType floor)
    {
        for (int x = 0; x < Width; x++)
            for (int y = 0; y < Height; y++)
                if (Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(centerX, centerY)) <= radius)
                    SetRoomCell(x, y, name, floor);
    }

    static void SetRoomCell(int x, int y, string name, FloorType floor)
    {
        cells[x, y] = CellType.Room;
        floors[x, y] = floor;
        roomNames[x, y] = name;
    }

    static void AddPath(int x0, int y0, int x1, int y1)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                cells[x, y] = CellType.Path;
                floors[x, y] = FloorType.Grass;
            }
    }

    static void AddGate(GateKind kind, int x0, int y0, int x1, int y1)
    {
        cells[x0, y0] = CellType.Gate;
        cells[x1, y1] = CellType.Gate;
        floors[x0, y0] = floors[x1, y1] = FloorType.Grass;
        Gates.Add(new GateSpot { Kind = kind, First = new Vector2Int(x0, y0), Second = new Vector2Int(x1, y1) });
    }

    static void AddHole(int x, int y)
    {
        cells[x, y] = CellType.Hole;
        Holes.Add(new Vector2Int(x, y));
    }

    static void AddWindow(int x, int y)
    {
        cells[x, y] = CellType.Window;
        Windows.Add(new Vector2Int(x, y));
    }
}
