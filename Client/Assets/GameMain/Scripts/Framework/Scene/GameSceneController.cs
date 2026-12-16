using System;

internal interface IGameSceneBackend
{
    string ResolveScenePath(string location);
    IGameSceneHandle LoadScene(string path);
    bool ActivateHostScene();
}

internal interface IGameSceneHandle
{
    bool IsValid { get; }
    bool IsDone { get; }
    bool Succeeded { get; }
    bool IsLoaded { get; }
    float Progress { get; }
    string Error { get; }
    bool Activate();
    IGameSceneUnloadOperation Unload();
    void Release();
    void DisposeWhenReady();
}

internal interface IGameSceneUnloadOperation
{
    bool IsDone { get; }
    bool Succeeded { get; }
    float Progress { get; }
    string Error { get; }
}

/// <summary>
/// 只负责场景请求的状态流转。常驻场景由后端保留；业务场景先卸载再加载。
/// 同时只持有一个业务场景句柄，清理失败也保留它，避免重试时覆盖未卸载场景。
/// </summary>
internal sealed class GameSceneController : IDisposable
{
    private enum Stage { Idle, Loading, Unloading }

    private readonly IGameSceneBackend m_Backend;
    private IGameSceneHandle m_Handle;
    private IGameSceneUnloadOperation m_UnloadOperation;
    private string m_HandlePath = string.Empty;
    private string m_TargetPath;
    private string m_Failure = string.Empty;
    private Stage m_Stage;
    private bool m_CleaningLoad;
    private bool m_CancelRequested;
    private bool m_Disposed;

    public GameSceneController(IGameSceneBackend backend)
    {
        m_Backend = backend ?? throw new ArgumentNullException(nameof(backend));
    }

    public string CurrentScenePath { get; private set; } = string.Empty;
    public bool IsBusy => CurrentOperation != null && !CurrentOperation.IsDone;
    public float Progress => CurrentOperation == null ? 0f : CurrentOperation.Progress;
    public string LastError { get; private set; } = string.Empty;
    public GameSceneOperation CurrentOperation { get; private set; }

    public GameSceneOperation SwitchScene(string location)
    {
        if (m_Disposed)
            return Rejected(location, "场景控制器已销毁。");

        string path;
        try
        {
            // 校验必须发生在卸载当前业务场景之前。
            path = m_Backend.ResolveScenePath(location);
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("场景地址为空。");
        }
        catch (Exception exception)
        {
            return Rejected(location, exception.Message);
        }

        if (IsBusy)
        {
            if (string.Equals(m_TargetPath, path, StringComparison.Ordinal))
                return CurrentOperation;
            return Rejected(path, "已有场景操作进行中。");
        }

        Begin(path, path);
        try
        {
            if (m_Handle != null && m_Handle.IsValid && m_Handle.IsLoaded
                && string.Equals(CurrentScenePath, path, StringComparison.Ordinal))
            {
                // 上一次卸载失败可能已把活动场景切回常驻场景，复用时仍需激活。
                ActivateLoadedRequest();
            }
            else
            {
                StartReplacingCurrent();
            }
        }
        catch (Exception exception)
        {
            Complete(false, exception.Message);
        }
        return CurrentOperation;
    }

    public GameSceneOperation UnloadCurrentScene()
    {
        if (m_Disposed)
            return Rejected(CurrentScenePath, "场景控制器已销毁。");
        if (IsBusy)
        {
            if (m_TargetPath == null)
                return CurrentOperation;
            return Rejected(CurrentScenePath, "已有场景操作进行中。");
        }

        Begin(null, m_HandlePath);
        try
        {
            StartReplacingCurrent();
        }
        catch (Exception exception)
        {
            Complete(false, exception.Message);
        }
        return CurrentOperation;
    }

    public void Cancel(GameSceneOperation operation)
    {
        if (!m_Disposed && IsBusy && ReferenceEquals(operation, CurrentOperation))
            m_CancelRequested = true;
    }

    public void Tick()
    {
        if (m_Disposed || !IsBusy)
            return;

        try
        {
            if (m_Stage == Stage.Loading)
                TickLoading();
            else if (m_Stage == Stage.Unloading)
                TickUnloading();
        }
        catch (Exception exception)
        {
            // 异常时仍保留句柄，下一次请求可重试清理。
            Complete(false, JoinError(m_Failure, exception.Message));
        }
    }

    public void Dispose()
    {
        if (m_Disposed)
            return;
        m_Disposed = true;

        if (IsBusy)
        {
            m_CancelRequested = true;
            Complete(false, "场景控制器已销毁。");
        }

        // 组件不再 Tick 后，由适配器独立等待加载结束并卸载，不能直接丢弃在途句柄。
        var handle = m_Handle;
        m_Handle = null;
        m_UnloadOperation = null;
        m_HandlePath = string.Empty;
        CurrentScenePath = string.Empty;
        if (handle != null)
            handle.DisposeWhenReady();
    }

    private void Begin(string targetPath, string operationPath)
    {
        CurrentOperation = new GameSceneOperation { ScenePath = operationPath ?? string.Empty };
        m_TargetPath = targetPath;
        m_CancelRequested = false;
        m_CleaningLoad = false;
        m_Failure = string.Empty;
        LastError = string.Empty;
        m_Stage = Stage.Idle;
    }

    private void StartReplacingCurrent()
    {
        if (m_Handle == null)
        {
            ContinueAfterRemoval();
            return;
        }

        if (!m_Handle.IsValid || (m_Handle.IsDone && !m_Handle.IsLoaded))
        {
            ReleaseRemovedHandle();
            ContinueAfterRemoval();
            return;
        }

        StartUnload();
    }

