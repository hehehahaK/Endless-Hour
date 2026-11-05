using UnityEngine;

public class InventoryManager : MonoBehaviour
{
    public InventorySlot[] slots;
    public GameObject inventoryItemPrefab;

    public void AddItem(Item item) => TryAddItem(item);

    public bool TryAddItem(Item item)
    {
        if (item == null || slots == null) return false;

        InventorySlot empty = null;
        foreach (var slot in slots)
        {
            if (slot == null) continue;
            // Hidden inventory panels still own their items.
            var existing = slot.GetComponentInChildren<InventoryItem>(true);
            if (existing == null)
            {
                if (empty == null) empty = slot;
            }
            else if (item.stackable && existing.item == item)
            {
                existing.AddToStack(1);
                return true;
            }
        }

        if (empty == null || inventoryItemPrefab == null) return false;
        var template = inventoryItemPrefab.GetComponent<InventoryItem>();
        if (template == null || template.image == null) return false;
        Instantiate(template, empty.transform).initialize(item);
        return true;
    }
}
