#nullable enable
using System;
using Client.Data.GFX;
using Client.Main.Controllers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// The round mark of a radio button. The files draw it with curves (a grey ring, a light disc and a dark dot
    /// when chosen), which the reader does not trace; it is drawn here with the same sizes and colours: 12 stage
    /// pixels at (4, 4) of the button.
    /// </summary>
    public static class GfxRadioMark
    {
        private const int Pixels = 48;
        private const float Unit = Pixels / 12f;

        private static Texture2D? _off, _on;

        public static void Draw(SpriteBatch spriteBatch, GfxNode button, in GfxMatrix stageTransform, bool selected, float alpha)
        {
            GraphicsDevice? device = GraphicsManager.Instance.Pixel?.GraphicsDevice;
            if (device == null)
                return;

            Texture2D texture = selected ? _on ??= Create(device, true) : _off ??= Create(device, false);
            GfxMatrix matrix = GfxMatrix.Multiply(stageTransform, button.StageMatrix());
            (float x0, float y0) = matrix.Apply(4f, 4f);
            (float x1, float y1) = matrix.Apply(16f, 16f);
            spriteBatch.Draw(texture, new Vector2(x0, y0), null, Color.White * alpha, 0f, Vector2.Zero,
                new Vector2((x1 - x0) / Pixels, (y1 - y0) / Pixels), SpriteEffects.None, 0f);
        }

        private static Texture2D Create(GraphicsDevice device, bool selected)
        {
            var data = new Color[Pixels * Pixels];
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    // Position in the 12 pixels of the drawing, centre at (6, 6).
                    float px = (x + 0.5f) / Unit, py = (y + 0.5f) / Unit;
                    float distance = MathF.Sqrt((px - 6f) * (px - 6f) + (py - 6f) * (py - 6f));

                    Vector4 colour = Vector4.Zero;
                    Blend(ref colour, new Vector3(114f), Cover(6f - distance));
                    float light = MathHelper.Lerp(242f, 196f, Math.Clamp((py - 2f) / 8f, 0f, 1f));
                    Blend(ref colour, new Vector3(light), Cover(5f - distance));
                    if (selected)
                        Blend(ref colour, new Vector3(77f), Cover(2.2f - distance));

                    data[y * Pixels + x] = new Color(colour.X / 255f, colour.Y / 255f, colour.Z / 255f, colour.W);
                }
            }

            var texture = new Texture2D(device, Pixels, Pixels);
            texture.SetData(data);
            return texture;
        }

        /// <summary>Share of a pixel inside an edge that lies <paramref name="inside"/> drawing pixels away.</summary>
        private static float Cover(float inside) => Math.Clamp(inside * Unit + 0.5f, 0f, 1f);

        /// <summary>Paints a colour over the pixel (premultiplied alpha).</summary>
        private static void Blend(ref Vector4 pixel, Vector3 colour, float cover)
        {
            pixel = new Vector4(colour * cover + new Vector3(pixel.X, pixel.Y, pixel.Z) * (1f - cover), cover + pixel.W * (1f - cover));
        }
    }
}
