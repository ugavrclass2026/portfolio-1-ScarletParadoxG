using UnityEngine;

public enum ItemType { None, SilverKey, GoldKey, AppleRadar, AppleScanner }

/// <summary>
/// An item resting somewhere in the maze (a key, the apple radar or the apple scanner).
/// It floats and turns slowly above its spot so it stands out. Grip puts it in the inventory;
/// if the inventory already holds an item, that item is put down here instead (see Inventory).
/// </summary>
public class ItemPickup : Interactable
{
    public ItemType Type { get; private set; }

    Vector3 restPosition;

    /// <summary>Builds an item floating just above "position" (the top of whatever it rests on).</summary>
    public static ItemPickup Create(ItemType type, Transform parent, Vector3 position)
    {
        Transform model = Props.ItemModel(type, parent, position);
        model.name = Name(type);
        var item = model.gameObject.AddComponent<ItemPickup>();
        item.Type = type;
        item.restPosition = position;
        return item;
    }

    protected override void Awake()
    {
        base.Awake();
        AddReachZone(0.14f, new Vector3(0f, 0.12f, 0f));
    }

    void Update()
    {
        // Bob up and down a few centimeters and turn slowly.
        float bob = 0.02f * Mathf.Sin(Time.time * 2f);
        transform.position = restPosition + Vector3.up * bob;
        transform.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);
    }

    public override void Use(HandController hand)
    {
        Inventory.Instance.PickUp(this);
    }

    /// <summary>Puts the item (back) into the world at a new resting spot.</summary>
    public void PlaceAt(Vector3 position)
    {
        restPosition = position;
        transform.position = position;
        gameObject.SetActive(true);
    }

    public Vector3 RestPosition => restPosition;

    public static string Name(ItemType type)
    {
        switch (type)
        {
            case ItemType.SilverKey: return "Silver key";
            case ItemType.GoldKey: return "Gold key";
            case ItemType.AppleRadar: return "Apple radar";
            case ItemType.AppleScanner: return "Apple scanner";
            default: return "Nothing";
        }
    }

    /// <summary>What the item does, shown on the HUD when it is picked up.</summary>
    public static string Description(ItemType type)
    {
        switch (type)
        {
            case ItemType.SilverKey: return "Opens silver gates";
            case ItemType.GoldKey: return "Opens gold gates";
            case ItemType.AppleRadar: return "Shows the distance to the nearest apple";
            case ItemType.AppleScanner: return "Beeps faster as you get close to an apple";
            default: return "";
        }
    }
}
