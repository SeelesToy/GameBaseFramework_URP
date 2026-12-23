using System.Collections;
using System.Collections.Generic;
using cfg;
using UnityEngine;

public class GridSystem : MonoBehaviour
{
    private readonly Dictionary<Vector2Int, PlacedItem> _occupiedCells = new Dictionary<Vector2Int, PlacedItem>();

    private Vector3 GridOrigin => transform.position;

    [SerializeField]
    private float cellSize = 0.5f;
    public float CellSize => cellSize;


    public Vector2Int WorldToGrid(Vector3 worldPosition)
    {
        var local = worldPosition - GridOrigin;

        Vector2Int gridPosition = new Vector2Int(
            Mathf.FloorToInt(local.x / cellSize),
            Mathf.FloorToInt(local.z / cellSize));

        return gridPosition;
    }

    public Vector3 GridToWorld(Vector2Int gridPosition)
    {
        Vector3 position = new Vector3(gridPosition.x * cellSize, 0f, gridPosition.y * cellSize);
        position += GridOrigin;
        return position;
    }

    public Vector2Int GetPlacementOrigin(Vector3 hitPoint, Vector2Int size)
    {
        // 将世界坐标转换为以格子为单位的浮点坐标
        float gridX = (hitPoint.x - GridOrigin.x) / cellSize;
        float gridZ = (hitPoint.z - GridOrigin.z) / cellSize;

        // 减去物品占地的一半
        gridX -= size.x * 0.5f;
        gridZ -= size.y * 0.5f;

        // 找到最近的网格起点
        int x = Mathf.RoundToInt(gridX);
        int z = Mathf.RoundToInt(gridZ);

        return new Vector2Int(x, z);
    }

    public Vector3 GetPlacementPosition(Vector2Int origin, Vector2Int size, float groundY)
    {
        Vector3 position = GridToWorld(origin);

        position.x += size.x * cellSize * 0.5f;
        position.z += size.y * cellSize * 0.5f;
        position.y = groundY;

        return position;
    }

    public bool IsCellOccupied(Vector2Int cell)
    {
        return GetPlacedItem(cell) != null;
    }

    public bool CanOccupy(RectInt rect)
    {
        if (rect.width <= 0 || rect.height <= 0)
            return false;

        foreach (var cell in rect.allPositionsWithin)
        {
            if (IsCellOccupied(cell))
                return false;
        }

        return true;
    }

    public bool Occupy(PlacedItem item)
    {
        if (item == null || !CanOccupy(item.GridRect))
            return false;
        
        foreach (var cell in item.GridRect.allPositionsWithin)
        {
            _occupiedCells[cell] = item;
        }
        return true;
    }

    public void Release(PlacedItem item)
    {
        if (item == null)
            return;
        
        foreach (var cell in item.GridRect.allPositionsWithin)
        {
            if (GetPlacedItem(cell) == item)
                _occupiedCells.Remove(cell);
        }
    }

    public PlacedItem GetPlacedItem(Vector2Int cell)
    {
        _occupiedCells.TryGetValue(cell, out var item);
        return item;
    }
}