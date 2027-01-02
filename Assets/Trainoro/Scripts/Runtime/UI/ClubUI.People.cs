using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022 step 2: everybody in the club as a card with a portrait: youth, scouted and market players, teams, coaches, hall staff.</summary>
    public partial class ClubUI
    {
        const float Face = 178f, CandidateHeight = 384f;

        static PictureActor Actor(RivalPlayer p, RivalClub r) => new PictureActor { Id = p.Id, Name = p.Name, Wear = r == null ? PictureWear.Member : r.OwnedByUs ? PictureWear.Ours : PictureWear.Theirs };
        static PictureActor Actor(Coach c) => new PictureActor { Id = c.Id, Name = c.Name, Wear = PictureWear.Coach, Coach = c.Role, CoachFace = c.Face };
        static PictureActor Actor(StaffMember s) => new PictureActor { Id = s.Id, Name = s.Name, Wear = PictureWear.Staff, Job = s.Job };

        Transform PeopleGrid(float height, bool side = false)
        {
            _cardWidth = FitWidth(PageWidth(side), 264f);
            return CardGrid(_cardWidth, height);
        }

        RectTransform PersonCard(Transform grid, string name, PictureActor who, RivalClub team, Action tap = null)
        {
            var c = Card("Person", grid, tap);
            FaceAt(c, who, team, 14f, 14f, _cardWidth - 28f, Face);
            Label(c, name, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 16f, 198f, _cardWidth - 32f, 32f);
            return c;
        }

        /// <summary>The large skill number with its bar, as on the squad's cards.</summary>
        void SkillPart(Transform card, float skill, int potential, int age)
        {
            Label(card, $"{skill:0}", 42, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 16f, 230f, 76f, 50f);
            Label(card, $"up to {potential}  ·  age {age}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 94f, 230f, _cardWidth - 110f, 26f);
            BarAt(card, 94f, 260f, _cardWidth - 112f, 16f, Accent, skill / 100f, potential / 100f);
        }

        // ------------------------------------------------------------------ Youth (YOUTH-001)

        void BuildYouth()
        {
            var y = _sim.Youth;
            if (!y.Enabled) { Hero("youth", "YOUTH GROUP", "This club has no youth group."); return; }
            if (!y.IsOpen)
            {
                Hero("youth", "YOUTH GROUP", $"Children from {9} years learn table tennis in your club, grow up here and can join the squad at {Youth.SquadAge}, without a signing fee and with a low wage. ${Youth.CostPerChild} a day for each child.",
                    $"Start a youth group  ${Youth.OpenPrice:N0}", "youth", _sim.Ledger.CanAfford(Youth.OpenPrice), () =>
                    {
                        if (!y.TryOpen()) return;
                        ClubAudio.Ui(Sfx.UiGoal); Celebrate.Win(); Toast("The first two children are here!");
                    });
                return;
            }

            float w = (PageWidth(false) - 24f) / 3f; const float h = 158f;
            var board = Board(h);
            var group = CardAt(board, "Group", 0f, w, h);
            IconAt(group, "youth", Gold, 22f, 24f, 92f);
            Label(group, $"{y.Children.Count} of {Youth.Places} children", 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 136f, 22f, w - 156f, 38f);
            Label(group, $"${y.DayCost}/day", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 136f, 62f, w - 156f, 28f);
            if (y.Graduates > 0) Label(group, $"Grown up into the squad: {y.Graduates}", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Positive, 136f, 96f, w - 156f, 28f);

            int cup = Math.Max(0, y.NextCupDay - _sim.Day);
            var c = CardAt(board, "Cup", w + 12f, w, h);
            IconAt(c, "trophy", Gold, 22f, 24f, 92f);
            Label(c, cup == 1 ? "Youth cup tomorrow" : $"Youth cup in {cup} days", 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 136f, 22f, w - 156f, 38f);
            Lines(c, "Your best three play against seven other clubs", 18, ArcadeKit.OnBlue, 136f, 62f, w - 156f, 46f);
            string was = y.LastCupPlace > 0 ? y.CupsWon > 0 ? $"Last time: place {y.LastCupPlace}  ·  Won: {y.CupsWon}" : $"Last time: place {y.LastCupPlace}" : null;
            if (was != null) Label(c, was, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 136f, 112f, w - 156f, 28f);

            var m = CardAt(board, "Mentor", (w + 12f) * 2f, w, h);
            if (y.Mentor != null) FaceAt(m, Actor(y.Mentor), null, 16f, 16f, 112f, 124f); else IconAt(m, "members", new Color(1f, 1f, 1f, 0.4f), 26f, 30f, 88f);
            Label(m, y.Mentor != null ? $"Mentor: {y.Mentor.Name}" : "No mentor", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 144f, 14f, w - 160f, 34f);
            Lines(m, y.Mentor != null ? "The children learn 35 % faster, the mentor trains 15 % slower" : "A squad player can look after the children", 18, ArcadeKit.OnBlue, 144f, 48f, w - 160f, 44f);
            CardButton(m, y.Mentor != null ? "Another mentor" : "Choose a mentor", "members", ButtonBlue, C.Players.Count > 0, () => y.SetMentor(NextMentor()), 144f, Mathf.Min(300f, w - 160f), 12f);

            var grid = PeopleGrid(448f);
            foreach (var child in y.Children)
            {
                int id = child.id; var k = child;
                var card = PersonCard(grid, k.name, new PictureActor { Id = k.id, Name = k.name, Wear = PictureWear.Ours }, null);
                SkillsButton(card, new SkillsOf { child = k });
                if (k.age >= Youth.LeaveAge - 1) Badge(card, "Leaves soon", Warning, 20f, 20f, 146f);
                SkillPart(card, k.skill, k.potential, k.age);
                Label(card, $"<color=#{Hex(Positive)}>+{y.DailyGain(k):0.00}</color>/day", 18, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 16f, 282f, _cardWidth - 32f, 24f);
                if (C.TraitsEnabled) Label(card, PlayerTraits.Title(k.Trait), 18, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 16f, 304f, _cardWidth - 32f, 24f);
                int wait = y.LessonWait(k);
                CardButton(card, wait > 0 ? $"Lesson {wait}d" : "Lesson", "play_tt", ButtonBlue, wait == 0 && k.skill < k.potential, () =>
                {
                    string weak = Loc.T(Attributes.Name(Athlete.Of(k).Weakest));
                    if (y.TryLesson(id)) { ClubAudio.Ui(Sfx.UiConfirm); Toast(C.AttributesEnabled ? $"You play with {k.name}: {weak} gets better" : $"You play with {k.name}: skill {k.skill:0}"); }
                }, 14f, _cardWidth - 28f, 70f);
                bool can = y.CanMoveUp(k, out string reason);
                CardButton(card, can ? "To the squad" : reason, can ? "upgrade" : null, Accent, can, () =>
                {
                    var p = y.TryMoveUp(id);
                    if (p == null) return;
                    Celebrate.Win(); Toast($"{p.Name} moves up to the squad!");
                }, 14f, _cardWidth - 28f);
            }
            int free = Youth.Places - y.Children.Count;
            if (free > 0) EmptyCard(grid, 448f, "youth", free == 1 ? "1 free place" : $"{free} free places", "New children come by themselves");
        }

        /// <summary>A pale card for places nobody has taken.</summary>
        void EmptyCard(Transform grid, float h, string icon, string title, string text, Action tap = null)
        {
            var card = Card("FreePlace", grid, tap);
            card.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.35f);
            IconAt(card, icon, new Color(1f, 1f, 1f, 0.7f), _cardWidth * 0.5f - 40f, h * 0.5f - 86f, 80f);
            Label(card, title, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, 16f, h * 0.5f + 8f, _cardWidth - 32f, 32f);
            Lines(card, text, 18, ArcadeKit.OnBlue, 16f, h * 0.5f + 42f, _cardWidth - 32f, 52f, TextAnchor.UpperCenter);
        }

        // ------------------------------------------------------------------ Transfers

        void BuildTransfers()
        {
            var lg = _sim.League;
            if (NoTeam("TRANSFERS")) return;
            bool open = _sim.LeagueEnabled && lg.Started;
            if (!IsMain) { if (open) BuildTeamTransfers(_team); else Hero("transfer", "TRANSFER MARKET", "Players can be bought and sold once the league has started."); return; }
            int day = _sim.Day;
            if (open && Market.Offers.Count > 0) { Offers(day); Gap(8); } // they wait for an answer
            BuildScouted();
            Gap(8);
            if (!open) { Hero("transfer", "TRANSFER MARKET", "Players can be bought and sold once the league has started."); return; }
            PlayersToBuy(day);
            Gap(8);
            News(null);
        }

        void BuildTeamTransfers(RivalClub r)
        {
            int day = _sim.Day;
            Note(r.OwnedByUs ? "This club's players can move to your main squad for free, and squad players can be sent here."
                             : $"{r.Name} can spend {TrainingHallUI.MoneyText(Math.Max(0, r.Money))} on players.");
            if (!r.OwnedByUs) { Offers(day, r.Id); Gap(8); }
            Heading($"PLAYERS OF {r.Name.ToUpperInvariant()}");
            TeamPlayers(r);
            if (r.OwnedByUs) SendPlayers(r);
            Gap(8);
            News(r.Name);
        }

        void Offers(int day, int from = -1)
        {
            var lg = _sim.League;
            Heading(from < 0 ? "OFFERS FOR YOUR PLAYERS" : "ITS OFFERS FOR YOUR PLAYERS");
            Transform grid = null; float w = FitWidth(PageWidth(false), 620f);
            foreach (var o in Market.Offers)
            {
                ClubPlayer p = null;
                foreach (var q in C.Players) if (q.Id == o.PlayerId) p = q;
                var c = lg.Rival(o.ClubId);
                if (p == null || c == null || (from >= 0 && c.Id != from)) continue;
                int value = Market.ValueOf(p), id = o.Id, left = Math.Max(0, o.ExpiresDay - day);
                if (grid == null) grid = CardGrid(w, 220f);
                var card = Card("Offer", grid, null);
                FaceAt(card, Actor(p), null, 14f, 14f, 168f, 188f);
                float x = 198f, half = w - x - 20f;
                Label(card, p.Name, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 12f, half - 130f, 32f);
                Label(card, $"{Days(left)} left", 18, TextAnchor.MiddleRight, FontStyle.Bold, left < 3 ? Warning : ArcadeKit.OnBlue, w - 150f, 12f, 130f, 32f);
                Label(card, $"skill {p.Skill:0}/{p.Potential}, age {p.Age}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 42f, half * 0.6f, 24f);
                if (Market.UpsetsPlayer(o)) Label(card, "wants to go", 18, TextAnchor.MiddleRight, FontStyle.Bold, Warning, x + half * 0.6f, 42f, half * 0.4f, 24f);
                LogoAt(card, _sim.EmblemOf(c), x, 72f, 62f);
                Label(card, c.Name, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x + 74f, 72f, half * 0.55f - 74f, 30f);
                Label(card, $"{lg.Settings.divisions[c.Division].title} league", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x + 74f, 102f, half * 0.55f - 74f, 26f);
                Label(card, $"${o.Amount:N0}", 32, TextAnchor.MiddleRight, FontStyle.Bold, Gold, x + half * 0.55f, 70f, half * 0.45f, 38f);
                Label(card, $"{o.Amount * 100f / Math.Max(1, value):0}% of value", 18, TextAnchor.MiddleRight, FontStyle.Bold, o.Amount >= value ? Positive : Warning, x + half * 0.55f, 106f, half * 0.45f, 24f);
                float b = (half - 20f) / 3f;
                CardButton(card, "Refuse", null, ButtonDark, true, () => Market.Refuse(id), x, b, 16f, Sfx.UiBack);
                CardButton(card, "Ask more", null, ButtonDark, !o.Countered, () => { Market.TryAskMore(id, out string answer); Toast(answer); }, x + b + 10f, b);
                void Sell()
                {
                    if (Market.TryAccept(id, _sim.Day, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"{p.Name} sold for ${o.Amount:N0}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                }
                CardButton(card, "Sell", "sell", Accent, true, () =>
                {
                    if (p.Lesson == null) { Sell(); return; }
                    AskOver("SELL PLAYER", $"{p.Name} is having a lesson: the ${p.Lesson.cost:N0} for it are lost.", "Keep", "Sell", Accent, true, Sell); // TRAIN-001
                }, x + (b + 10f) * 2f, b);
            }
            if (grid == null) Note("No offers.");
        }

        /// <summary>Young players the scout has found.</summary>
        void BuildScouted()
        {
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            var head = NewRow(50f);
            HeadCell(head, "SCOUTED PLAYERS", 22, FontStyle.Bold, Accent);
            HeadCell(head, $"new in {Days(days)}", 20, FontStyle.Normal, Muted);
            Flex(head);
            InfoButton(head, "SCOUTED PLAYERS", "The light part of a bar is what a player can still learn. Replace players who can't get better: sign a stronger one, then release the weakest.\n\nThe scout finds better prospects when your reputation grows.");
            if (C.PlayerCandidates.Count == 0) { Note("All prospects signed. The scout reports again next week."); return; }
            var grid = PeopleGrid(CandidateHeight);
            foreach (var p in C.PlayerCandidates)
            {
                var card = PersonCard(grid, p.Name, new PictureActor { Id = p.Id, Name = p.Name, Wear = PictureWear.Member }, null);
                SkillsButton(card, new SkillsOf { squad = p });
                if (p.FromAcademy) Badge(card, "Star academy trial", Positive, 20f, 20f, _cardWidth - 40f);
                SkillPart(card, p.Skill, p.Potential, p.Age);
                bool can = C.CanSign(p, _sim.Ledger, out string reason);
                Lines(card, can ? $"wage ${p.Wage}/day" : reason, 18, can ? ArcadeKit.OnBlue : Warning, 16f, 282f, _cardWidth - 32f, 32f, TextAnchor.MiddleLeft);
                int id = p.Id;
                CardButton(card, $"Sign  ${C.PlayerSigningFee(p):N0}", "plus", Accent, can, () =>
                {
                    if (_sim.TrySignPlayer(id, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Signed {p.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                }, 14f, _cardWidth - 28f).name = "Sign"; // the tutorial points at it
            }
        }

        void PlayersToBuy(int day)
        {
            var tabs = NewRow(50f);
            HeadCell(tabs, "TRANSFER MARKET", 22, FontStyle.Bold, Accent);
            string[] names = { "Would join you", "Talents", "No club", "Everybody" };
            for (int i = 0; i < names.Length; i++)
            {
                var f = (MarketFilter)i;
                SmallButton(tabs, names[i], 170, f == _filter ? Accent : ButtonDark, true, () => { _filter = f; _marketPage = 0; _dirty = true; });
            }
            var list = new List<(RivalClub club, RivalPlayer player)>();
            if (_filter != MarketFilter.FreeAgents)
                foreach (var c in _sim.League.Clubs)
                    foreach (var p in c.Players)
                    {
                        if (c.OwnedByUs && _filter != MarketFilter.All) continue;
                        if (_filter == MarketFilter.Talents && (p.Age > 21 || p.Potential < p.Skill + 8f)) continue;
                        if (_filter != MarketFilter.All && !Market.Interested(p, c, out _, out _)) continue;
                        list.Add((c, p));
                    }
            foreach (var p in Market.FreeAgents) if (_filter != MarketFilter.CanCome || Market.Interested(p, null, out _, out _))
                if (_filter != MarketFilter.Talents || p.Age <= 21 && p.Potential >= p.Skill + 8f) list.Add((null, p));
            bool talents = _filter == MarketFilter.Talents;
            var now = new HashSet<int>(); // DR-129: who can be bought right now comes first
            if (_filter != MarketFilter.All) foreach (var (c, p) in list) if (Market.CanBuy(c, p, day, out _)) now.Add(p.Id);
            list.Sort((a, b) =>
            {
                int first = now.Contains(b.player.Id).CompareTo(now.Contains(a.player.Id));
                return first != 0 ? first : talents ? b.player.Potential.CompareTo(a.player.Potential) : b.player.Skill.CompareTo(a.player.Skill);
            });
            _cardWidth = FitWidth(PageWidth(false), 264f);
            int onPage = 2 * Mathf.Max(1, Mathf.RoundToInt((PageWidth(false) + 12f) / (_cardWidth + 12f))); // two full lines of cards
            int pages = Math.Max(1, (list.Count + onPage - 1) / onPage);
            _marketPage = Mathf.Clamp(_marketPage, 0, pages - 1);
            Flex(tabs);
            Cell(tabs, $"{_marketPage + 1} / {pages}", 90, 20, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            SmallButton(tabs, "<", 60, ButtonDark, _marketPage > 0, () => { _marketPage--; _dirty = true; });
            SmallButton(tabs, ">", 60, ButtonDark, _marketPage < pages - 1, () => { _marketPage++; _dirty = true; });
            InfoButton(tabs, "TRANSFER MARKET", "The market is open every day. Clubs bid for the players you list on the Squad page, and bigger clubs may ask for your best ones.");
            if (list.Count == 0) { Note("Nobody here at the moment."); return; }
            var grid = CardGrid(_cardWidth, 416f);
            for (int i = _marketPage * onPage; i < Math.Min(list.Count, (_marketPage + 1) * onPage); i++) MarketCard(grid, list[i].club, list[i].player, day, null);
        }

        /// <summary>A player of another club (or without one), with what can be done: buy, and for our own teams line-up and training.</summary>
        void MarketCard(Transform grid, RivalClub c, RivalPlayer p, int day, Action<RectTransform> more, bool showClub = true)
        {
            int price = c != null ? Market.AskingPrice(c, p) : Market.FreeAgentFee(p), id = p.Id;
            bool own = c != null && c.OwnedByUs, can = Market.CanBuy(c, p, day, out string why);
            Market.Interested(p, c, out int wage, out _);
            var card = PersonCard(grid, p.Name, Actor(p, c), c);
            SkillsButton(card, new SkillsOf { player = p, club = c });
            if (c != null && showClub) LogoAt(card, _sim.EmblemOf(c), _cardWidth - 68f, 20f, 48f);
            SkillPart(card, p.Skill, p.Potential, p.Age);
            if (showClub) Label(card, c == null ? "No club" : $"{c.Name}  ·  {_sim.League.Settings.divisions[c.Division].title}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 16f, 284f, _cardWidth - 32f, 24f);
            more?.Invoke(card);
            float w = _cardWidth - 28f;
            if (!own)
            {
                float y = showClub ? 308f : 284f;
                Label(card, $"${price:N0}", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 16f, y, w * 0.52f, 34f);
                Label(card, $"wage ${wage:N0}/day", 18, TextAnchor.MiddleRight, FontStyle.Normal, ArcadeKit.OnBlue, 14f + w * 0.52f, y, w * 0.48f - 2f, 34f);
            }
            if (!can)
            {
                var t = Lines(card, why, 18, Warning, 16f, 0f, w - 4f, 50f, TextAnchor.MiddleCenter);
                Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(16f, 16f), new Vector2(w - 4f, 50f));
                return;
            }
            bool sure = _buyAsked == id && Time.unscaledTime < _buyAskedUntil; // two taps: it can be a lot of money
            bool haggle = c != null && !own;
            float half = haggle ? (w - 8f) / 2f : w;
            if (haggle) CardButton(card, "Offer 85%", null, ButtonDark, true, () => Buy(id, p.Name, true), 14f, half);
            CardButton(card, own ? "To my squad" : sure ? "Sure?" : "Buy", own ? "transfer" : null, sure ? Accent : ButtonBlue, true, () =>
            {
                if (own || sure) { _buyAsked = 0; Buy(id, p.Name, false); }
                else { _buyAsked = id; _buyAskedUntil = Time.unscaledTime + 5f; _dirty = true; }
            }, 14f + w - half, half);
        }

        /// <summary>On the page of a club we own: squad players who could play for it.</summary>
        void SendPlayers(RivalClub to)
        {
            if (C.Players.Count == 0) return;
            Gap(6);
            Heading("SEND A SQUAD PLAYER HERE");
            var grid = PeopleGrid(350f);
            foreach (var p in C.Players)
            {
                int id = p.Id;
                var card = PersonCard(grid, p.Name, Actor(p), null);
                SkillPart(card, p.Skill, p.Potential, p.Age);
                void Send()
                {
                    if (Market.TrySendTo(id, to, _sim.Day, out string r)) Toast($"{p.Name} now plays for {to.Name}");
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                }
                CardButton(card, "Send", "transfer", ButtonBlue, true, () =>
                {
                    if (p.Lesson == null) { Send(); return; }
                    AskOver("SEND PLAYER", $"{p.Name} is having a lesson: the ${p.Lesson.cost:N0} for it are lost.", "Keep", "Send", Accent, true, Send); // KI-229
                }, 14f, _cardWidth - 28f);
            }
        }

        // ------------------------------------------------------------------ A club's team

        void TeamPlayers(RivalClub r)
        {
            var players = new List<RivalPlayer>(r.Players);
            players.Sort((a, b) => b.Skill.CompareTo(a.Skill));
            var lineup = r.OwnedByUs ? _sim.League.LineupOf(r) : null;
            bool trains = r.OwnedByUs && _sim.TeamIn(_hall) == r;
            var grid = PeopleGrid(r.OwnedByUs ? trains ? 496f : 412f : 392f);
            foreach (var p in players)
                MarketCard(grid, r, p, _sim.Day, card =>
                {
                    float w = _cardWidth - 28f;
                    if (trains)
                    {
                        var coach = C.TeamCoach(r.HallId, r.Players.IndexOf(p));
                        bool done = p.Skill >= p.Potential - 0.01f;
                        Label(card, done ? "Can't get better" : coach != null ? $"with {coach.Name}" : "trains without your coach", 18, TextAnchor.MiddleLeft, FontStyle.Normal, coach != null || done ? ArcadeKit.OnBlue : Warning, 16f, 284f, w - 4f, 24f);
                        var who = new Trainee(p, r);
                        bool can = _sim.CanTrainWith(who, out _);
                        CardButton(card, can ? "Train together" : "Trained today", "play_tt", Accent, can, () => TrainTogether(who), 14f, w, 128f).name = "Train";
                    }
                    if (lineup == null) return;
                    int place = lineup.IndexOf(p);
                    if (place >= 0) { Badge(card, $"Plays as no. {place + 1}", Positive, 20f, 20f, 176f); return; }
                    CardButton(card, "Let play", "play", ButtonDark, true, () => LetPlay(r, lineup, p), 14f, w, 72f);
                }, showClub: false);
        }

        /// <summary>MATCH-009: who plays the league matches: a tap puts a player in, for the weakest of the three.</summary>
        void LetPlay(RivalClub r, List<RivalPlayer> lineup, RivalPlayer p)
        {
            var l = new List<RivalPlayer>(lineup);
            RivalPlayer weakest = null;
            foreach (var x in l) if (weakest == null || x.Skill < weakest.Skill) weakest = x;
            if (l.Count >= _sim.League.Settings.teamSize && weakest != null) l[l.IndexOf(weakest)] = p; else l.Add(p);
            _sim.League.SetTeamLineup(r.Id, l.ConvertAll(x => x.Id));
            _dirty = true;
            Toast(weakest != null ? $"{p.Name} plays for {weakest.Name}" : $"{p.Name} plays");
        }

        // ------------------------------------------------------------------ Coaches

        int _chosenCoach;
        bool NotNeeded(string effect) => effect.StartsWith($"<color=#{Hex(Warning)}>");

        /// <summary>True when a coach stands in the side panel.</summary>
        bool BuildCoaches()
        {
            var hall = _hall;
            var here = new List<Coach>(); int wages = 0;
            foreach (var c in C.Coaches) if (C.HallOf(c) == hall.Id) { here.Add(c); wages += c.Wage; }
            Coach chosen = null;
            foreach (var c in C.CoachCandidates) if (c.Id == _chosenCoach) chosen = c;
            foreach (var c in here) if (c.Id == _chosenCoach) chosen = c;
            if (chosen == null) chosen = here.Count > 0 ? here[0] : C.CoachCandidates.Count > 0 ? C.CoachCandidates[0] : null;
            bool side = chosen != null;
            int slots = C.CoachSlots(hall.Level), days = Math.Max(0, C.NextRefreshDay - _sim.Day);

            var top = NewRow(50f);
            HeadCell(top, $"COACHES  {here.Count} / {slots}", 24, FontStyle.Bold, Accent);
            HeadCell(top, $"wages ${wages:N0}/day", 20, FontStyle.Normal, Muted);
            Flex(top);
            WithIcon(SmallButton(top, "DESIGN KITS", 220, Accent, true, () => KitDesignerUI.Open(KitRole.Coach)), "paint"); // CHAR-010
            InfoButton(top, "COACHES", $"A club coach makes this club's members happier; a performance coach trains {(_sim.TeamIn(hall) is RivalClub own ? "the team of " + own.Name : "your squad")}.\n\nClub coaches visit member tables; performance coaches stand beside the squad's table.{(hall.IsMaxLevel ? "" : "\n\nA larger hall has room for more coaches.")}");

            var grid = PeopleGrid(CardHeight, side);
            foreach (var c in here)
            {
                var card = CoachCard(grid, c, c == chosen);
                if (NotNeeded(CoachEffect(c, hall))) Badge(card, "Not needed now", Warning, 20f, 20f, 170f);
            }
            int free = slots - here.Count;
            if (free > 0) EmptyCard(grid, CardHeight, "coach", free == 1 ? "1 free place" : $"{free} free places", "Hire a coach below");

            Gap(8);
            var head = NewRow(40f);
            HeadCell(head, "AVAILABLE COACHES", 22, FontStyle.Bold, Accent);
            HeadCell(head, $"new in {Days(days)}", 20, FontStyle.Normal, Muted);
            HeadCell(head, C.MaxCandidateStars == 1 ? "up to 1 star, more with reputation" : $"up to {C.MaxCandidateStars} stars, more with reputation", 20, FontStyle.Normal, Muted);
            if (C.CoachCandidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            else
            {
                grid = PeopleGrid(CandidateHeight, side);
                foreach (var c in C.CoachCandidates) HireCoach(CoachCard(grid, c, c == chosen), c, hall);
            }
            if (!side) return false;
            _into = _sideContent;
            CoachDetails(chosen, here.Contains(chosen), hall);
            return true;
        }

        RectTransform CoachCard(Transform grid, Coach c, bool chosen, bool tap = true)
        {
            int id = c.Id;
            var card = PersonCard(grid, c.Name, Actor(c), null, tap ? () => { _chosenCoach = id; _sideContent.anchoredPosition = Vector2.zero; _dirty = true; } : (Action)null);
            bool field = C.AttributesEnabled && c.Role == CoachRole.Performance; // TRAIN-001: a third line, so the others move up a little
            StaffPart(card, C.Role(c.Role).title, c.Stars, c.Wage, field ? 8f : 0f);
            if (field) Label(card, FieldsOf(c), 18, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 16f, 280f, _cardWidth - 32f, 24f);
            if (chosen) Ring(card);
            return card;
        }

        void StaffPart(Transform card, string job, int stars, int wage, float up = 0f)
        {
            Label(card, job, 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 16f, 230f - up * 0.5f, _cardWidth - 32f, 28f);
            StarsAt(card, stars, 16f, 264f - up, 26f - up * 0.5f);
            Label(card, $"${wage:N0}/day", 18, TextAnchor.MiddleRight, FontStyle.Bold, Gold, 166f, 262f - up, _cardWidth - 182f, 30f);
        }

        void HireCoach(RectTransform card, Coach c, FacilityState hall)
        {
            int id = c.Id;
            bool can = C.CanHire(c, hall, _sim.Ledger, out string reason);
            bool spare = can && C.AddsNothing(c, hall); // HAP-008
            if (!can || spare) Badge(card, can ? "Not needed now" : reason, Warning, 20f, 20f, can ? 170f : _cardWidth - 40f);
            CardButton(card, $"Hire  ${C.CoachSigningFee(c):N0}", "plus", Accent, can, () =>
            {
                if (_sim.TryHireCoach(id, hall, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Hired {c.Name}"); }
                else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
            }, 14f, _cardWidth - 28f);
        }

        void PersonHead(string name, PictureActor who, string job, int stars)
        {
            var head = NewRect("Head", _into);
            Size(head.gameObject, 0f, 218f);
            FaceAt(head, who, null, 2f, 2f, 190f, 212f);
            Label(head, name, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 210f, 10f, 380f, 40f);
            Label(head, job, 22, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 210f, 54f, 380f, 30f);
            StarsAt(head, stars, 210f, 98f, 42f);
        }

        void CoachDetails(Coach c, bool hired, FacilityState hall)
        {
            PersonHead(c.Name, Actor(c), C.Role(c.Role).title, c.Stars);
            ValueRow("money", "Wage", hired ? WageText(c.Wage, C.MarketWage(c), c.ContractEndDay) : $"${c.Wage:N0}/day", -1f, Gold);
            Note(C.Role(c.Role).description);
            CoachLessons(c, hired); // TRAIN-001
            if (!hired)
            {
                bool can = C.CanHire(c, hall, _sim.Ledger, out string reason);
                if (!can) Note($"<color=#{Hex(Warning)}>{reason}</color>");
                else if (C.AddsNothing(c, hall)) Note($"<color=#{Hex(Warning)}>Not needed now: your club coaches already cover everyone</color>");
                Note($"They start in {hall.DisplayName}.");
                return;
            }
            Note($"<color=#FFFFFF>{CoachEffect(c, hall)}</color>");
            int pay = C.CoachSeverance(c), id = c.Id;
            Gap(6);
            WideButton(ButtonRow(), $"Let go  ${pay:N0}", "close", ButtonDark, true, () => AskOver("LET SOMEBODY GO", $"{c.Name} leaves the club at once. You pay ${pay:N0}.", "Stay", "Let go", ArcadeKit.CloseRed * 0.9f, true, () =>
            {
                Toast(_sim.TryDismissCoach(id, out string reason) ? $"{c.Name} has left" : reason);
            }));
        }

        // ------------------------------------------------------------------ Hall staff (SYS-002)

        static readonly StaffJob[] StaffJobs = { StaffJob.Reception, StaffJob.Cleaner, StaffJob.Cafe, StaffJob.Physio, StaffJob.Maintenance };
        static string JobIcon(StaffJob j) => j == StaffJob.Reception ? "call" : j == StaffJob.Cleaner ? "star" : j == StaffJob.Cafe ? "shop" : j == StaffJob.Physio ? "energy" : "fix";
        StaffJob _chosenJob = StaffJob.Reception;

        /// <summary>The five jobs of the chosen hall as cards, the chosen one beside them, and the staff market.</summary>
        void BuildHallStaff(FacilityState hall)
        {
            var st = C.Staff;
            int wages = hall.EstimatedMaintenance; // MAINT-001
            foreach (var s in st.All) if (s.HallId == hall.Id) wages += s.Wage;
            var top = NewRow(50f);
            HeadCell(top, "HALL STAFF", 24, FontStyle.Bold, Accent);
            HeadCell(top, $"${wages:N0}/day", 20, FontStyle.Normal, Muted);
            Flex(top);
            WithIcon(SmallButton(top, "DESIGN KITS", 220, Accent, true, () => KitDesignerUI.Open(ClubKits.RoleOf(_chosenJob))), "paint");
            InfoButton(top, "HALL STAFF", "Each job needs its room here (cleaners and maintenance work anywhere). More stars do more.");

            _cardWidth = FitWidth(PageWidth(true), 400f);
            var grid = CardGrid(_cardWidth, 232f);
            var open = ClubPages.OpenJob(_sim, hall);
            foreach (var job in StaffJobs)
            {
                var j = job; var rules = C.StaffJobRules(job); int n = st.Count(hall.Id, job);
                var card = Card("Job_" + job, grid, () => { _chosenJob = j; _sideContent.anchoredPosition = Vector2.zero; _dirty = true; });
                IconAt(card, JobIcon(job), Accent, 18f, 14f, 34f);
                Label(card, rules.title, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 62f, 14f, _cardWidth - 150f, 34f);
                Label(card, $"{n} / {rules.maxPerHall}", 24, TextAnchor.MiddleRight, FontStyle.Bold, n > 0 ? Gold : ArcadeKit.OnBlue, _cardWidth - 92f, 14f, 72f, 34f);
                int at = 0;
                foreach (var s in st.All)
                {
                    if (s.HallId != hall.Id || s.Job != job || at >= 4) continue;
                    FaceAt(card, Actor(s), null, 20f + 92f * at++, 56f, 82f, 90f);
                }
                if (at == 0)
                {
                    IconAt(card, "members", new Color(1f, 1f, 1f, 0.25f), 24f, 62f, 74f);
                    Label(card, "Nobody yet", 20, TextAnchor.MiddleLeft, FontStyle.Bold, ArcadeKit.OnBlue, 116f, 80f, _cardWidth - 136f, 34f);
                }
                Lines(card, StaffEffect(hall, job), 18, ArcadeKit.OnBlue, 20f, 154f, _cardWidth - 40f, 64f);
                if (_chosenJob == job) Ring(card);
                if (open == job) Dot(card).SetActive(true);
            }

            Gap(8);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            var head = NewRow(40f);
            HeadCell(head, "AVAILABLE STAFF", 22, FontStyle.Bold, Accent);
            HeadCell(head, $"new in {Days(days)}", 20, FontStyle.Normal, Muted);
            if (st.Candidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            else
            {
                grid = PeopleGrid(CandidateHeight, true);
                foreach (var c in st.Candidates)
                {
                    int id = c.Id; var job = c.Job;
                    var card = PersonCard(grid, c.Name, Actor(c), null, () => { _chosenJob = job; _dirty = true; });
                    StaffPart(card, C.StaffJobRules(c.Job).title, c.Stars, c.Wage);
                    bool can = C.CanHireStaff(c, hall, _sim.Ledger, out string reason);
                    var room = StaffSettings.RoomFor(c.Job);
                    if (!can && room.HasValue && (hall.Rooms == null || !hall.HasWorkingRoom(room.Value))) reason = RoomMissing(hall, room.Value, brief: true);
                    if (!can) Badge(card, reason, Warning, 20f, 20f, _cardWidth - 40f);
                    CardButton(card, $"Hire  ${C.StaffSigningFee(c):N0}", "plus", Accent, can, () =>
                    {
                        if (_sim.TryHireStaff(id, hall, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Hired {c.Name}"); }
                        else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                    }, 14f, _cardWidth - 28f);
                }
            }
            _into = _sideContent;
            JobDetails(_chosenJob, hall);
        }

        void JobDetails(StaffJob job, FacilityState hall)
        {
            var st = C.Staff; var rules = C.StaffJobRules(job);
            var head = NewRow(58f);
            IconIn(head.transform, JobIcon(job), 46f, Accent);
            Cell(head, rules.title, 380, 30, FontStyle.Bold, Color.white);
            Note(StaffShort(job));
            Note($"<color=#FFFFFF>{StaffEffect(hall, job)}</color>");
            if (job == StaffJob.Maintenance) MaintenanceNote(hall); // MAINT-007: condition, broken, worn out, keeping up
            bool any = false;
            foreach (var s in st.All)
            {
                if (s.HallId != hall.Id || s.Job != job) continue;
                any = true;
                int pay = C.StaffSeverance(s), id = s.Id;
                var card = CardAt(Board(140f), "Worker", 0f, SideWidth - 44f, 132f);
                FaceAt(card, Actor(s), null, 12f, 12f, 92f, 102f);
                Label(card, s.Name, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 120f, 10f, 290f, 32f);
                StarsAt(card, s.Stars, 120f, 46f, 26f);
                Label(card, $"${s.Wage:N0}/day", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 120f, 80f, 200f, 30f);
                CardButton(card, $"Let go  ${pay:N0}", null, ButtonDark, true, () => AskOver("LET SOMEBODY GO", $"{s.Name} leaves the club at once. You pay ${pay:N0}.", "Stay", "Let go", ArcadeKit.CloseRed * 0.9f, true, () =>
                {
                    Toast(_sim.TryDismissStaff(id, out string reason) ? $"{s.Name} has left" : reason);
                }), SideWidth - 44f - 200f, 184f, 18f);
            }
            if (!any) { Note("Nobody does this job here. Hire somebody from the available staff."); return; }
            var wish = StaffWishes.First(hall, job); // STAFF-003: what they'd like (their room, a chair, an office table, a staff room)
            if (wish != null && (job != StaffJob.Cleaner || !wish.StartsWith("I've"))) ValueRow("talk", "Wish", "", -1f, Gold, wish);
        }

        // ------------------------------------------------------------------ Staff of a visited club

        void BuildVisitStaff(bool coaches)
        {
            var people = life != null ? life.Guests : null;
            if (_hall == null || people == null) return;
            int wages = 0;
            if (coaches)
            {
                foreach (var c in people.Coaches) wages += c.Wage;
                Heading($"COACHES  ({people.Coaches.Count})  ·  ${wages:N0}/day");
                if (people.Coaches.Count == 0) { Note("No coaches work here."); return; }
                var g = PeopleGrid(CardHeight);
                foreach (var c in people.Coaches) CoachCard(g, c, false, false);
                return;
            }
            foreach (var s in people.Staff) wages += s.Wage;
            Heading($"HALL STAFF  ({people.Staff.Count})  ·  ${wages:N0}/day");
            if (people.Staff.Count == 0) Note("No staff work here.");
            var grid = PeopleGrid(CardHeight);
            foreach (var job in StaffJobs)
                foreach (var s in people.Staff) if (s.Job == job) StaffPart(PersonCard(grid, s.Name, Actor(s), null), C.StaffJobRules(job).title, s.Stars, s.Wage);
            Note(_visit.Sold != null ? "You sold this club: it stands as you left it, without staff." : "They come with the club if you buy it.");
        }
    }
}
