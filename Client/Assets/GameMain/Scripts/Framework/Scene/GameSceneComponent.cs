using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityGameFramework.Runtime;
using YooAsset;

/// <summary>
/// 管理一个可切换的业务场景。挂在 Launch 的 GameModule 上，始终保留宿主场景。
/// 接口均在 Unity 主线程调用；操作结果可以轮询，不依赖调用方协程的生命周期。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(YooResourceComponent))]
[AddComponentMenu("Game Framework/Game Scene")]
public sealed class GameSceneComponent : GameFrameworkComponent
{
    private GameSceneController m_Controller;

    public string CurrentScenePath => m_Controller.CurrentScenePath;
    public bool IsBusy => m_Controller.IsBusy;
    public float Progress => m_Controller.Progress;
    public string LastError => m_Controller.LastError;
    public GameSceneOperation CurrentOperation => m_Controller.CurrentOperation;

    protected override void Awake()
    {
        base.Awake();
        m_Controller = new GameSceneController(new YooSceneBackend(this, gameObject.scene));
    }

    /// <summary>先卸载旧业务场景再叠加加载目标；同目标的在途请求共用结果。</summary>
    public GameSceneOperation SwitchScene(string sceneAssetPath)
    {
        return m_Controller.SwitchScene(sceneAssetPath);
    }

    /// <summary>卸载业务场景并回到 Launch；不会卸载宿主场景。</summary>
    public GameSceneOperation UnloadCurrentScene()
    {
        return m_Controller.UnloadCurrentScene();
    }

    /// <summary>取消提交，仍等待底层操作完成并清理，期间不接受其他目标。</summary>
    public void Cancel(GameSceneOperation operation)
    {
        m_Controller.Cancel(operation);
    }

    private void Update() { m_Controller.Tick(); }
    private void OnDestroy() { m_Controller?.Dispose(); }

    private sealed class YooSceneBackend : IGameSceneBackend
    {
        private readonly GameSceneComponent m_Owner;
        private readonly Scene m_HostScene;
        private SceneHandle m_OwnedHandle;

        public YooSceneBackend(GameSceneComponent owner, Scene hostScene)
        {
            m_Owner = owner;
            m_HostScene = hostScene;
        }

