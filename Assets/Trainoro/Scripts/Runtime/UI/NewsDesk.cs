using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    public enum NewsForm { Scene, Paper, ShopStep }

    /// <summary>One big piece of news that waits for its turn.</summary>
    public sealed class NewsItem
    {
        public NewsForm form;
        public string picture, title, line;
        /// <summary>UI-021: the real people for the scene.</summary>
        public PictureCast cast;
        /// <summary>The front page (for a scene: the page that follows it).</summary>
        public FrontPage page;
        public int from, to;
        /// <summary>Confetti and a cheer.</summary>
        public bool party;
        /// <summary>Still true when its turn comes? (null: always)</summary>
        public System.Func<bool> still;
    }

    /// <summary>
    /// UI-018: decides what big club news becomes (a picture scene, a front page, the shop's news) and hands it out one at a time.
    /// <see cref="ClubUI"/> asks for the next one as soon as nothing else is open. With the pictures switched off, scenes and
    /// pages are refused and the caller shows its short message.
    /// </summary>
    public sealed class NewsDesk
    {
        const string Pref = "trainoro.pictures";
        /// <summary>SETTINGS → Pictures.</summary>
        public static bool PicturesOn { get => PlayerPrefs.GetInt(Pref, 1) == 1; set => PlayerPrefs.SetInt(Pref, value ? 1 : 0); }

        readonly List<NewsItem> _waiting = new List<NewsItem>();
        public int Waiting => _waiting.Count;

        /// <summary>False: pictures are off, show a message instead.</summary>
        public bool Post(NewsItem n)
        {
            if (n == null || (n.form != NewsForm.ShopStep && !PicturesOn)) return false;
            var old = n.form == NewsForm.ShopStep ? _waiting.Find(x => x.form == NewsForm.ShopStep) : null;
            if (old != null) old.to = n.to; // two steps at once: one window
            else _waiting.Add(n);
            return true;
        }

        /// <summary>The next one, in the order they came; the shop's news comes last. Null: nothing waits.</summary>
        public NewsItem Next()
        {
            int i = _waiting.FindIndex(x => x.form != NewsForm.ShopStep);
            if (i < 0) i = _waiting.Count - 1;
            if (i < 0) return null;
            var n = _waiting[i];
            _waiting.RemoveAt(i);
            return n;
        }

        /// <summary>Another club was loaded.</summary>
        public void Clear() => _waiting.Clear();

        public static void Show(GameBootstrap boot, NewsItem n)
        {
            switch (n.form)
            {
                case NewsForm.Scene: SceneUI.Show(boot, n.picture, n.title, n.line, "CONTINUE", n.page == null ? null : () => NewspaperUI.Show(boot, n.page), cast: n.cast); break;
                case NewsForm.Paper: NewspaperUI.Show(boot, n.page); break;
                default: ShopStepUI.ShowNew(boot, n.from, n.to); return; // brings its own confetti
            }
            if (n.party) Celebrate.Big();
        }

        // ---------------------------------------------------------------- The news

        static string Date(ClubSimulation sim) => sim.LeagueEnabled && sim.League.Started ? $"Day {sim.Day}  ·  Season {sim.League.Season}" : $"Day {sim.Day}";

        /// <summary>A tournament won: the trophy scene, then the front page.</summary>
        public static NewsItem TournamentWon(ClubSimulation sim, TournamentResult t, int prize)
        {
            var p = new FrontPage
            {
                picture = "win", cast = PictureCast.Cup(sim, t.WinnerName), date = Date(sim), headline = t.Grand ? "GRAND MASTERS WON!" : "THE CUP COMES HOME!", caption = "The whole team celebrates",
                story = $"{t.WinnerName} wins the final against {t.RunnerUpName}.\nThe hall was so loud that the referee needed a second whistle.\nThe cup goes to {sim.Club.Name}.",
            };
            p.results.Add(("Winner", t.WinnerName));
            p.results.Add(("In the final against", t.RunnerUpName));
            p.results.Add(("Prize money", $"${prize:N0}"));
            if (t.Hosted) { p.results.Add(("Spectators", $"{t.Spectators:N0}")); p.results.Add(("Tickets and fee", $"${t.HostingIncome:N0}")); }
            return new NewsItem
            {
                form = NewsForm.Scene, party = true, picture = "trophy", cast = p.cast, title = t.Grand ? "GRAND MASTERS!" : "TOURNAMENT WON!",
                line = $"{t.WinnerName}  ·  +${prize:N0}", page = p,
            };
        }

        /// <summary>A club on the map belongs to us now.</summary>
        public static NewsItem ClubBought(ClubSimulation sim, FacilityState hall, MapClub c, int price)
        {
            bool crown = c != null && c.Definition.tier == ClubTier.Crown;
            var p = new FrontPage
            {
                picture = "club", cast = PictureCast.Bought(sim, c?.Team), date = Date(sim), headline = crown ? "A DREAM COMES TRUE!" : $"{sim.Club.Name.ToUpperInvariant()} IS GROWING!", caption = "The keys change hands",
                story = (crown ? "The most beautiful hall of the region has a new owner. People came from far away to see the key." : "A new owner, the same tables, and a lot of new ideas. The first members came with cake.")
                        + $"\n{hall.DisplayName} belongs to {sim.Club.Name} from today.",
            };
            p.results.Add(("New hall", hall.DisplayName));
            if (price > 0) p.results.Add(("Price", $"${price:N0}"));
            p.results.Add(("Halls of the club", $"{sim.Facilities.Count}"));
            return new NewsItem { form = NewsForm.Paper, party = true, page = p };
        }

        /// <summary>A player bought who is stronger than everybody in the squad was.</summary>
        public static NewsItem StarSigned(ClubSimulation sim, ClubPlayer who)
        {
            var p = new FrontPage
            {
                picture = "player", cast = PictureCast.NewStar(sim, who), date = Date(sim), headline = "A NEW STAR IS HERE!", caption = "First day in the new hall",
                story = $"{who.Name} plays for {sim.Club.Name} now.\nNobody in the squad is stronger. The first training was so full that the coach had to stand on a chair.",
            };
            p.results.Add(("New player", who.Name));
            p.results.Add(("Skill", $"{who.Skill:0}"));
            p.results.Add(("Age", $"{who.Age}"));
            p.results.Add(("Wage", $"${who.Wage:N0}/day"));
            return new NewsItem { form = NewsForm.Paper, page = p };
        }

        /// <summary>BRAND-003: after the first league match Trainoro wants to support the club; the page leads to its offer.</summary>
        public static NewsItem TrainoroAsks(ClubSimulation sim, Sponsor offer, System.Action seeOffer)
        {
            var p = new FrontPage
            {
                picture = "trainoro", cast = PictureCast.Talent(sim), date = Date(sim), headline = $"TRAINORO WANTS TO SUPPORT {sim.Club.Name.ToUpperInvariant()}!", caption = "New talents of the region",
                story = $"Trainoro wants to support new talents and clubs of the region. The first choice is {sim.Club.Name}.\n{(sim.Day <= 60 ? "\"This club has just started, and you can already see how much they love the game.\"" : "\"We have watched this club for a while, and you can see how much they love the game.\"")}\nThe offer is on the table.",
                button = "SEE THE OFFER", then = seeOffer,
            };
            p.results.Add(("Pay", $"${sim.Club.Sponsors.PaidBy(offer):N0}/day"));
            if (offer.SigningBonus > 0) p.results.Add(("Signing bonus", $"${offer.SigningBonus:N0}"));
            p.results.Add(("Contract", "As long as you want"));
            return new NewsItem { form = NewsForm.Paper, page = p, still = () => sim.Club.Sponsors.TrainoroAsks != null }; // answered already on the sponsor page: no news
        }

        public static NewsItem SeasonOver(ClubSimulation sim, SeasonReview r) =>
            new NewsItem { form = NewsForm.Paper, party = r.position <= 3 || r.change > 0, page = SeasonPage(sim, r) };

        /// <summary>REVIEW-001: the season edition with every number of the review.</summary>
        public static FrontPage SeasonPage(ClubSimulation sim, SeasonReview r)
        {
            var divs = sim.League.Settings.divisions;
            string club = sim.Club.Name, league = divs[Mathf.Clamp(r.division, 0, divs.Length - 1)].title;
            var p = new FrontPage { cast = PictureCast.Season(sim, r.change, r.position), date = $"Season {r.season}  ·  {league} league", caption = "The team after the last match" };
            if (r.change > 0)
            {
                p.picture = "promotion"; p.headline = $"{club.ToUpperInvariant()} GOES UP!";
                p.story = $"Promoted! What a season: next year {club} plays one league higher.";
            }
            else if (r.change < 0)
            {
                p.picture = "relegation"; p.headline = $"{club.ToUpperInvariant()} GOES DOWN";
                p.story = $"Relegated. It was not enough this time, but nobody hangs their head: {club} wants to come back.";
            }
            else
            {
                p.picture = "season"; p.headline = r.position == 1 ? $"{club.ToUpperInvariant()} IS CHAMPION!" : r.position <= 3 ? $"TOP THREE FOR {club.ToUpperInvariant()}!" : "THE SEASON IS OVER";
                p.story = r.position == 1 ? "Nobody was better this year. The whole hall is celebrating."
                    : r.position <= 3 ? "So close to the very top! Next year they want even more."
                    : "Good days, bad days, and a lot of lost balls. After a short rest, practice starts again.";
            }
            if (r.matchOpponent.Length > 0 && r.matchGap > 2f) p.story += $"\nThe surprise of the year: the win against {r.matchOpponent}, who were the favourites.";
            if (r.trophies > 0) p.story += $"\nTournaments won: {r.trophies}";
            foreach (int i in r.records) p.story += $"\nNew club record: {SeasonBook.RecordNames[i]}";

            p.results.Add(("Final place", League.Ordinal(r.position)));
            p.results.Add(("Matches", $"{r.won} won, {r.lost} lost"));
            p.results.Add(("Games", $"{r.gamesFor}–{r.gamesAgainst}"));
            p.results.Add(("Members", $"{r.membersFrom:N0} → {r.membersTo:N0}"));
            p.results.Add(("Money", $"{TrainingHallUI.MoneyText(r.moneyFrom)} → {TrainingHallUI.MoneyText(r.moneyTo)}"));
            if (r.bestPlayer.Length > 0) p.results.Add(($"Best player  ·  {r.bestWon} won, {r.bestLost} lost", r.bestPlayer));
            if (r.matchOpponent.Length > 0) p.results.Add(($"Best match  ·  {r.matchUs}–{r.matchThem}", r.matchOpponent));
            if (r.improved.Length > 0) p.results.Add(($"Most improved  ·  skill +{r.improvedBy:0.0}", r.improved));
            return p;
        }
    }
}
