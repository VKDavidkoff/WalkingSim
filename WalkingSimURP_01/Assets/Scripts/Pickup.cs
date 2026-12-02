using UnityEngine;

// Anything the player can collect: a flower, a cool rock, ... Put this on the
// item's root object. It needs a collider somewhere on itself or its children
// so PlayerPickupInteractor can find it; a trigger collider is best, so the
// player walks through items instead of bumping into them.
//
// Items with the same itemId stack in the inventory, so give every copy of a
// kind of item the same id (the prefab takes care of that).
public class Pickup : MonoBehaviour
{
    [Tooltip("Identifies the kind of item in the inventory. Copies with the same id are counted together.")]
    public string itemId = "test_item";

    [Tooltip("Shown in the on-screen prompt, e.g. \"Press E to pick up Bluebell\".")]
    public string displayName = "Test Item";

    // Called by PlayerPickupInteractor when the player presses E nearby.
    public void Collect(PlayerInventory inventory)
    {
        inventory.Add(itemId, displayName);
        Destroy(gameObject);
    }
}
