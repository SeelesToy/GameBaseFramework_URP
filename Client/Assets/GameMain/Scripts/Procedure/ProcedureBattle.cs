using GameFramework.Fsm;
using GameFramework.Procedure;
using UnityEngine;
using UnityGameFramework.Runtime;

public class ProcedureBattle : ProcedureBase
{
    private GameObject player;
    private GMPanel gmPanel;
    private bool m_ReturnToMenuRequested;
    protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
    {
        base.OnEnter(procedureOwner);
        m_ReturnToMenuRequested = false;
        Log.Info("Enter Procedure Battle HotUpdate Version101");
        player = GameObject.FindWithTag("Player");
        var drug = ConfigSystem.Instance.Tables.TbItem.GetOrDefault(10001);
        if (drug != null)
            Log.Info(drug);

        if (player == null)
        {
            Log.Error("战斗场景中没有找到玩家。");
            return;
        }

        // 锁定并隐藏鼠标
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Locked;

        if (Application.isEditor || Debug.isDebugBuild)
            gmPanel = GMPanel.Create(player);
    }

    public void ReturnToMenu()
    {
        m_ReturnToMenuRequested = true;
    }

    protected override void OnUpdate(IFsm<IProcedureManager> procedureOwner,
        float elapseSeconds, float realElapseSeconds)
    {
        base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);
        if (!m_ReturnToMenuRequested)
            return;
        m_ReturnToMenuRequested = false;
        ProcedureChangeScene.Prepare<ProcedureMenu>(procedureOwner, null);
        ChangeState<ProcedureChangeScene>(procedureOwner);
    }

    protected override void OnLeave(IFsm<IProcedureManager> procedureOwner, bool isShutdown)
    {
        if (gmPanel != null)
        {
            gmPanel.enabled = false;
            Object.Destroy(gmPanel.gameObject);
        }
        gmPanel = null;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        player = null;

        base.OnLeave(procedureOwner, isShutdown);
    }
}
