namespace WormWake
{
    public interface IPoolable
    {
        string PoolKey { get; set; }
        void OnSpawned();
        void OnDespawned();
    }
}
