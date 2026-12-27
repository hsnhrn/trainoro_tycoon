using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// TECH-005: the multiple-choice panel. Shows a question with four answers (keys 1–4 or tap); after the answer the
    /// right one turns green, a wrong pick red, with the explanation, and CONTINUE (Enter / Space) closes or goes on.
    /// Built in code on first use (its own canvas over the HUD).
    /// </summary>
    public sealed class CoachingUI : MonoBehaviour
    {
        static CoachingUI _instance;

        /// <summary>KI-103: the frame it last closed (its Space / Enter must not reach the hall's pause key).</summary>
        public static int ClosedFrame { get; private set; } = -1;

        public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;

        GameObject _root;
        TMP_Text _who, _question, _explanation, _continueLabel;
        readonly Image[] _optionBg = new Image[4];
        readonly TMP_Text[] _optionText = new TMP_Text[4];
        readonly Image[] _optionIcon = new Image[4];
        GameObject _hint; Image _hintIcon; TMP_Text _hintText;
        static readonly System.Collections.Generic.Dictionary<FaultId, Sprite> _faultIcons = new System.Collections.Generic.Dictionary<FaultId, Sprite>();
        Button _continue;
        Mcq _mcq;
        int _picked = -1;
        Action<bool> _answered;
        Action _closed;
        // TECH-006: another way to answer (SHOW BY PLAYING), offered before an answer is picked.
        Button _extra;
        TMP_Text _extraLabel;
        Action _extraAction;

        static readonly Color OptionColor = new Color(0.14f, 0.28f, 0.62f, 1f);
        static readonly Color RightColor = new Color(0.2f, 0.55f, 0.28f, 1f);
        static readonly Color WrongColor = new Color(0.65f, 0.22f, 0.2f, 1f);

        /// <summary>Opens a question. <paramref name="answered"/> runs as soon as an answer is picked (right or not);
        /// <paramref name="closed"/> when it closes (CONTINUE, or Esc / cancelled before an answer).</summary>
        public static void Show(string who, Mcq mcq, Action<bool> answered, Action closed = null, string extraLabel = null, Action extra = null)
        {
            if (mcq == null) return;
            if (_instance == null)
            {
                var go = new GameObject("CoachingUI");
                _instance = go.AddComponent<CoachingUI>();
                _instance.Build();
            }
            _instance.Open(who, mcq, answered, closed, extraLabel, extra);
        }

        /// <summary>Closes now, answered or not (Esc, walked away, mode changed); <c>closed</c> still runs.</summary>
        public static void Cancel()
        {
            if (!IsOpen) return;
            ClosedFrame = Time.frameCount;
            _instance._root.SetActive(false);
            var closed = _instance._closed;
            _instance._closed = null;
            closed?.Invoke();
        }

        /// <summary>The question on screen was answered.</summary>
        public static bool Answered => IsOpen && _instance._picked >= 0;

        Image _dim;
        RectTransform _panel;

        /// <summary>TECH-007: in walk mode the panel sits on the right and the hall stays bright, so the manager's
        /// gesture, the player and the hint ring stay in view; elsewhere it is centred over a dimmed screen.</summary>
        void Layout()
        {
            bool walk = WalkModeController.Instance != null && WalkModeController.Instance.Active;
            var anchor = walk ? new Vector2(1f, 0.5f) : new Vector2(0.5f, 0.5f);
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = anchor;
            _panel.anchoredPosition = walk ? new Vector2(-24f, 40f) : Vector2.zero;
            _panel.sizeDelta = new Vector2(walk ? 720f : 1100f, _panel.sizeDelta.y);
            _dim.color = new Color(0f, 0f, 0f, walk ? 0.12f : 0.45f);
        }

        void Build()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("CoachingCanvas", transform, 40);
            var safe = SafeRoot(canvas);
            var dim = Img("Dim", safe, new Color(0f, 0f, 0f, 0.45f)); // also keeps taps off the hall behind
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            _root = dim.gameObject;

            var panel = ArcadeKit.Window(Img("Panel", dim.transform, Color.white));
            _dim = dim; _panel = panel.rectTransform;
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 0f));
            VerticalPanel(panel, 28, 12);

            _who = Txt("Who", panel.transform, 20, TextAnchor.UpperLeft, FontStyle.Bold, Accent);
            _question = Txt("Question", panel.transform, 28, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var bg = Skin(Img($"Option{i}", panel.transform, OptionColor), "card");
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => Pick(index));
                var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
                v.padding = new RectOffset(18, 18, 12, 12);
                v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                bg.gameObject.AddComponent<LayoutElement>().minHeight = 64f;
                _optionBg[i] = bg;
                _optionText[i] = Txt("Text", bg.transform, 22, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
                // ART-017: the fault's icon on the left (only on "what is wrong?" options).
                var icon = Img("Icon", bg.transform, Color.white);
                icon.raycastTarget = false; icon.preserveAspect = true;
                icon.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var irt = icon.rectTransform;
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(12f, 0f); irt.sizeDelta = new Vector2(56f, 56f);
                icon.gameObject.SetActive(false);
                _optionIcon[i] = icon;
            }
            // The hint: a row under the question, the fault's icon (question 2) and the text that leads to the answer.
            var hint = Skin(Img("Hint", panel.transform, new Color(1f, 0.58f, 0.15f, 0.2f)), "card");
            var hl = hint.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(14, 14, 8, 8); hl.spacing = 12f; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            _hintIcon = Img("Icon", hint.transform, Color.white);
            _hintIcon.preserveAspect = true; _hintIcon.raycastTarget = false;
            var hle = _hintIcon.gameObject.AddComponent<LayoutElement>(); hle.preferredWidth = hle.preferredHeight = hle.minWidth = hle.minHeight = 48f;
            _hintText = Txt("Text", hint.transform, 21, TextAnchor.MiddleLeft, FontStyle.Normal, Accent);
            _hintText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            _hint = hint.gameObject;
            _explanation = Txt("Explanation", panel.transform, 21, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            _continue = Btn("Continue", panel.transform, "CONTINUE", 24, ButtonBlue, Close, out _continueLabel, Sfx.UiConfirm);
            Size(_continue.gameObject, 300f, 64f);
            _extra = Btn("Extra", panel.transform, "", 22, Positive * 0.7f + Color.black * 0.3f, Extra, out _extraLabel, Sfx.UiConfirm);
            Size(_extra.gameObject, 420f, 64f);
            _root.SetActive(false);
        }

        /// <summary>ART-017: the fault's icon (loaded once), or null if missing (text only).</summary>
        internal static Sprite FaultIcon(FaultId id)
        {
            if (_faultIcons.TryGetValue(id, out var s)) return s;
            var tex = Resources.Load<Texture2D>(TechniqueFaults.IconPath(id));
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
            _faultIcons[id] = s;
            return s;
        }

        void Open(string who, Mcq mcq, Action<bool> answered, Action closed, string extraLabel, Action extra)
        {
            _extraAction = extra;
            _extraLabel.text = extraLabel ?? "";
            _extra.gameObject.SetActive(extra != null);
            _mcq = mcq; _picked = -1; _answered = answered; _closed = closed;
            _who.text = who ?? "";
            _who.gameObject.SetActive(!string.IsNullOrEmpty(who));
            _question.text = mcq.question;
            _hint.SetActive(!string.IsNullOrEmpty(mcq.hint));
            _hintText.text = "<b>Hint:</b> " + mcq.hint;
            var hintSprite = mcq.hintFault.HasValue ? FaultIcon(mcq.hintFault.Value) : null;
            _hintIcon.sprite = hintSprite;
            _hintIcon.gameObject.SetActive(hintSprite != null);
            bool keys = !PointerInput.TouchMode;
            for (int i = 0; i < 4; i++)
            {
                _optionBg[i].color = OptionColor;
                _optionText[i].text = (keys ? $"<b>{i + 1}</b>   " : "") + mcq.options[i].text;
                var sprite = mcq.options[i].fault.HasValue ? FaultIcon(mcq.options[i].fault.Value) : null;
                _optionIcon[i].sprite = sprite;
                _optionIcon[i].gameObject.SetActive(sprite != null);
                _optionBg[i].GetComponent<VerticalLayoutGroup>().padding = new RectOffset(sprite != null ? 80 : 18, 18, 12, 12); // the setter re-lays it out
            }
            _explanation.text = "";
            _explanation.gameObject.SetActive(false);
            _continue.gameObject.SetActive(false);
            Layout();
            _root.SetActive(true);
        }

        void Pick(int i)
        {
            if (_picked >= 0 || _mcq == null) return;
            _picked = i;
            bool right = _mcq.options[i].right;
            int r = _mcq.Right;
            for (int k = 0; k < 4; k++)
                _optionBg[k].color = k == r ? RightColor : k == i ? WrongColor : OptionColor;
            _explanation.text = (right ? "<color=#73E680><b>Right.</b></color> " : "<color=#FF6661><b>Not quite.</b></color> ")
                                + _mcq.options[i].explanation
                                + (right ? "" : $"\n<b>Right answer:</b> {_mcq.options[r].text}. {_mcq.options[r].explanation}");
            _explanation.gameObject.SetActive(true);
            _continue.gameObject.SetActive(true);
            _extra.gameObject.SetActive(false);
            ClubAudio.Ui(right ? Sfx.UiConfirm : Sfx.UiBack);
            _answered?.Invoke(right);
        }

        /// <summary>The other answer (SHOW BY PLAYING): the panel closes (closed runs), then the action.</summary>
        void Extra()
        {
            if (_picked >= 0 || _extraAction == null) return;
            var act = _extraAction;
            _extraAction = null;
            Cancel();
            act();
        }

        void Close()
        {
            if (_picked < 0) return;
            ClosedFrame = Time.frameCount;
            _root.SetActive(false);
            var closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        void Update()
        {
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_picked < 0)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick(0);
                else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick(1);
                else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Pick(2);
                else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) Pick(3);
                else if (kb.pKey.wasPressedThisFrame && _extraAction != null) Extra();
                else if (kb.escapeKey.wasPressedThisFrame) Cancel();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) Close();
        }
    }
}
