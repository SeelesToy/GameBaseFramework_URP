using System.Collections;
using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;

public class InventorySelectionChangedEventArgs : GameEventArgs
{
    public static readonly int EventId = typeof(InventorySelectionChangedEventArgs).GetHashCode();
    
    public override int Id => EventId;
    
    public PlayerInventory Inventory { get; set; }
    
    public override void Clear()
    {
        Inventory = null;
    }

}
