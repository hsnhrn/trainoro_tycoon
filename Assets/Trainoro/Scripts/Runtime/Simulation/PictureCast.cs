using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>UI-021: what somebody does in a club picture.</summary>
    public enum PicturePose
    {
        Celebrate, Pump, Stand, Loss, Down,
        /// <summary>From here on the arms are placed by PictureFigure: both hands lift the cup, a big key in the right hand, both / one
        /// fist up, hands on the hips, arms crossed, holds the left wrist, waves, shows the bat.</summary>
        Cup, Key, Party, Cheer, Hips, Cross, Wrist, Wave, ShowBat,
    }

    /// <summary>UI-021: what somebody wears: our team's kit, the other team's, the manager's own look, a member's own clothes.</summary>
    public enum PictureWear { Ours, Theirs, Manager, Member, /* UI-022, portraits: */ Coach, Staff }

    /// <summary>UI-021: things in a picture besides the people.</summary>
    public enum PictureThing { None, ArrowsUp, ArrowsDown, Star, Bolt, Cake, Press, Film, Heart, Barrier, Boxes }

    /// <summary>UI-021: the light of a club picture.</summary>
    public enum PictureMood { Joy, Calm, Sad, Up, Down }

    /// <summary>UI-021: one person in a club picture.</summary>
    public sealed class PictureActor
    {
        public int Id;
        public string Name;
        public PicturePose Pose;
        public PictureWear Wear;
        /// <summary>The job of <see cref="PictureWear.Staff"/>.</summary>
        public StaffJob Job;
        /// <summary>The kind of <see cref="PictureWear.Coach"/>.</summary>
        public CoachRole Coach;
        /// <summary>CHAR-012: that coach's own look (<see cref="Coach.Face"/>).</summary>
        public int CoachFace;
        /// <summary>Metres from the middle (to the viewer's right), metres towards the viewer, degrees turned.</summary>
        public float X, Z, Turn;
    }

    /// <summary>UI-021 (DR-139): who is in a picture of a big club moment: real names, and whose shirts they wear. Plain data, drawn by ClubPicture.</summary>
    public sealed class PictureCast
    {
        /// <summary>A bought club's team; null: the main squad.</summary>
        public RivalClub Team;
        /// <summary>The other club: its flag on the right, and the shirts of <see cref="PictureWear.Theirs"/> (null: none).</summary>
        public RivalClub Other;
        public PictureMood Mood;
        public PictureThing Thing;
        public readonly List<PictureActor> Actors = new List<PictureActor>();

        /// <summary>A coached match is over: the players who played, the first one in front.</summary>
        public static PictureCast Match(LiveMatch m, RivalClub team)
        {
            var c = new PictureCast { Team = team, Mood = m.Won ? PictureMood.Joy : PictureMood.Sad };
            for (int i = 0; i < m.Ours.Count && i < 5; i++)
            {
                var f = m.Ours[i];
                var (x, z, turn) = Place(i);
                c.Actors.Add(new PictureActor
                {
                    Id = f.Id, Name = f.Name, X = x, Z = z, Turn = turn,
                    Pose = m.Won ? (i == 0 ? PicturePose.Celebrate : i % 2 == 1 ? PicturePose.Pump : PicturePose.Celebrate) : i == 1 ? PicturePose.Down : PicturePose.Loss,
                });
            }
            return c;
        }

        // ---------------------------------------------------------------- Who is in which picture

        /// <summary>The players of a team, its line-up first; with too few, club members in their own clothes.</summary>
        static List<PictureActor> People(ClubSimulation sim, RivalClub team, int n)
        {
            var l = new List<PictureActor>();
            void Add(int id, string name, PictureWear wear)
            {
                if (l.Count < n && !l.Exists(a => a.Id == id && a.Wear == wear)) l.Add(new PictureActor { Id = id, Name = name, Wear = wear });
            }
            var wear = team == null || team.OwnedByUs ? PictureWear.Ours : PictureWear.Theirs;
            if (team != null)
            {
                foreach (var p in sim.League.LineupOf(team)) Add(p.Id, p.Name, wear);
                foreach (var p in team.Players) Add(p.Id, p.Name, wear);
            }
            else
            {
                foreach (var p in sim.League.OurLineup(sim.Club)) Add(p.Id, p.Name, wear);
                foreach (var p in sim.Club.Players) Add(p.Id, p.Name, wear);
            }
            for (int i = 0; l.Count < n; i++) Add(-10 - i, null, PictureWear.Member);
            return l;
        }

        static PictureActor Boss() => new PictureActor { Id = -1, Wear = PictureWear.Manager };
        static PictureActor Member(int i, string name = null) => new PictureActor { Id = -10 - i, Name = name, Wear = PictureWear.Member };

        /// <summary>The first in front, the others beside, each with a pose.</summary>
        PictureCast Put(params (PictureActor who, PicturePose pose)[] people)
        {
            foreach (var (who, pose) in people)
            {
                (who.X, who.Z, who.Turn) = Place(Actors.Count);
                who.Pose = pose;
                Actors.Add(who);
            }
            return this;
        }

        /// <summary>"MATCH WON": the line-up.</summary>
        public static PictureCast Won(ClubSimulation sim)
        {
            var l = People(sim, null, 3);
            return new PictureCast().Put((l[0], PicturePose.Party), (l[1], PicturePose.Cheer), (l[2], PicturePose.Cheer));
        }

        /// <summary>UI-022: the wide picture on the CLUB window's home page: the team, with the manager when the club is ours.</summary>
        public static PictureCast Home(ClubSimulation sim, RivalClub team, bool ours)
        {
            int have = team != null ? team.Players.Count : sim.Club.Players.Count;
            var l = People(sim, team, System.Math.Min(6, System.Math.Max(4, have)));
            if (ours) l.Insert(1, Boss());
            var poses = new[] { PicturePose.Cross, PicturePose.Hips, PicturePose.Stand, PicturePose.Hips, PicturePose.ShowBat, PicturePose.Cross, PicturePose.Hips };
            var c = new PictureCast { Team = team, Mood = PictureMood.Calm };
            for (int i = 0; i < l.Count; i++) c.Put((l[i], poses[i]));
            return c;
        }

        /// <summary>A tournament won: the winner lifts the cup.</summary>
        public static PictureCast Cup(ClubSimulation sim, string winner)
        {
            PictureActor first = null;
            foreach (var p in sim.Club.Players) if (p.Name == winner) { first = new PictureActor { Id = p.Id, Name = p.Name }; break; }
            first ??= new PictureActor { Id = 0, Name = winner };
            var l = People(sim, null, 5);
            l.RemoveAll(a => a.Wear == PictureWear.Ours && a.Name == winner);
            return new PictureCast().Put((first, PicturePose.Cup), (l[0], PicturePose.Cheer), (l[1], PicturePose.Cheer), (l[2], PicturePose.Cheer), (l[3], PicturePose.Party));
        }

        /// <summary>The season is over: the squad with the manager.</summary>
        public static PictureCast Season(ClubSimulation sim, int change, int position)
        {
            var l = People(sim, null, 4); var boss = Boss();
            if (change > 0) return new PictureCast { Mood = PictureMood.Up, Thing = PictureThing.ArrowsUp }
                .Put((l[0], PicturePose.Party), (boss, PicturePose.Cheer), (l[1], PicturePose.Cheer), (l[2], PicturePose.Party), (l[3], PicturePose.Cheer));
            if (change < 0) return new PictureCast { Mood = PictureMood.Down, Thing = PictureThing.ArrowsDown }
                .Put((l[0], PicturePose.Loss), (boss, PicturePose.Cross), (l[1], PicturePose.Down), (l[2], PicturePose.Hips), (l[3], PicturePose.Loss));
            bool top = position <= 3;
            return new PictureCast { Mood = top ? PictureMood.Joy : PictureMood.Calm }
                .Put((boss, top ? PicturePose.Cheer : PicturePose.Cross), (l[0], top ? PicturePose.Party : PicturePose.Wave), (l[1], top ? PicturePose.Cheer : PicturePose.Hips),
                     (l[2], top ? PicturePose.Party : PicturePose.Stand), (l[3], top ? PicturePose.Cheer : PicturePose.Wave));
        }

        /// <summary>A club was bought: the manager with the key; the flag of the club's team beside ours.</summary>
        public static PictureCast Bought(ClubSimulation sim, RivalClub club)
        {
            var l = People(sim, null, 2);
            return new PictureCast { Other = club }.Put((Boss(), PicturePose.Key), (l[0], PicturePose.Cheer), (l[1], PicturePose.Cheer));
        }

        /// <summary>The best player the club ever had: in front, two teammates behind.</summary>
        public static PictureCast NewStar(ClubSimulation sim, ClubPlayer who)
        {
            var l = People(sim, null, 3);
            l.RemoveAll(a => a.Wear == PictureWear.Ours && a.Id == who.Id);
            return new PictureCast { Thing = PictureThing.Star }
                .Put((new PictureActor { Id = who.Id, Name = who.Name }, PicturePose.ShowBat), (l[0], PicturePose.Stand), (l[1], PicturePose.Cheer));
        }

        /// <summary>BRAND-003: one of our players in front of the sponsor's barrier.</summary>
        public static PictureCast Talent(ClubSimulation sim)
        {
            var c = new PictureCast { Thing = PictureThing.Barrier };
            c.Side(People(sim, null, 1)[0], PicturePose.ShowBat, -0.50f, 8f);
            return c;
        }

        /// <summary>NEW IN THE SHOP: two players between the boxes.</summary>
        public static PictureCast Delivery(ClubSimulation sim)
        {
            var l = People(sim, null, 2); var c = new PictureCast { Thing = PictureThing.Boxes };
            c.Side(l[0], PicturePose.Hips, -0.50f, 8f); c.Side(l[1], PicturePose.Wave, 0.56f, -8f);
            return c;
        }

        /// <summary>The two wall posters: one player with the bat, or two.</summary>
        public static PictureCast Poster(ClubSimulation sim, RivalClub club, bool team)
        {
            var l = People(sim, club, 2); var c = new PictureCast { Team = club, Mood = PictureMood.Calm };
            if (!team) { c.Side(l[0], PicturePose.ShowBat, 0.10f, 4f); return c; }
            c.Side(l[1], PicturePose.Hips, 0.22f, -6f); c.Side(l[0], PicturePose.Cross, -0.17f, 6f);
            c.Actors[0].Z -= 0.25f;
            return c;
        }

        void Side(PictureActor who, PicturePose pose, float x, float turn) { who.Pose = pose; who.X = x; who.Z = 0.25f; who.Turn = turn; Actors.Add(who); }

        /// <summary>STORY-001: who a letter is about (null: its picture shows nobody).</summary>
        public static PictureCast Letter(ClubSimulation sim, StoryCase s)
        {
            if (s == null) return null;
            PictureActor Player(int id)
            {
                foreach (var p in sim.Club.Players) if (p.Id == id) return new PictureActor { Id = p.Id, Name = p.Name };
                return People(sim, null, 1)[0];
            }
            var other = s.ClubId != 0 ? sim.League.Rival(s.ClubId) : null;
            var c = new PictureCast { Mood = PictureMood.Calm };
            switch (s.Id)
            {
                case "wrist": return c.Put((Player(s.PlayerId), PicturePose.Wrist));
                case "early": return c.Put((Player(s.PlayerId), PicturePose.Key));
                case "advert": c.Thing = PictureThing.Film; return c.Put((Player(s.PlayerId), PicturePose.ShowBat));
                case "tempt":
                {
                    c.Other = other;
                    c.Side(Player(s.PlayerId), PicturePose.Cross, -0.34f, 6f);
                    if (other != null) c.Side(People(sim, other, 1)[0], PicturePose.Wave, 0.42f, -20f);
                    return c;
                }
                case "mock":
                {
                    if (other == null) return null;
                    c.Other = other; c.Thing = PictureThing.Bolt;
                    var us = People(sim, null, 2); var them = People(sim, other, 2);
                    c.Side(us[0], PicturePose.Cross, -0.40f, 24f); c.Side(us[1], PicturePose.Hips, -0.94f, 24f);
                    c.Side(them[0], PicturePose.Hips, 0.40f, -24f); c.Side(them[1], PicturePose.Cross, 0.94f, -24f);
                    c.Actors[1].Z = c.Actors[3].Z = -0.1f;
                    return c;
                }
                case "quarrel":
                    c.Thing = PictureThing.Bolt;
                    c.Side(Player(s.PlayerId), PicturePose.Cross, -0.36f, -38f); c.Side(Player(s.OtherId), PicturePose.Cross, 0.36f, 38f);
                    return c;
                case "press": c.Thing = PictureThing.Press; return c.Put((Boss(), PicturePose.Hips));
                case "film": c.Thing = PictureThing.Film; return c.Put((Boss(), PicturePose.Hips), (Member(0), PicturePose.Wave), (Member(1), PicturePose.Cheer));
                case "birthday":
                    c.Mood = PictureMood.Joy; c.Thing = PictureThing.Cake;
                    return c.Put((Member(0, s.Name), PicturePose.Party), (Boss(), PicturePose.Cheer), (Member(1), PicturePose.Cheer));
                case "school": c.Mood = PictureMood.Joy; return c.Put((Boss(), PicturePose.Wave), (Member(0), PicturePose.Cheer), (Member(1), PicturePose.Wave));
                case "charity": c.Mood = PictureMood.Joy; c.Thing = PictureThing.Heart; return c.Put((Boss(), PicturePose.Hips), (Member(0), PicturePose.Wave), (Member(1), PicturePose.Cheer));
                default: return null; // roof, wallet, fee: things only
            }
        }

        /// <summary>The first in the middle and in front, the others beside and a little behind, turned to the middle.</summary>
        public static (float x, float z, float turn) Place(int i)
        {
            if (i == 0) return (0f, 0.35f, 0f);
            int row = (i + 1) / 2; float side = i % 2 == 1 ? -1f : 1f;
            return (side * (0.30f + 0.52f * row), 0.35f - 0.35f * row, -side * 9f * row);
        }

        static int Start(int id, int bodies) => ((id % bodies) + bodies) % bodies;

        /// <summary>UI-022: the body of somebody alone in a portrait: always the same one, and the first choice in every other picture too.</summary>
        public static int BodyOf(int id, string name, IReadOnlyList<bool> female)
        {
            if (female.Count == 0) return -1;
            var want = NameGenerator.IsFemale(name);
            int start = Start(id, female.Count);
            if (want == null || female[start] == want) return start;
            // KI-231: the others are shared out evenly. Taking the next body that fits gave 80 % of the men the same one.
            int fitting = 0;
            foreach (bool w in female) if (w == want) fitting++;
            if (fitting == 0) return start;
            int nth = Start(start + UnityEngine.Mathf.FloorToInt(id / (2f * female.Count)), fitting);
            for (int i = 0; i < female.Count; i++) if (female[i] == want && nth-- == 0) return i;
            return start;
        }

        /// <summary>
        /// A body for everybody: woman or man as the name says, the same one for the same person, and nobody twice while there
        /// are others. <paramref name="female"/>: the bodies there are; <paramref name="manager"/>: the one the manager chose (not
        /// one of these: −1).
        /// </summary>
        /// <param name="known">CHAR-011: the body of somebody who has one of their own (−1: nobody in particular); it never changes.</param>
        public int[] Bodies(IReadOnlyList<bool> female, int manager = -1, System.Func<PictureActor, int> known = null)
        {
            var got = new int[Actors.Count]; var used = new int[female.Count];
            if (manager >= 0 && manager < used.Length && Actors.Exists(a => a.Wear == PictureWear.Manager)) used[manager]++;
            for (int i = 0; i < got.Length; i++)
            {
                got[i] = known != null && Actors[i].Wear != PictureWear.Manager ? known(Actors[i]) : -1;
                if (got[i] >= 0) used[got[i]]++;
            }
            for (int i = 0; i < got.Length; i++)
            {
                if (Actors[i].Wear == PictureWear.Manager) { got[i] = manager; continue; }
                if (got[i] >= 0) continue;
                var want = NameGenerator.IsFemale(Actors[i].Name);
                int best = -1, start = BodyOf(Actors[i].Id, Actors[i].Name, female);
                for (int k = 0; k < female.Count; k++)
                {
                    int b = (start + k) % female.Count;
                    if (want != null && female[b] != want) continue;
                    if (best < 0 || used[b] < used[best]) best = b;
                }
                if (best < 0) best = start;
                used[best]++; got[i] = best;
            }
            return got;
        }
    }
}
