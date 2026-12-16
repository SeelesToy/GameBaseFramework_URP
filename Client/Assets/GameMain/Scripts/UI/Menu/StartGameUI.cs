using System;
using UnityEngine;
using UnityEngine.UI;
using UnityGameFramework.Runtime;

/// <summary>挂在 MenuPanel 根节点，由 UGF 调用打开、关闭和复用生命周期。</summary>
[RequireComponent(typeof(Canvas))]
public sealed class StartGameUI : UIFormLogic
{
    [SerializeField] private Button startBtn = null;

    private Canvas m_Canvas;
    private Action m_StartGame;

    protected override void OnInit(object userData)
    {
        base.OnInit(userData);
        m_Canvas = GetComponent<Canvas>();
        if (startBtn == null)
            throw new InvalidOperationException("MenuPanel 必须在 Inspector 中绑定 Start Button。");
    }

    protected override void OnOpen(object userData)
    {
        m_StartGame = userData as Action;
        base.OnOpen(userData);
        startBtn.interactable = m_StartGame != null;
        startBtn.onClick.AddListener(OnStartButtonClicked);
    }

    protected override void OnClose(bool isShutdown, object userData)
    {
        startBtn.onClick.RemoveListener(OnStartButtonClicked);
        m_StartGame = null;
        base.OnClose(isShutdown, userData);
    }

    protected override void OnDepthChanged(int uiGroupDepth, int depthInUIGroup)
    {
        base.OnDepthChanged(uiGroupDepth, depthInUIGroup);
        m_Canvas.overrideSorting = true;
        m_Canvas.sortingOrder = uiGroupDepth * 100 + depthInUIGroup;
    }

    public void OnStartButtonClicked()
    {
        if (!Available || !Visible || !startBtn.interactable || m_StartGame == null)
            return;

        // 按钮只发送请求；关闭菜单和切换场景由 Procedure 处理。
        startBtn.interactable = false;
        m_StartGame.Invoke();
    }
}
