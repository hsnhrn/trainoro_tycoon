using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// The pre-M2.5 "Table court" (18×10 cells = 9×5 m) expressed as modular pieces: a club table in the centre
    /// (6×4 footprint, 14×8 play zone) and 16 separators (3×1 cells) around it, with a 1 m entry gap in each end.
    /// Used to convert old saves and to build the starter layout.
    /// </summary>
    public static class CourtKitLayout
    {
        public const string LegacyKitId = "court_ittf";
        public const string TableId = "table_club";
        public const string SeparatorId = "barrier";
        public const int KitWidth = 18, KitDepth = 10;

        public struct Piece
        {
            public string equipmentId;
            public int x, y, rotation;
            public override string ToString() => $"{equipmentId}@({x},{y}) r{rotation}";
        }

        /// <summary>Pieces for a kit whose min corner is (x, y). Odd rotations swap the axes (the kit is symmetric).</summary>
        public static List<Piece> Expand(int x, int y, int rotation)
        {
            var local = new List<Piece>
            {
                new Piece { equipmentId = TableId, x = 6, y = 3, rotation = 0 },
            };
            for (int i = 0; i < 6; i++)
            {
                local.Add(new Piece { equipmentId = SeparatorId, x = i * 3, y = 0, rotation = 0 });
                local.Add(new Piece { equipmentId = SeparatorId, x = i * 3, y = KitDepth - 1, rotation = 0 });
            }
            foreach (int ex in new[] { 0, KitWidth - 1 })
            {
                local.Add(new Piece { equipmentId = SeparatorId, x = ex, y = 1, rotation = 1 });
                local.Add(new Piece { equipmentId = SeparatorId, x = ex, y = 6, rotation = 1 });
            }

            bool swap = (rotation & 1) == 1;
            var result = new List<Piece>(local.Count);
            foreach (var p in local)
            {
                result.Add(swap
                    ? new Piece { equipmentId = p.equipmentId, x = x + p.y, y = y + p.x, rotation = (p.rotation + 1) % 2 }
                    : new Piece { equipmentId = p.equipmentId, x = x + p.x, y = y + p.y, rotation = p.rotation });
            }
            return result;
        }
    }
}
