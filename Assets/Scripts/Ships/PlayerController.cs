using UnityEngine;
using UnityEngine.InputSystem;

namespace StubbornGull
{
    /// <summary>Keyboard (and gamepad) controls for the Stubborn Gull.</summary>
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public ShipMovement Movement { get; private set; }
        public Health Health { get; private set; }
        public Cannons Cannons { get; private set; }
        public ShipVisual Visual { get; private set; }

        /// <summary>When false (menus, dialogue, sinking) the ship ignores input.</summary>
        public bool Controllable = true;

        /// <summary>Optional autopilot used by the automated test run.</summary>
        public IShipPilot Pilot;

        void Awake()
        {
            Instance = this;
            Movement = GetComponent<ShipMovement>();
            Health = GetComponent<Health>();
            Cannons = GetComponent<Cannons>();
            Visual = GetComponent<ShipVisual>();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (!Controllable || Health.IsDead || GameFlow.Instance == null || GameFlow.Instance.State != GameState.Playing)
            {
                Movement.Steer = 0f;
                return;
            }

            if (Pilot != null)
            {
                Pilot.Drive(this);
                return;
            }

            var kb = Keyboard.current;
            var pad = Gamepad.current;
            float steer = 0f;
            bool sailUp = false, sailDown = false, firePort = false, fireStarboard = false, interact = false;

            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                sailUp |= kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame;
                sailDown |= kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame;
                firePort |= kb.qKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame;
                fireStarboard |= kb.eKey.wasPressedThisFrame || kb.lKey.wasPressedThisFrame;
                interact |= kb.fKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
            }
            if (pad != null)
            {
                float x = pad.leftStick.ReadValue().x;
                if (Mathf.Abs(x) > 0.2f) steer += x;
                sailUp |= pad.dpad.up.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame;
                sailDown |= pad.dpad.down.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame;
                firePort |= pad.leftShoulder.wasPressedThisFrame;
                fireStarboard |= pad.rightShoulder.wasPressedThisFrame;
                interact |= pad.buttonSouth.wasPressedThisFrame;
            }

            Movement.Steer = Mathf.Clamp(steer, -1f, 1f);
            if (sailUp) ChangeSail(+1);
            if (sailDown) ChangeSail(-1);
            if (firePort) TryFire(Side.Port);
            if (fireStarboard) TryFire(Side.Starboard);
            if (interact) Interact();
        }

        public void ChangeSail(int delta)
        {
            int before = Movement.SailLevel;
            Movement.SetSail(before + delta);
            if (Movement.SailLevel != before) AudioManager.Play(Sfx.Sail, transform.position, 0.7f);
        }

        public void TryFire(Side side)
        {
            if (Cannons.Fire(side)) { CameraFollow.Shake(0.14f); return; }
            if (Cannons.Ammo == 0) GameFlow.Instance.ShowToast("Out of cannonballs! Buy more at a harbor.");
        }

        public void Interact()
        {
            GameFlow.Instance.TryInteract();
        }
    }

    /// <summary>Anything that can drive the player's ship instead of the keyboard.</summary>
    public interface IShipPilot
    {
        void Drive(PlayerController ship);
    }
}
