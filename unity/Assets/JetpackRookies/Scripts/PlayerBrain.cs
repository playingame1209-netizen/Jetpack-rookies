using UnityEngine;
using UnityEngine.InputSystem;

namespace JetpackRookies
{
    /// Keyboard + mouse, gamepad and touch input for the player (Input System package).
    /// PC: WASD move, Space jetpack, mouse aim, left click fire, right click aim, 1-4 / Q / wheel weapons, G grenade, R reload.
    /// Touch: left side = floating joystick, right side = drag to aim, HUD buttons for fire / jet / aim / grenade / reload / weapon slots.
    /// Auto fire (on by default for touch, Settings) shoots when the crosshair is on an enemy.
    [RequireComponent(typeof(Soldier))]
    public class PlayerBrain : MonoBehaviour
    {
        public float mouseSens = .12f, touchSens = .18f, padSens = 160f;
        public static bool TouchFire, TouchJet, TouchNade, AimToggled, AimHeld;
        public static int SlotTap;
        public static bool StickActive; public static Vector2 StickStart, StickNow;   // for the HUD joystick
        Soldier s; float yaw, pitch;
        int moveId = -1, lookId = -1; Vector2 moveStart, lookLast, touchMove;

        void Awake() { s = GetComponent<Soldier>(); s.isPlayer = true; s.brain = Read; }
        void OnEnable() { yaw = transform.eulerAngles.y; }
        public void SetYaw(float y) { yaw = y; pitch = 0; }
        static bool TouchUI => Touchscreen.current != null || Application.isMobilePlatform;

        SoldierInput Read()
        {
            var i = new SoldierInput();
            var gm = GameManager.I;
            if (gm && (gm.InLobby || gm.Over)) { i.yaw = yaw; i.pitch = 0; StickActive = false; return i; }
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            float sens = Profile.Sensitivity;
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                mv.x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
                mv.y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
                i.jet |= kb.spaceKey.isPressed; i.reload |= kb.rKey.wasPressedThisFrame; i.grenade |= kb.gKey.wasPressedThisFrame;
                if (kb.digit1Key.wasPressedThisFrame) i.slot = 1; if (kb.digit2Key.wasPressedThisFrame) i.slot = 2;
                if (kb.digit3Key.wasPressedThisFrame) i.slot = 3; if (kb.digit4Key.wasPressedThisFrame) i.slot = 4;
                if (kb.qKey.wasPressedThisFrame) i.slot = Next(1);
                if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
            }
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var d = mouse.delta.ReadValue() * sens * (s.Aiming ? .55f : 1f); yaw += d.x * mouseSens; pitch += d.y * mouseSens;
                i.fire |= mouse.leftButton.isPressed; i.aim |= mouse.rightButton.isPressed;
                float wheel = mouse.scroll.ReadValue().y; if (wheel > .1f) i.slot = Next(-1); else if (wheel < -.1f) i.slot = Next(1);
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !TouchUI) Cursor.lockState = CursorLockMode.Locked;
            if (pad != null)
            {
                mv += pad.leftStick.ReadValue(); var r = pad.rightStick.ReadValue() * sens * (s.Aiming ? .55f : 1f);
                yaw += r.x * padSens * Time.deltaTime; pitch += r.y * padSens * Time.deltaTime;
                i.fire |= pad.rightTrigger.isPressed; i.jet |= pad.leftTrigger.isPressed || pad.buttonSouth.isPressed;
                i.aim |= pad.leftShoulder.isPressed;
                i.grenade |= pad.rightShoulder.wasPressedThisFrame; i.reload |= pad.buttonWest.wasPressedThisFrame;
                if (pad.buttonNorth.wasPressedThisFrame) i.slot = Next(1);
            }
            ReadTouch(sens);
            mv += touchMove;
            if (HUD.ReloadTap) { i.reload = true; HUD.ReloadTap = false; }
            if (SlotTap > 0) { i.slot = SlotTap; SlotTap = 0; }
            i.fire |= TouchFire; i.jet |= TouchJet; if (TouchNade) { i.grenade = true; TouchNade = false; }
            i.aim |= Profile.AimHold ? AimHeld : AimToggled;
            // auto fire: crosshair on an enemy in range
            if (TouchUI && Profile.AutoFire && !i.fire && Camera.main)
            {
                var c = Camera.main.transform;
                if (Physics.SphereCast(c.position + c.forward * 1f, .25f, c.forward, out var hit, s.Weapon.range, ~0, QueryTriggerInteraction.Ignore))
                { var t = hit.collider.GetComponentInParent<Soldier>(); if (t && t != s && !t.Dead && s.IsEnemy(t)) i.fire = true; }
            }
            pitch = Mathf.Clamp(pitch, -70, 70);
            i.move = Vector2.ClampMagnitude(mv, 1); i.yaw = yaw; i.pitch = pitch;
            return i;
        }

        int Next(int dir) => ((int)s.Weapon.id + dir + 4) % 4 + 1;

        void ReadTouch(float sens)
        {
            var ts = Touchscreen.current; touchMove = Vector2.zero; StickActive = false;
            if (ts == null) return;
            bool moveSeen = false, lookSeen = false; float k = touchSens * sens * (s.Aiming ? .5f : 1f);
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                int id = t.touchId.ReadValue(); Vector2 p = t.position.ReadValue();
                if (id != moveId && id != lookId && HUD.OverButton(p))
                {
                    if (HUD.IsFireButton(p)) { var d = t.delta.ReadValue(); yaw += d.x * k; pitch += d.y * k; }   // aim while holding fire
                    continue;
                }
                if (id == moveId || (moveId < 0 && p.x < Screen.width * .42f && id != lookId))
                {
                    if (moveId < 0) { moveId = id; moveStart = p; }
                    float rad = Screen.height * .12f; var off = p - moveStart;
                    if (off.magnitude > rad * 1.4f) moveStart = p - off.normalized * rad * 1.4f;   // the stick follows your thumb
                    touchMove = Vector2.ClampMagnitude((p - moveStart) / rad, 1); moveSeen = true;
                    StickActive = true; StickStart = moveStart; StickNow = p;
                }
                else if (id == lookId || lookId < 0)
                {
                    if (lookId < 0) { lookId = id; lookLast = p; }
                    var d = p - lookLast; yaw += d.x * k; pitch += d.y * k; lookLast = p; lookSeen = true;
                }
            }
            if (!moveSeen) moveId = -1; if (!lookSeen) lookId = -1;
        }
    }
}