        public string ResolveScenePath(string location)
        {
            if (string.IsNullOrWhiteSpace(location))
                throw new ArgumentException("场景地址不能为空。", nameof(location));
            var package = m_Owner.GetComponent<YooResourceComponent>().GetPackage();
            var info = package.GetAssetInfo(location.Trim().Replace('\\', '/'));
            if (!info.IsValid)
                throw new InvalidOperationException($"场景未加入 YooAsset 资源收集：{location}");
            if (!info.AssetPath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"资源不是场景：{info.AssetPath}");
            if (string.Equals(info.AssetPath, m_HostScene.path, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Launch 是常驻场景；返回时请调用 UnloadCurrentScene。");
            var existing = SceneManager.GetSceneByPath(info.AssetPath);
            bool owned = m_OwnedHandle != null && m_OwnedHandle.IsValid
                && m_OwnedHandle.SceneObject.handle == existing.handle;
            if (existing.IsValid() && existing.isLoaded && !owned)
                throw new InvalidOperationException($"场景已被其他系统加载：{info.AssetPath}");
            return info.AssetPath;
        }

        public IGameSceneHandle LoadScene(string path)
        {
            // 防止把手动打开或由其他系统管理的场景再加载一份。
            var existing = SceneManager.GetSceneByPath(path);
            if (existing.IsValid() && existing.isLoaded)
                throw new InvalidOperationException($"场景已被其他系统加载：{path}");

            var package = m_Owner.GetComponent<YooResourceComponent>().GetPackage();
            m_OwnedHandle = package.LoadSceneAsync(path, LoadSceneMode.Additive);
            return new YooSceneHandle(m_OwnedHandle);
        }

        public bool ActivateHostScene()
        {
            return m_HostScene.IsValid() && m_HostScene.isLoaded
                && SceneManager.SetActiveScene(m_HostScene);
        }
    }

    private sealed class YooSceneHandle : IGameSceneHandle
    {
        private readonly SceneHandle m_Handle;
        private UnloadSceneOperation m_Unload;
        private bool m_Disposing;

        public YooSceneHandle(SceneHandle handle) { m_Handle = handle; }
        public bool IsValid => m_Handle.IsValid;
        public bool IsDone => !IsValid || m_Handle.IsDone;
        public bool Succeeded => IsValid && m_Handle.Status == EOperationStatus.Succeeded;
        public bool IsLoaded => IsValid && m_Handle.SceneObject.IsValid() && m_Handle.SceneObject.isLoaded;
        public float Progress => IsValid ? m_Handle.Progress : 0f;
        public string Error => IsValid ? m_Handle.Error : "场景句柄已失效。";
        public bool Activate() => IsLoaded && m_Handle.ActivateScene();

        public IGameSceneUnloadOperation Unload()
        {
            if (m_Unload == null || m_Unload.IsDone)
                m_Unload = m_Handle.UnloadSceneAsync();
            return new YooSceneUnloadOperation(m_Unload);
        }

        public void Release()
        {
            if (IsLoaded || !IsDone)
                throw new InvalidOperationException("加载中或已加载的场景必须先完成卸载，不能直接释放句柄。");
            if (IsValid)
                m_Handle.Release();
        }

        public void DisposeWhenReady()
        {
            if (m_Disposing || !IsValid)
                return;
            m_Disposing = true;
            // 清理交给 YooAsset 调度器，组件销毁不等于底层场景加载取消。
            if (YooAssets.IsInitialized)
                YooAssets.StartOperation(new SceneCleanupOperation(this));
        }
    }

    private sealed class YooSceneUnloadOperation : IGameSceneUnloadOperation
    {
        private readonly UnloadSceneOperation m_Operation;
        public YooSceneUnloadOperation(UnloadSceneOperation operation) { m_Operation = operation; }
        public bool IsDone => m_Operation.IsDone;
        public bool Succeeded => m_Operation.Status == EOperationStatus.Succeeded;
        public float Progress => m_Operation.Progress;
        public string Error => m_Operation.Error;
    }

    /// <summary>销毁后的清理仍保留句柄；卸载暂时失败时降频重试，不提前释放依赖。</summary>
    private sealed class SceneCleanupOperation : CustomAsyncOperation
    {
        private readonly YooSceneHandle m_Handle;
        private IGameSceneUnloadOperation m_Unload;
        private float m_RetryAt;
        private bool m_Logged;

        public SceneCleanupOperation(YooSceneHandle handle) { m_Handle = handle; }
        protected override void InternalStart() { }

        protected override void InternalUpdate()
        {
            try
            {
                if (!m_Handle.IsValid)
                {
                    SetResult();
                    return;
                }
                if (!m_Handle.IsDone || Time.realtimeSinceStartup < m_RetryAt)
                    return;
                if (!m_Handle.IsLoaded)
                {
                    m_Handle.Release();
                    SetResult();
                    return;
                }
                if (m_Unload == null)
                {
                    m_Unload = m_Handle.Unload();
                    return;
                }
                if (!m_Unload.IsDone)
                    return;
                if (m_Unload.Succeeded)
                {
                    SetResult();
                    return;
                }
                Retry(m_Unload.Error);
            }
            catch (Exception exception)
            {
                Retry(exception.Message);
            }
        }

        private void Retry(string error)
        {
            if (!m_Logged)
            {
                Debug.LogError($"场景清理失败，将保留句柄并重试：{error}");
                m_Logged = true;
            }
            m_Unload = null;
            m_RetryAt = Time.realtimeSinceStartup + 1f;
        }
    }
}
