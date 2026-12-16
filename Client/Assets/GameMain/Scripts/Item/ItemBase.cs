using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityGameFramework.Runtime;

public class ItemBase : EntityLogic
{
    public int cfgId;
    public int price;
    protected override void OnInit(object userData)
    {
        base.OnInit(userData);
    }
    
    protected override void OnRecycle()
    {
        base.OnRecycle();
    }
}
