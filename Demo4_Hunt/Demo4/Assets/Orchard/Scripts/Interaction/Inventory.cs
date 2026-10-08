using System;
using UnityEngine;

/// <summary>
/// The player's single inventory slot. Items are never held in the hand: once picked up they disappear
/// from the world and only their icon shows on the HUD.
/// Picking up a second item swaps them: the old item is put down where the new one was.
/// </summary>
public class Inventory : MonoBehaviour
{
    public static Inventory Instance { get; private set; }

    /// <summary>Raised whenever the held item changes.</summary>
    public event Action Changed;

    ItemPickup held;

    public ItemType Held => held != null ? held.Type : ItemType.None;

    void Awake()
    {
        Instance = this;
    }

    public void PickUp(ItemPickup item)
    {
        ItemPickup old = held;
        Vector3 spot = item.RestPosition;

        held = item;
        item.gameObject.SetActive(false);

        if (old != null)
            old.PlaceAt(spot);

        Sounds.Play(Sounds.ItemPickedUp, item.transform.position);
        Hud.Instance.ShowMessage(ItemPickup.Name(item.Type) + "\n<size=70%>" + ItemPickup.Description(item.Type), 3f);
        Changed?.Invoke();
    }
}
