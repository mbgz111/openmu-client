#nullable enable
using System;
using System.Collections.Generic;
using Client.Data.GFX;
using Client.Main.Content;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Game.Inventory;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Game.Buffs
{
    /// <summary>
    /// The game's own row of effects (Original interface): <c>BuffList</c> of <c>Data/Interface/GFx/BuffList</c>.
    /// Helpful effects stand in the <c>BuffIcon</c> frames to the left of the middle, harmful ones in the
    /// <c>deBuffIcon</c> frames to the right; the pictures are those of the status icon sheets.
    /// </summary>
    internal sealed class OriginalBuffList : GfxWindowControl
    {
        private const string MovieName = "BuffList";

        // Stage pixels of the file: the two lists start side by side and each tile takes 34.
        private const float BuffStart = 238f;
        private const float DebuffStart = 272f;
        private const float TilePitch = 34f;
        private const int BuffTiles = 8;
        private const int DebuffTiles = 3;
        private static readonly GfxRect IconBox = new(0f, 0f, 20f, 26f);
        private static readonly Color NameColor = new(255, 204, 102);
        private static readonly Color TextColor = new(230, 230, 230);

        private static bool? _available;

        private readonly Tile[] _buffs = new Tile[BuffTiles];
        private readonly Tile[] _debuffs = new Tile[DebuffTiles];
        private int _hiddenBuffs;
        private int _hiddenDebuffs;

        public OriginalBuffList()
            : base(MovieName, "BuffList", StageSize)
        {
            Solo = true;
            // The row lies over the world: only the tiles react to the pointer, the gaps let clicks through.
            Interactive = false;
            for (int i = 0; i < BuffTiles; i++)
                _buffs[i] = new Tile(this, AddButton("buff" + i, null, null));
            for (int i = 0; i < DebuffTiles; i++)
                _debuffs[i] = new Tile(this, AddButton("debuff" + i, null, null));
        }

        /// <summary>Size of the row in the file.</summary>
        public static Point StageSize => new(366, 36);

        /// <summary>The place between the two lists (stage pixels from the left edge).</summary>
        public const float Middle = 268f;

        /// <summary>True when the Original interface is active and the file is in the game data.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        /// <summary>Shows these effects; the caller gives them in the order they were applied.</summary>
        public void SetBuffs(IReadOnlyList<ActiveBuffState> buffs)
        {
            int helpful = 0, harmful = 0;
            foreach (ActiveBuffState buff in buffs)
            {
                if (BuffIconAtlas.IsDebuff(buff.EffectId))
                {
                    if (harmful < DebuffTiles)
                        _debuffs[harmful].Set(buff);
                    harmful++;
                }
                else
                {
                    if (helpful < BuffTiles)
                        _buffs[helpful].Set(buff);
                    helpful++;
                }
            }

            for (int i = helpful; i < BuffTiles; i++)
                _buffs[i].Set(null);
            for (int i = harmful; i < DebuffTiles; i++)
                _debuffs[i].Set(null);
            _hiddenBuffs = Math.Max(0, helpful - BuffTiles);
            _hiddenDebuffs = Math.Max(0, harmful - DebuffTiles);
        }

        protected override void OnLoaded()
        {
            if (Movie == null || Window == null)
                return;

            // Helpful effects grow to the left from the middle, harmful ones to the right.
            for (int i = 0; i < BuffTiles; i++)
                Movie.Attach(Window, "BuffIcon", "buff" + i, BuffStart - TilePitch * i, 0f);
            for (int i = 0; i < DebuffTiles; i++)
                Movie.Attach(Window, "deBuffIcon", "debuff" + i, DebuffStart + TilePitch * i, 0f);
        }

        protected override void OnBeforeDraw()
        {
            foreach (Tile tile in _buffs)
                tile.Prepare();
            foreach (Tile tile in _debuffs)
                tile.Prepare();

            // The small counter of each list tells how many effects did not fit in the row.
            ShowCounter("_BuffList", _hiddenBuffs);
            ShowCounter("_DeBuffList", _hiddenDebuffs);
        }

        private void ShowCounter(string list, int hidden)
        {
            if (Resolve(list + "._BuffBundleIcon") is not { } counter)
                return;
            counter.Visible = hidden > 0;
            if (counter.Find("tfTwoDigit") is { } twoDigit)
                twoDigit.Visible = false;
            if (counter.Find("textField") is { } field)
                field.Text = hidden.ToString();
        }

        public override void DrawAfter(GameTime gameTime)
        {
            base.DrawAfter(gameTime);
            if (!Visible || !Ready)
                return;

            Tile? hovered = null;
            foreach (Tile tile in _buffs)
                hovered ??= tile.Hovered ? tile : null;
            foreach (Tile tile in _debuffs)
                hovered ??= tile.Hovered ? tile : null;
            if (hovered?.Buff is not { } buff || GraphicsManager.Instance.Sprite is not { } spriteBatch)
                return;

            var lines = new List<(string Text, Color Color)>(3)
            {
                (string.IsNullOrEmpty(buff.Name) ? BuffManager.GetBuffName((BuffEffectId)buff.EffectId) : buff.Name, NameColor),
            };
            if (!string.IsNullOrWhiteSpace(buff.ValueText))
                lines.Add((buff.ValueText, TextColor));
            if (RemainingText(buff) is { } remaining)
                lines.Add((remaining, TextColor));

            using SpriteBatchScope? scope = PlayerShopUi.BeginUiBatch();
            // Below the tile, so that the box does not cover the rest of the row.
            Rectangle box = hovered.Bounds;
            GfxTooltip.Draw(spriteBatch, lines, box, new Point(box.X - 18, box.Bottom + 4 - 18));
        }

        /// <summary>Time left of an effect whose end is known; nothing for the others.</summary>
        private static string? RemainingText(ActiveBuffState buff)
        {
            if (buff.GetRemainingTime(DateTime.UtcNow) is not { } left || left <= TimeSpan.Zero)
                return null;
            if (left.TotalHours >= 1)
                return $"{(int)left.TotalHours}h {left.Minutes:00}m";
            return left.TotalSeconds < 60 ? $"{Math.Ceiling(left.TotalSeconds)}s" : $"{(int)left.TotalMinutes}m {left.Seconds:00}s";
        }

        /// <summary>One frame of the row and the effect it shows.</summary>
        private sealed class Tile
        {
            private readonly OriginalBuffList _owner;
            private readonly GfxWindowButton _button;
            private readonly Action<GfxDrawContext, GfxNode, GfxMatrix, float> _painter;
            private Texture2D? _texture;
            private Rectangle _source;

            public Tile(OriginalBuffList owner, GfxWindowButton button)
            {
                _owner = owner;
                _button = button;
                _button.Visible = false;
                _painter = Paint;
            }

            public ActiveBuffState? Buff { get; private set; }

            public bool Hovered => Buff != null && _button.Hovered;

            public Rectangle Bounds => _button.Bounds;

            public void Set(ActiveBuffState? buff)
            {
                if (!ReferenceEquals(Buff, buff))
                    _texture = null;
                Buff = buff;
                _button.Visible = buff != null;
            }

            /// <summary>The frame gets new parts when its state changes, so the picture is hung on it before every draw.</summary>
            public void Prepare()
            {
                if (Buff == null || _button.Node is not { } node)
                    return;

                if (_texture == null && BuffIconAtlas.TryResolve(Buff.EffectId, out BuffIconFrame frame))
                {
                    _texture = TextureLoader.Instance.GetTexture2D(frame.TexturePath);
                    _source = frame.SourceRectangle;
                }

                if (node.Find("_icon") is { } icon)
                    icon.Painter = _painter;
                // The two fields are the developers' own marks; the game does not show them.
                if (node.Find("_devText_Count") is { } count)
                    count.Visible = false;
                if (node.Find("_devText_Icon") is { } mark)
                    mark.Visible = false;
            }

            private void Paint(GfxDrawContext context, GfxNode node, GfxMatrix world, float alpha)
            {
                if (_texture != null)
                    context.DrawTexture(_texture, world, IconBox, _source, Color.White * alpha, straightAlpha: false);
            }
        }
    }
}
