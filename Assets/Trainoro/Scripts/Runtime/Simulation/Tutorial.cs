using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>What to press for a step: the name of a button and what the card says while that button is on screen.</summary>
    public struct TutorialTarget
    {
        public string Name, Text;
        public TutorialTarget(string name, string text) { Name = name; Text = text; }
    }

    /// <summary>One card of the guided tutorial, or a one-time hint.</summary>
    public sealed class TutorialStep
    {
        public string Id, Title;
        /// <summary>Said when none of the <see cref="Targets"/> is on screen. Mouse text only where it differs.</summary>
        public string Text, MouseText;
        /// <summary>Most specific first: the first one on screen gets the ring and its text is shown.</summary>
        public TutorialTarget[] Targets = Array.Empty<TutorialTarget>();
        /// <summary>Step: already true in the club → done. Hint: true → time to show it.</summary>
        public Func<ClubSimulation, bool> When;
        /// <summary>The step is done when the screen reports this (<see cref="Tutorial.Report"/>).</summary>
        public string Event;
        /// <summary>Only to read: the card's button is NEXT.</summary>
        public bool Read;
    }

    [Serializable]
    public class TutorialSaveData
    {
        /// <summary>False in saves from before the tutorial: that club needs no first steps.</summary>
        public bool saved;
        /// <summary>Id of the step in progress; empty: finished.</summary>
        public string step;
        public bool tipsOff;
        public List<string> seen = new List<string>();
    }

    /// <summary>
    /// UI-015: the first ten minutes step by step, then one-time hints when something new opens up. Holds only which card
    /// is due; <c>TutorialUI</c> shows it. It never pays, blocks or changes the club: the goals stay as they are.
    /// </summary>
    public sealed class Tutorial
    {
        /// <summary>A club this old that was saved before the tutorial existed knows its way: no hints either.</summary>
        public const int KnowsItAllDay = 30;

        public static readonly IReadOnlyList<TutorialStep> Steps = new List<TutorialStep>
        {
            new TutorialStep
            {
                Id = "look", Title = "Look around your hall", Event = "camera",
                Text = "Drag with one finger to move. Pinch with two fingers to zoom, or use the + and - buttons.",
                MouseText = "Hold the right mouse button to move, scroll to zoom, or use the + and - buttons.",
            },
            new TutorialStep
            {
                Id = "table", Title = "Place a second table",
                When = s => (s.MainFacility?.Tables ?? 0) >= 2,
                Text = "Put your finger on the hall floor and move it: the table follows. Green is the best spot.",
                MouseText = "Move the table over the hall floor. Green is the best spot. Click to place it.",
                Targets = new[]
                {
                    new TutorialTarget("BuildCanvas/Place", "This spot is good. Tap Place."),
                    new TutorialTarget("BuildCanvas/Card_table_club", "Choose the club table. More tables give room for more members."),
                    new TutorialTarget("BuildCanvas/Tab_Tables", "Open the Tables page."),
                    new TutorialTarget("BuildCanvas/ShopButton", "Everything for your hall is in the SHOP. Open it to buy a table."),
                    new TutorialTarget("BuildCanvas/DoneButton", "Press DONE to leave EDIT HALL. New things are in the SHOP."),
                },
            },
            new TutorialStep
            {
                Id = "hall", Title = "See how your hall is doing", Event = "panel",
                Text = "Open the hall panel at the top right.",
                Targets = new[]
                {
                    new TutorialTarget("BuildCanvas/Cancel", "Your new table is ready. Tap Done."),
                    new TutorialTarget("TycoonCanvas/OpenHall", "Tap your hall's name: it shows members, income and happiness."),
                },
            },
            new TutorialStep
            {
                Id = "prices", Title = "Happy members stay", Read = true,
                Text = "Members pay a fee every day. They leave when they are unhappy, so keep the prices fair: FAIR PRICES does it for you.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/AutoPrices", null) },
            },
            new TutorialStep
            {
                Id = "squad", Title = "Sign three squad players",
                // Someone short of money, or with nobody left to sign, is not kept waiting.
                When = s => s.Club.Players.Count >= s.League.Settings.teamSize || (s.Club.Players.Count > 0 && s.Club.PlayerCandidates.Count == 0),
                Text = "Your team needs three players for league matches. Look in CLUB, TEAM, Transfers.",
                Targets = new[]
                {
                    new TutorialTarget("ClubCanvas/Sign", "Sign three players: a team needs three for a league match."),
                    new TutorialTarget("ClubCanvas/Tab_Transfers", "Open Transfers: here you find new players."),
                    new TutorialTarget("ClubCanvas/Group_Team", "Open TEAM: these players play for your club in the league."),
                    new TutorialTarget("TycoonCanvas/OpenClub", "Your club needs a team. Open CLUB."),
                },
            },
            new TutorialStep
            {
                Id = "walk", Title = "Walk through your club", Event = "walk",
                Text = "Use the walking figure at the right edge.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/WalkMode", "You are the manager. Tap the walking figure to go into the hall yourself.") },
            },
            new TutorialStep
            {
                Id = "talk", Title = "Talk to someone", Event = "talk",
                Text = "Left thumb: walk. Drag on the right: look. Go close to a person until a TALK button appears.",
                MouseText = "Walk with W A S D, hold the right mouse button to look. Go close to a person until a TALK button appears.",
                Targets = new[]
                {
                    new TutorialTarget("TycoonCanvas/Talk", "Tap this button to talk. A chat makes people happier. Here you can also fix worn tables and coach."),
                    new TutorialTarget("TycoonCanvas/WalkMode/tycoon", "Tap the walking figure again to go into the hall."),
                },
            },
            new TutorialStep
            {
                Id = "play", Title = "Play a match yourself", // PACE-001: the best part of the hall should not be missed
                When = s => s.Club.ManagerWins + s.Club.ManagerLosses > 0,
                Text = "Walk to a table until a PLAY button appears. Join a game there, or a member comes over.",
                Targets = new[]
                {
                    new TutorialTarget("TycoonCanvas/Play", "Tap PLAY for a short match: the first to 5 points wins. Swipe when the ball bounces on your side."),
                    new TutorialTarget("TycoonCanvas/WalkMode/tycoon", "Tap the walking figure again to go into the hall."),
                },
            },
            new TutorialStep
            {
                Id = "match", Title = "Your first league match", Event = "match",
                Text = "Your team plays every week. You will see the result here.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/Speed_4x", "Your team plays every week. Make the days go faster with these buttons.") },
            },
            new TutorialStep
            {
                Id = "end", Title = "The club is yours", Read = true,
                Text = "New teams often lose at first: your players get better with training. Now follow the goals here, each one pays a reward. The game saves by itself every day.",
            },
        };

        public static readonly IReadOnlyList<TutorialStep> Hints = new List<TutorialStep>
        {
            new TutorialStep
            {
                Id = "worn", Title = "A table is getting worn", When = s => HasWornTable(s.MainFacility),
                Text = "Worn tables make members unhappy. Go to it in walk mode and press FIX: that is free. Later, hire maintenance staff in CLUB, Staff.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/WalkMode/tycoon", null) },
            },
            new TutorialStep
            {
                Id = "coach", Title = "Time for a coach",
                When = s => (s.MainFacility?.Members ?? 0) >= 15 && s.Ledger.Money >= 600 && !HasCoach(s) && s.MainFacility.CoachPays, // PACE-001: not while the wage is more than the coach brings in
                Text = "You can pay a club coach now. Coaches make members happier. They cost wages every day. See CLUB, Staff.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/OpenClub", null) },
            },
            new TutorialStep
            {
                Id = "upgrade", Title = "Your hall can grow",
                When = s => s.MainFacility != null && s.MainFacility.Level == 1 && s.MainFacility.CanUpgrade(s.Ledger, out _),
                Text = "You have the money for a better hall. It allows better tables and higher prices. Press Upgrade at the bottom of the hall panel.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/OpenHall", null) },
            },
            new TutorialStep
            {
                Id = "sponsor", Title = "A sponsor is interested", When = s => s.Club.Sponsors.AnyOtherOffer && s.Club.Sponsors.OthersCount == 0,
                Text = "Sponsors pay you every day. Compare the offers in CLUB, MONEY, Sponsors. An offer goes away after some days.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/OpenClub", null) },
            },
            new TutorialStep
            {
                Id = "rooms", Title = "Build rooms", When = s => s.MainFacility != null && s.MainFacility.Level >= 2,
                Text = "A café or showers bring more members. Press EDIT HALL, then ROOMS, and pick a ready-made room.",
                Targets = new[] { new TutorialTarget("BuildCanvas/RoomsButton", null), new TutorialTarget("BuildCanvas/EditButton", null) },
            },
            new TutorialStep
            {
                Id = "region", Title = "Buy another club", When = CanBuyAClub,
                Text = "You can buy a second club. Open REGION: the map shows every club, its price and what it earns. Keep some money for wages.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/OpenRegion", null) },
            },
            new TutorialStep
            {
                Id = "crown", Title = "Crown Bay is waiting", When = CanPayCrownStage,
                Text = "You can pay for a stage of Crown Bay, the biggest club in the region. Every stage helps your club at once. See REGION.",
                Targets = new[] { new TutorialTarget("TycoonCanvas/OpenRegion", null) },
            },
        };

        readonly HashSet<string> _seen = new HashSet<string>();
        int _step;

        /// <summary>The step in progress; null when finished or switched off.</summary>
        public TutorialStep Current => TipsOff || _step >= Steps.Count ? null : Steps[_step];
        public int StepNumber => _step + 1;
        public bool Finished => _step >= Steps.Count;
        public bool TipsOff { get; private set; }
        public bool Seen(string hint) => _seen.Contains(hint);

        /// <summary>Moves past steps the club has already done. True when the card changed.</summary>
        public bool Check(ClubSimulation sim)
        {
            int before = _step;
            while (Current != null && Current.When != null && Current.When(sim)) _step++;
            return _step != before;
        }

        /// <summary>The screen saw something ("panel", "walk", "talk", "match"…). Only what the current step asks for counts.</summary>
        public bool Report(string what)
        {
            var c = Current;
            if (c == null || c.Event == null || c.Event != what) return false;
            _step++;
            return true;
        }

        /// <summary>NEXT or SKIP STEP.</summary>
        public void Next() { if (!Finished) _step++; }

        /// <summary>END TUTORIAL: the hints stay.</summary>
        public void Finish() => _step = Steps.Count;

        /// <summary>SETTINGS: from the first step again; what the club already has is passed over.</summary>
        public void Restart() { _step = 0; TipsOff = false; _seen.Clear(); }

        public void SetTips(bool on) => TipsOff = !on;

        /// <summary>The hint that is due (after the steps, each one once); null: none.</summary>
        public TutorialStep DueHint(ClubSimulation sim)
        {
            if (TipsOff || !Finished || sim == null || sim.GameOver) return null;
            // MAINT-010: worn or broken tables come first; no tip may cover that alert (or say "upgrade the hall" instead).
            bool tables = sim.MainFacility != null && sim.MainFacility.TableTrouble.level != TableLevel.Fine;
            foreach (var h in Hints) if (!_seen.Contains(h.Id) && (!tables || h.Id == "worn") && h.When(sim)) return h;
            return null;
        }

        public void MarkSeen(TutorialStep hint) { if (hint != null) _seen.Add(hint.Id); }

        /// <summary>An experienced player (a new club after GAME OVER): nothing to explain.</summary>
        public void KnowsItAll() { Finish(); foreach (var h in Hints) _seen.Add(h.Id); }

        public TutorialSaveData ToSaveData() => new TutorialSaveData
        {
            saved = true, step = Finished ? "" : Steps[_step].Id, tipsOff = TipsOff, seen = new List<string>(_seen),
        };

        public void Restore(TutorialSaveData d, int day)
        {
            _seen.Clear();
            TipsOff = false;
            if (d == null || !d.saved) // a club from before the tutorial
            {
                Finish();
                if (day >= KnowsItAllDay) KnowsItAll();
                return;
            }
            TipsOff = d.tipsOff;
            if (d.seen != null) foreach (var s in d.seen) if (!string.IsNullOrEmpty(s)) _seen.Add(s);
            _step = Steps.Count; // also for a step this version no longer has
            if (!string.IsNullOrEmpty(d.step)) for (int i = 0; i < Steps.Count; i++) if (Steps[i].Id == d.step) _step = i;
        }

        static bool HasWornTable(FacilityState f)
        {
            if (f == null) return false;
            foreach (var i in f.Layout.Items) if (i.Definition.isTable && i.Condition < 80f) return true;
            return false;
        }

        static bool HasCoach(ClubSimulation s)
        {
            foreach (var c in s.Club.Coaches) if (c.Role == CoachRole.Club) return true;
            return false;
        }

        static bool CanBuyAClub(ClubSimulation s)
        {
            if (s.Facilities.Count > 1) return false;
            foreach (var c in s.MapClubs) if (!c.Ours && !c.HasStages && !c.Definition.home && s.Ledger.Money >= c.Price) return true;
            return false;
        }

        static bool CanPayCrownStage(ClubSimulation s)
        {
            if (s.Facilities.Count < 2) return false; // first another club: the region hint explains the map
            foreach (var c in s.MapClubs) if (!c.Ours && c.HasStages && c.StagesPaid == 0 && s.Ledger.Money >= c.NextPrice) return true;
            return false;
        }
    }
}
