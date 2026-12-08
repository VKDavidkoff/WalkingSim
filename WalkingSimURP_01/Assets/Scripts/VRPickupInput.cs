using UnityEngine;
using UnityEngine.XR;

// Picks up items with a button on the same single controller that
// VRPlayerMovement reads the thumbstick from. Goes on the VR player next to
// PlayerPickupInteractor, which does the actual finding and collecting (and
// still listens to E on the keyboard for testing).
[RequireComponent(typeof(PlayerPickupInteractor))]
[RequireComponent(typeof(VRPlayerMovement))]
public class VRPickupInput : MonoBehaviour
{
    public enum PickupButton { Primary, Secondary, Trigger, Grip }

    [Tooltip("Primary = A (right) / X (left). Secondary = B / Y.")]
    public PickupButton button = PickupButton.Primary;

    private PlayerPickupInteractor interactor;
    private VRPlayerMovement movement;
    private bool wasPressed;

    // What the floating prompt shows, e.g. "A" for the right controller's primary button.
    public string ButtonLabel
    {
        get
        {
            bool left = movement != null && movement.controllerHand == VRPlayerMovement.Hand.Left;
            switch (button)
            {
                case PickupButton.Primary: return left ? "X" : "A";
                case PickupButton.Secondary: return left ? "Y" : "B";
                case PickupButton.Trigger: return "Trigger";
                default: return "Grip";
            }
        }
    }

    void Awake()
    {
        interactor = GetComponent<PlayerPickupInteractor>();
        movement = GetComponent<VRPlayerMovement>();
    }

    void Update()
    {
        bool pressed = IsPressed();

        // React to the moment it goes down, not every frame it's held.
        if (pressed && !wasPressed) interactor.TryPickup();
        wasPressed = pressed;
    }

    private bool IsPressed()
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(movement.ControllerNode);
        if (!device.isValid) return false;

        InputFeatureUsage<bool> usage;
        switch (button)
        {
            case PickupButton.Primary: usage = CommonUsages.primaryButton; break;
            case PickupButton.Secondary: usage = CommonUsages.secondaryButton; break;
            case PickupButton.Trigger: usage = CommonUsages.triggerButton; break;
            default: usage = CommonUsages.gripButton; break;
        }
        return device.TryGetFeatureValue(usage, out bool value) && value;
    }
}
