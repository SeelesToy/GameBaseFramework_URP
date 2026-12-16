using System;
using GameFramework.Fsm;
using GameFramework.Procedure;
using UnityGameFramework.Runtime;

/// <summary>只负责提交场景请求、显示操作状态，并在成功后切换业务流程。</summary>
public class ProcedureChangeScene : ProcedureBase
{
    private const string ScenePathKey = "GameScene.TargetPath";
    private const string NextProcedureKey = "GameScene.NextProcedure";
    private GameSceneOperation m_Operation;
    private string m_TargetPath;
    private Type m_NextProcedure;
    private bool m_Active;
    private bool m_Handled;
    private bool m_RetryRequested;

    public float Progress => m_Operation?.Progress ?? 0f;
    public bool IsLoading => m_Operation != null && !m_Operation.IsDone;
    public string Error { get; private set; }

    /// <summary>调用后由当前流程 ChangeState 到本流程；null/空路径表示返回常驻场景。</summary>
    public static void Prepare<TNextProcedure>(IFsm<IProcedureManager> owner, string scenePath) where TNextProcedure : ProcedureBase
    {
        if (!owner.HasState<ProcedureChangeScene>() || !owner.HasState<TNextProcedure>())
            throw new InvalidOperationException("切场景流程及目标业务流程必须先在 Procedure 组件注册。");
        owner.SetData<VarString>(ScenePathKey, scenePath ?? string.Empty);
        owner.SetData<VarString>(NextProcedureKey, typeof(TNextProcedure).AssemblyQualifiedName);
    }

    protected override void OnEnter(IFsm<IProcedureManager> procedureOwner)
    {
        base.OnEnter(procedureOwner);
        m_Active = true;
        m_Handled = false;
        m_RetryRequested = false;
        m_Operation = null;
        m_NextProcedure = null;
        Error = string.Empty;

        var path = procedureOwner.GetData<VarString>(ScenePathKey);
        var next = procedureOwner.GetData<VarString>(NextProcedureKey);
        m_TargetPath = path?.Value;
        m_NextProcedure = next == null ? null : Type.GetType(next.Value, false);
        procedureOwner.RemoveData(ScenePathKey);
        procedureOwner.RemoveData(NextProcedureKey);

        if (path == null || m_NextProcedure == null || !procedureOwner.HasState(m_NextProcedure))
        {
            Fail("缺少有效的场景切换请求，请先调用 ProcedureChangeScene.Prepare。");
            return;
        }
        BeginRequest();
    }

    /// <summary>供错误界面的重试按钮调用；失败后不会自动返回菜单形成循环。</summary>
    public bool Retry()
    {
        if (!m_Active || m_NextProcedure == null || IsLoading || string.IsNullOrEmpty(Error))
            return false;
        m_RetryRequested = true;
        return true;
    }

    protected override void OnUpdate(IFsm<IProcedureManager> procedureOwner, float elapseSeconds, float realElapseSeconds)
    {
        base.OnUpdate(procedureOwner, elapseSeconds, realElapseSeconds);
        if (m_RetryRequested)
        {
            m_RetryRequested = false;
            BeginRequest();
        }
        if (m_Handled || m_Operation == null || !m_Operation.IsDone)
            return;
        m_Handled = true;
        if (!m_Operation.Succeeded)
        {
            Fail(m_Operation.Error);
            return;
        }
        ChangeState(procedureOwner, m_NextProcedure);
    }

    protected override void OnLeave(IFsm<IProcedureManager> procedureOwner, bool isShutdown)
    {
        m_Active = false;
        if (m_Operation != null && !m_Operation.IsDone && GameModule.Scene != null)
            GameModule.Scene.Cancel(m_Operation);
        // 场景由组件持有；进入 Battle 不会卸载刚加载好的场景。
        m_Operation = null;
        base.OnLeave(procedureOwner, isShutdown);
    }

    private void BeginRequest()
    {
        Error = string.Empty;
        m_Handled = false;
        m_Operation = string.IsNullOrEmpty(m_TargetPath) ? GameModule.Scene.UnloadCurrentScene() : GameModule.Scene.SwitchScene(m_TargetPath);
    }

    private void Fail(string error)
    {
        m_Handled = true;
        Error = error;
        Log.Error("场景切换失败：{0}", error);
    }
}
