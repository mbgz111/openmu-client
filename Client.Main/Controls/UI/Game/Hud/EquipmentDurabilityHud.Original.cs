#nullable enable
using System;
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// Original interface: the worn-out equipment marks of the game itself, <c>ItemDurability</c> of
    /// <c>Data/Interface/GFx</c>. Every equipment slot has its own cell and its own figure in the file
    /// (frame of <c>_icon</c> = slot number); the two rings share one cell, a half each.
    /// </summary>
    public sealed partial class EquipmentDurabilityHud
    {
        private const string OriginalMovieName = "ItemDurability";
        private const int RingCell = 10, LeftRingSlot = 10, RightRingSlot = 11;

        // Cells of the file: 5 columns of 41 stage pixels, 3 rows.
        private const float OriginalGridWidth = 205f;
        private const int OriginalRightMargin = 8, OriginalTop = 150;

        // Figure of a ring half: worn (gold frame) and fine (grey frame).
        private const int RightHalfWorn = 10, RightHalfFine = 12, LeftHalfWorn = 0, LeftHalfFine = 1;

        private static readonly Color[] OriginalSeverityTint =
        {
            new(255, 232, 96),    // warning
            new(255, 150, 48),    // serious
            new(255, 64, 48),     // critical
        };

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalRoot;
        private readonly WarningSeverity?[] _originalSlots = new WarningSeverity?[EquipmentSlotCount];

        private static bool UseOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null)
                return;
            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            _originalMovie = _originalLoad.Result;
            _originalRoot = _originalMovie.Find("mc");
            _originalRoot?.MoveTo(0f, 0f);
        }

        /// <summary>Figure of a cell, coloured by how worn the item is (the colour goes on the picture itself).</summary>
        private static void ShowFigure(GfxNode holder, int frame, Color tint)
        {
            holder.GotoFrame(frame);
            foreach (GfxNode picture in holder.Children)
                picture.Tint = tint;
        }

        private void DrawOriginal(SpriteBatch spriteBatch)
        {
            EnsureOriginalMovie();
            if (_originalMovie == null || _originalRoot == null)
                return;

            Array.Clear(_originalSlots);
            foreach (DurabilityWarningEntry entry in _entries)
            {
                if (entry.Slot < EquipmentSlotCount)
                    _originalSlots[entry.Slot] = entry.Severity;
            }

            for (int slot = 0; slot < RingCell; slot++)
            {
                if (_originalRoot.Find("btItem_" + slot) is not { } cell)
                    continue;

                cell.Visible = _originalSlots[slot].HasValue;
                if (!cell.Visible)
                    continue;

                if (cell.Find("_dualicon") is { } unused)
                    unused.Visible = false;
                if (cell.Find("_icon") is { } icon)
                    ShowFigure(icon, slot, OriginalSeverityTint[(int)_originalSlots[slot]!.Value]);
            }

            if (_originalRoot.Find("btItem_" + RingCell) is { } rings)
            {
                WarningSeverity? left = _originalSlots[LeftRingSlot], right = _originalSlots[RightRingSlot];
                rings.Visible = left.HasValue || right.HasValue;
                if (rings.Visible)
                {
                    if (rings.Find("_dualicon") is { } leftHalf)
                    {
                        leftHalf.Visible = true;
                        ShowFigure(leftHalf, left.HasValue ? LeftHalfWorn : LeftHalfFine,
                            left.HasValue ? OriginalSeverityTint[(int)left.Value] : Color.White);
                    }

                    if (rings.Find("_icon") is { } rightHalf)
                    {
                        ShowFigure(rightHalf, right.HasValue ? RightHalfWorn : RightHalfFine,
                            right.HasValue ? OriginalSeverityTint[(int)right.Value] : Color.White);
                    }
                }
            }

            const float scale = GfxMovie.InterfaceScale;
            int x = UiScaler.VirtualSize.X - OriginalRightMargin - (int)MathF.Ceiling(OriginalGridWidth * scale);
            _originalMovie.Draw(spriteBatch, new GfxMatrix(scale, 0f, 0f, scale, x, OriginalTop), Alpha);
        }
    }
}
