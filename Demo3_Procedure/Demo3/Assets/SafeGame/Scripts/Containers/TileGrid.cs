using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Container 4: the 5x5 grid in the stone box's recess. Tiles snap to it at the closest of their
/// 8 possible orientations (4 turns, face up or face down), lined up exactly with the grid squares.
/// Tiles cannot overlap. When every square is covered, the box's front panel slides down.
///
/// This transform marks the grid: its origin is the center of cell (0,0), local X runs along a row
/// and local Y runs up a column.
/// </summary>
public class TileGrid : MonoBehaviour
{
    public int size = 5;
    public float cellSize = 0.045f;
    [Tooltip("How close (meters) a tile must be to the grid's surface to snap.")]
    public float snapDistance = 0.05f;

    [Tooltip("The front panel. Placed tiles are attached to it so they slide away with it.")]
    public SlidingPanel facePanel;
    public PuzzleTile[] tiles;

    // Which tile covers each cell, or null if the cell is empty.
    PuzzleTile[,] cellOwners;

    void Awake()
    {
        cellOwners = new PuzzleTile[size, size];
    }

    /// <summary>
    /// Works out where a tile would snap from where it is now.
    /// Returns false if it is too far away or would hang off the grid or overlap another tile.
    /// </summary>
    public bool TryGetSnapPose(PuzzleTile tile, out Pose pose)
    {
        pose = default;

        if (!GameManager.Instance.IsCurrent(GameState.SolveTilePuzzle))
            return false;

        // 1. Close enough to the grid's surface?
        Vector3 local = transform.InverseTransformPoint(tile.transform.position);
        if (Mathf.Abs(local.z) > snapDistance)
            return false;

        // 2. Round the rotation to the nearest grid-aligned rotation,
        //    and the tile's origin to the nearest cell center.
        Quaternion rotation = ClosestGridRotation(tile.transform.rotation);
        Vector2Int originCell = new Vector2Int(Mathf.RoundToInt(local.x / cellSize), Mathf.RoundToInt(local.y / cellSize));
        pose = new Pose(CellToWorld(originCell), rotation);

        // 3. Every square of the tile must land on an empty cell inside the grid.
        foreach (Vector2Int cell in CellsCovered(tile, pose))
        {
            if (!IsFreeFor(cell, tile))
                return false;
        }
        return true;
    }

    /// <summary>Places the tile if it is in a valid spot. Called when the player lets go of a tile.</summary>
    public void TryPlace(PuzzleTile tile)
    {
        if (!TryGetSnapPose(tile, out Pose pose))
            return;

        tile.SnapTo(pose, facePanel.transform);
        Sounds.Play(Sounds.Clack, pose.position);
        foreach (Vector2Int cell in CellsCovered(tile, pose))
            cellOwners[cell.x, cell.y] = tile;

        if (IsFull())
            Solve();
    }

    /// <summary>Frees every cell the tile was covering. Called when the player picks a tile up.</summary>
    public void Remove(PuzzleTile tile)
    {
        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                if (cellOwners[x, y] == tile)
                    cellOwners[x, y] = null;
            }
        }
    }

    void Solve()
    {
        foreach (PuzzleTile tile in tiles)
            tile.Lock();

        GameManager.Instance.CompleteStage(GameState.SolveTilePuzzle);
        facePanel.SlideOpen();
    }

    bool IsFull()
    {
        foreach (PuzzleTile owner in cellOwners)
        {
            if (owner == null)
                return false;
        }
        return true;
    }

    bool IsFreeFor(Vector2Int cell, PuzzleTile tile)
    {
        bool insideGrid = cell.x >= 0 && cell.x < size && cell.y >= 0 && cell.y < size;
        if (!insideGrid)
            return false;

        PuzzleTile owner = cellOwners[cell.x, cell.y];
        return owner == null || owner == tile;
    }

    // Of the 8 rotations that line up with the grid, return the one closest to the tile's current rotation.
    Quaternion ClosestGridRotation(Quaternion current)
    {
        Quaternion best = transform.rotation;
        float smallestAngle = float.MaxValue;

        for (int flip = 0; flip < 2; flip++)        // face up or face down
        {
            for (int turn = 0; turn < 4; turn++)    // 0, 90, 180 or 270 degrees
            {
                Quaternion candidate = transform.rotation * Quaternion.Euler(0f, flip * 180f, turn * 90f);
                float angle = Quaternion.Angle(current, candidate);
                if (angle < smallestAngle)
                {
                    smallestAngle = angle;
                    best = candidate;
                }
            }
        }
        return best;
    }

    // The grid cells a tile would cover if it were at the given pose.
    List<Vector2Int> CellsCovered(PuzzleTile tile, Pose pose)
    {
        var covered = new List<Vector2Int>();
        foreach (Vector2Int tileCell in tile.cells)
        {
            Vector3 cellWorld = pose.position + pose.rotation * new Vector3(tileCell.x * cellSize, tileCell.y * cellSize, 0f);
            Vector3 local = transform.InverseTransformPoint(cellWorld);
            covered.Add(new Vector2Int(Mathf.RoundToInt(local.x / cellSize), Mathf.RoundToInt(local.y / cellSize)));
        }
        return covered;
    }

    Vector3 CellToWorld(Vector2Int cell)
    {
        return transform.TransformPoint(new Vector3(cell.x * cellSize, cell.y * cellSize, 0f));
    }
}
