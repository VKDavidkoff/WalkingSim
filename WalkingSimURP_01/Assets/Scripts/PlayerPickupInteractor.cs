using UnityEngine;

// Lets the player pick up nearby items with E (or L2 on a PlayStation
// controller). Goes on the player
// (Player_Tread), next to PlayerMovement.
//
// Every frame it looks for Pickups within pickupRange and remembers the
// closest one; pressing E collects it. A big "E" floats above that item while
// it's in range, and a counter of collected units (Firewood, Mushrooms, ...)
// sits in the top-left corner. Both are drawn with IMGUI -- enough for
// testing, without needing a Canvas in the scene.
[RequireComponent(typeof(PlayerInventory))]
public class PlayerPickupInteractor : MonoBehaviour
{
    public KeyCode pickupKey = KeyCode.E;

    [Tooltip("Gamepad button that also picks up. Button 6 is L2 on a PlayStation controller (DualShock 4 / DualSense).")]
    public KeyCode controllerPickupButton = KeyCode.JoystickButton6;

    [Tooltip("How close (meters, from the player's center) an item has to be to be picked up.")]
    public float pickupRange = 1.75f;

    [Tooltip("Draw the prompt and collected counts on screen. Turned off in VR, where the screen overlay can't be seen in the headset (VRPickupHud draws them in 3D instead).")]
    public bool showDebugGui = true;

    [Tooltip("Font size of the key letter shown above an item in range.")]
    public int promptFontSize = 100;

    [Tooltip("How far above the item's pivot (its base) the key letter floats, in meters.")]
    public float promptHeight = 0.8f;

    [System.Serializable]
    public struct CounterEntry
    {
        public string itemId;
        public string label;
    }

    [Header("Collected counter (top-left)")]
    [Tooltip("Shown from the start, even at 0. Other kinds of item appear once collected.")]
    public CounterEntry[] alwaysShownItems =
    {
        new CounterEntry { itemId = "firewood", label = "Firewood" },
        new CounterEntry { itemId = "mushroom", label = "Mushrooms" },
    };

    public int counterFontSize = 32;

    private PlayerInventory inventory;
    private Pickup target;
    private readonly Collider[] hits = new Collider[32];

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
    }

    // The item that would be picked up right now, or null if none is in range.
    public Pickup Target => target;

    void Update()
    {
        target = FindClosestPickup();

        if (Input.GetKeyDown(pickupKey) || Input.GetKeyDown(controllerPickupButton))
        {
            TryPickup();
        }
    }

    // Collects the current target, if any. Called for E / L2 above, and by
    // other input sources such as VRPickupInput.
    public void TryPickup()
    {
        if (target == null) return;
        target.Collect(inventory);
        target = null;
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

        if (target != null) DrawPromptAboveTarget();
        DrawCounter();
    }

    // The counter's text, one line per kind of item: the always-shown items
    // first (so "Firewood: 0" is there from the start), then any other kind
    // once it has been collected. Also used by the VR HUD.
    public System.Collections.Generic.List<string> CounterLines()
    {
        var lines = new System.Collections.Generic.List<string>();
        var shown = new System.Collections.Generic.HashSet<string>();

        foreach (CounterEntry entry in alwaysShownItems)
        {
            lines.Add($"{entry.label}: {inventory.GetCount(entry.itemId)}");
            shown.Add(entry.itemId);
        }
        foreach (var entry in inventory.Counts)
        {
            if (shown.Contains(entry.Key)) continue;
            lines.Add($"{inventory.GetDisplayName(entry.Key)}: {entry.Value}");
        }
        return lines;
    }

    // Top-left panel on the monitor.
    private void DrawCounter()
    {
        var lines = CounterLines();
        if (lines.Count == 0) return;

        GUIStyle text = new GUIStyle(GUI.skin.label) { fontSize = counterFontSize, fontStyle = FontStyle.Bold };
        GUIStyle shadow = new GUIStyle(text);
        shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);

        float lineHeight = counterFontSize * 1.4f;
        float width = counterFontSize * 9f;
        GUI.Box(new Rect(10, 10, width + 20, lines.Count * lineHeight + 16), GUIContent.none);

        float y = 18f;
        foreach (string line in lines)
        {
            // A dark copy underneath keeps the text readable on bright sky or snow.
            GUI.Label(new Rect(22, y + 2, width, lineHeight), line, shadow);
            GUI.Label(new Rect(20, y, width, lineHeight), line, text);
            y += lineHeight;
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
