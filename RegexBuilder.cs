using ExileCore;
using ExileCore.Shared.Enums;
using RegexBuilder.Utils;
using ImGuiNET;
using SharpDX;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Windows.Forms;
using RectangleF = SharpDX.RectangleF;

namespace RegexBuilder
{
    public class RegexBuilder : BaseSettingsPlugin<Settings>
    {
        private SharpDX.Vector2 windowOffset;
        private bool _focusNameFieldOnNextDraw = false;
        private bool _settingsWindowWasOpen = false;
        private bool _regexBuilderHotkeyWasDown = false;

        // --- ADVANCED FILTER STATES ---
        // 0 = Any, 1 = Yes, 2 = No
        private int _filterRarity = 5; 
        private int _filterIdentified = 0;
        private int _filterCorrupted = 0;
        private int _filterFractured = 0;
        private int _filterMirrored = 0;
        private int _filterCrafted = 0;
        private int _filterVeiled = 0;
        private int _filterOriginator = 0;
        private int _filterDelirious = 0;
        private int _filterBlighted = 0;
        private int _filterMinWings = 0; 

        // Min Value States
        private string _minQuantity = "0";
        private string _minRarity = "0";
        private string _minPacksize = "0";
        private string _minAtlasDrops = "0";
        private string _minCurrency = "0";
        private string _minThreads = "0";
        private string _minDivination = "0";
        
        // Chart Min States
        private string _minSulphur = "0";

        // --- MAP MODS (BAD) LIST ---
        private bool _showMapModsWindow = false;
        private string _modSearchText = "";
        private string _mapModsFilePath;
        private List<MapModDef> _mapMods = new List<MapModDef>();

        // --- MAP MODS (GOOD) LIST ---
        private bool _showGoodMapModsWindow = false;
        private string _goodModSearchText = "";
        private List<MapModDef> _goodMapMods = new List<MapModDef>();

        // --- CHART MODS LIST ---
        private bool _showChartModsWindow = false;
        private string _chartModSearchText = "";
        private string _chartModsFilePath;
        private List<MapModDef> _chartMods = new List<MapModDef>();

        public class MapModDef
        {
            public string Name { get; set; }
            public string RegexTag { get; set; }
            public bool IsNightmare { get; set; }
            public bool Selected { get; set; }
            public string Description { get; set; } = "";
            // poe.re-ID der Mod (0 = unbekannt, z.B. bei chart_mods.json). Wird fuer die Tag-Optimierung gebraucht.
            public long Id { get; set; }
        }

        // Von poe.re vorberechnete Abkuerzung: ersetzt die Einzel-Tags mehrerer Mods durch einen gemeinsamen, kuerzeren Tag.
        public class ModComboDef
        {
            public List<long> Ids { get; set; } = new List<long>();
            public string Regex { get; set; } = "";
        }

        private Dictionary<string, ModComboDef> _modCombos = new Dictionary<string, ModComboDef>();

        // --- SAVED REGEXES ---
        private bool _showSavedRegexesWindow = false;
        private string _savedRegexesFilePath;

        public class SavedRegexEntry
        {
            public string Name { get; set; } = "";
            public string Regex { get; set; } = "";

            public string ItemSearchName { get; set; } = "";
            public string MaxFaustusPrice { get; set; } = "0";
            public int CurrencyType { get; set; } = 0;

            public int FilterRarity { get; set; } = 5;
            public int FilterIdentified { get; set; } = 0;
            public int FilterCorrupted { get; set; } = 0;
            public int FilterFractured { get; set; } = 0;
            public int FilterMirrored { get; set; } = 0;
            public int FilterCrafted { get; set; } = 0;
            public int FilterVeiled { get; set; } = 0;
            public int FilterOriginator { get; set; } = 0;
            public int FilterDelirious { get; set; } = 0;
            public int FilterBlighted { get; set; } = 0;
            public int FilterMinWings { get; set; } = 0;

            public string MinQuantity { get; set; } = "0";
            public string MinRarity { get; set; } = "0";
            public string MinPacksize { get; set; } = "0";
            public string MinAtlasDrops { get; set; } = "0";
            public string MinCurrency { get; set; } = "0";
            public string MinThreads { get; set; } = "0";
            public string MinDivination { get; set; } = "0";
            
            public string MinSulphur { get; set; } = "0";

            public List<string> SelectedMapMods { get; set; } = new List<string>();
            public List<string> SelectedGoodMapMods { get; set; } = new List<string>();
            public List<string> SelectedChartMods { get; set; } = new List<string>();
        }

        private List<SavedRegexEntry> _savedRegexes = new List<SavedRegexEntry>();

        public override bool Initialise()
        {
            base.Initialise();
            this.Name = "RegexBuilder";

            string imagesDirectory = Path.Combine(this.DirectoryFullName, "images");
            Directory.CreateDirectory(imagesDirectory);

            string rgxImagePath = Path.Combine(imagesDirectory, "rgx.png");
            if (!File.Exists(rgxImagePath))
                File.WriteAllBytes(rgxImagePath, Convert.FromBase64String(EmbeddedImages.Rgx));

            this.Graphics.InitImage(rgxImagePath.Replace('\\', '/'), false);

            _savedRegexesFilePath = Path.Combine(this.DirectoryFullName, "saved_regexes.json");
            LoadSavedRegexes();
            
            string sourceFolder = Path.GetFullPath(Path.Combine(this.DirectoryFullName, "..", "..", "Source", this.Name));
            _mapModsFilePath = Path.Combine(sourceFolder, "map_mods.json");
            _chartModsFilePath = Path.Combine(sourceFolder, "chart_mods.json");
            
            LoadMapMods();
            LoadModCombos();
            LoadChartMods();

            LogMessage("RegexBuilder loaded successfully.", 3);
            return true;
        }

