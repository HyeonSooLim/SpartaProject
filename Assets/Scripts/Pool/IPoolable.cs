namespace SpartaGame.Pool
{
    public interface IPoolable
    {
        void OnRent();
        void OnReturn();
    }
}
