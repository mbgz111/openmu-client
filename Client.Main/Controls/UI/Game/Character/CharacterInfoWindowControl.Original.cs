#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Character
{
    /// <summary>
    /// The game's own character window (<c>Data/Interface/GFx/CharacterInfoFrame</c>): its frame, the block of
    /// name, class and level, and the list of statistics built from the row of the file, as its scripts do.
    /// The layout of the control is the stage of the file; it is drawn at the interface scale.
    /// </summary>
    public partial class CharacterInfoWindowControl
    {
        private const string OriginalMovieName = "CharacterInfoFrame";
        private const string OriginalRowSymbol = "MuListItemRenderer_101";
        private const string OriginalPlusSymbol = "MuButton_statusUp";

        // The closed window on its stage: the frame is 345 wide, the handle that opens the details hangs on its right.
        private const int OriginalWidth = 362;
        private const int OriginalHeight = 642;

        // The list of the statistics inside "mcStatTable": 19 pixel rows in a 289x331 box.
        private const int OriginalRowCount = 17;
        private const float OriginalRowLeft = 13f, OriginalRowTop = 16f, OriginalRowHeight = 19f;

        private static readonly string[] OriginalStatNames = { "Strength", "Agility", "Stamina", "Energy", "Command" };
        private static readonly Color OriginalHeadColor = new(237, 237, 237);
        private static readonly Color OriginalValueColor = new(255, 157, 0);
        private static readonly Color OriginalBonusColor = new(120, 200, 255);

        private static bool? _originalAvailable;

        private sealed class OriginalRow
        {
            public GfxNode Node = null!;
            public GfxNode? Plus;
            public int Stat = -1;
            public bool CanAdd;
        }

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;
        private readonly List<OriginalRow> _originalRows = new();
        private readonly string[] _originalHead = new string[7 * 3];
        private int _originalHoverRow = -1, _originalPressedRow = -1;
        private bool _originalMasterHovered, _originalCanMaster;
        private bool _originalDragging;
        private Point _originalDragOffset;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            GfxMovie movie = _originalLoad.Result;
            _originalMovie = movie;
            GfxNode? window = movie.Find("g_CharacterInfoFrame.mcCharacterInfoFrame");
            if (window == null)
                return;

            // The page of the details and the page of the elements stay closed.
            foreach (string hidden in new[] { "mcDetailInfo", "mcPentagramInfo" })
            {
                if (window.Find(hidden) is { } node)
                    node.Visible = false;
            }

            if (window.Find("mcStatInfo.mcStatTable") is { } table)
            {
                for (int i = 0; i < OriginalRowCount; i++)
                {
                    GfxNode? node = movie.Attach(table, OriginalRowSymbol, "row" + i, OriginalRowLeft, OriginalRowTop + i * OriginalRowHeight);
                    if (node == null)
                        break;
                    var row = new OriginalRow { Node = node };
                    // The row marks the place of its button with an empty box.
                    GfxNode? place = node.Find("mcButton");
                    row.Plus = movie.Attach(node, OriginalPlusSymbol, "btnUp", place?.X ?? 92f, place?.Y ?? 1f);
                    node.Visible = false;
                    _originalRows.Add(row);
                }
            }

            _originalWindow = window;
            _hasCachedSnapshot = false;
        }

        /// <summary>Fills the block of the window head and the rows of the list from the character.</summary>
        private void BuildOriginal(CharacterInfoSnapshot s)
        {
            if (_originalWindow == null)
            {
                // Not loaded yet: the next update builds it.
                _hasCachedSnapshot = false;
                return;
            }

            void Head(int line, string label, string value, string extra = "")
            {
                _originalHead[line * 3] = label;
                _originalHead[line * 3 + 1] = value;
                _originalHead[line * 3 + 2] = extra;
            }

            Head(0, "Name", s.Name ?? string.Empty);
            Head(1, "Class", CharacterClassDatabase.GetClassName(s.Class));
            Head(2, "Level", s.Level.ToString(), s.Resets is ushort resets ? $"Reset {resets}" : string.Empty);
            Head(3, "Master Level", s.CanBeMaster ? s.MasterLevel.ToString() : "-",
                s.CanBeMaster && s.MasterLevelUpPoints > 0 ? $"+{s.MasterLevelUpPoints}" : string.Empty);
            Head(4, "Experience", $"{s.Experience} / {s.ExperienceForNextLevel}");
            Head(5, "Points", s.LevelUpPoints.ToString());
            bool fruits = s.Level > 9;
            Head(6, "Fruit Points", fruits
                ? $"+{s.UsedFruitPoints}/{s.MaxFruitPoints}   -{s.UsedNegativeFruitPoints}/{s.MaxNegativeFruitPoints}"
                : "-");

            _originalCanMaster = s.CanBeMaster && s.MasterLevel > 0;

            int used = 0;
            void Stat(int index)
            {
                if (used >= _originalRows.Count)
                    return;
                OriginalRow row = _originalRows[used++];
                ushort added = s.GetAddedStat(index);
                row.Stat = index;
                row.CanAdd = s.LevelUpPoints > 0;
                SetRow(row, OriginalStatNames[index], s.GetBaseStat(index).ToString(), added > 0 ? $"(+{added})" : string.Empty, true);
            }

            void Line(string label, string value)
            {
                if (used >= _originalRows.Count)
                    return;
                OriginalRow row = _originalRows[used++];
                row.Stat = -1;
                row.CanAdd = false;
                SetRow(row, "  " + label, value, string.Empty, false);
            }

            Stat(0);
            if (s.HasPhysicalDamage)
            {
                Line("Attack Power", $"{s.PhysicalMin} ~ {s.PhysicalMax}");
                Line("Attack Speed", s.AttackSpeed.ToString());
            }

            Stat(1);
            Line("Defense", s.Defense.ToString());
            Line("Attack Rate", $"{s.PvMAttackRate}  (PvP {s.PvPAttackRate})");
            Line("Defense Rate", $"{s.PvMDefenseRate}  (PvP {s.PvPDefenseRate})");

            Stat(2);
            Line("HP", $"{s.CurrentHealth} / {s.MaxHealth}");
            Line("SD", $"{s.CurrentShield} / {s.MaxShield}");

            Stat(3);
            if (s.HasMagicalDamage)
            {
                Line("Wizardry", $"{s.MagicalMin} ~ {s.MagicalMax}");
                if (!s.HasPhysicalDamage)
                    Line("Attack Speed", s.AttackSpeed.ToString());
            }

            Line("Mana", $"{s.CurrentMana} / {s.MaxMana}");
            Line("AG", $"{s.CurrentAbility} / {s.MaxAbility}");

            if (s.IsDarkLordFamily)
                Stat(4);

            for (int i = 0; i < _originalRows.Count; i++)
                _originalRows[i].Node.Visible = i < used;
        }

        private static void SetRow(OriginalRow row, string label, string value, string bonus, bool head)
        {
            if (row.Node.Find("textField1") is { } name)
            {
                name.Text = label;
                name.TextColor = head ? OriginalHeadColor : null;
            }

            if (row.Node.Find("textField2") is { } number)
            {
                number.Text = value;
                number.TextColor = head ? OriginalValueColor : null;
            }

            if (row.Node.Find("textField3") is { } extra)
            {
                extra.Text = bonus;
                extra.TextColor = OriginalBonusColor;
            }

            if (row.Plus != null)
                row.Plus.Visible = head && row.CanAdd;
        }

        /// <summary>The pointer on the stage of the file: the window is drawn at <see cref="GameControl.Scale"/>.</summary>
        private Point OriginalPointer(Point screen)
        {
            Point origin = DisplayRectangle.Location;
            float scale = MathF.Max(Scale, 0.01f);
            return new Point(
                (int)MathF.Floor((screen.X - origin.X) / scale),
                (int)MathF.Floor((screen.Y - origin.Y) / scale));
        }

        private static Rectangle OriginalBox(GfxNode? node) =>
            node != null ? GfxMovie.BoundsOf(node, GfxMatrix.Identity) : Rectangle.Empty;

        private void HandleOriginalInput()
        {
            GfxNode? window = _originalWindow;
            if (window == null)
                return;

            var mouse = MuGame.Instance.UiMouseState;
            var previous = MuGame.Instance.PrevUiMouseState;
            bool down = mouse.LeftButton == ButtonState.Pressed;
            bool pressed = down && previous.LeftButton == ButtonState.Released;
            bool released = !down && previous.LeftButton == ButtonState.Pressed;

            Point hit = OriginalPointer(PointerForHitTest(mouse.Position)); // only when no window lies on top of this one

            GfxNode? close = window.Find("mcBackgroundFrame.btnClose");
            _closeHovered = OriginalBox(close).Contains(hit);
            close?.GotoLabel(_closeHovered ? (down ? "down" : "over") : "up");
            if (released && _closeHovered)
            {
                HideWindow();
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                return;
            }

            // The title bar of the frame moves the window.
            Rectangle dragArea = OriginalBox(window.Find("mcBackgroundFrame.btnDrag"));
            if (dragArea.IsEmpty)
                dragArea = new Rectangle(10, 26, 330, 48);
            if (pressed && dragArea.Contains(hit) && !_closeHovered)
            {
                _originalDragging = true;
                _ornateMoved = true;
                _originalDragOffset = new Point(mouse.X - X, mouse.Y - Y);
                Align = ControlAlign.None;
            }

            if (_originalDragging)
            {
                if (!down)
                {
                    _originalDragging = false;
                }
                else
                {
                    Point screen = UiScaler.VirtualSize;
                    X = Math.Clamp(mouse.X - _originalDragOffset.X, 0, Math.Max(0, screen.X - DisplaySize.X));
                    Y = Math.Clamp(mouse.Y - _originalDragOffset.Y, 0, Math.Max(0, screen.Y - DisplaySize.Y));
                    return;
                }
            }

            GfxNode? master = window.Find("btnMasterSkillTree");
            _originalMasterHovered = _originalCanMaster && OriginalBox(master).Contains(hit);
            if (released && _originalMasterHovered && MuGame.Instance.ActiveScene is GameScene original && original.ToggleOriginalMasterTree())
            {
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
            }
            else if (released && _originalMasterHovered && MuGame.Instance.ActiveScene is GameScene scene && scene.MasteryTree is { } tree)
            {
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                tree.Visible = !tree.Visible;
                if (tree.Visible)
                {
                    tree.BringToFront();
                    scene.FocusControl = tree;
                }
            }

            _originalHoverRow = -1;
            for (int i = 0; i < _originalRows.Count; i++)
            {
                OriginalRow row = _originalRows[i];
                if (row.Plus == null || !row.Node.Visible || !row.Plus.Visible)
                    continue;
                bool over = OriginalBox(row.Plus).Contains(hit);
                if (over)
                    _originalHoverRow = i;
                row.Plus.GotoLabel(over ? (down ? "down" : "over") : "up");
            }

            if (pressed)
                _originalPressedRow = _originalHoverRow;
            if (released)
            {
                if (_originalPressedRow >= 0 && _originalPressedRow == _originalHoverRow)
                    OnStatButtonClicked(_originalRows[_originalPressedRow].Stat);
                _originalPressedRow = -1;
            }
        }

        private void DrawOriginal(SpriteBatch spriteBatch)
        {
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            if (movie == null || window == null)
                return;

            bool down = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;

            // The tabs: the statistics are the open page; elements and the trees of the 4th and 5th class are not in the server yet.
            window.Find("btnStatInfo")?.GotoLabel("selected_up");
            window.Find("btnPentagramInfo")?.GotoLabel("disabled");
            window.Find("btnMasterSkillTree")?.GotoLabel(
                !_originalCanMaster ? "disabled" : _originalMasterHovered ? (down ? "down" : "over") : "up");
            window.Find("btn4thSkillTree")?.GotoLabel("disabled");
            window.Find("btn5thSkillTree")?.GotoLabel("disabled");
            window.Find("btnInfoExpand")?.GotoLabel("disabled");

            // A button that changes its frame gets a new caption field, so the captions are set on every draw.
            SetOriginalText(window, "mcBackgroundFrame.tfTitle.textField", "Character");
            SetOriginalText(window, "btnStatInfo.textField", "Stats");
            SetOriginalText(window, "btnPentagramInfo.textField", "Element");
            SetOriginalText(window, "btnMasterSkillTree.textField", "Master");
            SetOriginalText(window, "btn4thSkillTree.textField", "4th");
            SetOriginalText(window, "btn5thSkillTree.textField", "5th");

            for (int line = 0; line < 7; line++)
            {
                SetOriginalText(window, $"mcStatInfo.tfConstantText{line}.textField", _originalHead[line * 3]);
                SetOriginalText(window, $"mcStatInfo.tfConstant1Value{line}.textField", _originalHead[line * 3 + 1]);
                SetOriginalText(window, $"mcStatInfo.tfConstant2Value{line}.textField", _originalHead[line * 3 + 2]);
            }

            Point origin = DisplayRectangle.Location;
            float scale = Scale;
            movie.Draw(spriteBatch, new GfxMatrix(scale, 0f, 0f, scale, origin.X, origin.Y), Alpha);
        }

        private static void SetOriginalText(GfxNode window, string path, string? text)
        {
            if (window.Find(path) is { } node)
                node.Text = text;
        }
    }
}
