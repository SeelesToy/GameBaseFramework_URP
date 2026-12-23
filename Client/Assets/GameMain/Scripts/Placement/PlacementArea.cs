using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlacementArea : MonoBehaviour
{
    public int areaId;

    public Vector2Int size;

    public bool allowPlacement = true;
    public GridSystem GridSystem;
    public RectInt AreaRect => new RectInt(GridSystem.WorldToGrid(transform.position), size);

    [Header("测试物品")] 
    public bool isShowTest = true;
    public Vector2Int testPosition;
    public Vector2Int testSize;
    
    
    private void Awake()
    {

    }

    public bool ContainsCell(Vector2Int cell)
    {
        return AreaRect.Contains(cell);
    }

    public bool ContainsFootprint(PlacedItem item)
    {
        if (item == null)
            return false;
        var areaRect = AreaRect;
        if (item.GridRect.xMin >= areaRect.xMin
            && item.GridRect.xMax <= areaRect.xMax
            && item.GridRect.yMin >= areaRect.yMin
            && item.GridRect.yMax <= areaRect.yMax)
            return true;
        return false;
    }
    
    public bool ContainsFootprint(RectInt rect)
    {
        if (rect.width <= 0 || rect.height <= 0)
            return false;
        var areaRect = AreaRect;
        if (rect.xMin >= areaRect.xMin
            && rect.xMax <= areaRect.xMax
            && rect.yMin >= areaRect.yMin
            && rect.yMax <= areaRect.yMax)
            return true;
        return false;
    }
    
    public bool CanPlace()
    {
        return allowPlacement;
    }

    private void OnDrawGizmosSelected()
    {
        if (GridSystem == null || GridSystem.CellSize <= 0f)
            return;
        // 编辑模式下 Awake 尚未执行，按当前位置和尺寸预览区域。
        var rect = AreaRect;
        if (rect.width <= 0 || rect.height <= 0)
            return;

        const float thickness = 0.02f;
        var center = GridSystem.GetPlacementPosition(rect.position, rect.size, transform.position.y + thickness * 0.5f);
        var worldSize = new Vector3(rect.width * GridSystem.CellSize, thickness, rect.height * GridSystem.CellSize);
        Gizmos.DrawWireCube(center, worldSize);

        var leftBottom = center - new Vector3(worldSize.x * 0.5f, 0f, worldSize.z * 0.5f);
        for (int i = 1; i < rect.width; i++)
        {
            Gizmos.DrawLine(leftBottom + new Vector3(GridSystem.CellSize * i, 0f, 0f), leftBottom + new Vector3(GridSystem.CellSize * i, 0f, worldSize.z));
        }

        for (int j = 1; j < rect.height; j++)
        {
            Gizmos.DrawLine(leftBottom + new Vector3(0f, 0f, GridSystem.CellSize * j), leftBottom + new Vector3(worldSize.x, 0f, GridSystem.CellSize * j));
        }

        if (!isShowTest) return;
        RectInt testRect = new RectInt(testPosition, testSize);
        float groundY = 0.2f;
        var testCenter = GridSystem.GetPlacementPosition(testRect.position, testRect.size, transform.position.y + groundY * 0.5f);
        var testWorldSize = new Vector3(testRect.width * GridSystem.CellSize, groundY, testRect.height * GridSystem.CellSize);
        Gizmos.color = ContainsFootprint(testRect) && CanPlace() ? Color.green : Color.red;
        Gizmos.DrawCube(testCenter, testWorldSize);
    }
}
