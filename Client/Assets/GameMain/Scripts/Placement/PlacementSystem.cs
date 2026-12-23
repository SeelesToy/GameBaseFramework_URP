using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum PlacementResult
{
    Success,  //允许放置
    InvalidItem,  //当前物品不可放置
    NoGround,  //没有检测到地面
    OutOfRange,  //超出操作距离
    OutsideArea,  //不在可放置区域内或超出边界
    NoPermission,  //当前区域没有放置权限
    Occupied,  //网格已经被其他物品占用
    Obstructed,  //存在物理障碍物
    Unsupported  //物品底部缺少地面支撑
}
public class PlacementSystem : MonoBehaviour
{
    public PlacementResult CheckPlacement()
    {

        return PlacementResult.Success;
    }

    public bool TryPlace()
    {

        return false;
    }

    public bool TryRecycle(PlacedItem item)
    {
        
        return false;
    }
}
