#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Helpers;
using Client.Main.Networking.PacketHandling.Handlers;
using Client.Main.Controls.UI.Game.Skills;
using Client.Main.Core.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Hud
{
    /// <summary>
    /// The game's own Illusion Temple panel (Original interface): <c>mcCursedTempleInfo</c> of
    /// <c>Data/Interface/GFx/CursedTempleinfo</c>, in the lower right corner: the points of the two teams, the time
    /// left and the four skills of the temple. <see cref="InstancedEventHud"/> owns the numbers and
    /// <see cref="IllusionTempleSkillBar"/> the rules and the hotkeys of the skills.
    /// </summary>
    internal sealed class OriginalIllusionTempleInfo : GfxWindowControl
    {
        private const string MovieName = "CursedTempleinfo";
        private const string SlotPath = "mcSkillFrame.ssMapSkillSlot";
        private const int Slots = 4;

        // Stage pixels of the file: the panel touches the right edge and stands 76 above the bottom of the 768 stage.
        private const int StageWidth = 215, StageHeight = 167, StageBottom = 76;

        private static readonly ushort[] Skills = { 210, 211, 212, 213 };
        private static readonly int[] Descriptions = { 2379, 2380, 2381, 2382 };
        private static readonly Color NameColor = new(255, 192, 0);
        private static readonly Color TextColor = new(171, 171, 171);
        private static readonly Color MissingColor = new(255, 60, 60);

        private static bool? _available;

        private readonly GfxWindowButton[] _slots = new GfxWindowButton[Slots];

        public OriginalIllusionTempleInfo()
            : base(MovieName, "gCursedTempleInfo.mcCursedTempleInfo", new Point(StageWidth, StageHeight))
        {
            Visible = false;
            for (int i = 0; i < Slots; i++)
            {
                ushort skill = Skills[i];
                _slots[i] = AddButton(SlotPath + i + ".button", null, () => IllusionTempleSkillBar.Instance.Press(skill));
            }
        }

        /// <summary>True when the Original interface is on and the game data has the panel.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        public override void Update(GameTime gameTime)
        {
            Visible = Usable && IllusionTempleSkillBar.Instance.Visible;
            if (Visible)
            {
                float scale = GfxMovie.InterfaceScale;
                Point screen = UiScaler.VirtualSize;
                X = screen.X - (int)MathF.Round(StageWidth * scale);
                Y = screen.Y - (int)MathF.Round((StageBottom + StageHeight) * scale);
            }

            base.Update(gameTime);
        }

        protected override void OnLoaded()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (Resolve(SlotPath + i) is not { } slot)
                    continue;
                // One picture of the file for every skill, in the order of the slots.
                slot.Find("icons")?.GotoFrame(i + 1);
                if (slot.Find("qtyFld") is { } quantity)
                    quantity.Visible = false;
                if (slot.Find("mcSelected2") is { } second)
                    second.Visible = false;
            }
        }

        protected override void OnBeforeDraw()
        {
            var hud = InstancedEventHud.Instance;
            int seconds = Math.Max(0, hud.RemainingSeconds);
            SetField("tfMatchTime", $"{seconds / 60:D2}:{seconds % 60:D2}");
            SetField("tfAlliedScore", hud.AlliedPoints.ToString());
            SetField("tfIllusionScore", hud.IllusionPoints.ToString());

            ushort armed = IllusionTempleSkillBar.Instance.ArmedSkill;
            for (int i = 0; i < Slots; i++)
            {
                _slots[i].Enabled = IllusionTempleSkillBar.CanAfford(Skills[i], hud.SkillPoints);
                if (Resolve(SlotPath + i + ".mcSelected") is { } selected)
                    selected.Visible = armed == Skills[i];
            }
        }

        private void SetField(string name, string text)
        {
            if (Resolve(name + ".textField") is { } field)
                field.Text = text;
        }

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            int points = InstancedEventHud.Instance.SkillPoints;
            for (int i = 0; i < Slots; i++)
                DrawSkillIcon(spriteBatch, _slots[i].Bounds, Skills[i], IllusionTempleSkillBar.CanAfford(Skills[i], points) ? 1f : 0.35f);

            int index = Array.FindIndex(_slots, slot => slot.Hovered);
            if (index < 0)
                return;

            // The box of a temple skill: name, what it does, and the kill points of the game texts 2377 and 2378.
            ushort skill = Skills[index];
            int cost = IllusionTempleSkillBar.Cost(skill);
            var lines = new List<(string Text, Color Color)>(4)
            {
                (InstancedEventHandler.IllusionTempleSkillName(skill), NameColor),
                (Words(Descriptions[index], string.Empty).Replace("%%", "%"), TextColor),
                ($"{Words(2377, "Achieved Kill Point")}: {points}", TextColor),
                ($"{Words(2378, "Required Kill Point")}: {cost}", points >= cost ? TextColor : MissingColor),
            };

            Rectangle box = _slots[index].Bounds;
            GfxTooltip.Draw(spriteBatch, lines, box, new Point(box.X - 200, box.Y - 110));
        }

        /// <summary>The picture of a skill of the game on its slot (the slot has the size of the pictures).</summary>
        private static void DrawSkillIcon(SpriteBatch spriteBatch, Rectangle slot, ushort skill, float alpha)
        {
            if (slot.Width <= 0 || !SkillIconAtlas.TryResolve(skill, SkillDatabase.GetSkillDefinition(skill), out var frame))
                return;
            if (SkillIconRenderer.GetIconTexture(frame.TexturePath, false, out Color tint) is { } texture)
                spriteBatch.Draw(texture, slot, frame.SourceRectangle, tint * alpha);
        }

        private static string Words(int key, string fallback) =>
            GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>Only the skills use a click; the rest of the panel lets it through to the world.</summary>
        public override bool OnClick() => Buttons.Any(button => button.Hovered) && base.OnClick();
    }
}
