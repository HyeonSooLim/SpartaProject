using UnityEngine;

namespace GameArch.UI
{
    /// <summary>
    /// Base 씬의 LoadingCanvas에 상주하며 Awake에서 LoadingController를 바인딩하는 브릿지.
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
