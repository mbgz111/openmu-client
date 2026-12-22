#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controls.UI.Game.Common;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controls.UI.Ornate;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own mix window (Chaos Machine and the other mix NPCs): frame, item cells, texts and Mix button of
    /// <c>Data/Interface/GFx/MixInventoryFrame</c>. A cell of the file is 26 stage pixels; it is drawn
    /// <see cref="OriginalSlot"/> units wide, so the items sit exactly on the cells of the art.
    /// </summary>
    public partial class ChaosMixControl
    {
        private const string OriginalMovieName = "MixInventoryFrame";
        private const float OriginalCell = 26f;

        /// <summary>Side of a cell in UI units (26 stage pixels at the interface scale are 20.8).</summary>
        private const int OriginalSlot = 21;

        /// <summary>UI units per stage pixel.</summary>
        private const float OriginalUnits = OriginalSlot / OriginalCell;

        private const int OriginalGuideLines = 6;
        private const int OriginalListLines = 5, OriginalListLineLength = 36;
        private const float OriginalListHeight = 93f, OriginalArrowHeight = 14f, OriginalThumbHeight = 41f, OriginalTrackHeight = 40f;

        // The frame art of the file is 327x639 stage pixels.
        private static int OriginalWidth => (int)MathF.Ceiling(327f * OriginalUnits);
        private static int OriginalHeight => (int)MathF.Ceiling(639f * OriginalUnits);

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalWindow;
        private Rectangle _originalListRect;
        private int _originalListScroll;

        /// <summary>True when the window is the game's own (Original interface and the file is in the game data).</summary>
        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        private static Rectangle OriginalRect(float x, float y, float width, float height) => new(
            (int)MathF.Round(x * OriginalUnits),
            (int)MathF.Round(y * OriginalUnits),
            (int)MathF.Round(width * OriginalUnits),
            (int)MathF.Round(height * OriginalUnits));

        private void BuildOriginalLayout()
        {
            _headerRect = OriginalRect(10f, 25f, 258f, 48f);
            _closeButtonRect = OriginalRect(268f, 38f, 27f, 27f);
            Rectangle gridOrigin = OriginalRect(60f, 200.5f, 0f, 0f);
            _gridRect = new Rectangle(gridOrigin.X, gridOrigin.Y, GRID_WIDTH, GRID_HEIGHT);
            _gridFrameRect = OriginalRect(39f, 180f, 248f, 144f);
            // The text above the cells: what is being mixed (a click there changes the socket).
            _infoRect = OriginalRect(21f, 81f, 285f, 90f);
            _mixButtonRect = OriginalRect(126f, 578f, 75f, 35f);
            _originalListRect = OriginalRect(20f, 436f, 286f, 130f);
        }

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || !IsOriginal)
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            // The stage of the file places the window at (55, 32); the control places it itself.
            _originalMovie.Find("g_mcMixInven")?.MoveTo(0f, 0f);
            _originalWindow = _originalMovie.Find("g_mcMixInven.mcMixInventory");
            if (_originalWindow == null)
                return;

            // The text areas of the file are stretched or squeezed in height; its scripts straighten them.
            foreach (string area in new[] { "tfMent", "taGuide01", "mcScrollList.scrollList" })
            {
                if (_originalWindow.Find(area) is not { } node)
                    continue;
                node.SetScale(1f, 1f);
                if (node.Find("textField") is { } text)
                {
                    text.SetScale(1f, 1f);
                    text.TextWrap = true;
                }
            }

            if (_originalWindow.Find("mcScrollList.sbSockList") is { } bar)
            {
                bar.SetScale(1f, 1f);
                bar.Find("downArrow")?.MoveTo(0f, OriginalListHeight - OriginalArrowHeight);
                if (bar.Find("track") is { } track)
                    track.SetScale(1f, (OriginalListHeight - 2f * OriginalArrowHeight + 6f) / OriginalTrackHeight);
            }
        }

        private void SetOriginalText(string path, string? text)
        {
            if (_originalWindow?.Find(path) is { } node)
                node.Text = text;
        }

        /// <summary>
        /// The lines of the window in three parts: what is being mixed, the hints, and what the mix asks for.
        /// </summary>
        private (List<string> Mix, List<string> Guide, List<string> Needs) OriginalTextParts()
        {
            var mix = new List<string>();
            var guide = new List<string>();
            var needs = new List<string>();
            bool recipe = _evaluation?.CurrentRecipe != null;
            List<string> target = recipe ? mix : guide;
            foreach (string line in _infoLines)
            {
                if (line.Length == 0)
                    continue;
                if (line == "Requirements:")
                {
                    target = needs;
                    continue;
                }

                target.Add(target == needs && line.StartsWith("- ", StringComparison.Ordinal) ? line[2..] : line);
            }

            if (!string.IsNullOrWhiteSpace(_warningLine))
                guide.Add(_warningLine);
            return (mix, guide, needs);
        }

        /// <summary>The lines of the list in view: a long line wraps and takes the room of two.</summary>
        private IEnumerable<string> OriginalListPage(List<string> needs)
        {
            int room = OriginalListLines;
            foreach (string line in needs.Skip(_originalListScroll))
            {
                room -= 1 + line.Length / OriginalListLineLength;
                if (room < 0)
                    yield break;
                yield return line;
            }
        }

        private void UpdateOriginalListScroll(int count)
        {
            var mouse = MuGame.Instance.UiMouseState;
            int wheel = Math.Sign(mouse.ScrollWheelValue - MuGame.Instance.PrevUiMouseState.ScrollWheelValue);
            if (wheel != 0 && Translate(_originalListRect).Contains(mouse.Position))
                _originalListScroll -= wheel;
            _originalListScroll = Math.Clamp(_originalListScroll, 0, Math.Max(0, count - OriginalListLines));
        }

        /// <summary>The game's item box beside the item under the pointer.</summary>
        private void DrawOriginalTooltip(SpriteBatch spriteBatch)
        {
            if (_hoveredItem is not { } item || _draggedItem != null)
                return;

            var lines = ItemUiHelper.BuildTooltipLines(item);
            var cell = new Rectangle(
                DisplayRectangle.X + _gridRect.X + item.GridPosition.X * SLOT_WIDTH,
                DisplayRectangle.Y + _gridRect.Y + item.GridPosition.Y * SLOT_HEIGHT,
                item.Definition.Width * SLOT_WIDTH,
                item.Definition.Height * SLOT_HEIGHT);
            Color rarity = item.Details.IsExcellent ? new Color(110, 230, 110)
                : item.Details.IsAncient ? new Color(90, 190, 255)
                : item.Details.Level >= 7 ? OrnateStyle.Gold
                : OrnateStyle.TextLight;
            OrnateItemUi.Tooltip(spriteBatch, lines, rarity, cell, MuGame.Instance.UiMouseState.Position);
        }

        private void DrawOriginalFrame(SpriteBatch spriteBatch)
        {
            EnsureOriginalMovie();
            GfxMovie? movie = _originalMovie;
            GfxNode? window = _originalWindow;
            if (movie == null || window == null)
                return;

            bool pressed = MuGame.Instance.UiMouseState.LeftButton == ButtonState.Pressed;
            window.Find("btnClose")?.GotoLabel(_closeHovered ? (pressed ? "down" : "over") : "up");
            window.Find("btnMix")?.GotoLabel(_mixInProgress ? "disabled" : _mixHovered ? (pressed ? "down" : "over") : "up");

            var (mix, guide, needs) = OriginalTextParts();
            UpdateOriginalListScroll(needs.Count);

            // A button that changes its frame gets a new caption field, so the captions are set on every draw.
            SetOriginalText("tfTitle.textField", OriginalNpcDialog.Plain(_window.Title));
            SetOriginalText("btnMix.textField", "Mix");
            SetOriginalText("tfMent.textField", string.Join("\n", mix));
            SetOriginalText("taGuide01.textField", string.Join("\n", guide.Take(OriginalGuideLines)));
            SetOriginalText("mcScrollList.tfSockListTitle.textField", needs.Count > 0 ? "Requirements" : string.Empty);
            SetOriginalText("mcScrollList.scrollList.textField", string.Join("\n", OriginalListPage(needs)));

            if (window.Find("mcScrollList.sbSockList.thumb") is { } thumb)
            {
                thumb.Visible = needs.Count > OriginalListLines;
                if (thumb.Visible)
                {
                    float track = OriginalListHeight - 2f * OriginalArrowHeight;
                    float height = Math.Clamp(track * OriginalListLines / needs.Count, 12f, track);
                    thumb.SetScale(1f, height / OriginalThumbHeight);
                    thumb.MoveTo(thumb.X, OriginalArrowHeight + (track - height) * _originalListScroll / Math.Max(1, needs.Count - OriginalListLines));
                }
            }

            Point origin = DisplayRectangle.Location;
            movie.Draw(spriteBatch, new GfxMatrix(OriginalUnits, 0f, 0f, OriginalUnits, origin.X, origin.Y), Alpha);
        }
    }
}
