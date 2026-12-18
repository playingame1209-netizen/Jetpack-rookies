using UnityEngine;
using UnityEngine.InputSystem;

namespace JetpackRookies
{
    /// Keyboard + mouse, gamepad and touch input for the player (Input System package).
    /// Touch: left half = move stick, right half = drag to aim, on-screen buttons from HUD for fire / jet / grenade.
    [RequireComponent(typeof(Soldier))]
    public class PlayerBrain : MonoBehaviour
    {
        public float mouseSens = .12f, touchSens = .18f, padSens = 160f;
        public static bool TouchFire, TouchJet, TouchNade;
        Soldier s; float yaw, pitch;
        int moveId = -1, lookId = -1; Vector2 moveStart, lookLast, touchMove;

        void Awake() { s = GetComponent<Soldier>(); s.isPlayer = true; s.brain = Read; }
        void OnEnable() { yaw = transform.eulerAngles.y; }

        SoldierInput Read()
        {
            var i = new SoldierInput();
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                mv.x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
                mv.y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
                i.jet |= kb.spaceKey.isPressed; i.reload |= kb.rKey.wasPressedThisFrame; i.grenade |= kb.gKey.wasPressedThisFrame;
            }
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var d = mouse.delta.ReadValue(); yaw += d.x * mouseSens; pitch += d.y * mouseSens;
                i.fire |= mouse.leftButton.isPressed;
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Touchscreen.current == null) Cursor.lockState = CursorLockMode.Locked;
            if (pad != null)
            {
                mv += pad.leftStick.ReadValue(); var r = pad.rightStick.ReadValue();
                yaw += r.x * padSens * Time.deltaTime; pitch += r.y * padSens * Time.deltaTime;
                i.fire |= pad.rightTrigger.isPressed; i.jet |= pad.leftTrigger.isPressed || pad.buttonSouth.isPressed;
                i.grenade |= pad.rightShoulder.wasPressedThisFrame; i.reload |= pad.buttonWest.wasPressedThisFrame;
            }
            ReadTouch();
            mv += touchMove;
            if (HUD.ReloadTap) { i.reload = true; HUD.ReloadTap = false; }
            i.fire |= TouchFire; i.jet |= TouchJet; if (TouchNade) { i.grenade = true; TouchNade = false; }
            pitch = Mathf.Clamp(pitch, -70, 70);
            i.move = Vector2.ClampMagnitude(mv, 1); i.yaw = yaw; i.pitch = pitch;
            return i;
        }

        void ReadTouch()
        {
            var ts = Touchscreen.current; touchMove = Vector2.zero;
            if (ts == null) return;
            bool moveSeen = false, lookSeen = false;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                int id = t.touchId.ReadValue(); Vector2 p = t.position.ReadValue();
                if (HUD.OverButton(p)) { if (HUD.IsFireButton(p)) { var d = t.delta.ReadValue(); yaw += d.x * touchSens; pitch += d.y * touchSens; } continue; }
                if (id == moveId || (moveId < 0 && p.x < Screen.width * .45f && id != lookId))
                {
                    if (moveId < 0) { moveId = id; moveStart = p; }
                    touchMove = Vector2.ClampMagnitude((p - moveStart) / (Screen.height * .12f), 1); moveSeen = true;
                }
                else if (id == lookId || lookId < 0)
                {
                    if (lookId < 0) { lookId = id; lookLast = p; }
                    var d = p - lookLast; yaw += d.x * touchSens; pitch += d.y * touchSens; lookLast = p; lookSeen = true;
                }
            }
            if (!moveSeen) moveId = -1; if (!lookSeen) lookId = -1;
        }
    }
}
