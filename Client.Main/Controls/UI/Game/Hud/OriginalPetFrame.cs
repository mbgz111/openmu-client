#nullable enable
using System;
using System.Linq;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controllers;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// The game's own list of companions (Original interface): <c>g_PetFrame</c> of <c>Data/Interface/GFx/PetFrame</c>,
    /// a slot with name and life bar for the mount or guardian and for the Dark Raven, under a bar that moves the
    /// list and a button that folds it. <see cref="ModernBottomHud"/> reads the life of the companions.
    /// </summary>
    internal sealed class OriginalPetFrame : GfxWindowControl
    {
        private const string MovieName = "PetFrame";
        private const string SlotPath = "mcPetSideMenu.mcPetMember";
        private const int Slots = 5;

        // Stage pixels of the file: 150 from the right edge and 57 from the top of the 1024 stage, like the party
        // list; the bar on top is 19 high and the slots follow each other every 33.
        private const int StageWidth = 100, StageRight = 150, StageTop = 57;
        private const int SlotTop = 19, SlotPitch = 33;
        private const int PartyWidth = 150;

        private static bool? _available;

        private readonly GfxWindowButton _minimize;
        private bool _minimized, _placed;

        public OriginalPetFrame()
            : base(MovieName, "g_PetFrame", new Point(StageWidth, SlotTop + Slots * SlotPitch))
        {
            Visible = false;
            DragPath = "mcPetSideMenu.btnDrag";
            _minimize = AddButton("mcPetSideMenu.btnMinimize", null, () => _minimized = !_minimized);
        }

        /// <summary>True when the Original interface is on and the game data has the list.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override void Update(GameTime gameTime)
        {
            int count = Usable ? Math.Min(Slots, ModernBottomHud.CompanionLives.Count) : 0;
            Visible = count > 0;
            if (Visible)
            {
                // The control covers the slots in use only, so a click below them reaches the world.
                ControlSize = new Point(StageWidth, _minimized ? SlotTop : SlotTop + count * SlotPitch);
                ViewSize = ControlSize;
                if (!_placed)
                {
                    // Beside the place of the party list, which stands on the same spot of the file.
                    _placed = true;
                    X = UiScaler.VirtualSize.X - (int)MathF.Round((StageRight + PartyWidth - 40) * GfxMovie.InterfaceScale);
                    Y = (int)MathF.Round(StageTop * GfxMovie.InterfaceScale);
                }

                _minimize.Selected = _minimized;
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (Resolve(SlotPath + (i + 1)) is not { } slot)
                    continue;
                // The name field is stretched; a wider owner keeps the size of the letters.
                slot.Find("tfName")?.SetScale(1.22f, 1f);
                if (slot.Find("pbYellowHPBar") is { } second)
                    second.Visible = false;
            }
        }

        protected override void OnBeforeDraw()
        {
            var lives = ModernBottomHud.CompanionLives;
            for (int i = 0; i < Slots; i++)
            {
                if (Resolve(SlotPath + (i + 1)) is not { } slot)
                    continue;

                slot.Visible = !_minimized && i < lives.Count;
                if (!slot.Visible)
                    continue;

                var (name, current, maximum) = lives[i];
                if (slot.Find("tfName.textField") is { } field)
                    field.Text = name;
                // The bar has one frame for every percent.
                float part = maximum > 0 ? Math.Clamp(current / (float)maximum, 0f, 1f) : 0f;
                slot.Find("pbHPBar")?.GotoFrame((int)MathF.Round(part * 100f));
            }
        }

        /// <summary>Only the buttons and the bar on top use a click; the slots let it through to the world.</summary>
        public override bool OnClick() => Buttons.Any(button => button.Hovered);
    }
}
