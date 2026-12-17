using System;
using System.Collections.Generic;
using UnityEngine;
using cfg;
using GameFramework;
using UnityGameFramework.Runtime;


public struct SlotData
{
    public ItemData item;
    public int amount;
    public bool IsEmpty => item == null || amount <= 0;
    // 首次入格时已经指定物品，但数量仍为 0，此时可以放入完整的一叠。
    public int RemainingSpace => item == null ? 0 : item.MaxHeap - amount;
    public SlotData(ItemData item, int amount)
    {
        this.item = item;
        this.amount = amount;
    }

    public void AddAmount(int count)
    {
        amount += count;
    }

    public void SetAmount(int count)
    {
        amount = count;
    }

    public void RemoveAmount(int count)
    {
        if (count >= amount)
            amount = 0;
        else
            amount -= count;
    }

    public void Clear()
    {
        amount = 0;
        item = null;
    }
}

public class PlayerInventory : MonoBehaviour
{
    private readonly SlotData[] _inventory =  new SlotData[10];
    public int Capacity => _inventory.Length;
    public int SelectedIndex { get; private set; } = 0;
    public bool IsShow { get; private set; } = true;
    public (SlotData, bool) SelectedSlot => (GetSlot(SelectedIndex), IsShow);

    private void Awake()
    {
        var args = ReferencePool.Acquire<InventoryChangedEventArgs>();
        args.Inventory = this;
        GameModule.Event.FireNow(this, args);
    }

    void Start()
    {

    }

    /// <summary>
    /// 向背包添加物品，优先补充已有的相同物品堆叠，再使用空槽位。
    /// 每个槽位最多存放 <see cref="ItemData.MaxHeap"/> 个物品，空间不足时会尽量添加。
    /// </summary>
    /// <param name="item">要添加的物品数据。</param>
    /// <param name="amount">要添加的物品数量。</param>
    /// <param name="surplus">背包未能容纳的物品数量。</param>
    /// <param name="target">目标位置</param>
    /// <returns>仍有剩余物品时返回 <c>false</c>，全部放入时返回 <c>true</c>。</returns>
    public bool TryAddItem(ItemData item, int amount, out int surplus, int target = -1)
    {
        surplus = amount;
        
        if (item == null || amount <= 0 || item.MaxHeap <= 0)
            return false;
        
        List<int> emptySlots = new List<int>();
        if (target >= 0 && target < Capacity)
        {
            surplus = AddItem(item, surplus, target);
        }
        else
        {
            for (int i = 0; i < _inventory.Length && surplus > 0; i++)
            {
                if (_inventory[i].amount <= 0)
                {
                    _inventory[i].Clear();
                }

                if (_inventory[i].IsEmpty)
                {
                    emptySlots.Add(i);
                    continue;
                }

                if (_inventory[i].item.Id == item.Id)
                {
                    surplus = AddItem(item, surplus, i);
                }
            }
        }
        

        if (surplus > 0 && emptySlots.Count > 0)
        {
            foreach (var slot in emptySlots)
            {
                surplus = AddItem(item, surplus, slot);
                if(surplus <= 0) break;
            }
        }

        if (amount > surplus)
        {
            var args = ReferencePool.Acquire<InventoryChangedEventArgs>();
            args.Inventory = this;
            GameModule.Event.FireNow(this, args);
        }
        
        return surplus == 0;
    }

    public bool TryRemoveItem(int slot, int amount)
    {
        if (slot < 0 || slot >= Capacity || _inventory[slot].IsEmpty || amount <= 0)
            return false;
        
        if (_inventory[slot].amount >= amount)
        {
            _inventory[slot].RemoveAmount(amount);
            if(_inventory[slot].IsEmpty) _inventory[slot].Clear();
            
            var args = ReferencePool.Acquire<InventoryChangedEventArgs>();
            args.Inventory = this;
            GameModule.Event.FireNow(this, args);
            
            return true;
        }
        Log.Error("超量移除");
        return false;
    }

    public SlotData GetSlot(int slot)
    {
        if (slot < 0 || slot >= Capacity)
            return default;
        return _inventory[slot];
    }
    
    private int AddItem(ItemData item, int amount, int slot)
    {
        int surplus = amount;
        if (slot >= _inventory.Length || slot < 0 || (_inventory[slot].item != null && _inventory[slot].item.Id != item.Id))
            return surplus;
        
        if(_inventory[slot].IsEmpty)
            _inventory[slot].item = item;
        
        if (amount <= _inventory[slot].RemainingSpace)
        {
            _inventory[slot].AddAmount(amount);
            surplus = 0;
        }
        else
        {
            surplus = amount - _inventory[slot].RemainingSpace;
            _inventory[slot].SetAmount(item.MaxHeap);
        }
        
        return surplus;
    }

    public void SelectSlot(int index)
    {
        if (index < 0 || index >= Capacity)
            return;
        if (SelectedIndex == index)
            IsShow = !IsShow;
        else
        {
            SelectedIndex = index;
            IsShow = true;
        }
        
        var args = ReferencePool.Acquire<InventorySelectionChangedEventArgs>();
        args.Inventory = this;
        GameModule.Event.FireNow(this, args);
    }
    
}
