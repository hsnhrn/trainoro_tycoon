using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022 step 4: CLUB → MONEY: what comes in and goes out as bars, and the sponsors' contracts as cards.</summary>
    public partial class ClubUI
    {
        bool _allClubs, _oneDay; // the Finance page shows: all clubs / this one, the last day / the last days

        static string CategoryIcon(FinanceCategory c)
        {
            switch (c)
            {
                case FinanceCategory.MemberFees: return "members";
                case FinanceCategory.Vip: return "star";
                case FinanceCategory.Visitors: return "visitor";
                case FinanceCategory.Shop: case FinanceCategory.Cafe: return "shop";
                case FinanceCategory.Tickets: return "calendar";
                case FinanceCategory.Television: return "play";
                case FinanceCategory.Sponsors: return "sponsor";
                case FinanceCategory.Prizes: return "trophy";
                case FinanceCategory.Transfers: return "transfer";
                case FinanceCategory.Sales: return "sell";
                case FinanceCategory.Rewards: return "goal";
                case FinanceCategory.Upkeep: return "hall";
                case FinanceCategory.Rent: case FinanceCategory.Property: return "home_view";
                case FinanceCategory.Maintenance: return "fix";
                case FinanceCategory.Wages: return "staff";
                case FinanceCategory.HeadOffice: return "club";
                case FinanceCategory.Training: return "play_tt";
                case FinanceCategory.Signings: return "plus";
                case FinanceCategory.Construction: return "upgrade";
                case FinanceCategory.League: return "region";
                default: return "money";
            }
        }

        void BuildFinance()
        {
            if (_visit != null) { BuildVisitFinance(); return; }
            var all = _sim.Ledger.Finance;
            var fin = all.OfHall(_hall.Id);
            bool clubs = _sim.Facilities.Count > 1, own = clubs && fin.Days.Count > 0; // no books yet: the total only
            bool total = !own || _allClubs;
            var shown = total ? all : fin;
            int n = Mathf.Clamp(shown.Days.Count, 1, 7);
            var day = _oneDay || n == 1 ? shown.LastDay ?? new DayFinance() : shown.Total(n);

            var pick = NewRow(54f);
            if (own)
            {
                SmallButton(pick, _hall.DisplayName, 340, total ? ButtonDark : Accent, true, () => { _allClubs = false; _dirty = true; });
                SmallButton(pick, "All clubs", 220, total ? Accent : ButtonDark, true, () => { _allClubs = true; _dirty = true; });
                NewRect("Space", pick.transform).gameObject.AddComponent<LayoutElement>().preferredWidth = 24f;
            }
            if (n > 1)
            {
                SmallButton(pick, $"Last {n} days", 220, _oneDay ? ButtonDark : Accent, true, () => { _oneDay = false; _dirty = true; });
                SmallButton(pick, "Last day", 200, _oneDay ? Accent : ButtonDark, true, () => { _oneDay = true; _dirty = true; });
            }
            else Cell(pick, "Last day", 200, 22, FontStyle.Bold, Accent);
            Flex(pick);
            InfoButton(pick, "FINANCE", "Purchases count on the day they are made." + (clubs ? "\n\nThe squad, sponsor contracts, prizes, transfers and goal rewards are booked on your main club." : ""));
            if (clubs && !own) Note("Each club's own books start with the next day; until then only the total of all clubs is known.");

            MoneyUses();
            NetBoard(day.Net, day.Income, day.Expenses, shown);
            var income = new List<(string, string, int)>(); var costs = new List<(string, string, int)>();
            foreach (var cats in new[] { FinanceHistory.IncomeCategories, FinanceHistory.ExpenseCategories })
                foreach (var c in cats)
                {
                    int v = day.Get(c);
                    if (v != 0) (v > 0 ? income : costs).Add((FinanceHistory.Label(c), CategoryIcon(c), v));
                }
            MoneyColumns(income, costs);

            Gap(4);
            Heading($"RUNNING COSTS NOW{(clubs ? $"  ·  {_hall.DisplayName}" : "")}");
            int rent = _hall.Tenure == HallTenure.Rented ? _hall.RentPerDay : 0, upkeep = _hall.TotalUpkeepPerDay + _hall.EstimatedMaintenance, wages = C.WagesIn(_hall.Id, IsMain);
            var tiles = new List<(string, string, string, Color)> { ("hall", $"${upkeep:N0}", "upkeep a day", Color.white), ("staff", $"${wages:N0}", "wages a day", Color.white) };
            if (rent > 0) tiles.Add(("home_view", $"${rent:N0}", "rent a day", Color.white));
            tiles.Add(("money", $"${RunningCosts(_hall):N0}", "together a day", Warning));
            if (clubs)
            {
                int sum = 0; foreach (var f in _sim.Facilities) sum += RunningCosts(f);
                tiles.Add(("club", $"${sum:N0}", "all clubs a day", Warning));
            }
            NumberTiles(tiles.ToArray());
        }

        int RunningCosts(FacilityState f) => f.TotalUpkeepPerDay + f.EstimatedMaintenance + (f.Tenure == HallTenure.Rented ? f.RentPerDay : 0) + C.WagesIn(f.Id, f == _sim.MainFacility);

        /// <summary>The big number, and the net of every day.</summary>
        void NetBoard(int net, int income, int expenses, FinanceHistory fin)
        {
            const float h = 196f; float w = PageWidth(false), left = fin != null ? Mathf.Min(560f, w * 0.34f) : w;
            var b = Board(h);
            var c = CardAt(b, "Net", 0f, left, h);
            Label(c, "NET", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 24f, 12f, 200f, 28f);
            Label(c, Signed(net), 58, TextAnchor.MiddleLeft, FontStyle.Bold, net >= 0 ? Positive : Negative, 24f, 42f, left - 48f, 72f);
            float half = left * 0.5f - 24f;
            IconAt(c, "income", Positive, 24f, 128f, 36f); Label(c, Signed(income), 24, TextAnchor.MiddleLeft, FontStyle.Bold, Positive, 68f, 128f, half - 48f, 36f);
            IconAt(c, "money", Negative, 24f + half, 128f, 36f); Label(c, Signed(-expenses), 24, TextAnchor.MiddleLeft, FontStyle.Bold, Negative, 68f + half, 128f, half - 48f, 36f);
            if (fin == null) return;
            var g = CardAt(b, "Chart", left + 12f, w - left - 12f, h);
            Label(g, "NET PER DAY  ·  last 30 days", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 24f, 12f, 600f, 28f);
            if (fin.Days.Count == 0) { Label(g, "The chart starts with the next days", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 24f, 80f, 600f, 30f); return; }
            var chart = NewRect("NetChart", g); Stretch(chart, 24f, 24f, 24f, 48f);
            NetBars(chart, fin, FinanceHistory.MaxDays);
        }

        /// <summary>One bar a day: up = earned, down = lost. The zero line sits where both fit.</summary>
        static void NetBars(RectTransform chart, FinanceHistory fin, int slots)
        {
            int up = 0, down = 0;
            foreach (var d in fin.Days) { up = Math.Max(up, d.Net); down = Math.Max(down, -d.Net); }
            float all = Math.Max(1, up + down), zero = down / all, slot = 1f / Math.Max(1, slots);
            for (int i = 0; i < fin.Days.Count; i++)
            {
                int v = fin.Days[i].Net; float to = zero + v / all, x = (slots - fin.Days.Count + i) * slot;
                if (Mathf.Abs(to - zero) < 0.02f) to = zero + (v < 0 ? -0.02f : 0.02f);
                var bar = Img("Bar", chart, v >= 0 ? Positive : Negative); bar.raycastTarget = false;
                var rt = bar.rectTransform;
                rt.anchorMin = new Vector2(x + slot * 0.15f, Mathf.Min(zero, to)); rt.anchorMax = new Vector2(x + slot * 0.85f, Mathf.Max(zero, to));
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            Line(chart, zero, new Color(1f, 1f, 1f, 0.3f));
        }

        static void Line(RectTransform chart, float at, Color color)
        {
            var line = Img("Line", chart, color); line.raycastTarget = false;
            var l = line.rectTransform; l.anchorMin = new Vector2(0f, at); l.anchorMax = new Vector2(1f, at); l.offsetMin = new Vector2(0f, -1f); l.offsetMax = new Vector2(0f, 1f);
        }

        /// <summary>Income left, costs right, the largest first; all bars on one scale.</summary>
        void MoneyColumns(List<(string label, string icon, int value)> income, List<(string label, string icon, int value)> costs)
        {
            income.Sort((a, b) => b.value.CompareTo(a.value)); costs.Sort((a, b) => a.value.CompareTo(b.value));
            int most = 1;
            foreach (var l in new[] { income, costs }) foreach (var e in l) most = Math.Max(most, Mathf.Abs(e.value));
            const float row = 44f; float w = (PageWidth(false) - 12f) * 0.5f, h = 62f + row * Mathf.Max(1, Mathf.Max(income.Count, costs.Count));
            var b = Board(h);
            void Column(float x, string title, List<(string label, string icon, int value)> all, Color color)
            {
                var c = CardAt(b, title, x, w, h);
                Label(c, title, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 20f, 10f, w - 40f, 30f);
                if (all.Count == 0) Label(c, "Nothing yet", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 20f, 46f, w - 40f, 34f);
                for (int i = 0; i < all.Count; i++)
                {
                    float y = 46f + row * i;
                    IconAt(c, all[i].icon, color, 20f, y + 2f, 32f);
                    Label(c, all[i].label, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 64f, y, 236f, 36f);
                    BarAt(c, 308f, y + 9f, w - 308f - 166f, 18f, color, Mathf.Abs(all[i].value) / (float)most);
                    Label(c, Signed(all[i].value), 20, TextAnchor.MiddleRight, FontStyle.Bold, color, w - 158f, y, 138f, 36f);
                }
            }
            Column(0f, "INCOME", income, Positive); Column(w + 12f, "COSTS", costs, Negative);
        }

        /// <summary>A visited club has no books to look into: what its hall would bring at today's members.</summary>
        void BuildVisitFinance()
        {
            var h = _hall;
            var people = life != null ? life.Guests : null;
            int wages = 0, net = 0, plus = 0;
            if (people != null) { foreach (var c in people.Coaches) wages += c.Wage; foreach (var s in people.Staff) wages += s.Wage; }
            var income = new List<(string, string, int)>(); var costs = new List<(string, string, int)>();
            void Add(string label, string icon, int v)
            {
                net += v; if (v > 0) plus += v;
                if (v != 0) (v > 0 ? income : costs).Add((label, icon, v));
            }
            void Of(FinanceCategory c, int v) => Add(FinanceHistory.Label(c), CategoryIcon(c), v);
            Of(FinanceCategory.MemberFees, h.MemberIncomePerDay);
            Of(FinanceCategory.Vip, h.VipIncomePerDay);
            Of(FinanceCategory.Cafe, h.CafeIncome(h.Members, 0));
            Of(FinanceCategory.Shop, h.ShopIncome(h.Members, 0));
            Add("Scoreboard advertising", "sponsor", h.ScoreboardSponsor);
            Of(FinanceCategory.Television, h.StudioPayPerDay);
            Of(FinanceCategory.Upkeep, -h.TotalUpkeepPerDay);
            Of(FinanceCategory.Wages, -wages);
            Add("More head office cost", "club", -_sim.HeadOfficeWith(h)); // ECO-003
            Note("Estimate per day at its members now, without visitors");
            NetBoard(net, plus, plus - net, null);
            MoneyColumns(income, costs);
            Gap(6);
            Note($"Price of the whole club: ${_visit.Price:N0}." + (_visit.StagesPaid > 0 ? $" Left to pay: ${_visit.LeftToPay:N0}." : "") + // ECO-006
                  " The head office runs your further clubs: the best-earning one pays nothing, the others a share of their own income." + (_team != null ? $" Its team can spend {TrainingHallUI.MoneyText(Math.Max(0, _team.Money))} on players." : ""));
        }

        // ------------------------------------------------------------------ Sponsors

        static Color CategoryColour(SponsorCategory c) => c == SponsorCategory.Title ? Gold : c == SponsorCategory.Premium ? Silver : c == SponsorCategory.Partner ? Bronze : ArcadeKit.OnBlue;

        /// <summary>A white name plate, as on the boards in the hall.</summary>
        static void Plate(Transform card, string name, float x, float y, float w, float h)
        {
            var p = Skin(Img("Plate", card, Color.white), "button"); p.raycastTarget = false;
            Place(p.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            var t = SingleLine(Txt("Name", p.transform, 26, TextAnchor.MiddleCenter, FontStyle.Bold, ArcadeKit.Navy), 0.5f);
            t.text = name; t.raycastTarget = false; Stretch(t.rectTransform, 12f, 0f, 12f, 0f);
        }

        void BuildSponsors()
        {
            if (NoTeam("SPONSORS")) { ScoreboardNote(); return; }
            if (!IsMain) { BuildTeamSponsors(_team); ScoreboardNote(); return; }
            var book = C.Sponsors; var ctx = C.SponsorContext(_sim.MainFacility);
            bool asks = false; foreach (var o in book.Offers) asks |= !o.Quiet;
            if (asks) { SponsorOffers(book); Gap(8); } // they wait for an answer
            int extra = Mathf.RoundToInt((book.PayFactor - 1f) * 100f); // KI-224
            var top = NewRow(50f);
            HeadCell(top, $"YOUR SPONSORS  {book.OthersCount} / {book.TotalSlots}", 24, FontStyle.Bold, Accent);
            HeadCell(top, $"${book.DailyIncome:N0}/day", 24, FontStyle.Bold, Positive);
            if (extra > 0) HeadCell(top, $"Your halls and extras bring +{extra} % sponsor pay. It is included here.", 20, FontStyle.Normal, Muted);
            Flex(top);
            InfoButton(top, "SPONSORS", "Sponsors follow your squad's results. Win league matches and tournaments: companies notice clubs that do well, and some leave rivals for you. They react every week.");

            var shares = book.BoardShares();
            var onShirts = book.ShirtNames(League.Us, _sim.League); // BRAND-001
            float w = _cardWidth = FitWidth(PageWidth(false), 440f); const float h = 318f;
            var grid = CardGrid(w, h);
            foreach (SponsorCategory cat in new[] { SponsorCategory.Title, SponsorCategory.Premium, SponsorCategory.Partner, SponsorCategory.Supporter })
                foreach (var s in book.Active)
                {
                    if (s.Category != cat) continue;
                    var sp = s; float share = 0f; foreach (var e in shares) if (e.sponsor == s) share = e.share;
                    var card = Card("Sponsor", grid, null);
                    Plate(card, s.Name, 16f, 14f, w - 32f, 62f);
                    Label(card, book.CategoryName(s.Category), 22, TextAnchor.MiddleLeft, FontStyle.Bold, CategoryColour(s.Category), 20f, 82f, w * 0.5f, 34f);
                    Label(card, $"${book.PaidBy(s)}/day", 26, TextAnchor.MiddleRight, FontStyle.Bold, Positive, w * 0.5f, 82f, w * 0.5f - 20f, 34f);
                    int left = Math.Max(0, s.EndDay - _sim.Day);
                    IconAt(card, "calendar", ArcadeKit.OnBlue, 20f, 122f, 26f);
                    if (!s.IsTrainoro) BarAt(card, 56f, 129f, w - 56f - 150f, 14f, left < 7 ? Warning : Accent, left / (float)Math.Max(1, s.ContractDays));
                    Label(card, s.IsTrainoro ? "No end" : $"{left} days left", 18, s.IsTrainoro ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, FontStyle.Normal, Color.white, s.IsTrainoro ? 56f : w - 146f, 120f, s.IsTrainoro ? 200f : 126f, 30f);
                    Label(card, VisibilityText(s.Category, share, Array.IndexOf(onShirts, s.Name) >= 0), 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 20f, 156f, w - 40f, 26f);
                    if (s.Warned) Lines(card, $"May leave in {Math.Max(0, s.LeaveDay - _sim.Day)} days: {s.Reason}", 18, Negative, 20f, 186f, w - 40f, 52f, TextAnchor.UpperLeft, FontStyle.Bold);
                    else Lines(card, TargetText(s, ctx), 18, s.TargetDone && s.TargetKind != SponsorTargetKind.None ? Positive : Gold, 20f, 186f, w - 40f, 52f);
                    CardButton(card, "Leave", "close", ButtonDark, true, () => AskLeave(sp), w - 186f, 170f);
                    if (s.IsTrainoro) CardButton(card, "trainoro.com", null, Accent, true, AskWebsite, 16f, w - 216f);
                }
            int free = book.TotalSlots - book.OthersCount;
            if (free > 0) EmptyCard(grid, h, "sponsor", free == 1 ? "1 free place" : $"{free} free places", _sim.LeagueEnabled ? "Good results bring offers" : "Sponsors come with league results.");

            ScoreboardNote();
            if (!asks) { Gap(8); SponsorOffers(book); }
            if (_team != null) { Gap(10); BuildTeamSponsors(_team); }
        }

        void SponsorOffers(SponsorBook book)
        {
            Heading("OFFERS");
            if (book.Offers.Count == 0) { Note(_sim.LeagueEnabled && _sim.League.Started ? "No offers this week. Better results bring offers, also from companies that sponsor your rivals." : "No offers yet."); return; }
            float w = FitWidth(PageWidth(false), 440f);
            var grid = CardGrid(w, 284f);
            foreach (var o in book.Offers)
            {
                int id = o.Id;
                var card = Card("Offer", grid, null);
                Plate(card, o.Name, 16f, 14f, w - 32f, 62f);
                Label(card, book.CategoryName(o.Category) + (o.Renewal ? $"  <size=18><color=#{Hex(Muted)}>renewal</color></size>" : ""), 22, TextAnchor.MiddleLeft, FontStyle.Bold, CategoryColour(o.Category), 20f, 82f, w * 0.5f, 34f);
                Label(card, $"${book.PaidBy(o)}/day", 26, TextAnchor.MiddleRight, FontStyle.Bold, Positive, w * 0.5f, 82f, w * 0.5f - 20f, 34f);
                IconAt(card, "calendar", ArcadeKit.OnBlue, 20f, 120f, 26f);
                Label(card, o.IsTrainoro ? "no end" : $"{o.ContractDays} days", 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 56f, 118f, 200f, 30f);
                bool can = book.CanSign(o, _sim.Day, C.Reputation, out string reason);
                Lines(card, can ? o.Reason ?? "" : reason, 18, can ? ArcadeKit.OnBlue : Warning, 20f, 152f, w - 40f, 52f);
                float half = (w - 42f) * 0.5f;
                if (!o.Quiet) CardButton(card, "No thanks", null, ButtonDark, true, () => _sim.DeclineSponsor(id), 16f, half, 16f, Sfx.UiBack);
                CardButton(card, o.SigningBonus > 0 ? $"Sign  +${o.SigningBonus:N0}" : o.IsTrainoro ? "Sign" : "Renew", "sponsor", Accent, can, () =>
                {
                    if (!_sim.TrySignSponsor(id, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                }, 26f + half, half);
            }
        }

        void BuildTeamSponsors(RivalClub r)
        {
            int count = 0, pay = 0;
            foreach (var c in C.Sponsors.SponsorsOf(r.Id)) { count++; pay += C.Sponsors.PayFor(c.Category, r.Division); }
            Heading($"SPONSORS OF {r.Name.ToUpperInvariant()}  ({count})  ·  ${pay:N0}/day");
            SponsorPlates(r);
            Note(r.OwnedByUs ? "They back this club's own team, which keeps the money. Your own sponsor contracts belong to your main club."
                             : "Sponsors follow results: beat this club and some of its sponsors may come to you; lose to it and yours may go there.");
        }
    }
}
