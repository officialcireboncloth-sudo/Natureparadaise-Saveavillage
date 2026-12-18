using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Adapter event Unity UI untuk satu slot inventory. Logika perpindahan tetap
/// dimiliki InventoryUI agar komponen slot tetap ringan dan mudah diganti visualnya.
/// </summary>
[DisallowMultipleComponent]
public sealed class InventorySlotDragHandler : MonoBehaviour,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler
{
    InventoryUI owner;
    InventoryUI Owner => owner != null ? owner : owner = FindFirstObjectByType<InventoryUI>();
    int slotIndex;

    public void Initialize(InventoryUI inventoryUI, int index)
    {
        owner = inventoryUI;
        slotIndex = index;
    }

    public void OnBeginDrag(PointerEventData eventData) => Owner?.BeginSlotDrag(slotIndex, eventData);
    public void OnDrag(PointerEventData eventData) => Owner?.UpdateSlotDrag(eventData);
    public void OnEndDrag(PointerEventData eventData) => Owner?.EndSlotDrag();
    public void OnDrop(PointerEventData eventData) => Owner?.DropOnSlot(slotIndex);
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right) Owner?.MoveSlot(slotIndex);
    }
}
