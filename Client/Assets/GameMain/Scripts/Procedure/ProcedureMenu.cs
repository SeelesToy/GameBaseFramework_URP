using System;
using GameFramework.Event;
using GameFramework.Fsm;
using GameFramework.Procedure;
using UnityGameFramework.Runtime;

public class ProcedureMenu : ProcedureBase
{
    private bool m_StartRequested;
    private bool m_Active;
    private int? m_MenuSerialId;
    private UIComponent m_UI;
    private EventComponent m_Event;

    protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
    {
        base.OnEnter(procedureOwner);
        Log.Info("Enter Procedure Menu");
        m_Active = true;
        m_StartRequested = false;
        m_UI = GameModule.UI;
        m_Event = GameModule.Event;
        m_Event.Subscribe(OpenUIFormFailureEventArgs.EventId, OnOpenMenuFailure);
        // userData 只传递按钮意图，UI 不依赖 Procedure 或场景切换实现。
        m_MenuSerialId = m_UI.OpenUIForm(GameUI.MenuPanelAsset, GameUI.NormalGroup,
            (Action)StartBattle);
    }

    public void StartBattle()
    {
        if (m_Active)
            m_StartRequested = true;
    }

    protected override void OnUpdate(IFsm<IProcedureManager> procedureOwner,
        float elapseSeconds, float realElapseSeconds)
    {
        base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);
        if (!m_StartRequested)
            return;
        m_StartRequested = false;
        ProcedureChangeScene.Prepare<ProcedureBattle>(procedureOwner, "Assets/GameMain/Res/Scenes/BattleStage.unity");
        ChangeState<ProcedureChangeScene>(procedureOwner);
    }

    protected override void OnLeave(IFsm<IProcedureManager> procedureOwner, bool isShutdown)
    {
        m_Active = false;
        m_StartRequested = false;
        // 退出游戏时 GameModule 可能已先于流程销毁，不依赖组件的销毁顺序。
        if (m_Event != null)
            m_Event.Unsubscribe(OpenUIFormFailureEventArgs.EventId, OnOpenMenuFailure);
        if (m_MenuSerialId.HasValue)
        {
            int serialId = m_MenuSerialId.Value;
            // UGF 同时支持关闭已打开界面和取消尚未完成的打开请求。
            if (m_UI != null && (m_UI.HasUIForm(serialId) || m_UI.IsLoadingUIForm(serialId)))
                m_UI.CloseUIForm(serialId);
            m_MenuSerialId = null;
        }
        m_UI = null;
        m_Event = null;
        base.OnLeave(procedureOwner, isShutdown);
    }

    private void OnOpenMenuFailure(object sender, GameEventArgs e)
    {
        var args = (OpenUIFormFailureEventArgs)e;
        if (args.SerialId != m_MenuSerialId)
            return;
        m_MenuSerialId = null;
        Log.Error("打开 MenuPanel 失败：{0}", args.ErrorMessage);
    }
}
