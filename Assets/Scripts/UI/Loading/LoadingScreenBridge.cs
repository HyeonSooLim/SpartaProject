using UnityEngine;

namespace SpartaGame.UI
{
    /// <summary>
    /// Base 씬의 LoadingCanvas에 상주하며 Awake에서 LoadingController를 바인딩하는 브릿지.
    /// LoadingView.Hide()로 오브젝트가 비활성화되더라도 컨트롤러가 EventBus 구독을 유지해
    /// 이후 Additive 씬 전환 시 LoadingStartedEvent로 즉시 재활성화될 수 있게 함.
    /// </summary>
    public sealed class LoadingScreenBridge : MonoBehaviour
    {
        [SerializeField] private LoadingView loadingView;

        private LoadingController _controller;

        private void Awake()
        {
            if (loadingView == null)
                loadingView = GetComponent<LoadingView>();

            if (loadingView != null)
                _controller = new LoadingController(loadingView);
        }

        private void OnDestroy()
        {
            _controller?.Dispose();
            _controller = null;
        }
    }
}
