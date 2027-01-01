using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// UI-022 (DR-140): the CLUB window. Large group buttons, below them the pages of the open group; the page scrolls on the left
    /// and, where people are shown, the chosen one stands in the panel on the right.
    /// </summary>
    public partial class ClubUI
    {
        const float SideWidth = 640f;
        static readonly int Groups = ClubPages.GroupNames.Length, Pages = ClubPages.Names.Length;
        readonly Image[] _groupImages = new Image[Groups], _pageImages = new Image[Pages];
        readonly TMP_Text[] _groupLabels = new TMP_Text[Groups], _pageLabels = new TMP_Text[Pages];
        readonly GameObject[] _groupDots = new GameObject[Groups], _pageDots = new GameObject[Pages];
        readonly ClubPage[] _lastPage = new ClubPage[Groups]; // each group opens where you left it
        bool? _tabsGerman; // LANG-001: the buttons are measured again when the language changes
        RectTransform _sideContent;
        GameObject _side;
        ScrollRect _scroll, _sideScroll;
        HallHidden _hallHidden;
        CanvasGroup _bodyFade; // another page comes up softly
        RectTransform _frame;
        ClubPage _scrolledTab = (ClubPage)(-1);

        void Go(ClubPage page)
        {
            _skillsOf = null; // TRAIN-001
            _tab = page; _lastPage[(int)ClubPages.GroupOf(page)] = page;
            _clubPage = -1; _division = -1; _programFor = NoPicker;
            _dirty = true;
        }

        void BuildWindow(Transform root)
        {
            for (int g = 0; g < Groups; g++) _lastPage[g] = ClubPages.Of((ClubGroup)g)[0];

            // The whole screen under the top bar; the hall behind it is not drawn meanwhile.
            var back = Img("ClubWindow", root, new Color(0.02f, 0.05f, 0.14f));
            _window = back.gameObject;
            _windowGroup = _window.AddComponent<CanvasGroup>();
            _hallHidden = _window.AddComponent<HallHidden>();
            var brt = back.rectTransform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(-300f, -60f); brt.offsetMax = new Vector2(300f, -66f); // past the safe area to the glass
            var img = ArcadeKit.Window(Img("Frame", back.transform, Color.white), pop: false);
            var rt = _frame = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(316f, 72f); rt.offsetMax = new Vector2(-312f, -10f);
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(30, 30, 22, 24); v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var header = Row("Header", rt, 12);
            ArcadeKit.HeaderRibbon(header.transform, "CLUB", 190, 88, 30, 22);
            for (int i = 0; i < Groups; i++)
            {
                var g = (ClubGroup)i;
                var b = Btn("Group_" + g, header.transform, ClubPages.GroupNames[i], 24, ButtonDark, () => Go(_lastPage[(int)g]), out _groupLabels[i]);
                IconOn(b, _groupLabels[i], ClubPages.GroupIcons[i], 34f);
                _groupImages[i] = b.GetComponent<Image>();
                _groupDots[i] = Dot(b.transform);
            }
            NewRect("Spacer", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", header.transform, "X", 24, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 58, 58);

            var sub = Row("SubtitleRow", rt, 10);
            for (int i = 0; i < Pages; i++)
            {
                var p = (ClubPage)i;
                var b = Btn("Tab_" + p, sub.transform, ClubPages.Names[i], 20, ButtonDark, () => Go(p), out _pageLabels[i]);
                IconOn(b, _pageLabels[i], ClubPages.Icons[i], 26f);
                _pageImages[i] = b.GetComponent<Image>();
                _pageDots[i] = Dot(b.transform);
            }
            NewRect("Spacer", sub.transform).gameObject.AddComponent<LayoutElement>().preferredWidth = 8;
            var prev = Btn("PrevClub", sub.transform, "<", 24, ButtonBlue, () => Step(-1), out _); _prev = prev.gameObject; Size(_prev, 60, 48);
            var next = Btn("NextClub", sub.transform, ">", 24, ButtonBlue, () => Step(1), out _); _next = next.gameObject; Size(_next, 60, 48);
            _logo = EmblemArt.Logo(sub.transform, "Logo", default); Size(_logo.gameObject, 50, 50); // CLUB-LOGO
            _subtitle = SingleLine(Txt("Subtitle", sub.transform, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Muted));
            var sl = _subtitle.gameObject.AddComponent<LayoutElement>(); sl.flexibleWidth = 1; sl.minWidth = 200; sl.preferredWidth = 200; sl.preferredHeight = 48;
            Separator(rt);

            var body = Row("Body", rt, 18);
            body.childForceExpandHeight = true;
            _bodyFade = body.gameObject.AddComponent<CanvasGroup>();
            body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            _scroll = ScrollArea("Viewport", body.transform, out _content, 8f);
            var view = _scroll.gameObject.AddComponent<LayoutElement>(); view.flexibleWidth = 1; view.minWidth = 0; view.preferredWidth = 400;
            var side = Skin(Img("Side", body.transform, Color.white), "card_arcade");
            _side = side.gameObject;
            var se = _side.AddComponent<LayoutElement>(); se.preferredWidth = se.minWidth = SideWidth;
            _sideScroll = ScrollArea("SideView", side.transform, out _sideContent, 10f);
            var srt = (RectTransform)_sideScroll.transform; srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(22f, 24f); srt.offsetMax = new Vector2(-22f, -20f);
            _side.SetActive(false);
            _into = _content;
        }

        /// <summary>SYS-002: a page scrolls when it is longer than the window.</summary>
        static ScrollRect ScrollArea(string name, Transform parent, out RectTransform content, float spacing)
        {
            var viewport = NewRect(name, parent);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var cv = content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = spacing;
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var s = viewport.gameObject.AddComponent<ScrollRect>();
            s.content = content; s.viewport = viewport;
            s.horizontal = false;
            s.movementType = ScrollRect.MovementType.Clamped;
            s.scrollSensitivity = 30f;
            return s;
        }

        /// <summary>The red dot on a button: something there waits for you.</summary>
        static GameObject Dot(Transform button)
        {
            var d = Img("Waits", button, ArcadeKit.CloseRed);
            d.sprite = Frame("circle"); d.raycastTarget = false;
            Place(d.rectTransform, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(-8f, -9f), new Vector2(24f, 24f));
            var rim = Img("Rim", d.transform, Color.white); rim.sprite = Frame("circle"); rim.raycastTarget = false; // white ring
            Stretch(rim.rectTransform); var red = Img("Red", d.transform, ArcadeKit.CloseRed); red.sprite = Frame("circle"); red.raycastTarget = false; Stretch(red.rectTransform, 3f, 3f, 3f, 3f);
            d.gameObject.SetActive(false);
            return d.gameObject;
        }

        void SetSubtitle()
        {
            string text = SubtitleText();
            if (_subtitle.text != text) _subtitle.text = text;
        }

        void RefreshButtons()
        {
            if (_tabsGerman != Loc.German)
            {
                _tabsGerman = Loc.German;
                for (int i = 0; i < Groups; i++) Size(_groupImages[i].gameObject, Mathf.Clamp(_groupLabels[i].GetPreferredValues(Loc.T(ClubPages.GroupNames[i])).x + 76f, 150f, 250f), 62);
                for (int i = 0; i < Pages; i++) Size(_pageImages[i].gameObject, Mathf.Clamp(_pageLabels[i].GetPreferredValues(Loc.T(ClubPages.Names[i])).x + 62f, 120f, 230f), 48);
            }
            var open = ClubPages.GroupOf(_tab);
            for (int g = 0; g < Groups; g++)
            {
                bool any = false;
                _groupImages[g].color = (int)open == g ? Accent : ButtonDark;
                foreach (var p in ClubPages.Of((ClubGroup)g))
                {
                    int i = (int)p;
                    bool waits = _visit == null && _hall != null && ClubPages.Waits(p, _sim, _hall, _team);
                    any |= waits;
                    _pageImages[i].gameObject.SetActive((int)open == g && p != ClubPage.Home);
                    _pageImages[i].color = _tab == p ? Accent : ButtonDark;
                    _pageDots[i].SetActive(waits);
                }
                _groupDots[g].SetActive(any);
            }
        }

        static void Empty(RectTransform content)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        void Rebuild()
        {
            if (_scrolledTab != _tab) // another page: from the top
            {
                _scrolledTab = _tab;
                _content.anchoredPosition = _sideContent.anchoredPosition = Vector2.zero;
                _bodyFade.alpha = 0f;
            }
            Empty(_content); Empty(_sideContent);
            _into = _content;
            ResolveClub();
            RefreshClubHeader();
            RefreshButtons();
            SetSubtitle();
            bool side = false;
            if (_hall == null) Note("Loading the club…");
            else if (BuildSkills()) { } // TRAIN-001: one player's page
            else switch (_tab)
            {
                case ClubPage.Home: BuildHome(); break;
                case ClubPage.Squad: side = BuildSquad(); break;
                case ClubPage.Youth: if (IsMain) BuildYouth(); else Hero("youth", "YOUTH GROUP", "The youth group belongs to your main club."); break;
                case ClubPage.Transfers: BuildTransfers(); break;
                case ClubPage.League: BuildLeague(); break;
                case ClubPage.Clubs: if (_clubPage > 0) BuildClubPage(_clubPage); else BuildClubs(); break;
                case ClubPage.Coaches: if (_visit != null) BuildVisitStaff(true); else side = BuildCoaches(); break;
                case ClubPage.HallStaff: if (_visit != null) BuildVisitStaff(false); else { BuildHallStaff(_hall); side = true; } break;
                case ClubPage.Finance: BuildFinance(); break;
                case ClubPage.Sponsors: BuildSponsors(); break;
                case ClubPage.Goals: BuildGoals(); break;
                case ClubPage.Trophies: BuildTrophies(); break;
                case ClubPage.Trends: BuildTrends(); break;
                default: BuildReputation(); break;
            }
            _into = _content;
            if (_side.activeSelf != side) _side.SetActive(side);
        }
    }
}
