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

        /// <summary>
        /// Draws a texture turned around <paramref name="origin"/> (texture pixels), which lands on
        /// <paramref name="position"/> (virtual UI units); the stage itself only places things upright.
        /// </summary>
        public void DrawRotated(Texture2D? texture, Vector2 position, Rectangle? source, Color color, float rotation,
            Vector2 origin, float scale, bool straightAlpha)
        {
            if (texture == null || scale <= 0f)
                return;
            Use(!straightAlpha);
            SpriteBatch.Draw(texture, position, source, color, rotation, origin, scale, SpriteEffects.None, 0f);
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

            // A sprite with a scaling grid keeps the corners and edges of its art when it is stretched.
            bool sliced = TryGetNineSlice(node, world, out NineSlice slice, out GfxMatrix unscaled);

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

                if (sliced && child.Character is GfxShape slicedShape && child.Matrix.IsAxisAligned)
                {
                    DrawSlicedShape(slicedShape, child.Matrix, unscaled, slice, childAlpha, child.Tint, childClip);
                    continue;
                }

                DrawNode(child, GfxMatrix.Multiply(world, child.Matrix), childAlpha, childClip);
            }

            node.Painter?.Invoke(this, node, world, alpha);
        }

        /// <summary>
        /// The scaling grid of a stretched sprite: positions left of / above the grid keep their distance to the
        /// near edge of the art, positions right of / below it their distance to the far edge, the middle takes the rest.
        /// </summary>
        private readonly struct NineSlice
        {
            private readonly GfxRect _bounds, _grid;
            private readonly float _scaleX, _scaleY;

            public NineSlice(in GfxRect bounds, in GfxRect grid, float scaleX, float scaleY)
            {
                _bounds = bounds;
                _grid = grid;
                _scaleX = scaleX;
                _scaleY = scaleY;
            }

            public float GridLeft => _grid.Left;
            public float GridRight => _grid.Right;
            public float GridTop => _grid.Top;
            public float GridBottom => _grid.Bottom;

            public float MapX(float x) => Map(x, _bounds.Left, _bounds.Right, _grid.Left, _grid.Right, _scaleX);
            public float MapY(float y) => Map(y, _bounds.Top, _bounds.Bottom, _grid.Top, _grid.Bottom, _scaleY);

            private static float Map(float value, float low, float high, float gridLow, float gridHigh, float scale)
            {
                float start = low * scale, end = high * scale;
                float innerStart = start + (gridLow - low), innerEnd = end - (high - gridHigh);
                if (innerEnd <= innerStart || gridHigh <= gridLow)
                    return value * scale; // too small for its borders: plain stretch
                if (value <= gridLow)
                    return start + (value - low);
                if (value >= gridHigh)
                    return end - (high - value);
                return innerStart + (value - gridLow) * (innerEnd - innerStart) / (gridHigh - gridLow);
            }
        }

        private bool TryGetNineSlice(GfxNode node, in GfxMatrix world, out NineSlice slice, out GfxMatrix unscaled)
        {
            slice = default;
            unscaled = default;
            if (node.Character is not GfxSprite sprite)
                return false;
            GfxRect grid;
            if (node.ScalingGrid is { } ownGrid)
                grid = ownGrid;
            else if (!_movie.File.ScalingGrids.TryGetValue(sprite.Id, out grid))
                return false;

            GfxMatrix own = node.Matrix;
            if (!own.IsAxisAligned || !world.IsAxisAligned || own.A <= 0.01f || own.D <= 0.01f)
                return false;
            if (MathF.Abs(own.A - 1f) < 0.002f && MathF.Abs(own.D - 1f) < 0.002f)
                return false;

            // The art the grid refers to: the shapes placed directly in the sprite.
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (GfxNode child in node.Children)
            {
                if (child.Character is not GfxShape shape || !child.Matrix.IsAxisAligned)
                    continue;
                (float x0, float y0) = child.Matrix.Apply(shape.Bounds.Left, shape.Bounds.Top);
                (float x1, float y1) = child.Matrix.Apply(shape.Bounds.Right, shape.Bounds.Bottom);
                left = MathF.Min(left, MathF.Min(x0, x1));
                right = MathF.Max(right, MathF.Max(x0, x1));
                top = MathF.Min(top, MathF.Min(y0, y1));
                bottom = MathF.Max(bottom, MathF.Max(y0, y1));
            }

            if (right <= left || bottom <= top)
                return false;

            slice = new NineSlice(new GfxRect(left, top, right, bottom), grid, own.A, own.D);
            unscaled = new GfxMatrix(world.A / own.A, 0f, 0f, world.D / own.D, world.Tx, world.Ty);
            return true;
        }

        /// <summary>Draws a shape of a sprite with a scaling grid: every fill is cut along the grid and each piece placed by it.</summary>
        private void DrawSlicedShape(GfxShape shape, in GfxMatrix place, in GfxMatrix unscaled, in NineSlice slice, float alpha, Color tint, RectangleF? clip)
        {
            if (MathF.Abs(place.A) < 1e-6f || MathF.Abs(place.D) < 1e-6f)
                return;

            // The grid in the coordinates of the shape.
            float gx0 = (slice.GridLeft - place.Tx) / place.A, gx1 = (slice.GridRight - place.Tx) / place.A;
            float gy0 = (slice.GridTop - place.Ty) / place.D, gy1 = (slice.GridBottom - place.Ty) / place.D;
            if (gx0 > gx1)
                (gx0, gx1) = (gx1, gx0);
            if (gy0 > gy1)
                (gy0, gy1) = (gy1, gy0);

            Span<float> xs = stackalloc float[4];
            Span<float> ys = stackalloc float[4];
            foreach (GfxFill fill in shape.Fills)
            {
                if (fill.Kind != GfxFillKind.Bitmap && (fill.A == 0 || _movie.HideSolidFills))
                    continue;

                GfxRect box = fill.Box;
                xs[0] = box.Left; xs[1] = Math.Clamp(gx0, box.Left, box.Right); xs[2] = Math.Clamp(gx1, box.Left, box.Right); xs[3] = box.Right;
                ys[0] = box.Top; ys[1] = Math.Clamp(gy0, box.Top, box.Bottom); ys[2] = Math.Clamp(gy1, box.Top, box.Bottom); ys[3] = box.Bottom;

                for (int row = 0; row < 3; row++)
                {
                    float ya = ys[row], yb = ys[row + 1];
                    if (yb - ya <= 0.001f)
                        continue;
                    float destY0 = slice.MapY(place.D * ya + place.Ty), destY1 = slice.MapY(place.D * yb + place.Ty);
                    float ky = (destY1 - destY0) / (yb - ya);

                    for (int column = 0; column < 3; column++)
                    {
                        float xa = xs[column], xb = xs[column + 1];
                        if (xb - xa <= 0.001f)
                            continue;
                        float destX0 = slice.MapX(place.A * xa + place.Tx), destX1 = slice.MapX(place.A * xb + place.Tx);
                        float kx = (destX1 - destX0) / (xb - xa);

                        GfxMatrix world = GfxMatrix.Multiply(unscaled, new GfxMatrix(kx, 0f, 0f, ky, destX0 - xa * kx, destY0 - ya * ky));
                        var piece = new GfxRect(xa, ya, xb, yb);
                        if (fill.Kind == GfxFillKind.Bitmap)
                        {
                            DrawBitmapFill(fill, piece, world, alpha, tint, clip);
                        }
                        else
                        {
                            (float x0, float y0) = world.Apply(xa, ya);
                            (float x1, float y1) = world.Apply(xb, yb);
                            RectangleF dest = RectangleF.FromCorners(x0, y0, x1, y1);
                            if (clip.HasValue)
                                dest = dest.Intersect(clip.Value);
                            if (dest.Width <= 0f || dest.Height <= 0f)
                                continue;
                            UseStraightAlpha();
                            SpriteBatch.Draw(GraphicsManager.Instance.Pixel, new Vector2(dest.X, dest.Y), null,
                                new Color(fill.R, fill.G, fill.B, (byte)(fill.A * alpha)), 0f, Vector2.Zero,
                                new Vector2(dest.Width, dest.Height), SpriteEffects.None, 0f);
                        }
                    }
                }
            }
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

        private void DrawBitmapFill(GfxFill fill, in GfxMatrix world, float alpha, Color tint, RectangleF? clip) =>
            DrawBitmapFill(fill, fill.Box, world, alpha, tint, clip);

        /// <summary>Draws the part <paramref name="box"/> of a bitmap fill (shape coordinates).</summary>
        private void DrawBitmapFill(GfxFill fill, in GfxRect box, in GfxMatrix world, float alpha, Color tint, RectangleF? clip)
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
            float u0 = (box.Left - fm.Tx) / fm.A, u1 = (box.Right - fm.Tx) / fm.A;
            float v0 = (box.Top - fm.Ty) / fm.D, v1 = (box.Bottom - fm.Ty) / fm.D;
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
            // A label, input or text area stretched to its size on the stage (different scale in width and height)
            // resizes its field and keeps the text at its own size, so the stretch is taken out again.
            if (node.Parent is { } owner)
            {
                float stretchX = MathF.Abs(owner.Matrix.A), stretchY = MathF.Abs(owner.Matrix.D);
                if (stretchY > 1e-4f && MathF.Abs(stretchX - stretchY) > 0.02f)
                    scale /= stretchY;
            }

            // The height of a text field is the font size in pixels; the UI fonts are sized in points of the same grid.
            float size = field.Height * scale * 0.86f;
            SpriteFont? font = GraphicsManager.GetUiFont(size, out float fontScale);
            if (font == null)
                return;

            (float x0, float y0) = world.Apply(field.Bounds.Left + 2f + field.LeftMargin, field.Bounds.Top + 2f);
            (float x1, float y1) = world.Apply(field.Bounds.Right - 2f - field.RightMargin, field.Bounds.Bottom - 2f);

            // The fields are sized for the words of the game's own language; a one-line caption that is a little
            // too long for its field is set slightly smaller instead of running over the art around it.
            bool multiline = field.Multiline || node.TextWrap;
            if (!multiline && x1 > x0)
            {
                float width = font.MeasureString(text).X * fontScale;
                if (width > x1 - x0)
                {
                    float fit = MathF.Max(0.72f, (x1 - x0) / width);
                    SpriteFont? smaller = GraphicsManager.GetUiFont(size * fit, out float smallerScale);
                    if (smaller != null)
                    {
                        font = smaller;
                        fontScale = smallerScale;
                        y0 += (size - size * fit) * 0.5f;
                    }
                }
            }
            if (clip.HasValue && (y1 < clip.Value.Y || y0 > clip.Value.Bottom || x1 < clip.Value.X || x0 > clip.Value.Right))
                return;

            Color color = node.TextColor ?? new Color(field.R, field.G, field.B);
            float lineHeight = (field.Height + field.Leading) * scale + 2f * scale;
            float y = y0;
            UsePremultiplied();
            foreach (string line in Lines(text, multiline, field.WordWrap || node.TextWrap, font, fontScale, x1 - x0))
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
                if (!multiline)
                    break;
            }
        }

        /// <summary>
        /// Number of lines a wrapped text takes in a field <paramref name="stageWidth"/> stage pixels wide, for windows
        /// that grow with their message. Uses the same font and wrapping as the drawing.
        /// </summary>
        public static int CountWrappedLines(string? text, float fieldHeight, float stageWidth)
        {
            if (string.IsNullOrEmpty(text))
                return 0;
            float scale = GfxMovie.InterfaceScale;
            SpriteFont? font = GraphicsManager.GetUiFont(fieldHeight * scale * 0.86f, out float fontScale);
            return font == null ? 1 : Lines(text, true, true, font, fontScale, (stageWidth - 4f) * scale).Length;
        }

        private static readonly char[] LineBreaks = { '\n' };

        private static string[] Lines(string text, bool multiline, bool wordWrap, SpriteFont font, float fontScale, float width)
        {
            if (!multiline)
                return new[] { text };
            string[] lines = text.Replace("\r", string.Empty).Split(LineBreaks);
            if (!wordWrap || width <= 0f)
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
