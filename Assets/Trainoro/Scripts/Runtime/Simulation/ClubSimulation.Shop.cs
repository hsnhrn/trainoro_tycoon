using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>SHOP-001 (DR-110): the club's shop step. It only ever rises, also after a hall is sold.</summary>
    public sealed partial class ClubSimulation
    {
        /// <summary>1–9, see <see cref="ShopSteps"/>.</summary>
        public int ShopStep { get; private set; } = 1;
        /// <summary>A new step (from, to). Not raised while a save loads.</summary>
        public event Action<int, int> ShopStepReached;

        int _newAbove = 1;
        bool _shopLoading;
        readonly HashSet<string> _seenInShop = new HashSet<string>();

        void UpdateShopStep()
        {
            int from = ShopStep, to = Math.Max(from, ShopSteps.Of(this));
            ShopStep = to;
            foreach (var f in _facilities) f.ClubStep = to;
            if (to == from) return;
            _newAbove = from;
            _seenInShop.Clear();
            if (!_shopLoading) ShopStepReached?.Invoke(from, to);
        }

        /// <summary>Unlocked by the last step and not looked at yet (the NEW badge).</summary>
        public bool IsNewInShop(string id, int step) => step > _newAbove && step <= ShopStep && !_seenInShop.Contains(id);
        public void MarkSeenInShop(string id) => _seenInShop.Add(id);

        ShopSaveData ShopToSaveData() => new ShopSaveData { step = ShopStep, newAbove = _newAbove, seen = new List<string>(_seenInShop) };

        void RestoreShop(ShopSaveData data)
        {
            _shopLoading = true; // until ShopRestored
            ShopStep = Math.Max(1, Math.Min(ShopSteps.Count, data?.step ?? 0));
            foreach (var f in _facilities) f.ClubStep = ShopStep;
        }

        void ShopRestored(ShopSaveData data)
        {
            UpdateShopStep(); // an older save: from the halls it owns
            _shopLoading = false;
            _seenInShop.Clear();
            bool known = data != null && data.step >= 1 && data.step == ShopStep;
            _newAbove = known ? Math.Max(1, Math.Min(ShopStep, data.newAbove)) : ShopStep;
            if (known && data.seen != null) foreach (var id in data.seen) if (!string.IsNullOrEmpty(id)) _seenInShop.Add(id);
        }
    }
}