    private void ContinueAfterRemoval()
    {
        if (m_CancelRequested)
        {
            Complete(false);
            return;
        }
        if (m_TargetPath == null)
        {
            if (m_Backend.ActivateHostScene())
                Complete(true);
            else
                Complete(false, "无法激活常驻场景。");
            return;
        }

        m_HandlePath = m_TargetPath;
        m_Handle = m_Backend.LoadScene(m_TargetPath);
        if (m_Handle == null)
            throw new InvalidOperationException("场景后端没有返回加载句柄。");
        m_Stage = Stage.Loading;
        AdvanceProgress(0.25f);
    }

    private void TickLoading()
    {
        if (!m_Handle.IsValid)
        {
            ReleaseRemovedHandle();
            Complete(false, "场景加载句柄已失效。");
            return;
        }

        AdvanceProgress(0.25f + 0.65f * Clamp01(m_Handle.Progress));
        if (!m_Handle.IsDone)
            return;

        if (!m_Handle.Succeeded || !m_Handle.IsLoaded)
        {
            m_Failure = string.IsNullOrEmpty(m_Handle.Error) ? "业务场景加载失败。" : m_Handle.Error;
            CleanLoadedRequest();
            return;
        }
        if (m_CancelRequested)
        {
            CleanLoadedRequest();
            return;
        }

        ActivateLoadedRequest();
    }

    private void ActivateLoadedRequest()
    {
        bool activated;
        try
        {
            activated = m_Handle.Activate();
        }
        catch (Exception exception)
        {
            m_Failure = exception.Message;
            CleanLoadedRequest();
            return;
        }
        if (!activated)
        {
            m_Failure = "无法将业务场景设为活动场景。";
            CleanLoadedRequest();
            return;
        }

        CurrentScenePath = m_HandlePath;
        Complete(true);
    }

    private void CleanLoadedRequest()
    {
        if (m_Handle.IsValid && m_Handle.IsLoaded)
        {
            m_CleaningLoad = true;
            StartUnload();
        }
        else
        {
            ReleaseRemovedHandle();
            Complete(false, m_Failure);
        }
    }

    private void StartUnload()
    {
        // 先把常驻场景设为活动场景，再卸载业务场景。
        if (!m_Backend.ActivateHostScene())
        {
            Complete(false, JoinError(m_Failure, "无法激活常驻场景，业务场景尚未卸载。"));
            return;
        }

        m_UnloadOperation = m_Handle.Unload();
        if (m_UnloadOperation == null)
            throw new InvalidOperationException("场景后端没有返回卸载操作。");
        m_Stage = Stage.Unloading;
    }

    private void TickUnloading()
    {
        float progress = Clamp01(m_UnloadOperation.Progress);
        AdvanceProgress(m_CleaningLoad ? 0.9f + 0.1f * progress : 0.25f * progress);
        if (!m_UnloadOperation.IsDone)
            return;

        if (!m_UnloadOperation.Succeeded)
        {
            string error = string.IsNullOrEmpty(m_UnloadOperation.Error)
                ? "业务场景卸载失败。" : m_UnloadOperation.Error;
            if (!m_Handle.IsValid || !m_Handle.IsLoaded)
                ReleaseRemovedHandle();
            // 场景仍存在时保留句柄；后续请求先重试卸载，再加载新场景。
            Complete(false, JoinError(m_Failure, error));
            return;
        }

        if (m_Handle.IsValid && m_Handle.IsLoaded)
        {
            Complete(false, JoinError(m_Failure, "卸载操作完成，但业务场景仍处于加载状态。"));
            return;
        }

        ReleaseRemovedHandle();
        if (m_CleaningLoad)
            Complete(false, m_Failure);
        else
            ContinueAfterRemoval();
    }

    private void ReleaseRemovedHandle()
    {
        if (m_Handle != null && m_Handle.IsValid)
            m_Handle.Release();
        m_Handle = null;
        m_UnloadOperation = null;
        m_HandlePath = string.Empty;
        CurrentScenePath = string.Empty;
    }

    private void Complete(bool succeeded, string error = null)
    {
        CurrentOperation.IsDone = true;
        CurrentOperation.IsCanceled = m_CancelRequested;
        CurrentOperation.Succeeded = succeeded && !m_CancelRequested;
        CurrentOperation.Progress = 1f;
        CurrentOperation.Error = CurrentOperation.Succeeded ? string.Empty
            : string.IsNullOrEmpty(error) ? (m_CancelRequested ? "场景操作已取消。" : "场景操作失败。") : error;
        LastError = CurrentOperation.Error;
        m_Stage = Stage.Idle;
        m_UnloadOperation = null;
    }

    private GameSceneOperation Rejected(string path, string error)
    {
        var operation = new GameSceneOperation
        {
            ScenePath = path ?? string.Empty,
            IsDone = true,
            Progress = 1f,
            Error = error
        };
        if (!IsBusy && !m_Disposed)
        {
            CurrentOperation = operation;
            LastError = error;
        }
        return operation;
    }

    private void AdvanceProgress(float value)
    {
        CurrentOperation.Progress = Math.Max(CurrentOperation.Progress, Clamp01(value));
    }

    private static float Clamp01(float value) => float.IsNaN(value) ? 0f : Math.Max(0f, Math.Min(1f, value));
    private static string JoinError(string first, string second) => string.IsNullOrEmpty(first) ? second : first + " " + second;
}
