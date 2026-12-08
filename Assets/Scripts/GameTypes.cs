using UnityEngine;

namespace RopuchNightShift
{
    public enum GameState
    {
        Playing,
        AttackSequence,
        GameOver_Fired,
        GameOver_Monster,
        Victory
    }

    public enum CarriedItemType
    {
        None,
        RawFries,
        CookedFries,
        BurntFries,
        RawHotDog,
        CookedHotDog,
        BurntHotDog,
        Soda,
        TaintedMeat,
        Mop,
        SupplyBox,
        TrashBag
    }

    public enum OrderType
    {
        Fries,
        HotDog,
        Soda,
        TaintedMeat
    }

    [System.Flags]
    public enum AnomalyType
    {
        None = 0,
        NeckBoneDistortion = 1 << 0,
        UncannyMaterialOrShadow = 1 << 1,
        DialogueGlitchOrForbidden = 1 << 2,
        CctvDistortion = 1 << 3
    }

    public interface IInteractable
    {
        string GetPrompt(PlayerInteraction player);
        void Interact(PlayerInteraction player);
    }

    public static class ItemHelper
    {
        public static string GetPolishName(CarriedItemType item)
        {
            switch (item)
            {
                case CarriedItemType.None: return "Puste ręce";
                case CarriedItemType.RawFries: return "Surowe frytki";
                case CarriedItemType.CookedFries: return "Gorące frytki";
                case CarriedItemType.BurntFries: return "Spalone frytki";
                case CarriedItemType.RawHotDog: return "Surowy hot-dog";
                case CarriedItemType.CookedHotDog: return "Hot-dog z grilla";
                case CarriedItemType.BurntHotDog: return "Zwęglony hot-dog";
                case CarriedItemType.Soda: return "Zimny napój";
                case CarriedItemType.TaintedMeat: return "Surowe, zepsute mięso";
                case CarriedItemType.Mop: return "Mop";
                case CarriedItemType.SupplyBox: return "Karton z towarem";
                case CarriedItemType.TrashBag: return "Worek ze śmieciami";
                default: return item.ToString();
            }
        }

        public static string GetOrderPolishName(OrderType order)
        {
            switch (order)
            {
                case OrderType.Fries: return "Frytki";
                case OrderType.HotDog: return "Hot-Dog";
                case OrderType.Soda: return "Zimny napój";
                case OrderType.TaintedMeat: return "Surowe mięso z chłodni";
                default: return order.ToString();
            }
        }

        public static bool DoesItemSatisfyOrder(CarriedItemType item, OrderType order)
        {
            switch (order)
            {
                case OrderType.Fries: return item == CarriedItemType.CookedFries;
                case OrderType.HotDog: return item == CarriedItemType.CookedHotDog;
                case OrderType.Soda: return item == CarriedItemType.Soda;
                case OrderType.TaintedMeat: return item == CarriedItemType.TaintedMeat;
                default: return false;
            }
        }

        public static bool IsFoodOrOrderItem(CarriedItemType item)
        {
            return item == CarriedItemType.CookedFries
                || item == CarriedItemType.BurntFries
                || item == CarriedItemType.CookedHotDog
                || item == CarriedItemType.BurntHotDog
                || item == CarriedItemType.Soda
                || item == CarriedItemType.TaintedMeat
                || item == CarriedItemType.RawFries
                || item == CarriedItemType.RawHotDog;
        }
    }
}
