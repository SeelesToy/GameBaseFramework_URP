using System;
using Cysharp.Threading.Tasks;
using GameFramework.Resource;
using UnityEngine;

/// <summary>
/// 仅供 UGF UIManager 使用的 YooAsset 资源适配器。
/// 只实现 UI prefab 的 LoadAsset / UnloadAsset；其他资源接口显式拒绝，避免混用两套资源引用。
/// UI 关闭不取消资源回调，由 UGF 处理加载完成后的回收。
/// </summary>
public sealed class YooUIResourceAdapter : IResourceManager
{
    private readonly YooResourceComponent m_Resource;

    public YooUIResourceAdapter(YooResourceComponent resource)
    {
        if (resource == null)
            throw new ArgumentNullException(nameof(resource));
        m_Resource = resource;
    }

    public void LoadAsset(string assetName, LoadAssetCallbacks loadAssetCallbacks)
        => LoadAsset(assetName, null, 0, loadAssetCallbacks, null);
    public void LoadAsset(string assetName, Type assetType, LoadAssetCallbacks loadAssetCallbacks)
        => LoadAsset(assetName, assetType, 0, loadAssetCallbacks, null);
    public void LoadAsset(string assetName, int priority, LoadAssetCallbacks loadAssetCallbacks)
        => LoadAsset(assetName, null, priority, loadAssetCallbacks, null);
    public void LoadAsset(string assetName, LoadAssetCallbacks loadAssetCallbacks, object userData)
        => LoadAsset(assetName, null, 0, loadAssetCallbacks, userData);
    public void LoadAsset(string assetName, Type assetType, int priority, LoadAssetCallbacks loadAssetCallbacks)
        => LoadAsset(assetName, assetType, priority, loadAssetCallbacks, null);
    public void LoadAsset(string assetName, Type assetType, LoadAssetCallbacks loadAssetCallbacks, object userData)
        => LoadAsset(assetName, assetType, 0, loadAssetCallbacks, userData);
    public void LoadAsset(string assetName, int priority, LoadAssetCallbacks loadAssetCallbacks, object userData)
        => LoadAsset(assetName, null, priority, loadAssetCallbacks, userData);

    public void LoadAsset(string assetName, Type assetType, int priority,
        LoadAssetCallbacks loadAssetCallbacks, object userData)
    {
        if (loadAssetCallbacks == null)
            throw new ArgumentNullException(nameof(loadAssetCallbacks));
        if (loadAssetCallbacks.LoadAssetSuccessCallback == null
            || loadAssetCallbacks.LoadAssetFailureCallback == null)
            throw new ArgumentException("UI 资源加载必须提供成功和失败回调。", nameof(loadAssetCallbacks));

        // 现有资源组件不提供优先级及依赖进度；保留 UGF 重载签名，但不伪造这些数据。
        LoadPrefabAsync(assetName, assetType, loadAssetCallbacks, userData).Forget();
    }

    public void UnloadAsset(object asset)
    {
        // 资源组件销毁时已经释放全部引用，不能再向旧组件重复归还。
        if (m_Resource != null)
            m_Resource.UnloadAsset(asset);
    }

