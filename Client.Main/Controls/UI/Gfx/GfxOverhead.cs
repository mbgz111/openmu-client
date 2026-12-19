#nullable enable
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// What the game shows above the heads in the Original interface, from <c>Data/Interface/GFx/hudPlayerName</c>:
    /// names without a box, the health bar of a monster, the chat box and the tag of a personal store.
    /// Positions are window pixels; the pieces are drawn in virtual UI units like the rest of the interface.
    /// </summary>
    public static class GfxOverhead
    {
        private const string MovieName = "hudPlayerName";
        private const float Scale = GfxMovie.InterfaceScale;

        /// <summary>Text of the file is 12 high on its stage.</summary>
        public const float FontSize = 12f * Scale * 0.86f;

        // Sizes on the stage of the file.
        private const float BarWidth = 109f, BarHeight = 11f, BarFill = 25.75f;
        private const float BoxArtWidth = 158f, BoxArtHeight = 96f;
        private const float StoreWidth = 146f, StoreHeight = 80f;
        private const float ChatWidth = 218f;
        private const float ItemBoxWidth = 158f, ItemBoxHeight = 96f;
        // The name field of the plate is 120 wide from -59, so its middle is 1 right of the plate's origin.
        private const float NameFieldMiddle = 1f;
        private const int GensRanks = 14;
        private static readonly Color OwnNameColor = new(200, 255, 0);

        private static bool? _available;
        private static GfxMovie? _movie;
        private static Task<GfxMovie?>? _load;
        private static GfxNode? _monster, _monsterFill, _chat, _chatBox, _store, _storeBox, _life, _lifeFill, _item, _itemBox, _plate, _gensMark;
        private static readonly List<GfxNode> _pieces = new();

        /// <summary>True when the Original interface is active and the file is ready to draw.</summary>
        public static bool Ready
        {
            get
            {
                if (UiThemeManager.CurrentId != UiThemeId.Original || !(_available ??= GfxMovie.Exists(MovieName)))
                    return false;
                if (_monster != null)
                    return true;

                _load ??= GfxMovie.LoadAsync(MovieName);
                if (!_load.IsCompletedSuccessfully || _load.Result == null)
                    return false;

                _movie = _load.Result;
                GfxNode holder = _movie.Find("_container") ?? _movie.Root;
                foreach (GfxNode child in holder.Children)
                    child.Visible = false;

                _monster = _movie.Attach(holder, "MonsterInfoMC", "monster", 0f, 0f);
                _chat = _movie.Attach(holder, "mcHudChat", "chat", 0f, 0f);
                _store = _movie.Attach(holder, "PlayerStore", "store", 0f, 0f);
                if (_monster == null || _chat == null || _store == null)
                {
                    _monster = null;
                    _available = false;
                    return false;
                }

                foreach (string hidden in new[] { "_txName", "_attribute", "_txHP" })
                    if (_monster.Find(hidden) is { } node)
                        node.Visible = false;
                _monsterFill = _monster.Find("_hp.mcValue");
                // The bar alone, with its corner on the origin.
                if (_monster.Find("_hp") is { } bar)
                    bar.MoveTo(0f, 0f);

                if (_chat.Find("_txt") is { } chatText)
                    chatText.Visible = false;
                _chatBox = _chat.Find("_bg");

                foreach (string hidden in new[] { "tfStore", "tfID", "tfStoreTitle" })
                    if (_store.Find(hidden) is { } node)
                        node.Visible = false;
                _storeBox = _store.Find("_bg");

                // The life bar of a player, for the score boards (duel).
                _life = _movie.Attach(holder, "mcPlayerHP", "life", 0f, 0f);
                _lifeFill = _life?.Find("mcValue");

                // The box of the name of an item lying on the ground.
                _item = _movie.Attach(holder, "mcItemName", "item", 0f, 0f);
                _itemBox = _item?.Find("_bg");
                if (_item?.Find("_txt") is { } itemText)
                    itemText.Visible = false;

                // The name plate of a player: only its gens mark is drawn from it, the rest is written here.
                _plate = _movie.Attach(holder, "mcPlayerName", "plate", 0f, 0f);
                if (_plate?.Find("_info") is { } info)
                {
                    foreach (GfxNode child in _plate.Children)
                        child.Visible = ReferenceEquals(child, info);
                    foreach (GfxNode child in info.Children)
                        child.Visible = false;
                    _gensMark = info.Find("_GensMark");
                    if (_gensMark != null)
                        _gensMark.Visible = true;
                }

                _pieces.Add(_monster);
                if (_plate != null)
                    _pieces.Add(_plate);
                _pieces.Add(_chat);
                _pieces.Add(_store);
                if (_item != null)
                    _pieces.Add(_item);
                if (_life != null)
                    _pieces.Add(_life);
                return true;
            }
        }

        /// <summary>Window pixels to virtual UI units under the transform the interface is drawn with.</summary>
        public static Vector2 ToVirtual(Vector2 pixels)
        {
            Matrix transform = UiScaler.SpriteTransform;
            float scale = MathF.Abs(transform.M11) < 0.0001f ? 1f : transform.M11;
            return new Vector2((pixels.X - transform.Translation.X) / scale, (pixels.Y - transform.Translation.Y) / scale);
        }

        private static void Show(GfxNode piece)
        {
            foreach (GfxNode node in _pieces)
                node.Visible = ReferenceEquals(node, piece);
        }

        private static SpriteBatchScope TextScope(SpriteBatch spriteBatch) =>
            new(spriteBatch, SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, transform: UiScaler.SpriteTransform);

        /// <summary>Text with a dark edge all around, as the names above the heads have no box behind them.</summary>
        private static void Outlined(SpriteBatch spriteBatch, string text, Vector2 position, Color color, bool bold = false)
        {
            position = UiScaler.SnapToPixel(position);
            float pixel = UiScaler.InverseScale;
            Color edge = Color.Black * 0.85f;
            OrnateDraw.Text(spriteBatch, text, position + new Vector2(-pixel, 0f), FontSize, edge, 1f, bold, shadow: false);
            OrnateDraw.Text(spriteBatch, text, position + new Vector2(pixel, 0f), FontSize, edge, 1f, bold, shadow: false);
            OrnateDraw.Text(spriteBatch, text, position + new Vector2(0f, -pixel), FontSize, edge, 1f, bold, shadow: false);
            OrnateDraw.Text(spriteBatch, text, position + new Vector2(0f, pixel), FontSize, edge, 1f, bold, shadow: false);
            OrnateDraw.Text(spriteBatch, text, position, FontSize, color, 1f, bold, shadow: false);
        }

        /// <summary>
        /// Lines of a name, the last one just above <paramref name="anchor"/> (window pixels), each centred.
        /// Returns the top of the block in virtual units.
        /// </summary>
        public static float DrawName(SpriteBatch spriteBatch, Vector2 anchor, IReadOnlyList<(string Text, Color Color)> lines)
        {
            Vector2 at = ToVirtual(anchor);
            using SpriteBatchScope scope = TextScope(spriteBatch);
            float y = at.Y;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                Vector2 size = OrnateDraw.Measure(lines[i].Text, FontSize);
                y -= MathF.Ceiling(size.Y) + 1f;
                Outlined(spriteBatch, lines[i].Text, new Vector2(at.X - size.X / 2f, y), lines[i].Color);
            }

            return y;
        }

        /// <summary>Name of a monster and, when its health is known, the bar of the file under it.</summary>
        public static void DrawMonster(SpriteBatch spriteBatch, Vector2 anchor, string name, float? health)
        {
            if (!Ready)
                return;

            Vector2 at = ToVirtual(anchor);
            float nameBottom = at.Y;
            if (health is float fraction)
            {
                float width = BarWidth * Scale, height = BarHeight * Scale;
                var corner = UiScaler.SnapToPixel(new Vector2(at.X - width / 2f, at.Y - height));
                Show(_monster!);
                _monsterFill?.SetScale(BarFill * Math.Clamp(fraction, 0f, 1f), 1f);
                if (_monsterFill != null)
                    _monsterFill.Visible = fraction > 0.001f;
                _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, corner.X, corner.Y));
                nameBottom = corner.Y - 1f;
            }

            using SpriteBatchScope scope = TextScope(spriteBatch);
            Vector2 size = OrnateDraw.Measure(name, FontSize);
            Outlined(spriteBatch, name, new Vector2(at.X - size.X / 2f, nameBottom - MathF.Ceiling(size.Y)), Color.White);
        }

        /// <summary>
        /// The name of an item on the ground in the box of the file, its bottom centre on
        /// <paramref name="anchor"/> (window pixels). False when the file has no such box.
        /// </summary>
        public static bool DrawItem(SpriteBatch spriteBatch, Vector2 anchor, string name, Color color)
        {
            if (!Ready || _item == null || _itemBox == null || string.IsNullOrEmpty(name))
                return false;

            Vector2 at = ToVirtual(anchor);
            Vector2 size = OrnateDraw.Measure(name, FontSize);
            float width = MathF.Ceiling(size.X) + 12f, height = MathF.Ceiling(size.Y) + 6f;
            var corner = UiScaler.SnapToPixel(new Vector2(at.X - width / 2f, at.Y - height));
            Show(_item);
            _itemBox.Matrix = new GfxMatrix(width / Scale / ItemBoxWidth, 0f, 0f, height / Scale / ItemBoxHeight, 0f, 0f);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, corner.X, corner.Y));

            using SpriteBatchScope scope = TextScope(spriteBatch);
            OrnateDraw.Text(spriteBatch, name, UiScaler.SnapToPixel(new Vector2(at.X - size.X / 2f, corner.Y + 3f)), FontSize, color, 1f);
            return true;
        }

        /// <summary>
        /// Name (with the guild line above it, if any) and life bar of the own character, the bar just above
        /// <paramref name="anchor"/> (window pixels).
        /// </summary>
        public static void DrawPlayer(SpriteBatch spriteBatch, Vector2 anchor, string? guildLine, string name, float health, int gensMark = -1)
        {
            if (!Ready)
                return;

            Vector2 at = ToVirtual(anchor);
            Vector2 bar = LifeBarSize;
            float bottom = at.Y;
            if (DrawLifeBar(spriteBatch, new Vector2(at.X - bar.X / 2f, at.Y - bar.Y), health))
                bottom = at.Y - bar.Y - 1f;
            DrawGensMark(spriteBatch, new Vector2(at.X, bottom + 1f), gensMark);

            using SpriteBatchScope scope = TextScope(spriteBatch);
            Vector2 size = OrnateDraw.Measure(name, FontSize);
            float y = bottom - MathF.Ceiling(size.Y);
            Outlined(spriteBatch, name, new Vector2(at.X - size.X / 2f, y), OwnNameColor);
            if (!string.IsNullOrEmpty(guildLine))
            {
                Vector2 guildSize = OrnateDraw.Measure(guildLine, FontSize);
                Outlined(spriteBatch, guildLine, new Vector2(at.X - guildSize.X / 2f, y - MathF.Ceiling(guildSize.Y) - 1f), OwnNameColor);
            }
        }

        /// <summary>
        /// Frame of the gens mark of the file for a gens (1 Duprian, 2 Vanert) and a rank (1 = the highest of the
        /// fourteen); -1 when there is no mark to show.
        /// </summary>
        public static int GensMarkFrame(int gens, uint rank)
        {
            if (gens is not (1 or 2) || rank is < 1 or > GensRanks)
                return -1;
            return (gens == 1 ? 0 : GensRanks) + (int)rank - 1;
        }

        /// <summary>
        /// The gens mark of the file left of a name, where the name plate of the file has it:
        /// <paramref name="origin"/> (virtual units) is the middle of the name at the line under it.
        /// </summary>
        public static void DrawGensMark(SpriteBatch spriteBatch, Vector2 origin, int frame, float alpha = 1f)
        {
            if (frame < 0 || !Ready || _plate == null || _gensMark == null)
                return;

            origin = UiScaler.SnapToPixel(origin);
            Show(_plate);
            _gensMark.GotoFrame(frame);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, origin.X - NameFieldMiddle * Scale, origin.Y), alpha);
        }

        /// <summary>Size of the life bar of <see cref="DrawLifeBar"/> in virtual units.</summary>
        public static Vector2 LifeBarSize => new(BarWidth * Scale, BarHeight * Scale);

        /// <summary>
        /// The life bar of a player of the file, its corner on <paramref name="corner"/> (virtual units). False when
        /// the file has no such bar.
        /// </summary>
        public static bool DrawLifeBar(SpriteBatch spriteBatch, Vector2 corner, float fraction, float alpha = 1f)
        {
            if (!Ready || _life == null)
                return false;

            corner = UiScaler.SnapToPixel(corner);
            Show(_life);
            _lifeFill?.SetScale(BarFill * Math.Clamp(fraction, 0f, 1f), 1f);
            if (_lifeFill != null)
                _lifeFill.Visible = fraction > 0.001f;
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, corner.X, corner.Y), alpha);
            return true;
        }

        /// <summary>
        /// The chat box of the file around lines of text, its tip on <paramref name="anchor"/> (virtual units).
        /// </summary>
        public static void DrawChat(SpriteBatch spriteBatch, Vector2 anchor, IReadOnlyList<string> lines, float alpha = 1f)
        {
            if (!Ready || lines.Count == 0)
                return;

            const float padX = 10f * Scale, padY = 6f * Scale;
            float textWidth = 0f, lineHeight = MathF.Ceiling(OrnateDraw.Measure("Ag", FontSize).Y) + 1f;
            foreach (string line in lines)
                textWidth = MathF.Max(textWidth, OrnateDraw.Measure(line, FontSize).X);

            float width = MathF.Ceiling(textWidth) + padX * 2f, height = lineHeight * lines.Count + padY * 2f;
            // The tip of the file is 10 high and ends on the origin.
            var corner = UiScaler.SnapToPixel(new Vector2(anchor.X - width / 2f, anchor.Y - 9f * Scale - height));

            Show(_chat!);
            if (_chatBox != null)
                _chatBox.Matrix = new GfxMatrix(width / Scale / BoxArtWidth, 0f, 0f, height / Scale / BoxArtHeight,
                    -width / Scale / 2f, -9f - height / Scale);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, anchor.X, corner.Y + height + 9f * Scale), alpha);

            using SpriteBatchScope scope = TextScope(spriteBatch);
            float y = corner.Y + padY;
            foreach (string line in lines)
            {
                Vector2 size = OrnateDraw.Measure(line, FontSize);
                OrnateDraw.Text(spriteBatch, line, UiScaler.SnapToPixel(new Vector2(anchor.X - size.X / 2f, y)), FontSize, Color.White * alpha, 1f);
                y += lineHeight;
            }
        }

        /// <summary>Widest text a chat box of the file takes on a line, in virtual units.</summary>
        public static float ChatTextWidth => ChatWidth * Scale;

        /// <summary>
        /// The store tag of the file: "store" and the seller on the first line, the name of the store below.
        /// Its bottom centre is <paramref name="anchor"/> (window pixels). Returns false when it cannot be drawn.
        /// </summary>
        public static bool DrawStore(SpriteBatch spriteBatch, Vector2 anchor, string label, string owner, string title)
        {
            if (!Ready)
                return false;

            Vector2 at = ToVirtual(anchor);
            const float height = 58f;
            float width = StoreWidth * Scale;
            float titleWidth = OrnateDraw.Measure(title, FontSize).X + 26f * Scale;
            float firstWidth = OrnateDraw.Measure(label + "  " + owner, FontSize).X + 26f * Scale;
            width = MathF.Max(width, MathF.Max(titleWidth, firstWidth));

            var corner = UiScaler.SnapToPixel(new Vector2(at.X - width / 2f, at.Y - height * Scale));
            Show(_store!);
            if (_storeBox != null)
                _storeBox.Matrix = new GfxMatrix(width / Scale / StoreWidth, 0f, 0f, height / StoreHeight, 0f, 0f);
            _movie!.Draw(spriteBatch, new GfxMatrix(Scale, 0f, 0f, Scale, corner.X, corner.Y));

            using SpriteBatchScope scope = TextScope(spriteBatch);
            float x = corner.X + 13f * Scale, y = corner.Y + 12f * Scale;
            OrnateDraw.Text(spriteBatch, label, new Vector2(x, y), FontSize, new Color(255, 138, 0), 1f);
            float labelWidth = MathF.Max(46f * Scale, OrnateDraw.Measure(label + "  ", FontSize).X);
            OrnateDraw.Text(spriteBatch, owner, new Vector2(x + labelWidth, y), FontSize, new Color(255, 255, 0), 1f);
            OrnateDraw.Text(spriteBatch, title, new Vector2(x, y + 19f * Scale), FontSize, Color.White, 1f);
            return true;
        }
    }
}
