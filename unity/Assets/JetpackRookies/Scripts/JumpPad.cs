using UnityEngine;

namespace JetpackRookies
{
    /// Glowing pad that launches anyone standing on it.
    public class JumpPad : MonoBehaviour
    {
        public Vector3 launch = new Vector3(0, 22f, 0); public float radius = 1.6f;
        static Soldier[] cache; static float cacheT;
        Transform ring; float pulse;
        void Start() { ring = transform.Find("Ring"); }
        void Update()
        {
            if (cache == null || Time.time > cacheT || Time.time < cacheT - 2f) { cache = FindObjectsByType<Soldier>(FindObjectsInactive.Exclude); cacheT = Time.time + 1f; }
            foreach (var s in cache)
            {
                if (!s || s.Dead || !s.gameObject.activeInHierarchy) continue;
                var d = s.transform.position - transform.position;
                if (Mathf.Abs(d.y) < .8f && new Vector2(d.x, d.z).magnitude < radius && s.Velocity.y < 5f)
                { s.Launch(launch); pulse = 1; Effects.Play("kjump", transform.position, .8f); }
            }
            pulse = Mathf.Max(0, pulse - Time.deltaTime * 2.5f);
            if (ring) ring.localScale = new Vector3(1 + pulse * .5f, 1, 1 + pulse * .5f) * (1 + Mathf.Sin(Time.time * 4) * .04f);
        }
    }
}
