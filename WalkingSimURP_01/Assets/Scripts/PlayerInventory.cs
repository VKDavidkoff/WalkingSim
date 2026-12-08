using System.Collections.Generic;
using UnityEngine;

// What the player has collected so far: a count of units per kind of item
// (a triple firewood bundle adds 3 to "firewood"). Deliberately
// minimal for now -- it exists so pickups have somewhere to go, and so other
// scripts (a UI, a quest) can later read the counts or listen for changes.
public class PlayerInventory : MonoBehaviour
{
    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly Dictionary<string, string> displayNames = new Dictionary<string, string>();

    // Fired after every pickup with the item's id and its new count.
    public event System.Action<string, int> ItemAdded;

    public IReadOnlyDictionary<string, int> Counts => counts;

    public int GetCount(string itemId) => counts.TryGetValue(itemId, out int count) ? count : 0;

    public string GetDisplayName(string itemId) => displayNames.TryGetValue(itemId, out string name) ? name : itemId;

    public void Add(string itemId, string displayName, int amount = 1)
    {
        int newCount = GetCount(itemId) + amount;
        counts[itemId] = newCount;
        displayNames[itemId] = displayName;

        Debug.Log($"[PlayerInventory] Picked up {amount} x {displayName} (now {newCount})");
        ItemAdded?.Invoke(itemId, newCount);
    }
}
