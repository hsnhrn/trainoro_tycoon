using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Root of the club simulation: day counter, ledger and facilities.
    /// Advanced one day at a time by whoever owns time (the bootstrap at runtime, tests directly).
    /// </summary>
    public sealed class ClubSimulation
    {
        public int Day { get; private set; } = 1;
        public Ledger Ledger { get; }
        public IReadOnlyList<FacilityState> Facilities => _facilities;

        /// <summary>Raised after all facilities have processed a new day (argument: new day).</summary>
        public event Action<int> DayAdvanced;
        /// <summary>Raised after a save has been applied.</summary>
        public event Action Restored;

        readonly List<FacilityState> _facilities = new List<FacilityState>();
        readonly Dictionary<string, FacilityState> _byId = new Dictionary<string, FacilityState>();

        readonly Func<string, EquipmentDefinition> _equipmentLookup;

        /// <param name="equipmentLookup">Resolves saved equipment ids (usually <c>EquipmentCatalog.Find</c>).</param>
        public ClubSimulation(int startingMoney, Func<string, EquipmentDefinition> equipmentLookup = null)
        {
            Ledger = new Ledger(startingMoney);
            _equipmentLookup = equipmentLookup;
        }

        public void AddFacility(FacilityState facility)
        {
            if (facility == null) throw new ArgumentNullException(nameof(facility));
            if (_byId.ContainsKey(facility.Id))
                throw new InvalidOperationException($"Duplicate facility id '{facility.Id}'.");
            _byId.Add(facility.Id, facility);
            _facilities.Add(facility);
        }

        public bool TryGetFacility(string id, out FacilityState facility) => _byId.TryGetValue(id, out facility);

        public void AdvanceDay()
        {
            Day++;
            foreach (var f in _facilities) f.AdvanceDay(Ledger);
            DayAdvanced?.Invoke(Day);
        }

        // ---------------------------------------------------------------- Save / load

        public SaveData CreateSaveData()
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                day = Day,
                money = Ledger.Money,
            };
            foreach (var f in _facilities) data.facilities.Add(f.ToSaveData());
            return data;
        }

        /// <summary>
        /// Applies a save. Facilities not in the save keep their start values;
        /// saved ids with no matching facility are skipped and returned as warnings.
        /// </summary>
        public List<string> Restore(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var warnings = new List<string>();

            Day = Math.Max(1, data.day);
            Ledger.Restore(data.money);

            if (data.facilities != null)
            {
                foreach (var fd in data.facilities)
                {
                    if (fd == null || string.IsNullOrEmpty(fd.id)) { warnings.Add("Skipped facility entry without id."); continue; }
                    if (_byId.TryGetValue(fd.id, out var facility)) facility.Restore(fd, _equipmentLookup, warnings);
                    else warnings.Add($"Saved facility '{fd.id}' does not exist in this scene; skipped.");
                }
            }

            Restored?.Invoke();
            return warnings;
        }
    }
}
