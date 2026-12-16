using GameFramework.UI;
using UnityEngine;
using UnityGameFramework.Runtime;

/// <summary>UGF 创建和缓存 UI 实例；释放缓存时归还对应的 YooAsset 引用。</summary>
public sealed class YooUIFormHelper : UIFormHelperBase
{
    private YooResourceComponent m_Resource;

    public override object InstantiateUIForm(object uiFormAsset)
    {
        m_Resource = GameModule.Resource;
        return Instantiate((GameObject)uiFormAsset);
    }

    public override IUIForm CreateUIForm(object uiFormInstance, IUIGroup uiGroup, object userData)
    {
        var instance = (GameObject)uiFormInstance;
        instance.transform.SetParent(((MonoBehaviour)uiGroup.Helper).transform, false);
        instance.transform.localScale = Vector3.one;
        return instance.GetOrAddComponent<UIForm>();
    }

    public override void ReleaseUIForm(object uiFormAsset, object uiFormInstance)
    {
        // 请求在加载完成前被关闭时，UGF 只释放资源，instance 为 null。
        var resource = m_Resource != null ? m_Resource : GameModule.Resource;
        if (uiFormInstance != null)
            Destroy((GameObject)uiFormInstance);
        if (resource != null)
            resource.UnloadAsset(uiFormAsset);
    }
}
