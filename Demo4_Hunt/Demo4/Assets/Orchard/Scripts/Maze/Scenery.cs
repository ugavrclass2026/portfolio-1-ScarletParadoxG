using UnityEngine;

/// <summary>
/// The world outside the maze: rows of blossoming orchard trees, and one tall landmark on each side,
/// so the player can tell which way they are facing from anywhere in the maze:
///   north: a windmill    east: a grain silo    south: a red barn    west: a row of tall poplars
/// The map boards name the same landmarks.
/// </summary>
public static class Scenery
{
    public static void Build(Transform parent, Transform moving)
    {
        Transform root = Shapes.Group("Scenery", parent, Vector3.zero);
        BuildOrchard(root);
        Windmill(root, moving, MazeLayout.ToWorld(33f, -13f));
        Silo(root, MazeLayout.ToWorld(80f, 32f));
        Barn(root, MazeLayout.ToWorld(32f, 80f));
        Poplars(root, MazeLayout.ToWorld(-13f, 33f));
    }

    // Orchard trees on a grid around the maze, leaving room for the maze and the landmarks.
    static void BuildOrchard(Transform parent)
    {
        Transform orchard = Shapes.Group("Orchard", parent, Vector3.zero);
        var random = new System.Random(9);
        const float spacing = 9f;
        for (float x = -40f; x <= 106f; x += spacing)
            for (float y = -40f; y <= 106f; y += spacing)
            {
                bool nearMaze = x > -5f && x < 71f && y > -5f && y < 71f;
                bool nearLandmark = Mathf.Abs(x - 33f) < 10f && (Mathf.Abs(y + 13f) < 10f || Mathf.Abs(y - 80f) < 12f)
                                 || Mathf.Abs(y - 32f) < 10f && (Mathf.Abs(x - 80f) < 9f || Mathf.Abs(x + 13f) < 9f);
                if (nearMaze || nearLandmark)
                    continue;

                float jitterX = (float)random.NextDouble() * 2f - 1f, jitterY = (float)random.NextDouble() * 2f - 1f;
                bool blossom = random.NextDouble() < 0.4;
                float size = 0.8f + (float)random.NextDouble() * 0.5f;
                OrchardTree(orchard, MazeLayout.ToWorld(x + jitterX, y + jitterY), size, blossom);
            }
    }

    static void OrchardTree(Transform parent, Vector3 position, float size, bool blossom)
    {
        Transform tree = Shapes.Group("Orchard Tree", parent, position);
        Shapes.Cylinder("Trunk", tree, new Vector3(0f, 1.2f * size, 0f), 0.3f * size, 2.4f * size, Palette.Bark);
        Material crown = blossom ? Palette.Blossom : Palette.Leaves;
        Shapes.Blob("Crown", tree, new Vector3(0f, 3.4f * size, 0f), new Vector3(3.6f, 2.6f, 3.6f) * size, crown);
        Shapes.Blob("Crown", tree, new Vector3(0.8f * size, 2.9f * size, 0.5f * size), new Vector3(2.2f, 1.8f, 2.2f) * size, crown);
    }

    // North: a white windmill with turning sails.
    static void Windmill(Transform parent, Transform moving, Vector3 position)
    {
        Transform mill = Shapes.Group("Windmill", parent, position);
        Shapes.Cylinder("Tower Low", mill, new Vector3(0f, 4f, 0f), 6f, 8f, Palette.WhitePaint);
        Shapes.Cylinder("Tower Mid", mill, new Vector3(0f, 10f, 0f), 4.6f, 4f, Palette.WhitePaint);
        Shapes.Cylinder("Tower High", mill, new Vector3(0f, 13.5f, 0f), 3.6f, 3f, Palette.WhitePaint);
        Shapes.Blob("Cap", mill, new Vector3(0f, 15.6f, 0f), new Vector3(4.4f, 3f, 4.4f), Palette.Roof);

        // The sails face the maze (south) and turn slowly.
        Transform hub = Shapes.Group("Sails", moving, position + new Vector3(0f, 14f, -2.6f)); // not under the static group: it turns
        hub.gameObject.AddComponent<Spinner>().degreesPerSecond = 20f;
        for (int i = 0; i < 4; i++)
        {
            Transform arm = Shapes.Group("Arm", hub, Vector3.zero);
            arm.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
            Shapes.Box("Spar", arm, new Vector3(0f, 4.5f, 0f), new Vector3(0.3f, 9f, 0.2f), Palette.DarkWood);
            Shapes.Box("Sail", arm, new Vector3(0.75f, 5.2f, 0.05f), new Vector3(1.2f, 7f, 0.05f), Palette.Paper);
        }
        Shapes.Sphere("Hub", hub, Vector3.zero, Vector3.one * 0.8f, Palette.DarkWood);
    }

    // East: a tall grain silo with a domed roof and red bands.
    static void Silo(Transform parent, Vector3 position)
    {
        Transform silo = Shapes.Group("Silo", parent, position);
        Material metal = Palette.Lit(new Color(0.75f, 0.77f, 0.8f), null, 0.6f, 0.6f);
        Shapes.Cylinder("Body", silo, new Vector3(0f, 7f, 0f), 5f, 14f, metal);
        Shapes.Sphere("Dome", silo, new Vector3(0f, 14f, 0f), new Vector3(5f, 3f, 5f), metal);
        foreach (float y in new[] { 4f, 9f })
            Shapes.Cylinder("Band", silo, new Vector3(0f, y, 0f), 5.1f, 0.5f, Palette.RedBarn);
        Shapes.Cylinder("Neighbour", silo, new Vector3(-4.5f, 5f, 1f), 3.5f, 10f, metal);
    }

    // South: a big red barn with a dark roof and white trim.
    static void Barn(Transform parent, Vector3 position)
    {
        Transform barn = Shapes.Group("Barn", parent, position);
        Shapes.Box("Walls", barn, new Vector3(0f, 3.5f, 0f), new Vector3(14f, 7f, 10f), Palette.RedBarn);
        foreach (float side in new[] { -1f, 1f })
        {
            GameObject roof = Shapes.Box("Roof", barn, new Vector3(side * 3.6f, 9f, 0f), new Vector3(8.6f, 0.4f, 10.6f), Palette.Roof);
            roof.transform.localRotation = Quaternion.Euler(0f, 0f, -side * 40f);
        }
        Shapes.Box("Gable", barn, new Vector3(0f, 8.6f, 0f), new Vector3(9f, 3.6f, 9.8f), Palette.RedBarn);
        Shapes.Box("Door", barn, new Vector3(0f, 2.5f, 5.02f), new Vector3(4f, 5f, 0.1f), Palette.WhitePaint);
        Shapes.Box("Door Inner", barn, new Vector3(0f, 2.5f, 5.06f), new Vector3(3.4f, 4.4f, 0.1f), Palette.RedBarn);
    }

    // West: a row of tall, narrow poplar trees.
    static void Poplars(Transform parent, Vector3 position)
    {
        Transform row = Shapes.Group("Poplars", parent, position);
        for (int i = -2; i <= 2; i++)
        {
            Vector3 spot = new Vector3(0f, 0f, i * 3.5f);
            float height = 14f + (i % 2) * 2f;
            Shapes.Cylinder("Trunk", row, spot + new Vector3(0f, 1.5f, 0f), 0.4f, 3f, Palette.Bark);
            Shapes.Blob("Crown", row, spot + new Vector3(0f, height / 2f + 1.5f, 0f), new Vector3(2.6f, height, 2.6f), Palette.Leaves);
        }
    }
}
