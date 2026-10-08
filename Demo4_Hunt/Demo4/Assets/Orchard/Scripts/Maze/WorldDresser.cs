using UnityEngine;

/// <summary>
/// Furnishes the maze after MazeBuilder has grown the hedges: the rooms' furniture and signs, the gates,
/// the 5 real apples, the 30 fakes, the 4 items, and the orchard and landmarks outside.
/// Positions are in grid meters (x east, y south), the same as on the hand-drawn map.
///
/// Things that never move are put under one "Static" group and combined into a few big meshes at the end,
/// which makes them much cheaper for the headset to draw.
/// </summary>
public class WorldDresser : MonoBehaviour
{
    Transform statics;   // never move: combined for speed
    Transform movers;    // apples, items and gates

    void Awake()
    {
        statics = Shapes.Group("Static", transform, Vector3.zero);
        movers = Shapes.Group("Interactive", transform, Vector3.zero);

        BuildStartRoom();
        BuildRooms();
        BuildGates();
        PlaceApples();
        PlaceFakes();
        PlaceItems();
        Scenery.Build(statics, movers);

        StaticBatchingUtility.Combine(statics.gameObject);
    }

    static Vector3 At(float x, float y, float height = 0f) => MazeLayout.ToWorld(x, y, height);

    // ---------------------------------------------------------------- S: the start clearing

    void BuildStartRoom()
    {
        // A wooden arch over the way into the maze, straight ahead of the player.
        Transform arch = Shapes.Group("Entrance Arch", statics, At(27f, 32.1f));
        foreach (float x in new[] { -1.05f, 1.05f })
            Shapes.Box("Post", arch, new Vector3(x, 1.5f, 0f), new Vector3(0.16f, 3f, 0.16f), Palette.DarkWood, true);
        Shapes.Box("Beam", arch, new Vector3(0f, 2.95f, 0f), new Vector3(2.5f, 0.12f, 0.2f), Palette.DarkWood);
        Shapes.Box("Name Board", arch, new Vector3(0f, 2.62f, -0.06f), new Vector3(1.7f, 0.34f, 0.05f), Palette.Paper);
        Labels.Create("Name", arch, new Vector3(0f, 2.62f, -0.09f), "THE ORCHARD MAZE", 1f, 1.6f, new Color(0.3f, 0.15f, 0.05f));

        Vector3 viewer = At(27f, 36.4f);
        Vector3 left = At(25.4f, 34.6f), right = At(28.6f, 34.6f);
        Props.SignBoard(statics, left, viewer - left, new Vector2(1.15f, 1f), 0.65f,
            "<size=125%><b>FIND 5 APPLES</b></size>\n" +
            "Five real apples hide in the maze.\n" +
            "Not everything red is an apple!\n\n" +
            "Keys, a radar and a scanner are\n" +
            "hidden too. You carry one item.\n\n" +
            "The timer starts at the arch.", 0.36f);

        Props.SignBoard(statics, right, viewer - right, new Vector2(1.15f, 1f), 0.65f,
            "<size=125%><b>CONTROLS</b></size>\n" +
            "<b>Right trigger</b>  hold and throw:\n" +
            "teleport where the ball lands\n" +
            "<b>Right stick</b>  walk (drive mode)\n" +
            "<b>Left stick</b>  snap turn\n" +
            "<b>Grip</b>  pick up, use a keyhole\n" +
            "<b>X</b>  settings     <b>Hold Y</b>  restart", 0.36f);

        Props.ArrowSign(statics, At(29.4f, 31.7f), Vector3.right, "MAP");
        Props.Bush(statics, At(24.6f, 36.6f), 0.9f, true);
        Props.Bush(statics, At(29.4f, 36.6f), 0.9f, true);
    }

    // ---------------------------------------------------------------- the other rooms

