using UnityEngine;

// Anything the player can collect: a flower, a cool rock, ... Put this on the
// item's root object. It needs a collider somewhere on itself or its children
// so PlayerPickupInteractor can find it; a trigger collider is best, so the
// player walks through items instead of bumping into them.
//
// Items with the same itemId stack in the inventory, so give every copy of a
// kind of item the same id (the prefab takes care of that). amount is how many
// units one pickup is worth: a bundle of three firewood logs is itemId
// "firewood" with amount 3, so it adds to the same count as a single log.
public class Pickup : MonoBehaviour
{
    [Tooltip("Identifies the kind of item in the inventory. Copies with the same id are counted together.")]
    public string itemId = "test_item";

    [Tooltip("Shown in the on-screen counter, e.g. \"Firewood: 5\".")]
    public string displayName = "Test Item";

    [Tooltip("How many units picking this up adds, e.g. 3 for a triple bundle of firewood.")]
    [Min(1)] public int amount = 1;

    // Called by PlayerPickupInteractor when the player presses E nearby.
    public void Collect(PlayerInventory inventory)
    {
        inventory.Add(itemId, displayName, amount);
        Destroy(gameObject);
    }
}
