using ExileCore.Shared.Attributes;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;
using System.Windows.Forms;

namespace RegexBuilder
{
    public class Settings : ISettings
    {
        public ToggleNode Enable { get; set; } = new ToggleNode(false);

        [Menu("Show regex builder")]
        public ToggleNode ShowFaustusBuyerSettings { get; set; } = new ToggleNode(true);

        [Menu("Use regex builder hotkey")]
        public ToggleNode UseRegexBuilderHotkey { get; set; } = new ToggleNode(false);

        [Menu("Set key")]
        public HotkeyNode RegexBuilderHotkey { get; set; } = new HotkeyNode(Keys.None);

        [Menu("Use Ctrl")]
        public ToggleNode RegexBuilderHotkeyCtrl { get; set; } = new ToggleNode(false);

        [Menu("Use Shift")]
        public ToggleNode RegexBuilderHotkeyShift { get; set; } = new ToggleNode(false);

        [Menu("Show regex button")]
        public ToggleNode FaustusButtonEnable { get; set; } = new ToggleNode(true);

        [Menu("Regex button width")]
        public RangeNode<float> FaustusButtonSize { get; set; } = new RangeNode<float>(70f, 20f, 200f);

        [Menu("Regex button height")]
        public RangeNode<float> FaustusButtonHeight { get; set; } = new RangeNode<float>(28f, 10f, 100f);

        [Menu("Regex button X")]
        public RangeNode<float> FaustusButtonX { get; set; } = new RangeNode<float>(1200f, 0f, 2560f);

        [Menu("Regex button Y")]
        public RangeNode<float> FaustusButtonY { get; set; } = new RangeNode<float>(1200f, 0f, 1440f);

        [Menu("Always show presets")]
        public ToggleNode AlwaysShowPresets { get; set; } = new ToggleNode(false);

        [Menu("Always show bad map mods")]
        public ToggleNode AlwaysShowBadMapMods { get; set; } = new ToggleNode(false);

        [Menu("Always show good map mods")]
        public ToggleNode AlwaysShowGoodMapMods { get; set; } = new ToggleNode(false);

        [Menu("Auto-paste regex")]
        public ToggleNode EnableRegexSniper { get; set; } = new ToggleNode(false);

        // Auf-/Zugeklappt-Zustand der Bereiche im Regex-Builder-Fenster (wird gespeichert)
        [IgnoreMenu]
        public ToggleNode SectionGeneralOpen { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode SectionMapsOpen { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode SectionChartsOpen { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public ToggleNode SectionBlueprintsOpen { get; set; } = new ToggleNode(true);

        [IgnoreMenu]
        public TextNode ItemSearchName { get; set; } = new TextNode("");

        [IgnoreMenu]
        public TextNode MaxFaustusPrice { get; set; } = new TextNode("0");

        [IgnoreMenu]
        public RangeNode<int> CurrencyType { get; set; } = new RangeNode<int>(0, 0, 1);
    }
}