using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// DECOR-001: fans on the gallery (<see cref="HallDecor"/>). A few regulars are always there, all seats are taken round a
    /// home match. They clap now and then, and cheer when the club has won. Only for the eye; they sit there from the start.
    /// </summary>
    public partial class ClubLifeDirector
    {
        readonly List<Person> _fans = new List<Person>();
        readonly List<Renderer> _fanRenderers = new List<Renderer>();
        HallDecor _decor;
        float _nextFanCheck, _nextClap;
        bool _fansHidden;
        int _fanMatchDay = -1;

        void UpdateFans()
        {
            if (_hall != null && (_decor == null || _decor.gameObject != _hall.gameObject)) { _decor = _hall.GetComponent<HallDecor>(); DropFans(); }
            if (_decor == null) return;
            if (Time.time >= _nextFanCheck) { _nextFanCheck = Time.time + 1.5f; SeatFans(); }
            if (_fans.Count == 0) return;
            if (_decor.GalleryVisible == _fansHidden) HideFans(!_decor.GalleryVisible);
            if (Time.time < _nextClap) return;
            _nextClap = Time.time + Random.Range(5f, 12f);
            foreach (var p in _fans) if (Random.value < 0.4f) p.React(Random.value < 0.25f ? CharacterKit.Cheer : CharacterKit.Clap, Random.Range(1.6f, 2.6f));
        }

        int FansWanted()
        {
            int seats = _decor.FanSeats.Count;
            if (seats == 0 || GameBootstrap.Visiting) return 0;
            var lg = _sim.League;
            var next = lg.Started ? lg.NextOpponentPairing() : null;
            bool match = _hall.State == _sim.MainFacility && ((next.HasValue && next.Value.home == League.Us && lg.RoundDay(lg.RoundsPlayed) - _sim.Day <= 1) || _sim.Day - _fanMatchDay <= 1);
            return match ? seats : Mathf.Min(seats, 2 + _hall.State.Members / 25);
        }

        void SeatFans()
        {
            // A rebuild of the match day sends everybody away; a new gallery has other seats.
            if (_fans.Exists(p => p.Current != Person.State.Sitting) || (_fans.Count > 0 && !_decor.FanSeats.Exists(s => Person.IsAt(_fans[0].transform.position, s, 0.05f)))) DropFans();
            int want = FansWanted();
            while (_fans.Count > want) { var p = _fans[_fans.Count - 1]; _fans.RemoveAt(_fans.Count - 1); Release(p); }
            while (_fans.Count < want)
            {
                var p = CrowdPerson();
                if (p == null) return;
                int i = _fans.Count, n = _decor.FanSeats.Count, seat = (n / 2 + (i % 2 == 0 ? i / 2 : -(i / 2 + 1)) + n) % n; // from the middle outwards
                p.Spawn(_entrance, false, _squadShirt); // in the club's colours
                p.SetBatVisible(false);
                p.Owner = _crowdTag;
                p.DisplayName = NameGenerator.FirstName(_nameSeed++);
                p.Sit(_decor.FanSeats[seat], _decor.FanFacing, _decor.FanLift);
                _fans.Add(p);
                HideFans(!_decor.GalleryVisible);
            }
        }

        void DropFans()
        {
            foreach (var p in _fans) Release(p);
            _fans.Clear();
        }

        void Release(Person p)
        {
            Hide(p, false);
            if (p.Current == Person.State.Pooled) return;
            p.Owner = null;
            p.Despawn();
        }

        void HideFans(bool hide)
        {
            _fansHidden = hide;
            foreach (var p in _fans) Hide(p, hide);
        }

        void Hide(Person p, bool hide)
        {
            if (p == null) return;
            p.GetComponentsInChildren(true, _fanRenderers);
            foreach (var r in _fanRenderers) r.forceRenderingOff = hide;
        }

        /// <summary>A league match of the club is over: full gallery for a day, and a cheer when it was won.</summary>
        void FansSawMatch(MatchResult m, int money)
        {
            if (m.HomeId != League.Us) return;
            _fanMatchDay = _sim.Day;
            if (m.Won(League.Us)) foreach (var p in _fans) p.React(CharacterKit.Cheer, Random.Range(3f, 5f));
        }
    }
}
