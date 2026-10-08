using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Collects many quads into one mesh. All the hedge walls of the maze become a single mesh this way,
/// which the headset can draw in one go instead of thousands of separate objects.
/// </summary>
public class MeshBuilder
{
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<Vector2> uvs = new List<Vector2>();
    readonly List<int> triangles = new List<int>();

    /// <summary>
    /// Adds a four-cornered face. Give the corners as seen from the front:
    /// bottom-left, top-left, top-right, bottom-right. The back of the face is invisible.
    /// </summary>
    public void AddQuad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight,
                        Vector2 uvBottomLeft, Vector2 uvTopLeft, Vector2 uvTopRight, Vector2 uvBottomRight)
    {
        int first = vertices.Count;
        vertices.Add(bottomLeft); vertices.Add(topLeft); vertices.Add(topRight); vertices.Add(bottomRight);
        uvs.Add(uvBottomLeft); uvs.Add(uvTopLeft); uvs.Add(uvTopRight); uvs.Add(uvBottomRight);
        triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
    }

    /// <summary>
    /// Adds a wall face. Its texture coordinates come from the world position (1 texture repeat per meter),
    /// so neighbouring walls line up without seams.
    /// </summary>
    public void AddWallQuad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight)
    {
        AddQuad(bottomLeft, topLeft, topRight, bottomRight, WallUV(bottomLeft), WallUV(topLeft), WallUV(topRight), WallUV(bottomRight));
    }

    /// <summary>Adds a face lying flat (floor or ceiling), textured by its x and z position.</summary>
    public void AddFlatQuad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight)
    {
        AddQuad(bottomLeft, topLeft, topRight, bottomRight, FlatUV(bottomLeft), FlatUV(topLeft), FlatUV(topRight), FlatUV(bottomRight));
    }

    /// <summary>
    /// Adds a grid of vertices (columns x rows) and joins neighbours into triangles.
    /// Used for the hedge walls, which are bent slightly so they do not look like flat boxes.
    /// </summary>
    public void AddGrid(Vector3[,] points)
    {
        int columns = points.GetLength(0), rows = points.GetLength(1);
        int first = vertices.Count;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                vertices.Add(points[c, r]);
                uvs.Add(WallUV(points[c, r]));
            }

        for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int bottomLeft = first + r * columns + c;
                int topLeft = bottomLeft + columns;
                triangles.Add(bottomLeft); triangles.Add(topLeft); triangles.Add(topLeft + 1);
                triangles.Add(bottomLeft); triangles.Add(topLeft + 1); triangles.Add(bottomLeft + 1);
            }
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // allows more than 65,535 vertices
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Makes an object that shows the collected mesh with one material.</summary>
    public GameObject ToObject(string name, Transform parent, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    static Vector2 WallUV(Vector3 p) => new Vector2(p.x + p.z, p.y);
    static Vector2 FlatUV(Vector3 p) => new Vector2(p.x, p.z);
}
