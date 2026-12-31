using System;
using System.Collections.Generic;
using System.IO;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Persistence
{
    /// <summary>
    /// JSON save files at <c>{directory}/save_{slot}.json</c>.
    /// Writes are atomic (temp file, then replace) and keep the previous file as <c>.bak</c>;
    /// loading falls back to the backup if the main file is missing or corrupt.
    /// </summary>
    public sealed class SaveService
    {
        public string Directory { get; }

        public SaveService(string directory)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("Save directory is required.", nameof(directory));
            Directory = directory;
        }

        public string GetPath(string slot) => Path.Combine(Directory, $"save_{slot}.json");
        string BackupPath(string slot) => GetPath(slot) + ".bak";
        string TempPath(string slot) => GetPath(slot) + ".tmp";

        public bool Exists(string slot) => File.Exists(GetPath(slot)) || File.Exists(BackupPath(slot));

        // ---------------------------------------------------------------- JSON

        public static string ToJson(SaveData data) => JsonUtility.ToJson(data); // KI-142: no indentation: a third of the size

        /// <summary>Parses and migrates JSON. Returns false with an error for corrupt or unsupported data.</summary>
        public static bool TryFromJson(string json, out SaveData data, out string error)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) { error = "Save file is empty."; return false; }
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                error = $"Save file is not valid JSON: {e.Message}";
                return false;
            }
            if (data == null) { error = "Save file could not be parsed."; return false; }
            // KI-163: JSON that isn't a save would load as an empty club (missing fields keep their defaults).
            if (json.IndexOf("\"version\"", StringComparison.Ordinal) < 0) { error = "Not a save file (no version)."; return false; }
            try
            {
                SaveRepair.Fix(data);
                return TryMigrate(data, out error);
            }
            catch (Exception e)
            {
                error = $"Save data is damaged: {e.Message}";
                return false;
            }
        }

        static bool TryMigrate(SaveData data, out string error)
        {
            if (data.version < 1) { error = $"Unknown save version {data.version}."; return false; }
            if (data.version > SaveData.CurrentVersion)
            {
                error = $"Save version {data.version} is newer than this game ({SaveData.CurrentVersion}).";
                return false;
            }
            if (data.facilities == null) data.facilities = new List<FacilitySaveData>();
            foreach (var f in data.facilities)
                if (f != null && f.items == null) f.items = new List<PlacedItemSaveData>();

            if (data.version == 1)
            {
                // v1 had no layouts; hasLayout deserializes as false so the scene's starter layout is kept.
                data.version = 2;
            }
            if (data.version == 2)
            {
                foreach (var f in data.facilities) if (f != null) ExpandCourtKits(f);
                data.version = 3;
            }
            if (data.version == 3)
            {
                // v3 → v4: prices and happiness did not exist. Fields missing from the JSON keep -1, which
                // FacilityState.Restore turns into fair prices and the default happiness. Force it in case of odd data.
                foreach (var f in data.facilities)
                {
                    if (f == null) continue;
                    f.memberFee = f.visitPrice = -1;
                    f.memberHappiness = f.visitorHappiness = -1f;
                }
                data.version = 4;
            }
            if (data.version == 4)
            {
                // v4 → v5: no club yet. hasClub stays false, so the club starts fresh (reputation 0, new candidates)
                // and goals already achieved are marked done without rewards.
                data.hasClub = false;
                data.version = 5;
            }
            if (data.club == null) data.club = new ClubSaveData();
            if (data.finance == null) data.finance = new List<DayFinanceSaveData>();
            if (data.history == null) data.history = new List<DayStatsSaveData>();
            if (data.version == 5)
            {
                // v5 → v6: conditions (-1 → 100), maintenance (-1 → on) and contract days (0 → set on load) use sentinels.
                foreach (var f in data.facilities)
                {
                    if (f == null) continue;
                    f.maintenance = -1;
                    foreach (var i in f.items) if (i != null) i.condition = -1f;
                }
                data.version = 6;
            }
            if (data.version == 6)
            {
                // v6 → v7: no admission limit yet → follow optimal (same game as before).
                foreach (var f in data.facilities) if (f != null) f.admissionLimit = -1;
                data.version = 7;
            }
            if (data.version == 7)
            {
                // v7 → v8: no sponsors yet; offers arrive at the next weekly refresh (SPON-001).
                data.version = 8;
            }
            if (data.version == 8)
            {
                // v8 → v9 (LOC-001): the one hall is the home locality's (empty localityId); coaches are settled at home
                // (morale −1 → start value on load); no listings yet (they arrive on the next day).
                data.version = 9;
            }
            if (data.version == 9)
            {
                // v9 → v10 (SYS-004): no league yet; the club enters the Local division on the next day.
                data.version = 10;
            }
            if (data.version == 10)
            {
                // v10 → v11 (REGION-001): the league's rivals move onto the map's clubs and the other divisions are filled
                // on load (League.JoinRegion); halls at a map club's site become that club; the old hall market is dropped.
                data.homeSold = false;
                data.version = 11;
            }
            // Future: if (data.version == 11) { ...; data.version = 12; }
            error = null;
            return true;
        }

        /// <summary>v2 → v3: each one-piece "Table court" becomes a club table + 16 separators at the same place.</summary>
        static void ExpandCourtKits(FacilitySaveData f)
        {
            int nextId = f.nextItemId;
            foreach (var i in f.items) if (i.id >= nextId) nextId = i.id + 1;

            var converted = new List<PlacedItemSaveData>(f.items.Count);
            foreach (var item in f.items)
            {
                if (item.equipmentId != CourtKitLayout.LegacyKitId) { converted.Add(item); continue; }
                bool first = true;
                foreach (var piece in CourtKitLayout.Expand(item.x, item.y, item.rotation))
                {
                    converted.Add(new PlacedItemSaveData
                    {
                        id = first ? item.id : nextId++, // the table keeps the court's id
                        equipmentId = piece.equipmentId,
                        x = piece.x,
                        y = piece.y,
                        rotation = piece.rotation,
                    });
                    first = false;
                }
            }
            f.items = converted;
            f.nextItemId = nextId;
        }

        // ---------------------------------------------------------------- Files

        public void Save(string slot, SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            System.IO.Directory.CreateDirectory(Directory);

            string path = GetPath(slot), tmp = TempPath(slot), bak = BackupPath(slot);
            long t = DayCost.Begin();
            string json = ToJson(data);
            DayCost.End("saveJson", t); t = DayCost.Begin();
            File.WriteAllText(tmp, json);
            DayCost.End("saveWrite", t);

            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, bak);
                    return;
                }
                catch (PlatformNotSupportedException) { }
                catch (IOException) { }
                // Fallback where File.Replace is unavailable: keep a backup, then move into place.
                if (File.Exists(bak)) File.Delete(bak);
                File.Move(path, bak);
            }
            File.Move(tmp, path);
        }

        /// <summary>Loads a slot, falling back to the backup if the main file is unreadable.</summary>
        public bool TryLoad(string slot, out SaveData data, out string error)
        {
            if (TryLoadFile(GetPath(slot), out data, out error)) return true;
            string mainError = error;
            KeepUnreadable(slot, GetPath(slot));
            if (TryLoadFile(BackupPath(slot), out data, out _))
            {
                error = $"Main save unreadable ({mainError}); loaded backup.";
                return true;
            }
            if (!File.Exists(GetPath(slot))) KeepUnreadable(slot, BackupPath(slot));
            error = mainError;
            return false;
        }

        /// <summary>KI-163: where a main save this game couldn't read is kept (one copy per slot).</summary>
        public string UnreadablePath(string slot) => Path.Combine(Directory, $"save_{slot}_unreadable.json");

        /// <summary>The next saves overwrite the slot: a file that couldn't be read (damaged, or from a newer version) is copied
        /// first, so it can still be rescued.</summary>
        void KeepUnreadable(string slot, string source)
        {
            try { if (File.Exists(source) && new FileInfo(source).Length > 0) File.Copy(source, UnreadablePath(slot), true); }
            catch (Exception) { } // a full disk must not stop the backup from loading
        }

        /// <summary>KI-166: the main save could be read but not loaded: keeps a copy and makes way for the backup.</summary>
        public void SetAside(string slot)
        {
            if (!File.Exists(GetPath(slot))) return;
            KeepUnreadable(slot, GetPath(slot));
            if (File.Exists(UnreadablePath(slot))) File.Delete(GetPath(slot));
        }

        /// <summary>TEST-001: a copy of one slot's club in another slot (replaces it; without a club there the other slot is empty). The source is only read.</summary>
        public void Copy(string from, string to)
        {
            Delete(to);
            ClearCarry(to);
            string source = File.Exists(GetPath(from)) ? GetPath(from) : BackupPath(from);
            if (File.Exists(source)) File.Copy(source, GetPath(to), true);
        }

        /// <summary>Where <see cref="Archive"/> keeps the replaced club (one copy per slot).</summary>
        public string ArchivePath(string slot) => Path.Combine(Directory, $"save_{slot}_previous.json");

        /// <summary>
        /// New game (KI-009): keeps a copy of the slot as <c>save_{slot}_previous.json</c> (replacing an older copy), then
        /// deletes the slot. Returns false when there was nothing to archive.
        /// </summary>
        public bool Archive(string slot)
        {
            string source = File.Exists(GetPath(slot)) ? GetPath(slot) : File.Exists(BackupPath(slot)) ? BackupPath(slot) : null;
            if (source == null) return false;
            System.IO.Directory.CreateDirectory(Directory);
            File.Copy(source, ArchivePath(slot), true);
            Delete(slot);
            return true;
        }

        public void Delete(string slot)
        {
            foreach (var p in new[] { GetPath(slot), BackupPath(slot), TempPath(slot) })
                if (File.Exists(p)) File.Delete(p);
        }

        // ---------------------------------------------------------------- Game over (REGION-001)

        /// <summary>Money of a finished club, for the next one. Written before the slot is cleared, removed after the new
        /// club's first save, so a crash in between can't lose it.</summary>
        public string CarryPath(string slot) => Path.Combine(Directory, $"carry_{slot}.json");

        public void WriteCarry(string slot, CarryData data)
        {
            System.IO.Directory.CreateDirectory(Directory);
            string path = CarryPath(slot), tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public bool TryReadCarry(string slot, out CarryData data)
        {
            data = null;
            try { if (File.Exists(CarryPath(slot))) data = JsonUtility.FromJson<CarryData>(File.ReadAllText(CarryPath(slot))); }
            catch (Exception) { data = null; }
            return data != null;
        }

        public void ClearCarry(string slot) { if (File.Exists(CarryPath(slot))) File.Delete(CarryPath(slot)); }

        static bool TryLoadFile(string path, out SaveData data, out string error)
        {
            data = null;
            if (!File.Exists(path)) { error = "No save file."; return false; }
            string json;
            try { json = File.ReadAllText(path); }
            catch (Exception e) { error = $"Could not read save: {e.Message}"; return false; }
            return TryFromJson(json, out data, out error);
        }
    }
}
