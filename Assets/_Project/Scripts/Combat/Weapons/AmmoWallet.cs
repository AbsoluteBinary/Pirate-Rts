using System;
using System.Collections.Generic;
using UnityEngine;
using _Project.Scripts.Combat.Weapons.Data;

namespace _Project.Scripts.Combat.Weapons
{
    public class AmmoWallet : MonoBehaviour
    {
        [Serializable]
        public struct AmmoStack
        {
            public AmmoType type;
            public int count;
        }

        [SerializeField] private List<AmmoStack> stacks = new();

        private void Awake()
        {
            Consolidate();
        }

        public int GetCount(AmmoType type)
        {
            int index = IndexOf(type);
            return index < 0 ? 0 : stacks[index].count;
        }

        public bool Has(AmmoType type, int amount)
        {
            if (type == null || amount <= 0)
                return false;

            return GetCount(type) >= amount;
        }

        public bool Consume(AmmoType type, int amount)
        {
            if (!Has(type, amount))
                return false;

            int index = IndexOf(type);
            AmmoStack stack = stacks[index];
            stack.count -= amount;
            stacks[index] = stack;
            return true;
        }

        public void Add(AmmoType type, int amount)
        {
            if (type == null || amount <= 0)
                return;

            int index = IndexOf(type);
            if (index < 0)
            {
                stacks.Add(new AmmoStack { type = type, count = amount });
                return;
            }

            AmmoStack stack = stacks[index];
            stack.count += amount;
            stacks[index] = stack;
        }

        private int IndexOf(AmmoType type)
        {
            if (type == null)
                return -1;

            for (int i = 0; i < stacks.Count; i++)
            {
                if (stacks[i].type == type)
                    return i;
            }

            return -1;
        }

        private void Consolidate()
        {
            for (int i = 0; i < stacks.Count; i++)
            {
                AmmoStack stack = stacks[i];
                if (stack.type == null)
                    continue;

                for (int j = stacks.Count - 1; j > i; j--)
                {
                    if (stacks[j].type != stack.type)
                        continue;

                    stack.count += stacks[j].count;
                    stacks.RemoveAt(j);
                }

                stacks[i] = stack;
            }
        }
    }
}