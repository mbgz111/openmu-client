#nullable enable
using System.Collections.Generic;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Skills
{
    /// <summary>What the game's skill box says about a skill of the character (Original interface).</summary>
    internal static class OriginalSkillTip
    {
        private static readonly List<(string Text, Color Color)> Lines = new();

        /// <summary>Draws the box for a skill; false when the box of the game is not available.</summary>
        /// <param name="key">Key of the bar slot that holds the skill, when it is in one.</param>
        public static bool Draw(SpriteBatch spriteBatch, SkillEntryState skill, string? key, Rectangle avoid, bool above = false)
        {
            if (!GfxSkillTooltip.Ready)
                return false;

            Color color = GfxSkillTooltip.TextColor;
            Lines.Clear();
            if (skill.SkillLevel > 0)
                Lines.Add(($"Level: {skill.SkillLevel}", color));
            if (SkillDatabase.GetSkillDefinition(skill.SkillId) is { } definition)
            {
                if (definition.ManaCost > 0)
                    Lines.Add(($"Mana: {definition.ManaCost}", color));
                if (definition.AbilityGaugeCost > 0)
                    Lines.Add(($"AG: {definition.AbilityGaugeCost}", color));
                if (definition.Damage > 0)
                    Lines.Add(($"Damage: {definition.Damage}", color));
                if (definition.Distance > 0)
                    Lines.Add(($"Range: {definition.Distance}", color));
            }

            if (!string.IsNullOrEmpty(key))
                Lines.Add(($"Key: {key}", color));

            return GfxSkillTooltip.Draw(spriteBatch, SkillDatabase.GetSkillName(skill.SkillId), Lines, avoid, above);
        }
    }
}
