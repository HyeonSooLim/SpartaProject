using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using SpartaGame.Core;

namespace SpartaGame.App
{
    /// <summary>
    /// Additive 씬 진입점이 구현해야 하는 공통 로딩·진입·이탈 수명주기 계약.
    /// </summary>
    public interface ISceneEntry
    {
        string SceneDisplayName { get; }
        void RegisterPreloadTasks(AppContext app, LoadingService loading, object payload, CancellationToken ct);
        UniTask OnEnterAsync(AppContext app, object payload, CancellationToken ct);
        UniTask OnExitAsync(CancellationToken ct);
    }
}
