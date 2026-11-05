using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class InventorySlot : MonoBehaviour, IDropHandler
{
    public void OnDrop(PointerEventData eventData) {
        if (transform.childCount != 0 || eventData.pointerDrag == null) return;
        if (eventData.pointerDrag.TryGetComponent(out InventoryItem inventoryItem))
            inventoryItem.parentAfterDrag = transform;
    }
}