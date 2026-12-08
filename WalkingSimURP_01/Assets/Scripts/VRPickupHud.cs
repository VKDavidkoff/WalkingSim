using UnityEngine;

// The VR version of the pickup prompt and counter. The desktop ones are drawn
// as a flat screen overlay, which doesn't show up inside a headset, so here
// both are real 3D text in the world:
//   - the button letter ("A") floats above the item in range, turned to face
//     the player;
//   - the counter ("Firewood: 3 / Mushrooms: 1") hangs a little below the
//     centre of view and moves with the head.
// Both are created at runtime, so the scene needs nothing but this component
// next to PlayerPickupInteractor.
[RequireComponent(typeof(PlayerPickupInteractor))]
public class VRPickupHud : MonoBehaviour
{
    [Header("Prompt above the item")]
    [Tooltip("Letter height in meters.")]
    public float promptLetterHeight = 0.12f;
    public Color promptColor = new Color(1f, 0.85f, 0.45f);

    [Header("Counter")]
    [Tooltip("Where the counter sits relative to the head: x right, y up, z forward (meters).")]
    public Vector3 counterOffset = new Vector3(0f, -0.3f, 1.1f);
    [Tooltip("Letter height in meters.")]
    public float counterLetterHeight = 0.035f;
    public Color counterColor = Color.white;

    private PlayerPickupInteractor interactor;
    private VRPickupInput vrInput;
    private TextMesh prompt;
    private TextMesh counter;

    void Awake()
    {
        interactor = GetComponent<PlayerPickupInteractor>();
        vrInput = GetComponent<VRPickupInput>();

        prompt = CreateText("PickupPrompt", promptLetterHeight, promptColor, TextAnchor.MiddleCenter);
        counter = CreateText("PickupCounter", counterLetterHeight, counterColor, TextAnchor.MiddleCenter);
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Transform head = cam.transform;

        // Counter: follows the head, but stays upright even if the head tilts.
        Quaternion headYaw = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
        counter.transform.SetPositionAndRotation(
            head.position + headYaw * counterOffset,
            Quaternion.LookRotation(headYaw * Vector3.forward));
        counter.text = string.Join("\n", interactor.CounterLines());

        // Prompt: above the target, facing the player.
        Pickup target = interactor.Target;
        prompt.gameObject.SetActive(target != null);
        if (target != null)
        {
            Vector3 position = target.transform.position + Vector3.up * interactor.promptHeight;
            prompt.transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position));
            prompt.text = vrInput != null ? vrInput.ButtonLabel : interactor.pickupKey.ToString();
        }
    }

    void OnDestroy()
    {
        if (prompt != null) Destroy(prompt.gameObject);
        if (counter != null) Destroy(counter.gameObject);
    }

    // Legacy 3D text: works in URP with Unity's built-in font, so it needs no
    // TextMeshPro assets imported into the project.
    private static TextMesh CreateText(string name, float letterHeight, Color color, TextAnchor anchor)
    {
        const int fontSize = 100; // rendered large, then scaled down, so it stays crisp

        var go = new GameObject(name);
        var text = go.AddComponent<TextMesh>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.anchor = anchor;
        text.alignment = TextAlignment.Center;
        text.color = color;
        // A TextMesh line is about fontSize * characterSize / 10 meters tall.
        text.characterSize = letterHeight * 10f / fontSize;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return text;
    }
}