        public override void Render()
        {
            this.windowOffset = this.GameController.Window.GetWindowRectangle().TopLeft;

            if (IsRegexBuilderHotkeyPressed())
            {
                this.Settings.ShowFaustusBuyerSettings.Value = !this.Settings.ShowFaustusBuyerSettings.Value;
            }

            // Catches the main window opening/closing no matter how it was triggered -
            // our own RGX button, the "Show Regex Builder" checkbox in ExileCore's native
            // settings, or the hotkey above. All of them just flip the same Settings value,
            // so we react to the value actually changing rather than to any specific trigger.
            bool isSettingsWindowOpenNow = this.Settings.ShowFaustusBuyerSettings.Value;
            if (isSettingsWindowOpenNow != _settingsWindowWasOpen)
            {
                if (isSettingsWindowOpenNow)
                {
                    _focusNameFieldOnNextDraw = true;

                    if ((bool)this.Settings.AlwaysShowPresets.Value)
                        _showSavedRegexesWindow = true;

                    if ((bool)this.Settings.AlwaysShowBadMapMods.Value)
                        _showMapModsWindow = true;

                    if ((bool)this.Settings.AlwaysShowGoodMapMods.Value)
                        _showGoodMapModsWindow = true;
                }
                else
                {
                    _showMapModsWindow = false;
                    _showGoodMapModsWindow = false;
                    _showChartModsWindow = false;
                    _showSavedRegexesWindow = false;
                }

                _settingsWindowWasOpen = isSettingsWindowOpenNow;
            }

            this.DrawSettingsWindow();
            this.DrawMapModsWindow();
            this.DrawGoodMapModsWindow();
            this.DrawChartModsWindow();
            this.DrawSavedRegexesWindow();

            if (!(bool)this.Settings.Enable)
                return;

            if ((bool)this.Settings.FaustusButtonEnable)
            {
                float faustusWidth = this.Settings.FaustusButtonSize.Value;
                float faustusHeight = this.Settings.FaustusButtonHeight.Value;
                RectangleF faustusButtonRect = new RectangleF(
                    this.windowOffset.X + this.Settings.FaustusButtonX.Value,
                    this.windowOffset.Y + this.Settings.FaustusButtonY.Value,
                    faustusWidth,
                    faustusHeight);

                ImGuiIOPtr io = ImGui.GetIO();
                bool isHoveringButton =
                    io.MousePos.X >= faustusButtonRect.X && io.MousePos.X <= faustusButtonRect.X + faustusButtonRect.Width &&
                    io.MousePos.Y >= faustusButtonRect.Y && io.MousePos.Y <= faustusButtonRect.Y + faustusButtonRect.Height;

                if (isHoveringButton)
                {
                    io.WantCaptureMouse = true;

                    if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                    {
                        this.Settings.ShowFaustusBuyerSettings.Value = !this.Settings.ShowFaustusBuyerSettings.Value;
                    }
                }

                this.Graphics.DrawImage("rgx.png", faustusButtonRect);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        // Edge-detects the configured hotkey (only fires on the down transition, not every
        // frame it's held) and requires Ctrl/Shift to also be held if those boxes are checked.
        private bool IsRegexBuilderHotkeyPressed()
        {
            if (!(bool)this.Settings.UseRegexBuilderHotkey.Value)
            {
                _regexBuilderHotkeyWasDown = false;
                return false;
            }

            Keys key = this.Settings.RegexBuilderHotkey.Value;
            if (key == Keys.None)
            {
                _regexBuilderHotkeyWasDown = false;
                return false;
            }

            bool keyDown = (GetAsyncKeyState((int)key) & 0x8000) != 0;

            if ((bool)this.Settings.RegexBuilderHotkeyCtrl.Value)
                keyDown = keyDown && (GetAsyncKeyState((int)Keys.ControlKey) & 0x8000) != 0;

            if ((bool)this.Settings.RegexBuilderHotkeyShift.Value)
                keyDown = keyDown && (GetAsyncKeyState((int)Keys.ShiftKey) & 0x8000) != 0;

            bool justPressed = keyDown && !_regexBuilderHotkeyWasDown;
            _regexBuilderHotkeyWasDown = keyDown;
            return justPressed;
        }

        private void PasteRegexIntoGame()
        {
            IntPtr poeHandle = FindWindow(null, "Path of Exile");
            if (poeHandle != IntPtr.Zero)
            {
                SetForegroundWindow(poeHandle);
                Thread.Sleep(Constants.WHILE_DELAY);
            }
            else
            {
                SharpDX.Vector2 focusClickPos = new SharpDX.Vector2(this.windowOffset.X + 60f, this.windowOffset.Y + 60f);
                Mouse.moveMouse(focusClickPos);
                Mouse.LeftDown(0);
                Mouse.LeftUp(0);
                Thread.Sleep(Constants.WHILE_DELAY);
            }

            Keyboard.KeyDown(Keys.ControlKey);
            Keyboard.KeyPress(Keys.F);
            Thread.Sleep(Constants.WHILE_DELAY);
            Keyboard.KeyPress(Keys.V);
            Keyboard.KeyUp(Keys.ControlKey);
            Keyboard.KeyPress(Keys.Enter);
        }

        private void LoadSavedRegexes()
        {
            try
            {
                if (File.Exists(_savedRegexesFilePath))
                {
                    string json = File.ReadAllText(_savedRegexesFilePath);
                    var loaded = JsonSerializer.Deserialize<List<SavedRegexEntry>>(json);
                    if (loaded != null)
                    {
                        _savedRegexes = loaded;
                    }
                }
            }
            catch (Exception ex)
            {
                LogMessage($"RegexBuilder: Could not load saved regexes: {ex.Message}", 6);
            }
        }

        private void SaveSavedRegexes()
        {
            try
            {
                string json = JsonSerializer.Serialize(_savedRegexes, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_savedRegexesFilePath, json);
            }
            catch (Exception ex)
            {
                LogMessage($"RegexBuilder: Could not save regexes: {ex.Message}", 6);
            }
        }

        // Sucht die JSON-Datei an mehreren Orten (Plugin-Ordner, Source\<Name>, Source\<Name>*),
        // faellt sonst auf die in die DLL eingebettete Kopie zurueck.
        private string ReadModsJson(string fileName)
        {
            var candidates = new List<string>
            {
                Path.Combine(this.DirectoryFullName, fileName),
                Path.Combine(this.DirectoryFullName, "..", "..", "Source", this.Name, fileName)
            };
            try
            {
                string sourceRoot = Path.GetFullPath(Path.Combine(this.DirectoryFullName, "..", "..", "Source"));
                if (Directory.Exists(sourceRoot))
                    foreach (var dir in Directory.GetDirectories(sourceRoot, this.Name + "*"))
                        candidates.Add(Path.Combine(dir, fileName));
            }
            catch { }

            foreach (var path in candidates)
            {
                try
                {
                    if (File.Exists(path)) return File.ReadAllText(path);
                }
                catch { }
            }

            using var stream = typeof(RegexBuilder).Assembly.GetManifestResourceStream(fileName);
            if (stream != null)
            {
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }

            LogMessage($"RegexBuilder: {fileName} nicht gefunden!", 5);
            return null;
        }

        private void LoadMapMods()
        {
            try
            {
                if (ReadModsJson("map_mods.json") is string json)
                {
                    // json kommt aus ReadModsJson (Datei oder eingebettete Kopie)
                    var loaded = JsonSerializer.Deserialize<List<MapModDef>>(json);
                    if (loaded != null && loaded.Count > 0)
                    {
                        _mapMods = loaded;
                        _goodMapMods = JsonSerializer.Deserialize<List<MapModDef>>(json);
                        return;
                    }
                }
                else
                {
                    LogMessage("RegexBuilder: map_mods.json nicht gefunden!", 5);
                }
            }
            catch (Exception ex) 
            { 
                LogMessage($"RegexBuilder: Fehler map_mods.json: {ex.Message}", 6); 
            }
            
            if (_mapMods == null) _mapMods = new List<MapModDef>();
            if (_goodMapMods == null) _goodMapMods = new List<MapModDef>();
        }

        // Suchfeld mit kleinem "x" am rechten Ende, das den Text leert.
        private void DrawSearchInput(string id, ref string text, float width)
        {
            ImGui.SetNextItemWidth(width);
            ImGui.SetNextItemAllowOverlap();
            ImGui.InputTextWithHint($"##{id}", "Search", ref text, 100);

            if (text.Length > 0)
            {
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                float size = max.Y - min.Y;
                var afterInput = ImGui.GetCursorScreenPos();

                ImGui.SetCursorScreenPos(new System.Numerics.Vector2(max.X - size, min.Y));
                if (ImGui.Button($"x##{id}clear", new System.Numerics.Vector2(size, size)))
                {
                    text = "";
                }
                ImGui.SetCursorScreenPos(afterInput);
            }
        }

        // Einklapp-Header, dessen Zustand (auf/zu) in den Plugin-Settings gespeichert wird.
        private bool SectionHeader(string label, ExileCore.Shared.Nodes.ToggleNode state)
        {
            ImGui.SetNextItemOpen(state.Value, ImGuiCond.Once);
            bool open = ImGui.CollapsingHeader(label);
            if (state.Value != open) state.Value = open;
            return open;
        }

        private void LoadModCombos()
        {
            try
            {
                if (ReadModsJson("map_mods_optimization.json") is string json)
                {
                    var loaded = JsonSerializer.Deserialize<Dictionary<string, ModComboDef>>(json);
                    if (loaded != null) _modCombos = loaded;
                }
            }
            catch (Exception ex)
            {
                LogMessage($"RegexBuilder: Fehler map_mods_optimization.json: {ex.Message}", 6);
            }

            if (_modCombos == null) _modCombos = new Dictionary<string, ModComboDef>();
        }

        // Tags der ausgewaehlten "Bad Mods". Wie bei poe.re werden Kombinationen mehrerer Mods durch kuerzere
        // gemeinsame Tags ersetzt (groesste Kombinationen zuerst), der Rest bekommt seinen Einzel-Tag.
        private List<string> GetBadModTags()
        {
            var selected = _mapMods.Where(m => m.Selected).ToList();
            var ids = selected.Where(m => m.Id != 0).Select(m => m.Id).Distinct().OrderBy(i => i).ToList();
            var tags = new List<string>();
            var remaining = new List<long>(ids);

            if (ids.Count >= 2 && _modCombos.Count > 0)
            {
                int maxSize = ids.Count < 15 ? 8 : ids.Count < 18 ? 7 : ids.Count < 21 ? 6 : ids.Count < 28 ? 5 : 4;
                var idSet = new HashSet<long>(ids);
                var applicable = _modCombos
                    .Where(kv => kv.Value.Ids.Count >= 2 && kv.Value.Ids.Count <= maxSize && kv.Value.Ids.All(idSet.Contains))
                    .Select(kv => (Key: kv.Key, Ids: kv.Value.Ids, Regex: kv.Value.Regex))
                    .OrderByDescending(c => c.Key.Length)
                    .ThenBy(c => c.Ids, Comparer<List<long>>.Create(CompareIdLists))
                    .ToList();

                foreach (var combo in applicable)
                {
                    if (!combo.Ids.All(remaining.Contains)) continue;
                    tags.Add(combo.Regex);
                    remaining.RemoveAll(combo.Ids.Contains);
                }
            }

            foreach (var id in remaining)
            {
                var mod = selected.First(m => m.Id == id);
                tags.Add(mod.RegexTag);
            }
            tags.AddRange(selected.Where(m => m.Id == 0).Select(m => m.RegexTag));

            return tags.Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
        }

        private static int CompareIdLists(List<long> a, List<long> b)
        {
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
            {
                int c = a[i].CompareTo(b[i]);
                if (c != 0) return c;
            }
            return a.Count.CompareTo(b.Count);
        }

        private List<string> GetGoodModTags()
        {
            return _goodMapMods.Where(m => m.Selected).Select(m => m.RegexTag).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
        }

        // Alle Tags in EINE Gruppe, wie bei poe.re: "!a|b|c" (negate) bzw. "a|b|c".
        private static string BuildModTerm(List<string> tags, bool negate)
        {
            if (tags.Count == 0) return "";
            return $"\"{(negate ? "!" : "")}{string.Join("|", tags)}\"";
        }

        private void LoadChartMods()
        {
            try
            {
                if (ReadModsJson("chart_mods.json") is string json)
                {
                    // json kommt aus ReadModsJson (Datei oder eingebettete Kopie)
                    var loaded = JsonSerializer.Deserialize<List<MapModDef>>(json);
                    if (loaded != null) _chartMods = loaded;
                }
                else
                {
                    LogMessage("RegexBuilder: chart_mods.json nicht gefunden!", 5);
                }
            }
            catch (Exception ex) 
            { 
                LogMessage($"RegexBuilder: Fehler chart_mods.json: {ex.Message}", 6); 
            }

            if (_chartMods == null) _chartMods = new List<MapModDef>();
        }

        private void DrawMapModsWindow()
        {
            if (!(bool)this.Settings.Enable || !_showMapModsWindow) return;

            ImGui.SetNextWindowSize(new System.Numerics.Vector2(550, 450), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowBgAlpha(0.95f);
            if (!ImGui.Begin("Map Mod Filter (Bad Mods)", ref _showMapModsWindow))
            {
                ImGui.End();
                return;
            }

            DrawSearchInput("modsearch", ref _modSearchText, 350f);
            ImGui.SameLine();
            if (ImGui.Button("Clear All"))
            {
                foreach (var mod in _mapMods) mod.Selected = false;
                _modSearchText = "";
            }

            ImGui.Separator();
            int selectedCount = _mapMods.Count(m => m.Selected);
            ImGui.Text($"Selected Mods: {selectedCount}");
            
            string currentModString = BuildModTerm(GetBadModTags(), true);

            if (currentModString.Length > 0)
            {
                ImGui.TextWrapped(currentModString);
            }

            ImGui.Separator();

            ImGui.BeginChild("ModListChild", new System.Numerics.Vector2(0, 0), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);
            string searchLower = _modSearchText.ToLower();
            
            foreach (var mod in _mapMods)
            {
                if (!string.IsNullOrEmpty(searchLower) && !mod.Name.ToLower().Contains(searchLower))
                    continue;

                bool wasSelected = mod.Selected;
                
                if (wasSelected) 
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 1.0f, 0.2f, 1.0f));
                }
                else if (mod.IsNightmare)
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.7f, 0.5f, 1.0f, 1.0f));
                }
                else
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.88f, 0.42f, 0.32f, 1.0f));
                }
                
                if (ImGui.Selectable(mod.Name, ref wasSelected))
                {
                    mod.Selected = wasSelected;
                }

                ImGui.PopStyleColor();
            }
            
            ImGui.EndChild();
            ImGui.End();
        }

        private void DrawGoodMapModsWindow()
        {
            if (!(bool)this.Settings.Enable || !_showGoodMapModsWindow) return;

            ImGui.SetNextWindowSize(new System.Numerics.Vector2(550, 450), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowBgAlpha(0.95f);
            if (!ImGui.Begin("Map Mod Filter (Good Mods)", ref _showGoodMapModsWindow))
            {
                ImGui.End();
                return;
            }

            DrawSearchInput("goodmodsearch", ref _goodModSearchText, 350f);
            ImGui.SameLine();
            if (ImGui.Button("Clear All"))
            {
                foreach (var mod in _goodMapMods) mod.Selected = false;
                _goodModSearchText = "";
            }

            ImGui.Separator();
            int selectedCount = _goodMapMods.Count(m => m.Selected);
            ImGui.Text($"Selected Mods: {selectedCount}");
            
            string currentModString = BuildModTerm(GetGoodModTags(), false);

            if (currentModString.Length > 0)
            {
                ImGui.TextWrapped(currentModString);
            }

            ImGui.Separator();

            ImGui.BeginChild("GoodModListChild", new System.Numerics.Vector2(0, 0), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);
            string searchLower = _goodModSearchText.ToLower();
            
            foreach (var mod in _goodMapMods)
            {
                if (!string.IsNullOrEmpty(searchLower) && !mod.Name.ToLower().Contains(searchLower))
                    continue;

                bool wasSelected = mod.Selected;
                
                if (wasSelected) 
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 1.0f, 0.2f, 1.0f));
                }
                else if (mod.IsNightmare)
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.7f, 0.5f, 1.0f, 1.0f));
                }
                else
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.88f, 0.42f, 0.32f, 1.0f));
                }
                
                if (ImGui.Selectable(mod.Name, ref wasSelected))
                {
                    mod.Selected = wasSelected;
                }

                ImGui.PopStyleColor();
            }
            
            ImGui.EndChild();
            ImGui.End();
        }

        private void DrawChartModsWindow()
        {
            if (!(bool)this.Settings.Enable || !_showChartModsWindow) return;

            ImGui.SetNextWindowSize(new System.Numerics.Vector2(550, 450), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowBgAlpha(0.95f);
            if (!ImGui.Begin("Chart Mods (Voyage)", ref _showChartModsWindow))
            {
                ImGui.End();
                return;
            }

            DrawSearchInput("chartmodsearch", ref _chartModSearchText, 350f);
            ImGui.SameLine();
            if (ImGui.Button("Clear All"))
            {
                foreach (var mod in _chartMods) mod.Selected = false;
                _chartModSearchText = "";
            }

            ImGui.Separator();
            int selectedCount = _chartMods.Count(m => m.Selected);
            ImGui.Text($"Selected Mods: {selectedCount}");
            
            var selectedTags = _chartMods.Where(m => m.Selected).Select(m => m.RegexTag).Distinct().ToList();
            string currentModString = "";
            if (selectedTags.Count > 0)
            {
                StringBuilder sb = new StringBuilder();
                StringBuilder chunk = new StringBuilder();
                List<string> chunks = new List<string>();
                
                foreach(var tag in selectedTags)
                {
                    if (chunk.Length == 0) 
                    {
                        chunk.Append(tag);
                    }
                    else
                    {
                        if (chunk.Length + tag.Length + 1 <= 40)
                        {
                            chunk.Append("|" + tag);
                        }
                        else
                        {
                            chunks.Add(chunk.ToString());
                            chunk.Clear();
                            chunk.Append(tag);
                        }
                    }
                }
                if (chunk.Length > 0) chunks.Add(chunk.ToString());
                
                foreach(var c in chunks)
                {
                    sb.Append($" \"{c}\""); 
                }
                currentModString = sb.ToString().Trim();
            }

            if (currentModString.Length > 0)
            {
                ImGui.TextWrapped(currentModString);
            }

            ImGui.Separator();

            ImGui.BeginChild("ChartModListChild", new System.Numerics.Vector2(0, 0), ImGuiChildFlags.Borders, ImGuiWindowFlags.None);
            string searchLower = _chartModSearchText.ToLower();
            
            foreach (var mod in _chartMods)
            {
                if (!string.IsNullOrEmpty(searchLower) && !mod.Name.ToLower().Contains(searchLower))
                    continue;

                bool wasSelected = mod.Selected;
                
                if (wasSelected) 
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.2f, 1.0f, 0.2f, 1.0f));
                }
                else if (mod.IsNightmare)
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.7f, 0.5f, 1.0f, 1.0f)); 
                }
                else
                {
                    ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(0.88f, 0.42f, 0.32f, 1.0f)); 
                }
                
                if (ImGui.Selectable(mod.Name, ref wasSelected))
                {
                    mod.Selected = wasSelected;
                }

                ImGui.PopStyleColor();

                if (!string.IsNullOrEmpty(mod.Description))
                {
                    ImGui.SameLine();
                    ImGui.TextColored(new System.Numerics.Vector4(0.75f, 0.75f, 0.75f, 1.0f), $"| {mod.Description}");
                }
            }
            
            ImGui.EndChild();
            ImGui.End();
        }

        private void DrawSavedRegexesWindow()
        {
            if (!(bool)this.Settings.Enable || !_showSavedRegexesWindow) return;

            ImGui.SetNextWindowSize(new System.Numerics.Vector2(620, 300), ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowBgAlpha(0.95f);
            if (!ImGui.Begin("Regex Presets", ref _showSavedRegexesWindow))
            {
                ImGui.End();
                return;
            }

            if (_savedRegexes.Count == 0)
            {
                ImGui.TextDisabled("No saved regex yet. Add one via \"Save regex\".");
            }

            int indexToDelete = -1;
            int moveUpIndex = -1;
            int moveDownIndex = -1;

            for (int i = 0; i < _savedRegexes.Count; i++)
            {
                ImGui.PushID(i);

                string entryName = _savedRegexes[i].Name ?? "";
                ImGui.SetNextItemWidth(260f);
                if (ImGui.InputText("##Name", ref entryName, 100))
                {
                    _savedRegexes[i].Name = entryName;
                    SaveSavedRegexes();
                }

                ImGui.SameLine();
                if (ImGui.Button("Copy"))
                {
                    SavedRegexEntry entry = _savedRegexes[i];
                    ImGui.SetClipboardText(entry.Regex);

                    this.Settings.ItemSearchName.Value = entry.ItemSearchName;
                    this.Settings.MaxFaustusPrice.Value = entry.MaxFaustusPrice;
                    this.Settings.CurrencyType.Value = entry.CurrencyType;

                    _filterRarity = entry.FilterRarity;
                    _filterIdentified = entry.FilterIdentified;
                    _filterCorrupted = entry.FilterCorrupted;
                    _filterFractured = entry.FilterFractured;
                    _filterMirrored = entry.FilterMirrored;
                    _filterCrafted = entry.FilterCrafted;
                    _filterVeiled = entry.FilterVeiled;
                    _filterOriginator = entry.FilterOriginator;
                    _filterDelirious = entry.FilterDelirious;
                    _filterBlighted = entry.FilterBlighted;
                    _filterMinWings = entry.FilterMinWings;

                    _minQuantity = entry.MinQuantity;
                    _minRarity = entry.MinRarity;
                    _minPacksize = entry.MinPacksize;
                    _minAtlasDrops = entry.MinAtlasDrops;
                    _minCurrency = entry.MinCurrency;
                    _minThreads = entry.MinThreads;
                    _minDivination = entry.MinDivination;
                    _minSulphur = entry.MinSulphur ?? "0";

                    foreach (var mod in _mapMods)
                    {
                        mod.Selected = entry.SelectedMapMods != null && entry.SelectedMapMods.Contains(mod.Name);
                    }

                    foreach (var mod in _goodMapMods)
                    {
                        mod.Selected = entry.SelectedGoodMapMods != null && entry.SelectedGoodMapMods.Contains(mod.Name);
                    }

                    foreach (var mod in _chartMods)
                    {
                        mod.Selected = entry.SelectedChartMods != null && entry.SelectedChartMods.Contains(mod.Name);
                    }

                    if ((bool)this.Settings.EnableRegexSniper.Value)
                    {
                        PasteRegexIntoGame();
                    }
                }

                ImGui.SameLine();
                if (ImGui.Button("Update"))
                {
                    int maxPriceUpdate = int.TryParse(this.Settings.MaxFaustusPrice.Value, out int pUpdate) ? pUpdate : 0;
                    string regexToUpdate = GenerateRegexString(this.Settings.ItemSearchName.Value, maxPriceUpdate, this.Settings.CurrencyType.Value);

                    if (regexToUpdate.Length <= 250)
                    {
                        var entry = _savedRegexes[i];
                        entry.Regex = regexToUpdate;

                        entry.ItemSearchName = this.Settings.ItemSearchName.Value ?? "";
                        entry.MaxFaustusPrice = this.Settings.MaxFaustusPrice.Value ?? "0";
                        entry.CurrencyType = this.Settings.CurrencyType.Value;

                        entry.FilterRarity = _filterRarity;
                        entry.FilterIdentified = _filterIdentified;
                        entry.FilterCorrupted = _filterCorrupted;
                        entry.FilterFractured = _filterFractured;
                        entry.FilterMirrored = _filterMirrored;
                        entry.FilterCrafted = _filterCrafted;
                        entry.FilterVeiled = _filterVeiled;
                        entry.FilterOriginator = _filterOriginator;
                        entry.FilterDelirious = _filterDelirious;
                        entry.FilterBlighted = _filterBlighted;
                        entry.FilterMinWings = _filterMinWings;

                        entry.MinQuantity = _minQuantity;
                        entry.MinRarity = _minRarity;
                        entry.MinPacksize = _minPacksize;
                        entry.MinAtlasDrops = _minAtlasDrops;
                        entry.MinCurrency = _minCurrency;
                        entry.MinThreads = _minThreads;
                        entry.MinDivination = _minDivination;
                        entry.MinSulphur = _minSulphur;

                        entry.SelectedMapMods = _mapMods.Where(m => m.Selected).Select(m => m.Name).ToList();
                        entry.SelectedGoodMapMods = _goodMapMods.Where(m => m.Selected).Select(m => m.Name).ToList();
                        entry.SelectedChartMods = _chartMods.Where(m => m.Selected).Select(m => m.Name).ToList();

                        SaveSavedRegexes();
                    }
                }

                ImGui.SameLine();
                if (ImGui.Button("Delete"))
                {
                    indexToDelete = i;
                }

                ImGui.SameLine();
                if (ImGui.Button("^"))
                {
                    if (i > 0) moveUpIndex = i;
                }

                ImGui.SameLine();
                if (ImGui.Button("v"))
                {
                    if (i < _savedRegexes.Count - 1) moveDownIndex = i;
                }

                ImGui.PopID();
            }

            if (moveUpIndex > 0)
            {
                var item = _savedRegexes[moveUpIndex];
                _savedRegexes.RemoveAt(moveUpIndex);
                _savedRegexes.Insert(moveUpIndex - 1, item);
                SaveSavedRegexes();
            }

            if (moveDownIndex >= 0 && moveDownIndex < _savedRegexes.Count - 1)
            {
                var item = _savedRegexes[moveDownIndex];
                _savedRegexes.RemoveAt(moveDownIndex);
                _savedRegexes.Insert(moveDownIndex + 1, item);
                SaveSavedRegexes();
            }

            if (indexToDelete >= 0)
            {
                _savedRegexes.RemoveAt(indexToDelete);
                SaveSavedRegexes();
            }

            ImGui.End();
        }

        private void DrawFilterRow(string label, ref int state)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text(label);
            ImGui.SameLine(120f); 
            if (ImGui.RadioButton($"Yes##{label}", state == 1)) state = 1;
            ImGui.SameLine(180f);
            if (ImGui.RadioButton($"No##{label}", state == 2)) state = 2;
            ImGui.SameLine(240f);
            if (ImGui.RadioButton($"Any##{label}", state == 0)) state = 0;
        }

        private void DrawMinInput(string label, ref string val)
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text(label);
            ImGui.SameLine(120f); 
            ImGui.SetNextItemWidth(50f);
            if (ImGui.InputText($"##{label}", ref val, 10))
            {
                string digitsOnly = new string(val.Where(char.IsDigit).Take(4).ToArray());
                val = string.IsNullOrEmpty(digitsOnly) ? "0" : digitsOnly;
            }
        }

        private void DrawSettingsWindow()
        {
            if (!(bool)this.Settings.Enable) return;

            bool windowOpen = this.Settings.ShowFaustusBuyerSettings.Value;
            if (!windowOpen) return;

            ImGuiWindowFlags flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse;
            ImGui.SetNextWindowBgAlpha(0.95f);

            if (!ImGui.Begin("Regex Builder Settings", ref windowOpen, flags))
            {
                ImGui.End();
                this.Settings.ShowFaustusBuyerSettings.Value = windowOpen;
                return;
            }

            this.Settings.ShowFaustusBuyerSettings.Value = windowOpen;

            ImGui.Spacing();

            int previewMaxPrice = int.TryParse(this.Settings.MaxFaustusPrice.Value, out int previewPrice) ? previewPrice : 0;
            int currentRegexLength = GenerateRegexString(this.Settings.ItemSearchName.Value, previewMaxPrice, this.Settings.CurrencyType.Value).Length;

            if (currentRegexLength >= 250)
                ImGui.TextColored(new System.Numerics.Vector4(1f, 0.3f, 0.3f, 1f), $"Current length: {currentRegexLength}/250");
            else
                ImGui.TextDisabled($"Current length: {currentRegexLength}/250");

            ImGui.Spacing();

            string nameText = this.Settings.ItemSearchName?.Value ?? "";
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Search");
            ImGui.SameLine(85f);
            ImGui.SetNextItemWidth(-1); 
            if (_focusNameFieldOnNextDraw)
            {
                ImGui.SetKeyboardFocusHere();
                _focusNameFieldOnNextDraw = false;
            }
            if (ImGui.InputText("##ItemSearchName", ref nameText, 248))
            {
                this.Settings.ItemSearchName.Value = nameText;
            }

            string priceText = this.Settings.MaxFaustusPrice?.Value ?? "0";
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Max Price");
            ImGui.SameLine(85f);
            ImGui.SetNextItemWidth(50f);
            if (ImGui.InputText("##FaustusMaxPrice", ref priceText, 10))
            {
                string digitsOnly = new string(priceText.Where(char.IsDigit).Take(9).ToArray());
                this.Settings.MaxFaustusPrice.Value = string.IsNullOrEmpty(digitsOnly) ? "0" : digitsOnly;
            }

            ImGui.SameLine(0, 15f);
            int currencySelection = this.Settings.CurrencyType.Value;
            if (ImGui.RadioButton("Chaos", ref currencySelection, 0))
                this.Settings.CurrencyType.Value = 0;

            ImGui.SameLine(0, 10f);
            if (ImGui.RadioButton("Divine", ref currencySelection, 1))
                this.Settings.CurrencyType.Value = 1;

            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();

            ImGui.Dummy(new System.Numerics.Vector2(360f, 0f));

            if (SectionHeader("General", this.Settings.SectionGeneralOpen))
            {
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Rarity");
                ImGui.SameLine(120f);
                if (ImGui.RadioButton("Normal", _filterRarity == 0)) _filterRarity = 0; ImGui.SameLine();
                if (ImGui.RadioButton("Magic", _filterRarity == 1)) _filterRarity = 1; ImGui.SameLine();
                if (ImGui.RadioButton("Rare", _filterRarity == 2)) _filterRarity = 2; 
                
                ImGui.SetCursorPosX(120f);
                if (ImGui.RadioButton("Unique", _filterRarity == 3)) _filterRarity = 3; ImGui.SameLine();
                if (ImGui.RadioButton("Non-Unique", _filterRarity == 4)) _filterRarity = 4; ImGui.SameLine();
                if (ImGui.RadioButton("Any##Rarity", _filterRarity == 5)) _filterRarity = 5;

                ImGui.Spacing(); 

                DrawFilterRow("Identified", ref _filterIdentified);
                DrawFilterRow("Corrupted", ref _filterCorrupted);
                DrawFilterRow("Fractured", ref _filterFractured);
                DrawFilterRow("Mirrored", ref _filterMirrored);
                DrawFilterRow("Crafted", ref _filterCrafted);
                DrawFilterRow("Veiled", ref _filterVeiled);
            }

            ImGui.Spacing(); 

            if (SectionHeader("Maps", this.Settings.SectionMapsOpen))
            {
                DrawFilterRow("Originator", ref _filterOriginator);
                DrawFilterRow("Delirious", ref _filterDelirious);
                DrawFilterRow("Blighted", ref _filterBlighted);

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.Spacing();

                ImGui.AlignTextToFramePadding();
                ImGui.Text("Min Quantity");
                ImGui.SameLine(120f); 
                ImGui.SetNextItemWidth(50f);
                if (ImGui.InputText("##Min Quantity", ref _minQuantity, 10))
                {
                    string digitsOnly = new string(_minQuantity.Where(char.IsDigit).Take(4).ToArray());
                    _minQuantity = string.IsNullOrEmpty(digitsOnly) ? "0" : digitsOnly;
                }
                ImGui.SameLine(0, 10f);
                if (ImGui.Button("Bad Mods", new System.Numerics.Vector2(90f, 0))) _showMapModsWindow = !_showMapModsWindow;
                ImGui.SameLine(0, 8f);
                if (ImGui.Button("Good Mods", new System.Numerics.Vector2(90f, 0))) _showGoodMapModsWindow = !_showGoodMapModsWindow;

                DrawMinInput("Min Rarity", ref _minRarity);
                DrawMinInput("Min Packsize", ref _minPacksize);
                DrawMinInput("Min Atlas Drops", ref _minAtlasDrops);
                DrawMinInput("Min Currency", ref _minCurrency);
                DrawMinInput("Min Threads", ref _minThreads);
                DrawMinInput("Min Div Cards", ref _minDivination);
            }

            ImGui.Spacing();

            if (SectionHeader("Charts (Voyage)", this.Settings.SectionChartsOpen))
            {
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Min Sulphur");
                ImGui.SameLine(120f); 
                ImGui.SetNextItemWidth(50f);
                if (ImGui.InputText("##Min Sulphur", ref _minSulphur, 10))
                {
                    string digitsOnly = new string(_minSulphur.Where(char.IsDigit).Take(4).ToArray());
                    _minSulphur = string.IsNullOrEmpty(digitsOnly) ? "0" : digitsOnly;
                }
                ImGui.SameLine(0, 10f);
                // Hier auf 90f korrigiert, damit er exakt die gleiche Größe hat wie Bad/Good Mods
                if (ImGui.Button("Chart Mods", new System.Numerics.Vector2(90f, 0)))
                {
                    _showChartModsWindow = !_showChartModsWindow;
                }
            }

            ImGui.Spacing(); 

            if (SectionHeader("Blueprints", this.Settings.SectionBlueprintsOpen))
            {
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Min Wings");
                
                ImGui.SameLine(120f);
                if (ImGui.RadioButton(" 3 ##Wings", _filterMinWings == 1)) _filterMinWings = 1; 
                
                ImGui.SameLine(180f);
                if (ImGui.RadioButton(" 4 ##Wings", _filterMinWings == 2)) _filterMinWings = 2; 
                
                ImGui.SameLine(240f);
                if (ImGui.RadioButton("Any##Wings", _filterMinWings == 0)) _filterMinWings = 0;
            }

            ImGui.Spacing();
            ImGui.Separator();
            ImGui.Spacing();

            bool autoPaste = this.Settings.EnableRegexSniper.Value;
            if (ImGui.Checkbox("Auto-paste regex", ref autoPaste))
            {
                this.Settings.EnableRegexSniper.Value = autoPaste;
            }

            ImGui.Spacing();

            float totalWidth = ImGui.GetContentRegionAvail().X;
            float buttonWidth = (totalWidth - 8f) * 0.5f;

            if (ImGui.Button("Copy regex", new System.Numerics.Vector2(buttonWidth, 0)))
            {
                int maxPrice = int.TryParse(this.Settings.MaxFaustusPrice.Value, out int p) ? p : 0;
                string regex = GenerateRegexString(this.Settings.ItemSearchName.Value, maxPrice, currencySelection);

                if (regex.Length > 250)
                {
                    ImGui.OpenPopup("##RegexWarning");
                }
                else
                {
                    ImGui.SetClipboardText(regex);

                    if ((bool)this.Settings.EnableRegexSniper.Value)
                    {
                        PasteRegexIntoGame();
                    }
                }
            }

            ImGui.SameLine(0, 8f);

            if (ImGui.Button("Save regex", new System.Numerics.Vector2(buttonWidth, 0)))
            {
                int maxPriceSave = int.TryParse(this.Settings.MaxFaustusPrice.Value, out int pSave) ? pSave : 0;
                string regexToSave = GenerateRegexString(this.Settings.ItemSearchName.Value, maxPriceSave, currencySelection);

                if (regexToSave.Length > 250)
                {
                    ImGui.OpenPopup("##RegexWarning");
                }
                else
                {
                    _savedRegexes.Add(new SavedRegexEntry
                    {
                        Name = "New Entry",
                        Regex = regexToSave,

                        ItemSearchName = this.Settings.ItemSearchName.Value ?? "",
                        MaxFaustusPrice = this.Settings.MaxFaustusPrice.Value ?? "0",
                        CurrencyType = currencySelection,

                        FilterRarity = _filterRarity,
                        FilterIdentified = _filterIdentified,
                        FilterCorrupted = _filterCorrupted,
                        FilterFractured = _filterFractured,
                        FilterMirrored = _filterMirrored,
                        FilterCrafted = _filterCrafted,
                        FilterVeiled = _filterVeiled,
                        FilterOriginator = _filterOriginator,
                        FilterDelirious = _filterDelirious,
                        FilterBlighted = _filterBlighted,
                        FilterMinWings = _filterMinWings,

                        MinQuantity = _minQuantity,
                        MinRarity = _minRarity,
                        MinPacksize = _minPacksize,
                        MinAtlasDrops = _minAtlasDrops,
                        MinCurrency = _minCurrency,
                        MinThreads = _minThreads,
                        MinDivination = _minDivination,
                        MinSulphur = _minSulphur,

                        SelectedMapMods = _mapMods.Where(m => m.Selected).Select(m => m.Name).ToList(),
                        SelectedGoodMapMods = _goodMapMods.Where(m => m.Selected).Select(m => m.Name).ToList(),
                        SelectedChartMods = _chartMods.Where(m => m.Selected).Select(m => m.Name).ToList()
                    });
                    SaveSavedRegexes();
                    
                    _showSavedRegexesWindow = true;
                }
            }

            if (ImGui.Button("Clear All", new System.Numerics.Vector2(buttonWidth, 0)))
            {
                _filterRarity = 5;
                _filterIdentified = 0;
                _filterCorrupted = 0;
                _filterFractured = 0;
                _filterMirrored = 0;
                _filterCrafted = 0;
                _filterVeiled = 0;
                _filterOriginator = 0;
                _filterDelirious = 0;
                _filterBlighted = 0;
                _filterMinWings = 0;

                _minQuantity = "0";
                _minRarity = "0";
                _minPacksize = "0";
                _minAtlasDrops = "0";
                _minCurrency = "0";
                _minThreads = "0";
                _minDivination = "0";
                _minSulphur = "0";

                this.Settings.ItemSearchName.Value = "";
                this.Settings.MaxFaustusPrice.Value = "0";

                foreach (var mod in _mapMods) mod.Selected = false;
                foreach (var mod in _goodMapMods) mod.Selected = false;
                foreach (var mod in _chartMods) mod.Selected = false;
                _modSearchText = "";
                _goodModSearchText = "";
                _chartModSearchText = "";
            }

            ImGui.SameLine(0, 8f);

            if (ImGui.Button("My Presets", new System.Numerics.Vector2(buttonWidth, 0)))
            {
                _showSavedRegexesWindow = !_showSavedRegexesWindow;
            }

            bool warningOpen = true;
            ImGui.SetNextWindowSize(new System.Numerics.Vector2(240, 85));
            if (ImGui.BeginPopupModal("##RegexWarning", ref warningOpen, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize))
            {
                float winWidth = ImGui.GetWindowSize().X;
                ImGui.Spacing();
                ImGui.Spacing();

                string warnText = "Regex too long!";
                float textWidth = ImGui.CalcTextSize(warnText).X;
                ImGui.SetCursorPosX((winWidth - textWidth) * 0.5f);
                ImGui.Text(warnText);

                ImGui.Spacing();
                ImGui.Spacing();

                float btnWidth = 70f;
                ImGui.SetCursorPosX((winWidth - btnWidth) * 0.5f);
                if (ImGui.Button("OK", new System.Numerics.Vector2(btnWidth, 0)))
                {
                    ImGui.CloseCurrentPopup();
                }
                ImGui.EndPopup();
            }

            ImGui.End();
        }

        private void AppendFilter(StringBuilder sb, int state, string tag)
        {
            if (state == 1) sb.Append($" \"{tag}\"");
            else if (state == 2) sb.Append($" \"!{tag}\"");
        }

        private string GetMinRegex(int min)
        {
            if (min <= 0) return "";
            if (min < 10)
            {
                if (min == 1) return ".";
                return $"([{min}-9]|[1-9].|\\d..)";
            }
            if (min < 100)
            {
                int tens = min / 10;
                int units = min % 10;
                List<string> parts = new List<string>();
                if (units == 0)
                {
                    parts.Add($"[{tens}-9].");
                }
                else
                {
                    parts.Add($"{tens}[{units}-9]");
                    if (tens < 9)
                    {
                        parts.Add($"[{tens + 1}-9].");
                    }
                }
                parts.Add("\\d..");
                return "(" + string.Join("|", parts) + ")";
            }
            if (min < 1000)
            {
                int h = min / 100;
                int t = (min % 100) / 10;
                int u = min % 10;
                List<string> parts = new List<string>();
                if (u == 0 && t == 0)
                {
                    parts.Add($"[{h}-9]..");
                }
                else
                {
                    if (u != 0)
                    {
                        parts.Add($"{h}{t}[{u}-9]");
                        if (t < 9)
                        {
                            parts.Add($"{h}[{t + 1}-9].");
                        }
                    }
                    else
                    {
                        parts.Add($"{h}[{t}-9].");
                    }
                    if (h < 9)
                    {
                        parts.Add($"[{h + 1}-9]..");
                    }
                }
                parts.Add("\\d...");
                return "(" + string.Join("|", parts) + ")";
            }
            return min.ToString();
        }

        private void AppendMinRegex(StringBuilder sb, string valStr, string prefix)
        {
            if (int.TryParse(valStr, out int val) && val > 0)
            {
                string minRegex = GetMinRegex(val);
                // wie poe.re: [8-9] -> [89], [9-9] -> 9 (spart Zeichen)
                minRegex = System.Text.RegularExpressions.Regex.Replace(minRegex, @"\[(\d)-(\d)\]", m =>
                {
                    char a = m.Groups[1].Value[0], b = m.Groups[2].Value[0];
                    return a == b ? a.ToString() : b - a == 1 ? $"[{a}{b}]" : m.Value;
                });
                sb.Append($" \"{prefix}{minRegex}%\"");
            }
        }

        private string GenerateRegexString(string itemName, int maxPrice, int currencyType)
        {
            StringBuilder sb = new StringBuilder();
            string trimmedName = (itemName ?? "").Trim();

            if (!string.IsNullOrEmpty(trimmedName))
            {
                if ((trimmedName.StartsWith("\"") && trimmedName.EndsWith("\"")) || (trimmedName.StartsWith("'") && trimmedName.EndsWith("'")))
                {
                    sb.Append(trimmedName);
                }
                else
                {
                    sb.Append($"\"{trimmedName}\"");
                }
            }
            
            if (maxPrice > 0)
            {
                string currency = currencyType == 0 ? "chaos" : "divine";
                string priceRegex = GetCompactRegexRange(maxPrice);
                
                if (sb.Length > 0) sb.Append(" ");
                sb.Append($"\"\\b{priceRegex}\\b {currency}\"");
            }

            if (_filterRarity == 0) sb.Append(" \"rarity: normal\"");
            else if (_filterRarity == 1) sb.Append(" \"rarity: magic\"");
            else if (_filterRarity == 2) sb.Append(" \"rarity: rare\"");
            else if (_filterRarity == 3) sb.Append(" \"rarity: unique\"");
            else if (_filterRarity == 4) sb.Append(" \"!rarity: unique\"");

            if (_filterIdentified == 1) sb.Append(" \"!unid\"");
            else if (_filterIdentified == 2) sb.Append(" \"unid\"");

            AppendFilter(sb, _filterCorrupted, "corrupted");
            AppendFilter(sb, _filterFractured, "fractured");
            AppendFilter(sb, _filterMirrored, "mirrored");
            AppendFilter(sb, _filterCrafted, "crafted");
            AppendFilter(sb, _filterVeiled, "veiled");

            AppendFilter(sb, _filterOriginator, "origin");
            AppendFilter(sb, _filterDelirious, "deli");
            AppendFilter(sb, _filterBlighted, "blighted");

            AppendMinRegex(sb, _minQuantity, "q.*\\+");
            AppendMinRegex(sb, _minRarity, "rit.*\\+");
            AppendMinRegex(sb, _minPacksize, "k s.*\\+");
            AppendMinRegex(sb, _minAtlasDrops, "as d.*");
            AppendMinRegex(sb, _minCurrency, "cy:.*");
            AppendMinRegex(sb, _minThreads, "e thr.*");
            AppendMinRegex(sb, _minDivination, "div.*");
            AppendMinRegex(sb, _minSulphur, "phur.*\\+");
            
            // --- BAD MODS (! prefix) ---
            var badTerm = BuildModTerm(GetBadModTags(), true);
            if (badTerm.Length > 0) sb.Append(" " + badTerm);

            // --- GOOD MODS (no prefix) ---
            var goodTerm = BuildModTerm(GetGoodModTags(), false);
            if (goodTerm.Length > 0) sb.Append(" " + goodTerm);

            // --- CHART MODS (no prefix) ---
            var selectedChartMods = _chartMods.Where(m => m.Selected).Select(m => m.RegexTag).Distinct().ToList();
            if (selectedChartMods.Count > 0)
            {
                StringBuilder chunk = new StringBuilder();
                List<string> chunks = new List<string>();
                
                foreach(var tag in selectedChartMods)
                {
                    if (chunk.Length == 0) 
                    {
                        chunk.Append(tag);
                    }
                    else
                    {
                        if (chunk.Length + tag.Length + 1 <= 40)
                        {
                            chunk.Append("|" + tag);
                        }
                        else
                        {
                            chunks.Add(chunk.ToString());
                            chunk.Clear();
                            chunk.Append(tag);
                        }
                    }
                }
                if (chunk.Length > 0) chunks.Add(chunk.ToString());
                
                foreach(var c in chunks)
                {
                    sb.Append($" \"{c}\""); 
                }
            }

            if (_filterMinWings == 1) sb.Append(" \"aled: \\d/3\"");
            else if (_filterMinWings == 2) sb.Append(" \"aled: \\d/4\"");

            return sb.ToString().Trim();
        }

        private string GetCompactRegexRange(int max)
        {
            if (max < 10) return $"[1-{max}]";
            
            List<string> parts = new List<string>();
            parts.Add("[1-9]");
            
            if (max < 100)
            {
                int tens = max / 10;
                int units = max % 10;
                if (tens > 1) parts.Add($"[1-{tens - 1}]\\d");
                parts.Add(units == 0 ? $"{tens}0" : $"{tens}[0-{units}]");
            }
            else if (max < 1000)
            {
                parts.Add("[1-9]\\d");
                int hundreds = max / 100;
                int tens = (max % 100) / 10;
                int units = max % 10;
                
                if (hundreds > 1) parts.Add($"[1-{hundreds - 1}]\\d\\d");
                if (tens > 0) parts.Add($"{hundreds}[0-{tens - 1}]\\d");
                parts.Add(units == 0 ? $"{hundreds}{tens}0" : $"{hundreds}{tens}[0-{units}]");
            }
            else
            {
                parts.Add("[1-9]\\d");
                parts.Add("[1-9]\\d\\d");
                parts.Add($"[1-9]\\d{{3,}}"); 
            }
            
            return "(" + string.Join("|", parts) + ")";
        }
    }
}