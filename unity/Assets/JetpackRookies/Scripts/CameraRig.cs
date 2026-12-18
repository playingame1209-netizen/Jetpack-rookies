using UnityEngine;

namespace JetpackRookies
{
    /// Over-the-shoulder camera that follows the player's aim, pulls in when a wall is behind, and shakes on explosions.
    public class CameraRig : MonoBehaviour
    {
        public Soldier target;
        public float distance = 4.6f, shoulder = .9f, height = 2.1f;
        static float shake;
        Vector3 deathPos; float orbit;

        public static void Shake(Vector3 at, float amount)
        {
            var cam = Camera.main; if (!cam) return;
            shake = Mathf.Max(shake, amount * Mathf.Clamp01(1 - Vector3.Distance(cam.transform.position, at) / 35f));
        }

        void LateUpdate()
        {
            if (!target) return;
            if (target.Dead || !target.gameObject.activeSelf)
            {
                orbit += Time.deltaTime * .4f;
                transform.position = deathPos + new Vector3(Mathf.Sin(orbit) * 9, 7, Mathf.Cos(orbit) * 9);
                transform.LookAt(deathPos);
                return;
            }
            deathPos = target.transform.position;
            var rot = Quaternion.Euler(-target.Pitch, target.Yaw, 0);
            Vector3 pivot = target.transform.position + Vector3.up * height + Quaternion.Euler(0, target.Yaw, 0) * Vector3.right * shoulder;
            Vector3 want = pivot - rot * Vector3.forward * distance + Vector3.up * .4f;
            Vector3 dir = want - pivot; float len = dir.magnitude;
            if (Physics.SphereCast(pivot, .25f, dir / len, out var hit, len, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Soldier>())
                want = pivot + dir / len * Mathf.Max(.3f, hit.distance - .1f);
            transform.position = want + Random.insideUnitSphere * shake * .5f;
            transform.rotation = rot;
            shake = Mathf.Max(0, shake - Time.deltaTime * 1.8f);
        }
    }
}
