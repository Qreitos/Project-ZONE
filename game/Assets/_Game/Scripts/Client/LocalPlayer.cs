#if UNITY_EDITOR || ZONE_DEVELOPMENT_SMOKE
using Game.Domain;
using Game.Unity.Shared;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Client
{
    // Only the local greybox entry point creates this player.
    [RequireComponent(typeof(CharacterController))]
    public sealed class LocalPlayer : MonoBehaviour
    {
        private const float Tick = 1f / 30f;
        private const float LeanDistance = 0.38f;
        private const float EyeInset = 0.16f;
        private const float ViewRadius = 0.12f;
        private const float PostureMetresPerSecond = 2.4f;
        private const float Sensitivity = 0.1f;
        private static readonly Vector3 StartPoint = new Vector3(0, 0.02f, -8);
        private InputActionMap toggles;
        private Camera view;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        private float originalNearClip;
        private CharacterController body;
        private CharacterMotor motor;
        private Vector3 previousPosition;
        private float elapsed;
        private float yaw;
        private float pitch;
        private float lean;
        private float eyeHeight;
        private float startHeight;
        private float targetHeight;
        private float postureProgress;
        private bool capturing;

        internal static void Spawn(Camera camera)
        {
            var root = new GameObject("Local Player");
            // Camera sweeps use DefaultRaycastLayers and must never hit our own capsule.
            root.layer = LayerMask.NameToLayer("Ignore Raycast");
            root.transform.position = StartPoint;
            var player = root.AddComponent<LocalPlayer>();
            player.Initialize(camera);
        }

        private void Initialize(Camera camera)
        {
            body = GetComponent<CharacterController>();
            motor = new CharacterMotor(body);
            ResetEyeHeight();
            previousPosition = transform.position;
            view = camera;
            originalPosition = view.transform.localPosition;
            originalRotation = view.transform.localRotation;
            originalNearClip = view.nearClipPlane;
            view.nearClipPlane = 0.035f;
            // Button actions preserve successive press/release events within one frame.
            toggles = new InputActionMap("Local movement");
            toggles.AddAction("Pace", InputActionType.Button, "<Keyboard>/capsLock").performed +=
                _ => motor.State.ToggleRun();
            toggles.AddAction("Crouch", InputActionType.Button, "<Keyboard>/c").performed +=
                _ => motor.TogglePosture(Stance.Crouched);
            toggles.AddAction("Prone", InputActionType.Button, "<Keyboard>/z").performed +=
                _ => motor.TogglePosture(Stance.Prone);
            SetCapture(true);
            UpdateView(0);
        }

        private void SetCapture(bool active)
        {
            capturing = active;
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
            if (active) toggles.Enable();
            else
            {
                toggles.Disable();
                motor.State.SetHeld();
                lean = 0;
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && capturing) SetCapture(false);
        }

        private void OnDisable()
        {
            if (capturing) SetCapture(false);
            if (!view) return;
            view.nearClipPlane = originalNearClip;
            view.transform.SetLocalPositionAndRotation(originalPosition, originalRotation);
        }

        private void OnDestroy() => toggles?.Dispose();

        private void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (capturing && keys != null && keys.escapeKey.wasPressedThisFrame)
                SetCapture(false);
            else if (!capturing && mouse != null && mouse.leftButton.wasPressedThisFrame)
                SetCapture(true);
            if (capturing) ReadInput(keys, mouse);

            // Local clock only. The networked motor will receive the Fusion tick delta.
            elapsed += Mathf.Min(Time.deltaTime, 0.25f);
            while (elapsed >= Tick)
            {
                previousPosition = transform.position;
                motor.Step(yaw, Tick);
                elapsed -= Tick;
                if (transform.position.y < -4f)
                {
                    // This local test map has an open edge and no respawn system.
                    body.enabled = false;
                    previousPosition = transform.position = StartPoint;
                    body.enabled = true;
                    motor = new CharacterMotor(body);
                    ResetEyeHeight();
                    elapsed = yaw = pitch = lean = 0;
                }
            }
        }

        private void ReadInput(Keyboard keys, Mouse mouse)
        {
            if (mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue() * Sensitivity;
                yaw = Mathf.Repeat(yaw + delta.x, 360f);
                pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            }
            if (keys == null)
            {
                motor.State.SetHeld();
                return;
            }

            motor.State.SetHeld(keys.wKey.isPressed, keys.sKey.isPressed, keys.aKey.isPressed,
                keys.dKey.isPressed, keys.shiftKey.isPressed, keys.qKey.isPressed, keys.eKey.isPressed);
        }

        private void LateUpdate()
        {
            // The persistent client root may be destroyed before the map unloads.
            if (!view) enabled = false;
            else UpdateView(Time.deltaTime);
        }

        private void ResetEyeHeight()
        {
            eyeHeight = targetHeight = body.height - EyeInset;
            postureProgress = 1;
        }

        private void UpdateEyeHeight(Vector3 feet, float seconds)
        {
            float next = body.height - EyeInset;
            if (next != targetHeight)
            {
                // Changing direction mid-transition must start at the current view height.
                startHeight = eyeHeight;
                targetHeight = next;
                postureProgress = 0;
            }
            if (postureProgress >= 1) return;

            float duration = Mathf.Max(0.1f, Mathf.Abs(targetHeight - startHeight) / PostureMetresPerSecond);
            // When moving into a low opening, lower the view before crossing the edge.
            Vector3 velocity = body.velocity;
            velocity.y = 0;
            Vector3 low = feet + Vector3.up * targetHeight;
            if (startHeight > targetHeight && velocity.sqrMagnitude > 0.01f &&
                Physics.CapsuleCast(low, low + velocity * 0.35f, ViewRadius, Vector3.up, out _,
                    startHeight - targetHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                duration = Mathf.Min(duration, 0.2f);
            postureProgress = Mathf.Min(1, postureProgress + seconds / duration);
            eyeHeight = Mathf.SmoothStep(startHeight, targetHeight, postureProgress);

            // The shorter capsule can already move under cover while the view is descending.
            if (eyeHeight > targetHeight && Physics.SphereCast(low,
                ViewRadius, Vector3.up, out var hit, eyeHeight - targetHeight,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                eyeHeight = targetHeight + Mathf.Max(0, hit.distance - 0.01f);
                startHeight = eyeHeight;
                postureProgress = 0;
            }
        }

        private void UpdateView(float seconds)
        {
            var feet = Vector3.Lerp(previousPosition, transform.position, elapsed / Tick);
            UpdateEyeHeight(feet, seconds);
            var eyes = feet + Vector3.up * eyeHeight;
            lean = Mathf.MoveTowards(lean, motor.State.Lean, 7f * seconds);
            Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            float offset = lean * LeanDistance;
            // Sweep from inside our own controller. The camera must not cross nearby cover.
            if (offset != 0 && Physics.SphereCast(eyes, ViewRadius, right * Mathf.Sign(offset),
                out var hit, Mathf.Abs(offset), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                offset = Mathf.Sign(offset) * Mathf.Max(0, hit.distance - 0.01f);
            var rotation = Quaternion.Euler(pitch, yaw, -12f * offset / LeanDistance);
            view.transform.SetPositionAndRotation(eyes + right * offset, rotation);
        }
    }
}
#endif