    void BuildRooms()
    {
        // B: a bench along the south wall (the radar floats above it) and a sign to the map room.
        Props.Bench(statics, At(48f, 42.62f), 180f, 1.7f);
        Props.ArrowSign(statics, At(46.3f, 39.3f), Vector3.left, "MAP"); // reaching over the west door

        // M1 and M2: the map boards.
        MapBoard.Create(statics, MazeLayout.M1MapSpot, Vector3.back, showHolesAndKeys: true, showApples: false);
        MapBoard.Create(statics, MazeLayout.M2MapSpot, Vector3.right, showHolesAndKeys: false, showApples: true);

        // T: the tree, with a bush near the hidden hole in the east wall.
        Props.Tree(statics, At(19.6f, 17.4f));
        Props.Bush(statics, At(20.45f, 19.75f), 0.8f, false);
        Props.Bush(statics, At(15.6f, 22.4f), 0.7f, true);

        // R: the statue faces the south door, so the scanner on its base is visible through the silver gate.
        statueHand = Props.Statue(statics, At(26f, 18.6f), Vector3.back);

        // H: benches along both long walls (gaps left at the doors).
        foreach (float y in new[] { 13.5f, 21.2f, 29.5f })
            Props.Bench(statics, At(53.32f, y), -90f, 1.8f);
        foreach (float y in new[] { 14f, 16.8f, 24f, 27f })
            Props.Bench(statics, At(57.68f, y), 90f, 1.8f);

        // K1 and K2: marble pedestals for the keys, with bushes around.
        foreach (Vector2 spot in new[] { MazeLayout.SilverKeySpot, MazeLayout.GoldKeySpot })
        {
            Props.Pedestal(statics, MazeLayout.ToWorld(spot));
            Props.Bush(statics, MazeLayout.ToWorld(spot + new Vector2(-1.6f, 1.2f)), 0.7f, true);
            Props.Bush(statics, MazeLayout.ToWorld(spot + new Vector2(1.6f, 1.2f)), 0.7f, true);
        }
    }

    Vector3 statueHand;

    // ---------------------------------------------------------------- gates

    void BuildGates()
    {
        foreach (GateSpot spot in MazeLayout.Gates)
            Gate.Create(spot, movers);
    }

    // ---------------------------------------------------------------- the 5 real apples

    void PlaceApples()
    {
        Vector2[] apples = MazeLayout.RealApples;

        // M2: on a table
        float table = Props.Table(statics, MazeLayout.ToWorld(apples[0]));
        Apple.Create(movers, MazeLayout.ToWorld(apples[0], table));

        // T: hanging from the tree on a short stalk
        Vector3 hanging = MazeLayout.ToWorld(apples[1], 1.52f);
        Props.Hanger(statics, hanging + Vector3.up * 0.1f, 0.7f);
        Apple.Create(movers, hanging);

        // Behind H's windows: on two stacked crates, high enough to be seen over the window sills.
        float lower = Props.Crate(statics, MazeLayout.ToWorld(apples[2]), 0.55f);
        float upper = Props.Crate(statics, MazeLayout.ToWorld(apples[2], lower), 0.45f);
        Apple.Create(movers, MazeLayout.ToWorld(apples[2], lower + upper));

        // The other two sit on tree stumps, like many of the fakes.
        for (int i = 3; i < apples.Length; i++)
        {
            float top = Props.Stump(statics, MazeLayout.ToWorld(apples[i]));
            Apple.Create(movers, MazeLayout.ToWorld(apples[i], top));
        }
    }

    // ---------------------------------------------------------------- the 30 fakes

