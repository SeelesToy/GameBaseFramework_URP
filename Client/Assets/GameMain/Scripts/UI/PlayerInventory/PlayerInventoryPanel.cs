using System.Collections.Generic;
using GameFramework.Event;
using UnityEngine;
using UnityGameFramework.Runtime;

public class PlayerInventoryPanel : MonoBehaviour
{
    public GameObject content;
    
    public PlayerInventory _inventory;
    private readonly List<UIInventoryItem> slots = new List<UIInventoryItem>();

    private int SlotCount => _inventory.Capacity;
    private GameObject _slotPrefab;

    private void Start()
    {
        if (_inventory == null || content == null || GameModule.Resource == null)
        {
            Log.Error("物品栏未绑定玩家背包、内容节点或资源组件。");
            return;
        }

        _slotPrefab = GameModule.Resource.LoadAsset<GameObject>(UIPath.InventorySlot);
        if (_slotPrefab == null || _slotPrefab.GetComponentInChildren<UIInventoryItem>() == null)
        {
            Log.Error("Slot prefab is invalid.");
            return;
        }

        for (int i = 0; i < SlotCount; i++)
        {
            var slot = Instantiate(_slotPrefab, content.transform).GetComponentInChildren<UIInventoryItem>();
            slots.Add(slot);
        }

        RefreshAll();
    }

    private void OnEnable()
    {
        if (_inventory == null)
            return;

        GameModule.Event.Subscribe(InventoryChangedEventArgs.EventId, OnInventoryChanged);
        GameModule.Event.Subscribe(InventorySelectionChangedEventArgs.EventId, OnInventorySelected);
        RefreshAll();
    }

    private void OnInventoryChanged(object sender, GameEventArgs e)
    {
        var args = (InventoryChangedEventArgs)e;

        _inventory = args.Inventory;
        RefreshAll();
    }
    
    private void OnInventorySelected(object sender, GameEventArgs e)
    {
        var args = (InventorySelectionChangedEventArgs)e;

        _inventory = args.Inventory;
        RefreshAll();
    }
    
    private void RefreshAll()
    {
        // 首次 OnEnable 早于 Start，此时还没有创建格子。
        for (int i = 0; i < slots.Count; i++)
        {
            slots[i].Refresh(_inventory.GetSlot(i), _inventory.SelectedIndex == i && _inventory.IsShow);
        }
    }

    private void OnDisable()
    {
        if (GameModule.Event != null)
        {
            GameModule.Event.Unsubscribe(InventoryChangedEventArgs.EventId, OnInventoryChanged);
            GameModule.Event.Unsubscribe(InventorySelectionChangedEventArgs.EventId, OnInventorySelected);
        }
    }

    private void OnDestroy()
    {
        if (_slotPrefab != null && GameModule.Resource != null)
        {
            GameModule.Resource.UnloadAsset(_slotPrefab);
        }
    }
}
