using UnityEngine;

// Lets the player pick up nearby items with E (or L2 on a PlayStation
// controller). Goes on the player
// (Player_Tread), next to PlayerMovement.
//
// Every frame it looks for Pickups within pickupRange and remembers the
// closest one; pressing E collects it. A big "E" floats above that item while
// it's in range, and the collected counts sit in the top-left
// corner. Both are drawn with IMGUI -- enough for testing, without needing a
// Canvas in the scene.
[RequireComponent(typeof(PlayerInventory))]
public class PlayerPickupInteractor : MonoBehaviour
{
    public KeyCode pickupKey = KeyCode.E;

    [Tooltip("Gamepad button that also picks up. Button 6 is L2 on a PlayStation controller (DualShock 4 / DualSense).")]
    public KeyCode controllerPickupButton = KeyCode.JoystickButton6;

    [Tooltip("How close (meters, from the player's center) an item has to be to be picked up.")]
    public float pickupRange = 1.75f;

    [Tooltip("Draw the prompt and collected counts on screen.")]
    public bool showDebugGui = true;

    [Tooltip("Font size of the key letter shown above an item in range.")]
    public int promptFontSize = 100;

    [Tooltip("How far above the item's pivot (its base) the key letter floats, in meters.")]
    public float promptHeight = 0.8f;

    private PlayerInventory inventory;
    private Pickup target;
    private readonly Collider[] hits = new Collider[32];

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
    }

    void Update()
    {
        target = FindClosestPickup();

        if (target != null && (Input.GetKeyDown(pickupKey) || Input.GetKeyDown(controllerPickupButton)))
        {
            target.Collect(inventory);
            target = null;
        }
    }

    private Pickup FindClosestPickup()
    {
        // Collide, not the project default, so trigger colliders on items count.
        int count = Physics.OverlapSphereNonAlloc(transform.position, pickupRange, hits,
                                                  Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        Pickup closest = null;
        float closestDistSq = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            // The collider may sit on a child (the model), with Pickup on the root.
            Pickup pickup = hits[i].GetComponentInParent<Pickup>();
            if (pickup == null) continue;

            float distSq = (pickup.transform.position - transform.position).sqrMagnitude;
            if (distSq < closestDistSq)
            {
                closest = pickup;
                closestDistSq = distSq;
            }
        }
        return closest;
    }

    void OnGUI()
    {
        if (!showDebugGui) return;

        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 20 };

        if (target != null) DrawPromptAboveTarget();

        float y = 10f;
        foreach (var entry in inventory.Counts)
        {
            GUI.Label(new Rect(10, y, 400, 30), $"{inventory.GetDisplayName(entry.Key)}: {entry.Value}", style);
            y += 26f;
        }
    }

    // Just the key's letter, floating a little above the item's pivot.
    private void DrawPromptAboveTarget()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 screen = cam.WorldToScreenPoint(target.transform.position + Vector3.up * promptHeight);
        if (screen.z <= 0f) return; // behind the camera

        GUIStyle prompt = new GUIStyle(GUI.skin.label)
        {
            fontSize = promptFontSize,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };

        // Screen space has y going up; IMGUI has it going down.
        float size = promptFontSize * 2f;
        GUI.Label(new Rect(screen.x - size / 2f, Screen.height - screen.y - size / 2f, size, size),
                  pickupKey.ToString(), prompt);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, pickupRange);
    }
}
