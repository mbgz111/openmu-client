#nullable enable
using System;
using System.Text;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// Draws the nodes of a <see cref="GfxMovie"/> with the UI sprite batch. The atlases of the game store plain
    /// (not premultiplied) alpha while fonts and the client's own textures are premultiplied, so the batch is
    /// switched between the two blend modes as needed.
    /// </summary>
    public sealed class GfxDrawContext : IDisposable
    {
        /// <summary>
        /// Plain-alpha colour blending that leaves the alpha of the target intact (opaque stays opaque), unlike
        /// <see cref="BlendState.NonPremultiplied"/>, which would punch translucent holes into a render target.
        /// </summary>
        private static readonly BlendState StraightAlpha = new()
        {
            Name = "Gfx.StraightAlpha",
            ColorSourceBlend = Blend.SourceAlpha,
            ColorDestinationBlend = Blend.InverseSourceAlpha,
            AlphaSourceBlend = Blend.One,
            AlphaDestinationBlend = Blend.InverseSourceAlpha
        };

        private readonly GfxMovie _movie;
        private SpriteBatchScope? _scope;
        private bool _premultiplied;

        internal GfxDrawContext(GfxMovie movie, SpriteBatch spriteBatch)
        {
            _movie = movie;
            SpriteBatch = spriteBatch;
        }

        public SpriteBatch SpriteBatch { get; }

        /// <summary>Opens the batch for the client's own (premultiplied) textures and fonts.</summary>
        public void UsePremultiplied() => Use(true);

        /// <summary>Opens the batch for the atlases of the game data (plain alpha).</summary>
        public void UseStraightAlpha() => Use(false);

        private void Use(bool premultiplied)
        {
            if (_scope.HasValue && _premultiplied == premultiplied)
                return;
            _scope?.Dispose();
            _premultiplied = premultiplied;
            _scope = new SpriteBatchScope(
                SpriteBatch,
                SpriteSortMode.Deferred,
                premultiplied ? BlendState.AlphaBlend : StraightAlpha,
                SamplerState.LinearClamp,
                transform: UiScaler.SpriteTransform);
        }

        public void Dispose()
        {
            _scope?.Dispose();
            _scope = null;
        }

        /// <summary>
        /// Draws a texture into a box given in the coordinates of a node (for painters). <paramref name="source"/>
        /// null draws the whole texture; <paramref name="straightAlpha"/> is true for atlases of the game data.
        /// </summary>
        public void DrawTexture(Texture2D? texture, in GfxMatrix world, in GfxRect box, Rectangle? source, Color color, bool straightAlpha)
        {
            if (texture == null)
                return;
            (float x0, float y0) = world.Apply(box.Left, box.Top);
            (float x1, float y1) = world.Apply(box.Right, box.Bottom);
            RectangleF dest = RectangleF.FromCorners(x0, y0, x1, y1);
            Rectangle src = source ?? new Rectangle(0, 0, texture.Width, texture.Height);
            if (dest.Width <= 0f || dest.Height <= 0f || src.Width <= 0 || src.Height <= 0)
                return;
            Use(!straightAlpha);
            SpriteBatch.Draw(texture, new Vector2(dest.X, dest.Y), src, color, 0f, Vector2.Zero,
                new Vector2(dest.Width / src.Width, dest.Height / src.Height), SpriteEffects.None, 0f);
        }

        /// <summary>Fills a box given in the coordinates of a node with a colour (premultiplied).</summary>
        public void FillBox(in GfxMatrix world, in GfxRect box, Color color)
        {
            (float x0, float y0) = world.Apply(box.Left, box.Top);
            (float x1, float y1) = world.Apply(box.Right, box.Bottom);
            RectangleF dest = RectangleF.FromCorners(x0, y0, x1, y1);
            if (dest.Width <= 0f || dest.Height <= 0f)
                return;
            UsePremultiplied();
            SpriteBatch.Draw(GraphicsManager.Instance.Pixel, new Vector2(dest.X, dest.Y), null, color, 0f, Vector2.Zero,
                new Vector2(dest.Width, dest.Height), SpriteEffects.None, 0f);
        }

        /// <summary>Box of a node's coordinates on screen (virtual UI units).</summary>
        public static Rectangle ScreenBox(in GfxMatrix world, in GfxRect box)
        {
            (float x0, float y0) = world.Apply(box.Left, box.Top);
            (float x1, float y1) = world.Apply(box.Right, box.Bottom);
            return RectangleF.FromCorners(x0, y0, x1, y1).ToRectangle();
        }

        internal void DrawNode(GfxNode node, in GfxMatrix world, float alpha, RectangleF? clip)
        {
            if (node.Clip is { } local)
            {
                (float x0, float y0) = world.Apply(local.Left, local.Top);
                (float x1, float y1) = world.Apply(local.Right, local.Bottom);
                RectangleF own = RectangleF.FromCorners(x0, y0, x1, y1);
                clip = clip.HasValue ? clip.Value.Intersect(own) : own;
            }

            switch (node.Character)
            {
                case GfxShape shape:
                    DrawShape(shape, world, alpha, node.Tint, clip);
                    break;

                case GfxEditText text:
                    DrawText(text, node, world, alpha, clip);
                    break;
            }

            // A mask covers the siblings above it up to its clip depth.
            RectangleF? mask = null;
            int maskUntil = -1;
            foreach (GfxNode child in node.Children)
            {
                if (child.ClipDepth >= 0)
                {
                    GfxMatrix maskWorld = GfxMatrix.Multiply(world, child.Matrix);
                    if (child.TryGetLocalBounds(out GfxRect box))
                    {
                        (float x0, float y0) = maskWorld.Apply(box.Left, box.Top);
                        (float x1, float y1) = maskWorld.Apply(box.Right, box.Bottom);
                        mask = RectangleF.FromCorners(x0, y0, x1, y1);
                        maskUntil = child.ClipDepth;
                    }

                    continue;
                }

                if (!child.Visible)
                    continue;
                float childAlpha = alpha * child.Alpha * child.TimelineAlpha;
                if (childAlpha <= 0.004f)
                    continue;

                RectangleF? childClip = clip;
                if (mask.HasValue && child.Depth <= maskUntil)
                    childClip = clip.HasValue ? clip.Value.Intersect(mask.Value) : mask;
                if (childClip is { Width: <= 0f } or { Height: <= 0f })
                    continue;

                DrawNode(child, GfxMatrix.Multiply(world, child.Matrix), childAlpha, childClip);
            }

            node.Painter?.Invoke(this, node, world, alpha);
        }

        private void DrawShape(GfxShape shape, in GfxMatrix world, float alpha, Color tint, RectangleF? clip)
        {
            foreach (GfxFill fill in shape.Fills)
            {
                switch (fill.Kind)
                {
                    case GfxFillKind.Bitmap:
                        DrawBitmapFill(fill, world, alpha, tint, clip);
                        break;

                    default:
                        if (fill.A == 0 || _movie.HideSolidFills)
                            break;
                        (float x0, float y0) = world.Apply(fill.Box.Left, fill.Box.Top);
                        (float x1, float y1) = world.Apply(fill.Box.Right, fill.Box.Bottom);
                        RectangleF dest = RectangleF.FromCorners(x0, y0, x1, y1);
                        if (clip.HasValue)
                            dest = dest.Intersect(clip.Value);
                        if (dest.Width <= 0f || dest.Height <= 0f)
                            break;
                        UseStraightAlpha();
                        SpriteBatch.Draw(GraphicsManager.Instance.Pixel, new Vector2(dest.X, dest.Y), null,
                            new Color(fill.R, fill.G, fill.B, (byte)(fill.A * alpha)), 0f, Vector2.Zero,
                            new Vector2(dest.Width, dest.Height), SpriteEffects.None, 0f);
                        break;
                }
            }
        }

        private void DrawBitmapFill(GfxFill fill, in GfxMatrix world, float alpha, Color tint, RectangleF? clip)
        {
            if (!_movie.TryGetBitmap(fill.BitmapId, out Texture2D? texture, out RectangleF source, out Vector2 size) || texture == null)
                return;

            GfxMatrix fm = fill.Matrix;
            if (MathF.Abs(fm.A) < 1e-6f || MathF.Abs(fm.D) < 1e-6f || !fm.IsAxisAligned || !world.IsAxisAligned)
            {
                DrawRotatedFill(fill, world, alpha, tint, texture, source, size);
                return;
            }

            // The box of the shape in bitmap pixels.
            float u0 = (fill.Box.Left - fm.Tx) / fm.A, u1 = (fill.Box.Right - fm.Tx) / fm.A;
            float v0 = (fill.Box.Top - fm.Ty) / fm.D, v1 = (fill.Box.Bottom - fm.Ty) / fm.D;
            if (u0 > u1)
                (u0, u1) = (u1, u0);
            if (v0 > v1)
                (v0, v1) = (v1, v0);

            GfxMatrix full = GfxMatrix.Multiply(world, fm);
            var color = new Color(tint.R, tint.G, tint.B, (byte)(255f * alpha));
            UseStraightAlpha();

            if (!fill.Repeats)
            {
                DrawPiece(texture, source, size, full, MathF.Max(u0, 0f), MathF.Max(v0, 0f), MathF.Min(u1, size.X), MathF.Min(v1, size.Y), 0f, 0f, color, clip);
                return;
            }

            int kx0 = (int)MathF.Floor(u0 / size.X + 1e-4f), kx1 = (int)MathF.Ceiling(u1 / size.X - 1e-4f);
            int ky0 = (int)MathF.Floor(v0 / size.Y + 1e-4f), ky1 = (int)MathF.Ceiling(v1 / size.Y - 1e-4f);
            if ((long)(kx1 - kx0) * (ky1 - ky0) > 4096)
                return;
            for (int ky = ky0; ky < ky1; ky++)
            {
                for (int kx = kx0; kx < kx1; kx++)
                {
                    float ox = kx * size.X, oy = ky * size.Y;
                    DrawPiece(texture, source, size, full, MathF.Max(u0, ox), MathF.Max(v0, oy),
                        MathF.Min(u1, ox + size.X), MathF.Min(v1, oy + size.Y), ox, oy, color, clip);
                }
            }
        }

        /// <summary>
        /// Draws the part [u0,u1]x[v0,v1] of a bitmap (bitmap pixels; <paramref name="ox"/>/<paramref name="oy"/> is
        /// the origin of the tile it belongs to) through <paramref name="full"/>, cut by <paramref name="clip"/>.
        /// </summary>
        private void DrawPiece(Texture2D texture, in RectangleF source, Vector2 size, in GfxMatrix full,
            float u0, float v0, float u1, float v1, float ox, float oy, Color color, RectangleF? clip)
        {
            if (u1 - u0 <= 0.001f || v1 - v0 <= 0.001f)
                return;

            (float dx0, float dy0) = full.Apply(u0, v0);
            (float dx1, float dy1) = full.Apply(u1, v1);
            bool flipX = dx1 < dx0, flipY = dy1 < dy0;
            RectangleF dest = RectangleF.FromCorners(dx0, dy0, dx1, dy1);
            if (dest.Width <= 0.01f || dest.Height <= 0.01f)
                return;

            // Bitmap pixels of the left/top and right/bottom screen edges.
            float su0 = flipX ? u1 : u0, su1 = flipX ? u0 : u1;
            float sv0 = flipY ? v1 : v0, sv1 = flipY ? v0 : v1;
            if (clip.HasValue)
            {
                RectangleF cut = dest.Intersect(clip.Value);
                if (cut.Width <= 0.01f || cut.Height <= 0.01f)
                    return;
                float ul = su0 + (su1 - su0) * (cut.X - dest.X) / dest.Width;
                float ur = su0 + (su1 - su0) * (cut.Right - dest.X) / dest.Width;
                float vt = sv0 + (sv1 - sv0) * (cut.Y - dest.Y) / dest.Height;
                float vb = sv0 + (sv1 - sv0) * (cut.Bottom - dest.Y) / dest.Height;
                su0 = ul; su1 = ur; sv0 = vt; sv1 = vb;
                dest = cut;
            }

            float fx = source.Width / size.X, fy = source.Height / size.Y;
            float sl = source.X + (MathF.Min(su0, su1) - ox) * fx, sr = source.X + (MathF.Max(su0, su1) - ox) * fx;
            float st = source.Y + (MathF.Min(sv0, sv1) - oy) * fy, sb = source.Y + (MathF.Max(sv0, sv1) - oy) * fy;
            int left = (int)MathF.Round(sl), top = (int)MathF.Round(st);
            int width = Math.Max(1, (int)MathF.Round(sr) - left), height = Math.Max(1, (int)MathF.Round(sb) - top);
            var src = new Rectangle(left, top, width, height);

            SpriteEffects effects = (flipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None) |
                                    (flipY ? SpriteEffects.FlipVertically : SpriteEffects.None);
            SpriteBatch.Draw(texture, new Vector2(dest.X, dest.Y), src, color, 0f, Vector2.Zero,
                new Vector2(dest.Width / width, dest.Height / height), effects, 0f);
        }

        private void DrawRotatedFill(GfxFill fill, in GfxMatrix world, float alpha, Color tint, Texture2D texture, in RectangleF source, Vector2 size)
        {
            GfxMatrix full = GfxMatrix.Multiply(world, fill.Matrix);
            float scaleX = MathF.Sqrt(full.A * full.A + full.B * full.B), scaleY = MathF.Sqrt(full.C * full.C + full.D * full.D);
            if (scaleX < 1e-5f || scaleY < 1e-5f)
                return;
            float rotation = MathF.Atan2(full.B, full.A);
            // A mirrored bitmap has a negative determinant.
            bool mirrored = full.A * full.D - full.B * full.C < 0f;
            float fx = source.Width / size.X, fy = source.Height / size.Y;
            UseStraightAlpha();
            SpriteBatch.Draw(texture, new Vector2(full.Tx, full.Ty), source.ToRectangle(),
                new Color(tint.R, tint.G, tint.B, (byte)(255f * alpha)), rotation, Vector2.Zero,
                new Vector2(scaleX / fx, (mirrored ? -scaleY : scaleY) / fy), SpriteEffects.None, 0f);
        }

        private void DrawText(GfxEditText field, GfxNode node, in GfxMatrix world, float alpha, RectangleF? clip)
        {
            string? text = node.Text;
            if (string.IsNullOrEmpty(text))
                return;

            float scale = MathF.Abs(world.D);
            // The height of a text field is the font size in pixels; the UI fonts are sized in points of the same grid.
            float size = field.Height * scale * 0.86f;
            SpriteFont? font = GraphicsManager.GetUiFont(size, out float fontScale);
            if (font == null)
                return;

            (float x0, float y0) = world.Apply(field.Bounds.Left + 2f + field.LeftMargin, field.Bounds.Top + 2f);
            (float x1, float y1) = world.Apply(field.Bounds.Right - 2f - field.RightMargin, field.Bounds.Bottom - 2f);
            if (clip.HasValue && (y1 < clip.Value.Y || y0 > clip.Value.Bottom || x1 < clip.Value.X || x0 > clip.Value.Right))
                return;

            Color color = node.TextColor ?? new Color(field.R, field.G, field.B);
            float lineHeight = (field.Height + field.Leading) * scale + 2f * scale;
            float y = y0;
            UsePremultiplied();
            foreach (string line in Lines(text, field, font, fontScale, x1 - x0))
            {
                Vector2 measured = font.MeasureString(line) * fontScale;
                float x = field.Align switch
                {
                    1 => x1 - measured.X,
                    2 => (x0 + x1 - measured.X) * 0.5f,
                    _ => x0
                };
                Vector2 position = UiScaler.SnapToPixel(new Vector2(x, y));
                float pixel = UiScaler.InverseScale;
                SpriteBatch.DrawString(font, line, position + new Vector2(pixel, pixel), Color.Black * (0.8f * alpha), 0f, Vector2.Zero, fontScale, SpriteEffects.None, 0f);
                SpriteBatch.DrawString(font, line, position, color * alpha, 0f, Vector2.Zero, fontScale, SpriteEffects.None, 0f);
                y += lineHeight;
                if (!field.Multiline)
                    break;
            }
        }

        private static readonly char[] LineBreaks = { '\n' };

        private static string[] Lines(string text, GfxEditText field, SpriteFont font, float fontScale, float width)
        {
            if (!field.Multiline)
                return new[] { text };
            string[] lines = text.Replace("\r", string.Empty).Split(LineBreaks);
            if (!field.WordWrap || width <= 0f)
                return lines;

            var wrapped = new System.Collections.Generic.List<string>();
            var current = new StringBuilder();
            foreach (string line in lines)
            {
                current.Clear();
                foreach (string word in line.Split(' '))
                {
                    string candidate = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && font.MeasureString(candidate).X * fontScale > width)
                    {
                        wrapped.Add(current.ToString());
                        current.Clear();
                        current.Append(word);
                    }
                    else
                    {
                        current.Clear();
                        current.Append(candidate);
                    }
                }

                wrapped.Add(current.ToString());
            }

            return wrapped.ToArray();
        }
    }
}
