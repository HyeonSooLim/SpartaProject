namespace GameArch.Pool
{
    public interface IPoolable
    {
        void OnRent();
        void OnReturn();
    }
}
