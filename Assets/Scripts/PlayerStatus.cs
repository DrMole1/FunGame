using UnityEngine;

// Points de vie, faim, sérénité et inventaire (5 cases, 6 avec une Sacoche) du joueur local.
public class PlayerStatus : MonoBehaviour
{
    public int Hp { get; private set; } = GameRules.MaxHp;
    public int Serenity { get; private set; } = GameRules.MaxSerenity;
    // V0.7.2 (chapitre 3.5) : faim, de 100 à 0.
    public int Hunger { get; private set; } = GameRules.MaxHunger;
    public bool Dead { get; private set; }
    // Note 10 (V0.4.3) : une case est toujours sélectionnée, la case 1 par défaut.
    public int Selected { get; private set; }

    readonly ItemType[] slots = new ItemType[GameRules.MaxInventorySize];

    // V0.7.31 (O20) : 5 cases, 6 pour un joueur qui a pris une Sacoche (jusqu'à la fin de la partie, même après une mort).
    public int Capacity { get; private set; } = GameRules.InventorySize;
    public bool HasSatchel => Capacity > GameRules.InventorySize;

    public void SetSatchel(bool on)
    {
        int capacity = on ? GameRules.MaxInventorySize : GameRules.InventorySize;
        if (capacity == Capacity) return;
        Capacity = capacity;
        for (int i = capacity; i < slots.Length; i++) slots[i] = ItemType.None;
        if (Selected >= capacity) Selected = 0;
        Changed?.Invoke();
    }

    public event System.Action Changed;

    public ItemType this[int slot] => slots[slot];

    public int ItemCount
    {
        get
        {
            int n = 0;
            foreach (var s in slots) if (s != ItemType.None) n++;
            return n;
        }
    }

    public int FreeSlots => Capacity - ItemCount;

    public int Add(ItemType type)
    {
        for (int i = 0; i < Capacity; i++)
            if (slots[i] == ItemType.None)
            {
                slots[i] = type;
                Changed?.Invoke();
                return i;
            }
        return -1;
    }

    public ItemType RemoveAt(int slot)
    {
        ItemType t = slots[slot];
        slots[slot] = ItemType.None;
        Changed?.Invoke();
        return t;
    }

    public void ClearInventory()
    {
        for (int i = 0; i < slots.Length; i++) slots[i] = ItemType.None;
        Selected = 0;
        Changed?.Invoke();
    }

    // Touche 1 à 5 (6 avec une Sacoche) : sélectionne la case (V0.4.3 : on ne peut plus la désélectionner).
    public void Select(int slot)
    {
        if (Selected == slot || slot >= Capacity) return;
        Selected = slot;
        Changed?.Invoke();
    }

    public void SetHp(int hp)
    {
        hp = Mathf.Clamp(hp, 0, GameRules.MaxHp);
        if (hp == Hp) return;
        Hp = hp;
        Changed?.Invoke();
    }

    public void SetHunger(int value)
    {
        value = Mathf.Clamp(value, 0, GameRules.MaxHunger);
        if (value == Hunger) return;
        Hunger = value;
        Changed?.Invoke();
    }

    public void SetSerenity(int value)
    {
        value = Mathf.Clamp(value, 0, GameRules.MaxSerenity);
        if (value == Serenity) return;
        Serenity = value;
        Changed?.Invoke();
    }

    public int IndexOf(ItemType type)
    {
        for (int i = 0; i < slots.Length; i++) if (slots[i] == type) return i;
        return -1;
    }

    public bool Has(ItemType type) => IndexOf(type) >= 0;

    // V0.7.11 : remplace l'objet d'une case (Sac à Os dont le compteur change).
    public void Replace(int slot, ItemType type)
    {
        if (slot < 0 || slot >= slots.Length || slots[slot] == type) return;
        slots[slot] = type;
        Changed?.Invoke();
    }

    public void SetDead(bool dead)
    {
        Dead = dead;
        if (dead) Hp = 0;
        Changed?.Invoke();
    }
}
