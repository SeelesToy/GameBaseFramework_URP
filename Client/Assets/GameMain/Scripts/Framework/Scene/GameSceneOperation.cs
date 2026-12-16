/// <summary>一次业务场景切换或卸载请求。取消也会等到在途场景完成清理后结束。</summary>
public sealed class GameSceneOperation
{
    public string ScenePath { get; internal set; } = string.Empty;
    public bool IsDone { get; internal set; }
    public bool Succeeded { get; internal set; }
    public bool IsCanceled { get; internal set; }
    public float Progress { get; internal set; }
    public string Error { get; internal set; } = string.Empty;
}
