#nullable enable
using System;
using System.Collections.Generic;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Skills
{
    /// <summary>
    /// The list of the character's skills that opens above the bar (Original interface). The bar file has no
    /// window for it: the list is made of the same skill tiles as the bar (<c>SkillHotKey</c> of
    /// <c>Data/Interface/GFx/main</c>), with the tile's own mark around the skill under the pointer.
    /// </summary>
    internal sealed class OriginalSkillList : GfxWindowControl
    {
        private const string MovieName = "main";
        public const int MaxColumns = 8;
        private const int MaxTiles = 64;

        // Stage pixels: a tile is one skill icon (26x36) and the mark around it reaches 5 further out.
        private const float Edge = 6f;
        private const float PitchX = 32f;
        private const float PitchY = 42f;
        private static readonly GfxRect IconBox = new(0f, 0f, SkillIconAtlas.IconWidth, SkillIconAtlas.IconHeight);
        private static readonly GfxRect BackBox = new(-1f, -1f, SkillIconAtlas.IconWidth + 1f, SkillIconAtlas.IconHeight + 1f);
        private static readonly Color BackColor = new(0, 0, 0, 190);
        private static readonly string[] UnusedParts = { "_mcIconDisabled", "_mcDelay", "_damageType", "_stamp" };

        private static bool? _available;

        private readonly GfxWindowButton[] _tiles = new GfxWindowButton[MaxTiles];
        private readonly Action<GfxDrawContext, GfxNode, GfxMatrix, float>[] _painters = new Action<GfxDrawContext, GfxNode, GfxMatrix, float>[MaxTiles];
        private readonly List<SkillEntryState> _skills = new();
        private int _columns = 1;

        public OriginalSkillList()
            : base(MovieName, "mc.mcSkillHotKey", new Point(64, 64))
        {
            Solo = true;
            Hide("_page1");
            Hide("_page2");
            Hide("_selectSlot");
            for (int i = 0; i < MaxTiles; i++)
            {
                int index = i;
                _tiles[i] = AddButton("skill" + i, null, null);
                _tiles[i].Visible = false;
                _painters[i] = (context, _, world, alpha) => Paint(context, world, alpha, index);
            }
        }

        /// <summary>True when the Original interface is active and the bar file is in the game data.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>The skill the character uses now; its tile keeps the mark.</summary>
        public ushort? Current { get; set; }

        /// <summary>Index of the skill under the pointer, -1 when there is none.</summary>
        public int HoveredIndex
        {
            get
            {
                for (int i = 0; i < _skills.Count && i < MaxTiles; i++)
                {
                    if (_tiles[i].Hovered)
                        return i;
                }

                return -1;
            }
        }


        /// <summary>Shows these skills and returns the size of the list in stage pixels.</summary>
        public Point SetSkills(IReadOnlyList<SkillEntryState> skills)
        {
            _skills.Clear();
            for (int i = 0; i < skills.Count && i < MaxTiles; i++)
                _skills.Add(skills[i]);

            _columns = Math.Clamp(_skills.Count, 1, MaxColumns);
            int rows = Math.Max(1, (_skills.Count + _columns - 1) / _columns);
            for (int i = 0; i < MaxTiles; i++)
                _tiles[i].Visible = i < _skills.Count;

            var size = new Point(
                (int)MathF.Ceiling(Edge * 2f + (_columns - 1) * PitchX + SkillIconAtlas.IconWidth * 1.3f),
                (int)MathF.Ceiling(Edge * 2f + (rows - 1) * PitchY + SkillIconAtlas.IconHeight * 1.29f));
            ControlSize = ViewSize = size;
            Arrange();
            return size;
        }

        protected override void OnLoaded()
        {
            if (Movie == null || Window == null)
                return;
            for (int i = 0; i < MaxTiles; i++)
                Movie.Attach(Window, "SkillHotKey", "skill" + i, 0f, 0f);
            Arrange();
        }

        private void Arrange()
        {
            if (Window == null)
                return;
            for (int i = 0; i < MaxTiles; i++)
                Window.Find("skill" + i)?.MoveTo(Edge + i % _columns * PitchX, Edge + i / _columns * PitchY);
        }

        protected override void OnBeforeDraw()
        {
            for (int i = 0; i < _skills.Count; i++)
            {
                if (_tiles[i].Node is not { } node)
                    continue;
                foreach (string part in UnusedParts)
                {
                    if (node.Find(part) is { } unused)
                        unused.Visible = false;
                }

                if (node.Find("_select") is { } mark)
                    mark.Visible = _tiles[i].Hovered || _skills[i].SkillId == Current;
                if (node.Find("_mcIcon") is { } icon)
                    icon.Painter = _painters[i];
            }
        }

        private void Paint(GfxDrawContext context, in GfxMatrix world, float alpha, int index)
        {
            if (index >= _skills.Count)
                return;

            // The tiles of the bar lie in the wells of its art; here a dark box takes their place.
            context.FillBox(world, BackBox, BackColor * alpha);

            ushort skillId = _skills[index].SkillId;
            var definition = SkillDatabase.GetSkillDefinition(skillId);
            if (!SkillIconAtlas.TryResolve(skillId, definition, out var frame))
                return;

            bool unusable = !SkillManager.MeetsDemandConditions(skillId);
            Texture2D? texture = SkillIconRenderer.GetIconTexture(frame.TexturePath, unusable, out Color tint);
            if (texture != null)
                context.DrawTexture(texture, world, IconBox, frame.SourceRectangle, tint * alpha, straightAlpha: false);
        }
    }
}
