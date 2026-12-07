using System;

namespace SunnySettlers.Core
{
    /// <summary>
    /// Tracks stockpile and escrowed (reserved) resources for one kingdom.
    /// </summary>
    public class FactionEconomy
    {
        public Faction Owner { get; }
        public int Wood { get; private set; }
        public int Stone { get; private set; }
        public int Food { get; private set; }

        public int ReservedWood { get; private set; }
        public int ReservedStone { get; private set; }

        public event Action<Faction> OnChanged;

        public FactionEconomy(Faction owner, int startWood, int startStone, int startFood)
        {
            Owner = owner;
            Wood = startWood;
            Stone = startStone;
            Food = startFood;
        }

        public bool CanAfford(int wood, int stone, int food = 0)
        {
            return Wood >= wood && Stone >= stone && Food >= food;
        }

        public bool TryReserve(int wood, int stone, int food = 0)
        {
            if (!CanAfford(wood, stone, food)) return false;
            Wood -= wood;
            Stone -= stone;
            Food -= food;
            ReservedWood += wood;
            ReservedStone += stone;
            OnChanged?.Invoke(Owner);
            return true;
        }

        public void ConsumeReserved(int wood, int stone)
        {
            ReservedWood = Math.Max(0, ReservedWood - wood);
            ReservedStone = Math.Max(0, ReservedStone - stone);
            OnChanged?.Invoke(Owner);
        }

        public void RefundReserved(int wood, int stone)
        {
            int rw = Math.Min(ReservedWood, wood);
            int rs = Math.Min(ReservedStone, stone);
            ReservedWood -= rw;
            ReservedStone -= rs;
            Wood += wood;
            Stone += stone;
            OnChanged?.Invoke(Owner);
        }

        public bool TryConsumeImmediate(int wood, int stone, int food)
        {
            if (!CanAfford(wood, stone, food)) return false;
            Wood -= wood;
            Stone -= stone;
            Food -= food;
            OnChanged?.Invoke(Owner);
            return true;
        }

        public void AddResource(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            switch (type)
            {
                case ResourceType.Wood: Wood += amount; break;
                case ResourceType.Stone: Stone += amount; break;
                case ResourceType.Food: Food += amount; break;
            }
            OnChanged?.Invoke(Owner);
        }

        public void ApplyNetworkState(int wood, int stone, int food, int reservedWood, int reservedStone)
        {
            if (Wood == wood && Stone == stone && Food == food && ReservedWood == reservedWood && ReservedStone == reservedStone)
            {
                return;
            }
            Wood = wood;
            Stone = stone;
            Food = food;
            ReservedWood = reservedWood;
            ReservedStone = reservedStone;
            OnChanged?.Invoke(Owner);
        }
    }
}
