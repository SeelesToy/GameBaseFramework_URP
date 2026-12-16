using System;

/// <summary>每条指令对应一个按钮，所有指令共用参数框。新增指令时在 All 里登记。</summary>
internal sealed class GMCommand
{
    public static readonly GMCommand[] All =
    {
        new GMCommand("添加物品", "AddItem", "物品 ID,数量", "10001,5", AddItem)
    };

    public readonly string Name;
    public readonly string Alias;
    public readonly string Parameters;
    public readonly string Example;
    private readonly Func<PlayerInventory, string[], Result> _execute;

    private GMCommand(string name, string alias, string parameters, string example,
        Func<PlayerInventory, string[], Result> execute)
    {
        Name = name;
        Alias = alias;
        Parameters = parameters;
        Example = example;
        _execute = execute;
    }

    public bool Matches(string query)
    {
        return Name.Contains(query) || Alias.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public Result Execute(PlayerInventory inventory, string input)
    {
        string[] args = input.Replace('，', ',').Split(',');
        for (int i = 0; i < args.Length; i++)
            args[i] = args[i].Trim();
        return _execute(inventory, args);
    }

    private static Result AddItem(PlayerInventory inventory, string[] args)
    {
        if (args.Length != 2 || !int.TryParse(args[0], out int id) || id <= 0 ||
            !int.TryParse(args[1], out int amount) || amount <= 0)
            return new Result("请输入两个正整数，例如 10001,5");
        if (inventory == null)
            return new Result("当前玩家没有物品栏");

        var item = ConfigSystem.Instance.Tables.TbItem.GetOrDefault(id);
        if (item == null)
            return new Result($"物品表中找不到 ID {id}");
        if (item.MaxHeap <= 0)
            return new Result($"物品 {id} 的堆叠上限配置无效");

        // TryAddItem 返回 false 时仍可能已放入一部分。
        inventory.TryAddItem(item, amount, out int surplus);
        int added = amount - surplus;
        if (surplus == 0)
            return new Result($"已添加 {item.Name}（{id}） × {added}", true);
        return new Result($"容量不足，{item.Name} 已添加 {added} 个，剩余 {surplus} 个未放入");
    }

    internal readonly struct Result
    {
        public readonly string Message;
        public readonly bool Success;

        public Result(string message, bool success = false)
        {
            Message = message;
            Success = success;
        }
    }
}
