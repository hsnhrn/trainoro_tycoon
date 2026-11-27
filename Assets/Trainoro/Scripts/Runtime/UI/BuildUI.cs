using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// Build button + shop panel: catalog grouped into Tables / Separators / Furniture (price, size, stats,
    /// lock reason), colour swatches for colourable items, and Move / Recolour / Sell for the selected item.
    /// Runtime-built prototype UI (UI-003 replaces it).
    /// </summary>
    public class BuildUI : MonoBehaviour
    {
        class ItemRow
        {
            public EquipmentDefinition def;
            public Text info;
            public Button buy;
            public Text buyLabel;
        }

        static readonly (EquipmentCategory cat, string title)[] Sections =
        {
            (EquipmentCategory.Table, "Tables"),
            (EquipmentCategory.Separator, "Separators"),
            (EquipmentCategory.Furniture, "Furniture"),
        };

        ClubSimulation _sim;
        BuildModeController _build;
        EquipmentCatalog _catalog;
        TrainingHallView _hall;
        TrainingHallUI _hallUi;
        FacilityState _watched;

        GameObject _panel, _selectedBox, _selectedSwatchRow;
        Text _buildLabel, _hint, _selectedTitle, _sellLabel;
        Image _buildButtonImage;
        readonly List<ItemRow> _rows = new List<ItemRow>();
        readonly List<Image> _shopSwatches = new List<Image>();
        readonly List<Image> _selectedSwatches = new List<Image>();
        List<Material> _palette = new List<Material>();
        string _lastHint;

        public void Bind(ClubSimulation simulation, BuildModeController build, EquipmentCatalog catalog,
                         TrainingHallView hall, TrainingHallUI hallUi)
        {
            _sim = simulation;
            _build = build;
            _catalog = catalog;
            _hall = hall;
            _hallUi = hallUi;
        }

        void Start()
        {
            if (_sim == null || _build == null || _catalog == null || _hall == null || _hall.State == null)
            {
                Debug.LogError("[Trainoro] BuildUI was not bound; add a GameBootstrap with catalog + build controller.", this);
                enabled = false;
                return;
            }
            // Shared palette: the first colourable item's options (all tables use the same colours).
            foreach (var d in _catalog.items)
                if (d != null && d.IsColorable) { _palette = d.colorOptions; break; }

            EnsureEventSystem();
            BuildCanvas();

            _build.StateChanged += Refresh;
            _build.Notice += OnNotice;
            _sim.Ledger.MoneyChanged += OnMoneyChanged;
            _sim.Restored += Refresh;
            _watched = _hall.State;
            _watched.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (_build != null) { _build.StateChanged -= Refresh; _build.Notice -= OnNotice; }
            if (_sim != null) { _sim.Ledger.MoneyChanged -= OnMoneyChanged; _sim.Restored -= Refresh; }
            if (_watched != null) _watched.Changed -= Refresh;
        }

        void Update()
        {
            if (_panel == null || !_build.IsActive) return;
            string hint = HintText();
            if (hint != _lastHint) { _lastHint = hint; _hint.text = hint; }
        }

        void OnMoneyChanged(int balance, int delta, string reason) => Refresh();

        void OnNotice(string message)
        {
            if (_hallUi != null) _hallUi.Toast(message);
        }

        // ---------------------------------------------------------------- Refresh

        void Refresh()
        {
            if (_panel == null) return;
            bool active = _build.IsActive;
            _panel.SetActive(active);
            _buildLabel.text = active ? "DONE" : "BUILD";
            _buildButtonImage.color = active ? Accent : ButtonBlue;
            if (!active) return;

            var f = _hall.State;
            foreach (var row in _rows)
            {
                var d = row.def;
                bool can = f.CanBuy(d, _sim.Ledger, out string reason);
                string size = $"{d.footprint.x * HallLayout.CellSize:0.#}×{d.footprint.y * HallLayout.CellSize:0.#} m";
                string meta = d.isTable
                    ? $"${d.price:N0} · {f.TableCapacity(d)} members · quality ×{d.quality:0.00} · space {d.ZoneLabel(SpaceTier.Small)}–{d.ZoneLabel(SpaceTier.Optimal)}"
                    : d.comfort > 0 ? $"${d.price:N0} · {size} · comfort +{d.comfort:0.#}" : $"${d.price:N0} · {size}";
                row.info.text = $"<b>{d.displayName}</b>\n<size=14>{meta}</size>" +
                                (can ? "" : $"\n<size=14><color=#{ColorUtility.ToHtmlStringRGB(Negative)}>{reason}</color></size>");
                row.buy.interactable = can;
                bool placingThis = _build.CurrentMode == BuildModeController.Mode.Placing && _build.GhostDefinition == d;
                row.buyLabel.text = placingThis ? "Placing…" : "Buy";
            }
            HighlightSwatches(_shopSwatches, _build.SelectedColor);

            var sel = _build.Selected;
            bool showSelected = sel != null && _build.CurrentMode == BuildModeController.Mode.Idle;
            _selectedBox.SetActive(showSelected);
            if (showSelected)
            {
                string colour = sel.Definition.IsColorable ? $" ({sel.Definition.ColorName(sel.ColorIndex)})" : "";
                _selectedTitle.text = $"Selected: <b>{sel.Definition.displayName}</b>{colour}";
                _sellLabel.text = $"Sell  +${sel.Definition.SellValue:N0}";
                _selectedSwatchRow.SetActive(sel.Definition.IsColorable);
                HighlightSwatches(_selectedSwatches, sel.ColorIndex);
            }

            _lastHint = HintText();
            _hint.text = _lastHint;
        }

        string HintText()
        {
            string bad = _build.InvalidReason != null
                ? $"\n<color=#{ColorUtility.ToHtmlStringRGB(Negative)}>{_build.InvalidReason}</color>" : "";
            var def = _build.GhostDefinition;
            switch (_build.CurrentMode)
            {
                case BuildModeController.Mode.Placing when def != null && def.category == EquipmentCategory.Separator:
                    if (_build.IsDraggingLine)
                        return $"Release to buy {_build.LineValidCount} of {_build.LineCount} × {def.displayName} = ${_build.LineValidCount * def.price:N0}{bad}";
                    return $"<b>{def.displayName}</b>: click-drag to draw a line · right-click / Esc to stop{bad}";
                case BuildModeController.Mode.Placing when def != null:
                    return $"Placing <b>{def.displayName}</b>: click to place · R rotate · right-click / Esc to stop.{SpaceHint(def)}{bad}";
                case BuildModeController.Mode.Moving when def != null:
                    return _build.IsDraggingItem
                        ? $"Moving <b>{def.displayName}</b>: release to drop · R rotate · right-click / Esc to cancel{SpaceHint(def)}{bad}"
                        : $"Moving <b>{def.displayName}</b>: click to drop · R rotate · right-click / Esc to cancel{SpaceHint(def)}{bad}";
                default:
                    return _build.Selected != null
                        ? "Drag the selected item to move it · R rotate · Del sell · Esc deselect. Click another item to select it."
                        : "Buy an item, or click placed equipment to select it (then drag to move).";
            }
        }

        /// <summary>Space tier of the table ghost and how many tables it would squeeze.</summary>
        string SpaceHint(EquipmentDefinition def)
        {
            if (_build.InvalidReason != null)
                return def.HasPlayZone ? $"\nA table needs at least {def.ZoneLabel(SpaceTier.Small)} free (green {def.ZoneLabel(SpaceTier.Optimal)})." : "";
            string line = "";
            if (def.HasPlayZone)
            {
                switch (_build.GhostTier)
                {
                    case SpaceTier.Optimal: line = $"\n<color=#{Hex(Positive)}>Space: optimal ({def.ZoneLabel(SpaceTier.Optimal)})</color>"; break;
                    case SpaceTier.Medium: line = $"\n<color=#{Hex(Warning)}>Space: medium ({def.ZoneLabel(SpaceTier.Medium)}): members a bit less happy</color>"; break;
                    case SpaceTier.Small: line = $"\n<color=#{Hex(Orange)}>Space: small ({def.ZoneLabel(SpaceTier.Small)}): members unhappy</color>"; break;
                }
            }
            if (_build.GhostDowngrades > 0)
                line += $"\n<color=#{Hex(Warning)}>Reduces the space of {_build.GhostDowngrades} nearby table{(_build.GhostDowngrades == 1 ? "" : "s")}</color>";
            return line;
        }

        void HighlightSwatches(List<Image> swatches, int selected)
        {
            for (int i = 0; i < swatches.Count; i++)
            {
                var outline = swatches[i].GetComponent<Outline>();
                if (outline != null) outline.enabled = i == selected;
            }
        }

        // ---------------------------------------------------------------- Build UI

        void BuildCanvas()
        {
            var root = CreateCanvas("BuildCanvas", transform, 11).transform;

            var toggle = Btn("BuildButton", root, "BUILD", 26, ButtonBlue, () => _build.SetActive(!_build.IsActive), out _buildLabel);
            _buildButtonImage = toggle.GetComponent<Image>();
            Place((RectTransform)toggle.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24), new Vector2(200, 64));

            var panelImg = Img("BuildPanel", root, PanelBg);
            _panel = panelImg.gameObject;
            var rt = panelImg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
            rt.anchoredPosition = new Vector2(-24, 100);
            rt.sizeDelta = new Vector2(500, 0);
            VerticalPanel(panelImg, 18, 5);

            var title = Txt("Title", rt, 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            title.text = "Build";

            if (_palette.Count > 1)
            {
                var swRow = Row("Colours", rt, 8);
                var label = Txt("Label", swRow.transform, 16, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
                label.text = "Table colour";
                Size(label.gameObject, 110, 34);
                BuildSwatches(swRow.transform, _shopSwatches, i => _build.SetColor(i));
            }

            foreach (var (cat, header) in Sections)
            {
                bool any = false;
                foreach (var def in _catalog.items)
                {
                    if (def == null || def.category != cat) continue;
                    if (!any)
                    {
                        Separator(rt);
                        var h = Txt($"Header_{header}", rt, 17, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
                        h.text = header.ToUpperInvariant();
                        any = true;
                    }
                    var row = Row($"Item_{def.id}", rt, 10);
                    var info = Txt("Info", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
                    info.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                    var captured = def;
                    var buy = Btn("Buy", row.transform, "Buy", 18, ButtonBlue, () => _build.BeginPlace(captured), out var buyLabel);
                    Size(buy.gameObject, 100, 44);
                    var colors = buy.colors;
                    colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f);
                    buy.colors = colors;
                    _rows.Add(new ItemRow { def = def, info = info, buy = buy, buyLabel = buyLabel });
                }
            }

            Separator(rt);
            var selRt = NewRect("Selected", rt);
            _selectedBox = selRt.gameObject;
            var selLayout = _selectedBox.AddComponent<VerticalLayoutGroup>();
            selLayout.spacing = 6;
            selLayout.childControlWidth = selLayout.childControlHeight = true;
            selLayout.childForceExpandWidth = true; selLayout.childForceExpandHeight = false;
            _selectedTitle = Txt("SelectedTitle", selRt, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            var actions = Row("Actions", selRt, 10);
            var sell = Btn("Sell", actions.transform, "Sell", 18, new Color(0.7f, 0.2f, 0.18f), () => _build.SellSelected(), out _sellLabel);
            Size(sell.gameObject, 170, 44);
            var recolor = Row("Recolor", selRt, 8);
            _selectedSwatchRow = recolor.gameObject;
            var rl = Txt("Label", recolor.transform, 16, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            rl.text = "Repaint (free)";
            Size(rl.gameObject, 120, 34);
            BuildSwatches(recolor.transform, _selectedSwatches, i => _build.RecolorSelected(i));

            _hint = Txt("Hint", rt, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            _hint.lineSpacing = 1.1f;
        }

        void BuildSwatches(Transform parent, List<Image> into, System.Action<int> onPick)
        {
            for (int i = 0; i < _palette.Count; i++)
            {
                int index = i;
                var mat = _palette[i];
                var color = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.grey;
                color.a = 1f;
                var b = Btn($"Swatch_{i}", parent, "", 12, color, () => onPick(index), out _);
                Size(b.gameObject, 34, 34);
                var o = b.gameObject.AddComponent<Outline>();
                o.effectColor = Color.white;
                o.effectDistance = new Vector2(3, -3);
                o.enabled = false;
                into.Add(b.GetComponent<Image>());
            }
        }
    }
}
