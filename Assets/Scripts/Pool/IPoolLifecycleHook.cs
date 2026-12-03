using UnityEngine;

namespace SpartaGame.Pool
{
    /// <summary>
    /// GameObjectPool의 인스턴스 대여·반납·파괴 생명주기에 외부 시스템을 연동하기 위한 훅 인터페이스.
    /// </summary>
    public interface IPoolLifecycleHook
    {
        void OnRent(GameObject instance);
        void OnReturn(GameObject instance);
        void OnDestroy(GameObject instance);
    }
}
