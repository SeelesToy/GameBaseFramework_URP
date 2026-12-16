using GameFramework;
using GameFramework.UI;

/// <summary>UGF UI 的项目配置；资源加载使用启动流程已初始化的 YooAsset 包。</summary>
public static class GameUI
{
    public const string NormalGroup = "Normal";
    public const string MenuPanelAsset = "Assets/GameMain/Res/Prefabs/UI/MenuPanel.prefab";

    // 在 ProcedureLaunch 中调用，此时 UGF UIComponent.Start 已完成。
    public static void Initialize()
    {
        var uiManager = GameFrameworkEntry.GetModule<IUIManager>();
        uiManager.SetResourceManager(new YooUIResourceAdapter(GameModule.Resource));
        if (!GameModule.UI.HasUIGroup(NormalGroup))
            GameModule.UI.AddUIGroup(NormalGroup, 0);
    }
}