    void PlaceFakes()
    {
        // T (4): two baubles hanging in the tree, a tomato on a crate, a toadstool in the grass.
        HangingFake(FakeKind.Ornament, 20.4f, 16.7f, 1.78f);
        HangingFake(FakeKind.Ornament, 18.5f, 16.8f, 1.72f);
        Props.Fake(FakeKind.Tomato, statics, At(16f, 21.3f, Props.Crate(statics, At(16f, 21.3f), 0.35f)));
        Props.Fake(FakeKind.Toadstool, statics, At(16.3f, 15.7f));

        // H (4): on the benches
        Props.Fake(FakeKind.ToyBall, statics, At(53.35f, 13.3f, 0.45f));
        Props.Fake(FakeKind.Pomegranate, statics, At(57.65f, 16.6f, 0.45f));
        Props.Fake(FakeKind.Tomato, statics, At(57.65f, 24.3f, 0.45f));
        Props.Fake(FakeKind.RedRock, statics, At(53.35f, 29.8f, 0.45f));

        // B (1): on a crate in the corner
        Props.Fake(FakeKind.Tomato, statics, At(49.5f, 36.5f, Props.Crate(statics, At(49.5f, 36.5f), 0.45f)));

        // V (1): on a crate beside the window into R
        Props.Fake(FakeKind.ToyBall, statics, At(31.4f, 21.55f, Props.Crate(statics, At(31.4f, 21.55f), 0.5f)));

        // R (1): in the statue's open hand
        Props.Fake(FakeKind.Pomegranate, statics, statueHand);

        // Paths (9): mostly at dead ends, on stumps or in the grass
        Props.Fake(FakeKind.Toadstool, statics, At(9.8f, 10.6f));
        StumpFake(FakeKind.Tomato, 40.9f, 3.6f);
        StumpFake(FakeKind.Ornament, 50.9f, 13.3f);
        StumpFake(FakeKind.RedRock, 60.9f, 16.3f);
        StumpFake(FakeKind.ToyBall, 61.9f, 26.5f);
        StumpFake(FakeKind.Pomegranate, 45.9f, 22.5f);
        Props.Fake(FakeKind.Toadstool, statics, At(23.4f, 25.9f));
        StumpFake(FakeKind.Tomato, 14.9f, 40.4f);
        StumpFake(FakeKind.RedRock, 41.3f, 36.9f);

        // Paths (10 more), filling the parts of the maze that had none, kept to the edge of each path
        StumpFake(FakeKind.RedRock, 29f, 7.4f);              // north, under M2
        StumpFake(FakeKind.Pomegranate, 6f, 23.4f);          // west, on the way to K2
        StumpFake(FakeKind.Ornament, 9.35f, 39f);            // south-west, long west path
        StumpFake(FakeKind.Tomato, 17f, 43.6f);              // south-west, M1's west door
        StumpFake(FakeKind.ToyBall, 13f, 48.6f);             // south-west, same path as the apple below M1
        StumpFake(FakeKind.Pomegranate, 44f, 30.4f);         // middle, the long path north of S
        Props.Fake(FakeKind.RedRock, statics, At(57f, 39.3f)); // east, B's east door
        StumpFake(FakeKind.ToyBall, 62.55f, 42.5f);          // east, path down to the K1 maze
        Props.Fake(FakeKind.Toadstool, statics, At(59.5f, 49.3f)); // south-east, K1 maze
        StumpFake(FakeKind.Pomegranate, 55.3f, 57.4f);       // south, dead end in the K1 maze
    }

    void StumpFake(FakeKind kind, float x, float y)
    {
        float top = Props.Stump(statics, At(x, y));
        Props.Fake(kind, statics, At(x, y, top));
    }

    void HangingFake(FakeKind kind, float x, float y, float height)
    {
        Props.Hanger(statics, At(x, y, height + 0.1f), 0.5f);
        Props.Fake(kind, statics, At(x, y, height));
    }

    // ---------------------------------------------------------------- the 4 items

    void PlaceItems()
    {
        ItemPickup.Create(ItemType.SilverKey, movers, MazeLayout.ToWorld(MazeLayout.SilverKeySpot, 1.0f));
        ItemPickup.Create(ItemType.GoldKey, movers, MazeLayout.ToWorld(MazeLayout.GoldKeySpot, 1.0f));
        ItemPickup.Create(ItemType.AppleRadar, movers, At(48f, 42.55f, 0.5f));
        // On a little stand at the front of the statue's base, so it shows through the silver gate.
        Shapes.Cylinder("Scanner Stand", statics, At(26f, 19.0f, 0.78f), 0.16f, 0.3f, Palette.Marble, true);
        ItemPickup.Create(ItemType.AppleScanner, movers, At(26f, 19.0f, 0.95f));
    }
}
