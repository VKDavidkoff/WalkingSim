using UnityEngine;
using UnityEngine.XR;

// VR counterpart of PlayerMovement, played with ONE controller (the other
// hand is free to hold the treadmill's handrail):
//   - Forward speed comes from the treadmill (TreadmillClient) whenever it is
//     connected and sending fresh data, scaled by treadmillSpeedMultiplier.
//   - Otherwise forward/back falls back to that controller's thumbstick Y,
//     so the game can be tested without running.
//   - Turning is always the thumbstick's X axis (the treadmill reports speed,
//     not direction).
// Movement follows this object's yaw (set by the thumbstick), not where the
// head is looking, matching the desktop version's tank-style feel.
//
// Without a headset (or for quick tests) the keyboard still works, exactly
// as in the desktop scene: A/D to turn, W/S to move.
[RequireComponent(typeof(CharacterController))]
public class VRPlayerMovement : MonoBehaviour
{
    public enum Hand { Left, Right }
    public enum TurnMode { Smooth, Snap }

    [Header("Controller")]
    [Tooltip("The one controller the player holds. Its thumbstick moves and turns; VRPickupInput reads its button too.")]
    public Hand controllerHand = Hand.Right;
    [Range(0f, 0.9f)] public float stickDeadzone = 0.2f;

    [Header("Turning (thumbstick left/right)")]
    public TurnMode turnMode = TurnMode.Smooth;
    public float smoothTurnDegPerSec = 90f;
    public float snapTurnDegrees = 30f;
    [Range(0.3f, 0.95f)] public float snapTriggerThreshold = 0.7f;

    [Header("Fallback movement (thumbstick forward/back) -- used when the treadmill isn't engaged")]
    public float fallbackMoveSpeed = 4f;

    [Header("Treadmill input")]
    [Tooltip("When on, forward speed comes from TreadmillClient (if connected and receiving fresh data); otherwise falls back to the thumbstick.")]
    public bool useTreadmillInput = true;
    [Tooltip("Scales the treadmill's real-world speed before it's applied in-game. Tunable live in Play mode.")]
    public float treadmillSpeedMultiplier = 2.0f;

    [Header("Physics")]
    public float gravity = -9.81f;

    public XRNode ControllerNode => controllerHand == Hand.Left ? XRNode.LeftHand : XRNode.RightHand;

    private CharacterController controller;
    private float verticalVelocity;
    private bool snapLatched;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        Vector2 stick = ReadStick();

        // Keyboard, for testing without the headset on. Whichever is pushed
        // further wins, so a resting thumbstick doesn't block the keys.
        Vector2 keys = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
        if (keys.sqrMagnitude > stick.sqrMagnitude) stick = keys;

        if (turnMode == TurnMode.Smooth)
        {
            transform.Rotate(0f, stick.x * smoothTurnDegPerSec * Time.deltaTime, 0f);
        }
        else
        {
            HandleSnapTurn(stick.x);
        }

        bool treadmillActive = useTreadmillInput && TreadmillClient.Instance != null && TreadmillClient.Instance.IsDataFresh;

        float forwardSpeed = treadmillActive
            ? TreadmillClient.Instance.SpeedMetersPerSecond * treadmillSpeedMultiplier
            : stick.y * fallbackMoveSpeed;

        Vector3 move = transform.forward * forwardSpeed;

        if (controller.isGrounded)
        {
            verticalVelocity = -0.5f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);
    }

    // Latches after each snap so holding the stick over gives one turn, not
    // a continuous spin; releasing it back toward center re-arms it.
    private void HandleSnapTurn(float x)
    {
        if (!snapLatched && Mathf.Abs(x) >= snapTriggerThreshold)
        {
            transform.Rotate(0f, Mathf.Sign(x) * snapTurnDegrees, 0f);
            snapLatched = true;
        }
        else if (snapLatched && Mathf.Abs(x) < snapTriggerThreshold * 0.5f)
        {
            snapLatched = false;
        }
    }

    private Vector2 ReadStick()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(ControllerNode);
        if (!device.isValid || !device.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick))
        {
            return Vector2.zero;
        }
        return stick.magnitude < stickDeadzone ? Vector2.zero : stick;
    }
}
