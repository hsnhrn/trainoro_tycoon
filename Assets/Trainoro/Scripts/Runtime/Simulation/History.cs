using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>One closed day of the main hall and club, for the Trends charts (HAP-003).</summary>
    public sealed class DayStats
    {
        public int Day, Members, Capacity, Visitors, Joined, Left;
        public float MemberHappiness, VisitorHappiness, Reputation;
    }

    /// <summary>Rolling record of the last <see cref="MaxDays"/> days. Plain C#; saved with the club.</summary>
    public sealed class ClubHistory
    {
        public const int MaxDays = 30;
        readonly List<DayStats> _days = new List<DayStats>();

        /// <summary>Oldest first.</summary>
        public IReadOnlyList<DayStats> Days => _days;
        public DayStats Last => _days.Count > 0 ? _days[_days.Count - 1] : null;

        internal void Record(int day, FacilityState hall, float reputation)
        {
            if (hall == null) return;
            Add(new DayStats
            {
                Day = day, Members = hall.Members, Capacity = hall.Capacity, Visitors = hall.LastDayVisitors,
                Joined = hall.LastDayJoined, Left = hall.LastDayLeft,
                MemberHappiness = hall.MemberHappiness, VisitorHappiness = hall.VisitorHappiness, Reputation = reputation,
            });
        }

        void Add(DayStats d)
        {
            _days.Add(d);
            while (_days.Count > MaxDays) _days.RemoveAt(0);
        }

        /// <summary>Members who left over the last <paramref name="days"/> days.</summary>
        public int LeftInLast(int days)
        {
            int n = 0;
            for (int i = Math.Max(0, _days.Count - days); i < _days.Count; i++) n += _days[i].Left;
            return n;
        }

        internal List<DayStatsSaveData> ToSaveData()
        {
            var list = new List<DayStatsSaveData>(_days.Count);
            foreach (var d in _days)
                list.Add(new DayStatsSaveData
                {
                    day = d.Day, members = d.Members, capacity = d.Capacity, visitors = d.Visitors, joined = d.Joined, left = d.Left,
                    memberHappiness = d.MemberHappiness, visitorHappiness = d.VisitorHappiness, reputation = d.Reputation,
                });
            return list;
        }

        internal void Restore(List<DayStatsSaveData> saved)
        {
            _days.Clear();
            if (saved == null) return;
            foreach (var s in saved)
                if (s != null)
                    Add(new DayStats
                    {
                        Day = s.day, Members = s.members, Capacity = s.capacity, Visitors = s.visitors, Joined = s.joined, Left = s.left,
                        MemberHappiness = s.memberHappiness, VisitorHappiness = s.visitorHappiness, Reputation = s.reputation,
                    });
        }
    }
}
