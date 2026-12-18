using UnityEngine;

namespace JetpackRookies
{
    /// Over-the-shoulder camera that follows the player's aim, zooms when aiming (deeper for the sniper),
    /// kicks with recoil, pulls in when a wall is behind, shakes on explosions,
    /// and in the lobby frames the character like a showcase.
    public class CameraRig : MonoBehaviour
    {
        public Soldier target;
        public float distance = 4.6f, shoulder = .9f, height = 2.1f, fov = 62f;
        static float shake, kick;
        Vector3 deathPos; float orbit, aim;
        Camera cam;

        public static void Shake(Vector3 at, float amount)
        {
            var c = Camera.main; if (!c) return;
            shake = Mathf.Max(shake, amount * Mathf.Clamp01(1 - Vector3.Distance(c.transform.position, at) / 35f));
        }
        /// Recoil: tips the view up a little, then it settles back.
        public static void Kick(float degrees) => kick = Mathf.Min(kick + degrees, 8f);

        void Awake() { cam = GetComponent<Camera>(); }

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.deltaTime; var gm = GameManager.I;

            if (gm && gm.InLobby)
            {
                // showcase: in front of the character, slowly swaying
                var f = Quaternion.Euler(0, target.Yaw, 0); var p = target.transform.position; float t = Time.time * .25f;
                Vector3 want = p + f * new Vector3(Mathf.Sin(t) * .9f, 1.55f, 4.4f);
                transform.position = Vector3.Lerp(transform.position, want, 1 - Mathf.Exp(-4 * dt));
                transform.rotation = Quaternion.LookRotation(p + Vector3.up * 1.15f - transform.position);
                if (cam) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 48f, 1 - Mathf.Exp(-4 * dt));
                return;
            }
            if (target.Dead || !target.gameObject.activeSelf)
            {
                orbit += dt * .4f;
                transform.position = deathPos + new Vector3(Mathf.Sin(orbit) * 9, 7, Mathf.Cos(orbit) * 9);
                transform.LookAt(deathPos);
                return;
            }
            deathPos = target.transform.position;
            aim = Mathf.MoveTowards(aim, target.Aiming ? 1 : 0, dt * 6f);
            bool sniper = target.Weapon != null && target.Weapon.id == WeaponId.Sniper;
            float wantFov = Mathf.Lerp(fov, sniper ? 24f : 44f, aim);
            if (cam) cam.fieldOfView = wantFov;

            var rot = Quaternion.Euler(-target.Pitch - kick, target.Yaw, 0);
            float dist = Mathf.Lerp(distance, 2.4f, aim), sh = Mathf.Lerp(shoulder, .75f, aim);
            Vector3 pivot = target.transform.position + Vector3.up * Mathf.Lerp(height, 1.95f, aim) + Quaternion.Euler(0, target.Yaw, 0) * Vector3.right * sh;
            Vector3 want2 = pivot - rot * Vector3.forward * dist + Vector3.up * .4f * (1 - aim);
            Vector3 dir = want2 - pivot; float len = dir.magnitude;
            if (Physics.SphereCast(pivot, .25f, dir / len, out var hit, len, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<Soldier>())
                want2 = pivot + dir / len * Mathf.Max(.3f, hit.distance - .1f);
            transform.position = want2 + Random.insideUnitSphere * shake * .5f;
            transform.rotation = rot;
            shake = Mathf.Max(0, shake - dt * 1.8f);
            kick = Mathf.Lerp(kick, 0, 1 - Mathf.Exp(-14 * dt));
        }
    }
}
