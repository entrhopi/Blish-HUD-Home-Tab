using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Graphics.UI;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static Blish_HUD.GameService;

namespace entrhopi.HomeTab
{
    internal sealed class HomeTabSettingsView : View
    {
        private const int DropdownWidth = 320;
        private const int RowHeight = 44;
        private const int LabelWidth = 220;
        private static readonly int[] SplitChoices = { 30, 40, 50, 60, 70 };

        private readonly Module _module;
        private readonly Dictionary<HomeTabQuadrant, Dropdown> _dropdowns =
            new Dictionary<HomeTabQuadrant, Dropdown>();
        private readonly Dictionary<HomeTabQuadrant, List<string>> _choiceIds =
            new Dictionary<HomeTabQuadrant, List<string>>();
        private Dropdown _leftSplitDropdown;
        private Dropdown _rightSplitDropdown;

        private bool _updating;

        public HomeTabSettingsView(Module module)
        {
            _module = module ?? throw new ArgumentNullException(nameof(module));
        }

        protected override Task<bool> Load(IProgress<string> progress)
        {
            _module.AssignmentsChanged += OnAssignmentsChanged;
            _module.BlocksChanged += OnBlocksChanged;
            return base.Load(progress);
        }

        protected override void Build(Container buildPanel)
        {
            var root = new Panel()
            {
                Parent           = buildPanel,
                Location         = Point.Zero,
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            root.CanScroll = true;

            new Label()
            {
                Parent         = root,
                Location       = new Point(10, 10),
                Text           = HomeTabStrings.LayoutTitle,
                Font           = Content.GetFont(ContentService.FontFace.Menomonia, ContentService.FontSize.Size24, ContentService.FontStyle.Regular),
                TextColor      = Color.White,
                AutoSizeWidth  = true,
                AutoSizeHeight = true
            };

            new Label()
            {
                Parent         = root,
                Location       = new Point(10, 48),
                Text           = HomeTabStrings.LayoutDescription,
                Font           = Content.DefaultFont14,
                TextColor      = Color.LightGray,
                WrapText       = true,
                AutoSizeWidth  = false,
                AutoSizeHeight = true,
                Width          = Math.Max(0, buildPanel.ContentRegion.Width - 20)
            };

            AddRow(root, HomeTabQuadrant.TopLeft, HomeTabStrings.TopLeft, 86);
            AddRow(root, HomeTabQuadrant.BottomLeft, HomeTabStrings.BottomLeft, 86 + RowHeight);
            _leftSplitDropdown = AddSplitRow(root, HomeTabStrings.LeftColumnSplit, 86 + RowHeight * 2, true);

            AddRow(root, HomeTabQuadrant.TopRight, HomeTabStrings.TopRight, 86 + RowHeight * 3);
            AddRow(root, HomeTabQuadrant.BottomRight, HomeTabStrings.BottomRight, 86 + RowHeight * 4);
            _rightSplitDropdown = AddSplitRow(root, HomeTabStrings.RightColumnSplit, 86 + RowHeight * 5, false);

            var resetButton = new StandardButton()
            {
                Parent   = root,
                Location = new Point(10, 86 + RowHeight * 6 + 8),
                Width    = 220,
                Text     = HomeTabStrings.ResetConfig
            };

            resetButton.Click += (sender, args) => _module.ResetAssignments();

            RefreshDropdowns();
        }

        private Dropdown AddSplitRow(Panel root, string labelText, int top, bool isLeftColumn)
        {
            var row = new Panel()
            {
                Parent          = root,
                Location        = new Point(10, top),
                WidthSizingMode = SizingMode.Fill,
                Height          = RowHeight
            };

            new Label()
            {
                Parent         = row,
                Location       = new Point(0, 10),
                Text           = labelText,
                Font           = Content.DefaultFont16,
                TextColor      = Color.White,
                AutoSizeWidth  = true,
                AutoSizeHeight = true
            };

            var dropdown = new Dropdown()
            {
                Parent               = row,
                Location             = new Point(LabelWidth, 4),
                Width                = DropdownWidth,
                Height               = 32,
                BasicTooltipText     = isLeftColumn ? HomeTabStrings.LeftColumnSplitDescription : HomeTabStrings.RightColumnSplitDescription
            };

            foreach (int topPercent in SplitChoices)
            {
                dropdown.Items.Add(SplitLabel(topPercent));
            }

            dropdown.ValueChanged += (sender, args) => OnSplitChanged(isLeftColumn);
            return dropdown;
        }

        private static string SplitLabel(int topPercent)
        {
            return $"{topPercent}% / {100 - topPercent}%";
        }

        private void OnSplitChanged(bool isLeftColumn)
        {
            if (_updating) return;

            var dropdown = isLeftColumn ? _leftSplitDropdown : _rightSplitDropdown;
            var index = dropdown.Items.IndexOf(dropdown.SelectedItem);
            if (index < 0 || index >= SplitChoices.Length) return;

            if (isLeftColumn)
            {
                _module.SetLeftColumnSplit(SplitChoices[index]);
            }
            else
            {
                _module.SetRightColumnSplit(SplitChoices[index]);
            }
        }

        private void AddRow(Panel root, HomeTabQuadrant quadrant, string labelText, int top)
        {
            var row = new Panel()
            {
                Parent          = root,
                Location        = new Point(10, top),
                WidthSizingMode = SizingMode.Fill,
                Height          = RowHeight
            };

            new Label()
            {
                Parent         = row,
                Location       = new Point(0, 10),
                Text           = labelText,
                Font           = Content.DefaultFont16,
                TextColor      = Color.White,
                AutoSizeWidth  = true,
                AutoSizeHeight = true
            };

            var dropdown = new Dropdown()
            {
                Parent   = row,
                Location = new Point(LabelWidth, 4),
                Width    = DropdownWidth,
                Height   = 32
            };

            dropdown.ValueChanged += (sender, args) => OnDropdownChanged(quadrant);
            _dropdowns[quadrant] = dropdown;
        }

        private void OnDropdownChanged(HomeTabQuadrant quadrant)
        {
            if (_updating) return;

            var dropdown = _dropdowns[quadrant];
            var index = dropdown.Items.IndexOf(dropdown.SelectedItem);
            if (index < 0 || index >= _choiceIds[quadrant].Count) return;

            _module.SetAssignedBlockId(quadrant, _choiceIds[quadrant][index]);
        }

        private void OnAssignmentsChanged(object sender, EventArgs e)
        {
            RefreshDropdowns();
        }

        private void OnBlocksChanged(object sender, EventArgs e)
        {
            RefreshDropdowns();
        }

        private void RefreshDropdowns()
        {
            if (_dropdowns.Count == 0) return;

            _updating = true;

            try
            {
                var blocks = _module.GetAvailableBlocks();

                foreach (var pair in _dropdowns)
                {
                    var quadrant = pair.Key;
                    var dropdown = pair.Value;
                    var currentId = _module.GetAssignedBlockId(quadrant);

                    var choices = BuildChoices(blocks);
                    if (!string.IsNullOrWhiteSpace(currentId)
                     && choices.All(choice => !string.Equals(choice.Id, currentId, StringComparison.OrdinalIgnoreCase)))
                    {
                        choices.Add((currentId, $"{currentId}{HomeTabStrings.UnavailableSuffix}"));
                    }

                    _choiceIds[quadrant] = choices.Select(choice => choice.Id).ToList();

                    dropdown.Items.Clear();

                    foreach (var choice in choices)
                    {
                        dropdown.Items.Add(choice.Label);
                    }

                    var selectedIndex = choices.FindIndex(choice =>
                        string.Equals(choice.Id, currentId, StringComparison.OrdinalIgnoreCase));

                    dropdown.SelectedItem = selectedIndex >= 0
                        ? dropdown.Items[selectedIndex]
                        : dropdown.Items.FirstOrDefault();
                }

                SelectSplitChoice(_leftSplitDropdown, _module.LeftColumnSplitPercent);
                SelectSplitChoice(_rightSplitDropdown, _module.RightColumnSplitPercent);
            }
            finally
            {
                _updating = false;
            }
        }

        private static void SelectSplitChoice(Dropdown dropdown, int percent)
        {
            if (dropdown == null) return;

            var label = SplitLabel(percent);
            dropdown.SelectedItem = dropdown.Items.Contains(label)
                ? label
                : dropdown.Items.FirstOrDefault();
        }

        private static List<(string Id, string Label)> BuildChoices(IEnumerable<Contracts.IHomeTabBlock> blocks)
        {
            var choices = new List<(string Id, string Label)>
            {
                (string.Empty, HomeTabStrings.None)
            };

            var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);

            foreach (var block in blocks)
            {
                var label = block.DisplayName;

                if (!names.Add(label))
                {
                    label = $"{label} [{block.Id}]";
                }

                choices.Add((block.Id, label));
            }

            return choices;
        }

        protected override void Unload()
        {
            _module.AssignmentsChanged -= OnAssignmentsChanged;
            _module.BlocksChanged -= OnBlocksChanged;
        }
    }
}
