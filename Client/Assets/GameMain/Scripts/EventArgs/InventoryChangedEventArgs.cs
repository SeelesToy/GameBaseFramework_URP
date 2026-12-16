using System.Collections;
using System.Collections.Generic;
using GameFramework.Event;

public class InventoryChangedEventArgs : GameEventArgs
{
    public static readonly int EventId = typeof(InventoryChangedEventArgs).GetHashCode();
    public override int Id => EventId;
    
    public PlayerInventory Inventory { get; set; }
    
    public override void Clear()
    {
        Inventory = null;
    }

}
