using Unity.Netcode;

namespace JetpackRookies
{
    /// Tiny helper: are we in an online match, and are we the authority (host/server)?
    /// Offline counts as "server", so single-player code paths keep working unchanged.
    public static class Net
    {
        public static bool Active => NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        public static bool IsServer => !Active || NetworkManager.Singleton.IsServer;
        public static bool IsClientOnly => Active && !NetworkManager.Singleton.IsServer;
        public static ulong LocalId => Active ? NetworkManager.Singleton.LocalClientId : 0;

        public static Soldier Find(ulong networkObjectId)
        {
            if (!Active || networkObjectId == ulong.MaxValue) return null;
            return NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var no) ? no.GetComponent<Soldier>() : null;
        }
        public static ulong Id(Soldier s)
        {
            if (!s) return ulong.MaxValue;
            var no = s.GetComponent<NetworkObject>();
            return no && no.IsSpawned ? no.NetworkObjectId : ulong.MaxValue;
        }
    }
}
