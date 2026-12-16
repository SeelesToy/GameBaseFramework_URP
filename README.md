## 概述
此项目基于Unity2020.3.49f1c1开发，集成了UGF框架，luban表，YooAsset资源管理，HybridCLR代码热更的URP游戏框架，目的是整合一些我认为能为开发带来便利的工具，方便后续做其他游戏时不用再重新搭一遍。

## 运行流程
进入init场景，通过GameBoot启动游戏，可以通过GameBoot脚本配置启动包和启动场景，启动游戏后先进入热更界面，可通过Tools->HotUpdate->PublishWindow进行热更资源更新，热更完成后进入指定的Launch Scene,读取luban表Hero.xlsx并输出第一行记录。
## Ex
此项目目前不包含联机框架

## 菜单 UI

从 `init` 场景启动，YooAsset 初始化完成后进入 Launch。`ProcedureLaunch` 调用 `GameUI.Initialize()`，为 UGF UI 接入 YooAsset 资源适配器并创建 `Normal` 界面组；随后进入 `ProcedureMenu` 打开菜单，等待玩家点击开始。

- `ProcedureMenu.OnEnter`：`GameModule.UI.OpenUIForm(GameUI.MenuPanelAsset, GameUI.NormalGroup, (Action)StartBattle)`，保存返回的界面编号。
- `ProcedureMenu.OnLeave`：按编号调用 `CloseUIForm`，包括尚未加载完成的菜单请求。
- `StartGameUI`：挂在 `MenuPanel.prefab` 根节点，Inspector 的 `startBtn` 绑定子节点按钮；在 UGF `OnOpen` 中监听，在 `OnClose` 中解绑。UI 只调用传入的开始回调，不查询流程或直接切换场景。
- `ProcedureBattle.ReturnToMenu()`：沿用场景切换流程返回菜单，UGF 重新打开并可复用缓存实例。

Launch 保留一套 EventSystem，不预放 MenuPanel。MenuPanel 通过 YooAsset 的 `UI` 收集组动态加载。Launch 中 UGF UI 的界面辅助器为 `YooUIFormHelper`；关闭仅交回 UGF 对象池，缓存释放时再归还 YooAsset 资源引用。

`YooUIResourceAdapter` 仅适配 UI prefab 加载和卸载，其余 `IResourceManager` 接口不支持；普通资源继续用 `GameModule.Resource`，业务场景继续用 `GameModule.Scene`。新增资源收集项后，发布客户端资源时需要重新构建资源包。

## 引用
各个工具的使用方法详见以下链接：

[Game Framework | 基于 Unity 引擎的开源游戏框架](http://gameframework.cn/)

[使用指南 | HybridCLR](https://www.hybridclr.cn/docs/guide)

[Hello from YooAsset | YooAsset](https://www.yooasset.com/)

[什么是 Luban | Luban](https://www.datable.cn/docs/intro)
