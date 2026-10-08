using UnityEngine;

/// <summary>
/// Small helpers for building objects out of simple shapes (boxes, spheres, cylinders).
/// Every prop in the orchard is a handful of these. Shapes have no collider unless asked for one.
/// Sizes are full sizes in meters (a sphere's size is its diameter).
/// </summary>
public static class Shapes
{
    public static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Cube, name, parent, position, size, material, collider);
    }

    public static GameObject Sphere(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Sphere, name, parent, position, size, material, collider);
    }

    /// <summary>A cylinder standing upright. Unity's cylinder is 2 units tall, so the height is halved for the scale.</summary>
    public static GameObject Cylinder(string name, Transform parent, Vector3 position, float diameter, float height, Material material, bool collider = false)
    {
        return Make(PrimitiveType.Cylinder, name, parent, position, new Vector3(diameter, height / 2f, diameter), material, collider);
    }

    public static GameObject Quad(string name, Transform parent, Vector3 position, Vector2 size, Material material)
    {
        return Make(PrimitiveType.Quad, name, parent, position, new Vector3(size.x, size.y, 1f), material, false);
    }

    /// <summary>A chunky low-poly ball (80 flat faces). Cheap to draw, used for tree tops, rocks and bushes.</summary>
    public static GameObject Blob(string name, Transform parent, Vector3 position, Vector3 size, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        go.AddComponent<MeshFilter>().sharedMesh = LowPolySphere;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>An empty object to group other shapes under.</summary>
    public static Transform Group(string name, Transform parent, Vector3 position, float yaw = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go.transform;
    }

    /// <summary>A soft dark circle on the floor, so props look like they are standing on it (there are no real shadows).</summary>
    public static void ShadowUnder(Transform parent, Vector3 position, float diameter)
    {
        GameObject shadow = Quad("Shadow", parent, position + Vector3.up * 0.012f, new Vector2(diameter, diameter), Palette.Shadow);
        shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    static GameObject Make(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        if (collider)
            go.layer = Layers.Solid;
        else
            Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // ---------------------------------------------------------------- the low-poly sphere mesh

    static Mesh lowPolySphere;
    static Mesh LowPolySphere => lowPolySphere != null ? lowPolySphere : (lowPolySphere = MakeLowPolySphere());

    // An icosahedron (20 triangles) with each triangle split into 4, pushed out to a sphere of diameter 1.
    // Every triangle gets its own corners so it is lit flat, which gives the faceted look.
    static Mesh MakeLowPolySphere()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] p =
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
        };
        int[] faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        var vertices = new System.Collections.Generic.List<Vector3>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = p[faces[i]].normalized, b = p[faces[i + 1]].normalized, c = p[faces[i + 2]].normalized;
            Vector3 ab = ((a + b) / 2f).normalized, bc = ((b + c) / 2f).normalized, ca = ((c + a) / 2f).normalized;
            vertices.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
        }

        var triangles = new int[vertices.Count];
        var uvs = new Vector2[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
        {
            vertices[i] *= 0.5f;
            triangles[i] = i;
            uvs[i] = new Vector2(vertices[i].x + vertices[i].z, vertices[i].y) * 2f;
        }

        var mesh = new Mesh { name = "LowPolySphere" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.SetUVs(0, uvs);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return mesh;
    }
}
