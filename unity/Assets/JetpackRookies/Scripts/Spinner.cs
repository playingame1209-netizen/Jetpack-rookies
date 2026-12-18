using UnityEngine;

namespace JetpackRookies
{
    /// Spins and bobs decor (coins, floating bits).
    public class Spinner : MonoBehaviour
    {
        public float degPerSec = 120f, bob = .25f, bobSpeed = 2f;
        Vector3 p0; float ph;
        void Start() { p0 = transform.localPosition; ph = Random.value * 6f; }
        void Update()
        {
            transform.Rotate(0, degPerSec * Time.deltaTime, 0, Space.World);
            transform.localPosition = p0 + Vector3.up * Mathf.Sin(Time.time * bobSpeed + ph) * bob;
        }
    }
}