    private async UniTask LoadPrefabAsync(string assetName, Type assetType,
        LoadAssetCallbacks callbacks, object userData)
    {
        float started = Time.realtimeSinceStartup;
        GameObject prefab = null;
        string error = null;
        LoadResourceStatus failureStatus = LoadResourceStatus.AssetError;
        // 即使缓存已命中，也让 OpenUIForm 先返回 serialId，再回调调用方。
        await UniTask.Yield();
        try
        {
            if (string.IsNullOrWhiteSpace(assetName))
            {
                failureStatus = LoadResourceStatus.NotExist;
                error = "UI prefab 地址不能为空。";
            }
            else if (assetType != null && assetType != typeof(GameObject))
            {
                failureStatus = LoadResourceStatus.TypeError;
                error = "UI 资源适配器只加载 GameObject prefab。";
            }
            else if (m_Resource == null || !m_Resource.IsInitialized)
            {
                failureStatus = LoadResourceStatus.NotReady;
                error = "UI 资源组件或 YooAsset 资源包尚未就绪。";
            }
            else
            {
                prefab = await m_Resource.LoadAssetAsync<GameObject>(assetName);
                if (prefab == null)
                    error = "加载 UI prefab 失败：" + assetName;
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        // 原样传回 UGF 的 OpenUIFormInfo；提前 Close 的请求也必须收到完成回调。
        // 成功回调后资源所有权归 UIManager/Helper，不在这里主动释放或转换为第二次失败回调。
        if (error != null)
            callbacks.LoadAssetFailureCallback(assetName, failureStatus, error, userData);
        else
            callbacks.LoadAssetSuccessCallback(assetName, prefab,
                Time.realtimeSinceStartup - started, userData);
    }

    private static NotSupportedException Unsupported()
        => new NotSupportedException("YooUIResourceAdapter 仅支持 UI prefab 的 LoadAsset / UnloadAsset。");

    // 以下是本地 IResourceManager 的完整接口边界，未使用动态代理或运行时反射。
    public string ReadOnlyPath => throw Unsupported();
    public string ReadWritePath => throw Unsupported();
    public global::GameFramework.Resource.ResourceMode ResourceMode => throw Unsupported();
    public string CurrentVariant => throw Unsupported();
    public global::GameFramework.Resource.PackageVersionListSerializer PackageVersionListSerializer => throw Unsupported();
    public global::GameFramework.Resource.UpdatableVersionListSerializer UpdatableVersionListSerializer => throw Unsupported();
    public global::GameFramework.Resource.ReadOnlyVersionListSerializer ReadOnlyVersionListSerializer => throw Unsupported();
    public global::GameFramework.Resource.ReadWriteVersionListSerializer ReadWriteVersionListSerializer => throw Unsupported();
    public global::GameFramework.Resource.ResourcePackVersionListSerializer ResourcePackVersionListSerializer => throw Unsupported();
    public string ApplicableGameVersion => throw Unsupported();
    public int InternalResourceVersion => throw Unsupported();
    public int AssetCount => throw Unsupported();
    public int ResourceCount => throw Unsupported();
    public int ResourceGroupCount => throw Unsupported();
    public string UpdatePrefixUri { get => throw Unsupported(); set => throw Unsupported(); }
    public int GenerateReadWriteVersionListLength { get => throw Unsupported(); set => throw Unsupported(); }
    public string ApplyingResourcePackPath => throw Unsupported();
    public int ApplyWaitingCount => throw Unsupported();
    public int UpdateRetryCount { get => throw Unsupported(); set => throw Unsupported(); }
    public global::GameFramework.Resource.IResourceGroup UpdatingResourceGroup => throw Unsupported();
    public int UpdateWaitingCount => throw Unsupported();
    public int UpdateWaitingWhilePlayingCount => throw Unsupported();
    public int UpdateCandidateCount => throw Unsupported();
    public int LoadTotalAgentCount => throw Unsupported();
    public int LoadFreeAgentCount => throw Unsupported();
    public int LoadWorkingAgentCount => throw Unsupported();
    public int LoadWaitingTaskCount => throw Unsupported();
    public float AssetAutoReleaseInterval { get => throw Unsupported(); set => throw Unsupported(); }
    public int AssetCapacity { get => throw Unsupported(); set => throw Unsupported(); }
    public float AssetExpireTime { get => throw Unsupported(); set => throw Unsupported(); }
    public int AssetPriority { get => throw Unsupported(); set => throw Unsupported(); }
    public float ResourceAutoReleaseInterval { get => throw Unsupported(); set => throw Unsupported(); }
    public int ResourceCapacity { get => throw Unsupported(); set => throw Unsupported(); }
    public float ResourceExpireTime { get => throw Unsupported(); set => throw Unsupported(); }
    public int ResourcePriority { get => throw Unsupported(); set => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceVerifyStartEventArgs> ResourceVerifyStart { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceVerifySuccessEventArgs> ResourceVerifySuccess { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceVerifyFailureEventArgs> ResourceVerifyFailure { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceApplyStartEventArgs> ResourceApplyStart { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceApplySuccessEventArgs> ResourceApplySuccess { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceApplyFailureEventArgs> ResourceApplyFailure { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceUpdateStartEventArgs> ResourceUpdateStart { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceUpdateChangedEventArgs> ResourceUpdateChanged { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceUpdateSuccessEventArgs> ResourceUpdateSuccess { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceUpdateFailureEventArgs> ResourceUpdateFailure { add => throw Unsupported(); remove => throw Unsupported(); }
    public event global::System.EventHandler<global::GameFramework.Resource.ResourceUpdateAllCompleteEventArgs> ResourceUpdateAllComplete { add => throw Unsupported(); remove => throw Unsupported(); }
    public void SetReadOnlyPath(string @readOnlyPath) => throw Unsupported();
    public void SetReadWritePath(string @readWritePath) => throw Unsupported();
    public void SetResourceMode(global::GameFramework.Resource.ResourceMode @resourceMode) => throw Unsupported();
    public void SetCurrentVariant(string @currentVariant) => throw Unsupported();
    public void SetObjectPoolManager(global::GameFramework.ObjectPool.IObjectPoolManager @objectPoolManager) => throw Unsupported();
    public void SetFileSystemManager(global::GameFramework.FileSystem.IFileSystemManager @fileSystemManager) => throw Unsupported();
    public void SetDownloadManager(global::GameFramework.Download.IDownloadManager @downloadManager) => throw Unsupported();
    public void SetDecryptResourceCallback(global::GameFramework.Resource.DecryptResourceCallback @decryptResourceCallback) => throw Unsupported();
    public void SetResourceHelper(global::GameFramework.Resource.IResourceHelper @resourceHelper) => throw Unsupported();
    public void AddLoadResourceAgentHelper(global::GameFramework.Resource.ILoadResourceAgentHelper @loadResourceAgentHelper) => throw Unsupported();
    public void InitResources(global::GameFramework.Resource.InitResourcesCompleteCallback @initResourcesCompleteCallback) => throw Unsupported();
    public global::GameFramework.Resource.CheckVersionListResult CheckVersionList(int @latestInternalResourceVersion) => throw Unsupported();
    public void UpdateVersionList(int @versionListLength, int @versionListHashCode, int @versionListCompressedLength, int @versionListCompressedHashCode, global::GameFramework.Resource.UpdateVersionListCallbacks @updateVersionListCallbacks) => throw Unsupported();
    public void VerifyResources(int @verifyResourceLengthPerFrame, global::GameFramework.Resource.VerifyResourcesCompleteCallback @verifyResourcesCompleteCallback) => throw Unsupported();
    public void CheckResources(bool @ignoreOtherVariant, global::GameFramework.Resource.CheckResourcesCompleteCallback @checkResourcesCompleteCallback) => throw Unsupported();
    public void ApplyResources(string @resourcePackPath, global::GameFramework.Resource.ApplyResourcesCompleteCallback @applyResourcesCompleteCallback) => throw Unsupported();
    public void UpdateResources(global::GameFramework.Resource.UpdateResourcesCompleteCallback @updateResourcesCompleteCallback) => throw Unsupported();
    public void UpdateResources(string @resourceGroupName, global::GameFramework.Resource.UpdateResourcesCompleteCallback @updateResourcesCompleteCallback) => throw Unsupported();
    public void StopUpdateResources() => throw Unsupported();
    public bool VerifyResourcePack(string @resourcePackPath) => throw Unsupported();
    public global::GameFramework.TaskInfo[] GetAllLoadAssetInfos() => throw Unsupported();
    public void GetAllLoadAssetInfos(global::System.Collections.Generic.List<global::GameFramework.TaskInfo> @results) => throw Unsupported();
    public global::GameFramework.Resource.HasAssetResult HasAsset(string @assetName) => throw Unsupported();
    public void LoadScene(string @sceneAssetName, global::GameFramework.Resource.LoadSceneCallbacks @loadSceneCallbacks) => throw Unsupported();
    public void LoadScene(string @sceneAssetName, int @priority, global::GameFramework.Resource.LoadSceneCallbacks @loadSceneCallbacks) => throw Unsupported();
    public void LoadScene(string @sceneAssetName, global::GameFramework.Resource.LoadSceneCallbacks @loadSceneCallbacks, object @userData) => throw Unsupported();
    public void LoadScene(string @sceneAssetName, int @priority, global::GameFramework.Resource.LoadSceneCallbacks @loadSceneCallbacks, object @userData) => throw Unsupported();
    public void UnloadScene(string @sceneAssetName, global::GameFramework.Resource.UnloadSceneCallbacks @unloadSceneCallbacks) => throw Unsupported();
    public void UnloadScene(string @sceneAssetName, global::GameFramework.Resource.UnloadSceneCallbacks @unloadSceneCallbacks, object @userData) => throw Unsupported();
    public string GetBinaryPath(string @binaryAssetName) => throw Unsupported();
    public bool GetBinaryPath(string @binaryAssetName, out bool @storageInReadOnly, out bool @storageInFileSystem, out string @relativePath, out string @fileName) => throw Unsupported();
    public int GetBinaryLength(string @binaryAssetName) => throw Unsupported();
    public void LoadBinary(string @binaryAssetName, global::GameFramework.Resource.LoadBinaryCallbacks @loadBinaryCallbacks) => throw Unsupported();
    public void LoadBinary(string @binaryAssetName, global::GameFramework.Resource.LoadBinaryCallbacks @loadBinaryCallbacks, object @userData) => throw Unsupported();
    public byte[] LoadBinaryFromFileSystem(string @binaryAssetName) => throw Unsupported();
    public int LoadBinaryFromFileSystem(string @binaryAssetName, byte[] @buffer) => throw Unsupported();
    public int LoadBinaryFromFileSystem(string @binaryAssetName, byte[] @buffer, int @startIndex) => throw Unsupported();
    public int LoadBinaryFromFileSystem(string @binaryAssetName, byte[] @buffer, int @startIndex, int @length) => throw Unsupported();
    public byte[] LoadBinarySegmentFromFileSystem(string @binaryAssetName, int @length) => throw Unsupported();
    public byte[] LoadBinarySegmentFromFileSystem(string @binaryAssetName, int @offset, int @length) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, byte[] @buffer) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, byte[] @buffer, int @length) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, byte[] @buffer, int @startIndex, int @length) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, int @offset, byte[] @buffer) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, int @offset, byte[] @buffer, int @length) => throw Unsupported();
    public int LoadBinarySegmentFromFileSystem(string @binaryAssetName, int @offset, byte[] @buffer, int @startIndex, int @length) => throw Unsupported();
    public bool HasResourceGroup(string @resourceGroupName) => throw Unsupported();
    public global::GameFramework.Resource.IResourceGroup GetResourceGroup() => throw Unsupported();
    public global::GameFramework.Resource.IResourceGroup GetResourceGroup(string @resourceGroupName) => throw Unsupported();
    public global::GameFramework.Resource.IResourceGroup[] GetAllResourceGroups() => throw Unsupported();
    public void GetAllResourceGroups(global::System.Collections.Generic.List<global::GameFramework.Resource.IResourceGroup> @results) => throw Unsupported();
    public global::GameFramework.Resource.IResourceGroupCollection GetResourceGroupCollection(string[] @resourceGroupNames) => throw Unsupported();
    public global::GameFramework.Resource.IResourceGroupCollection GetResourceGroupCollection(global::System.Collections.Generic.List<string> @resourceGroupNames) => throw Unsupported();
}
