using UnityEngine;

namespace JetpackRookies
{
    /// A gold coin: the player grabs it by touching it (+coins, saved), it comes back after a while.
    public class CoinPickup : MonoBehaviour
    {
        public int value = 5; public float respawn = 12f, radius = 1.3f;
        float hiddenT; Renderer[] rs;
        void Start() { rs = GetComponentsInChildren<Renderer>(); }
        void Update()
        {
            if (hiddenT > 0) { hiddenT -= Time.deltaTime; if (hiddenT <= 0) Show(true); return; }
            var gm = GameManager.I; if (!gm || !gm.player || gm.player.Dead) return;
            if (Vector3.Distance(gm.player.transform.position + Vector3.up, transform.position) < radius + .6f)
            {
                gm.AddCoins(value); Effects.Play("kcoin", transform.position, .7f);
                Effects.Puff(transform.position, new Color(1f, .85f, .2f), 8, .18f, 3f);
                hiddenT = respawn; Show(false);
            }
        }
        void Show(bool on) { foreach (var r in rs) r.enabled = on; }
    }
}
