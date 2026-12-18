#nullable enable
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Gfx
{
    /// <summary>
    /// Lays a text field of the client over an input box of a window of the game data. The box is drawn by the
    /// window; the field only adds the typed text and the caret.
    /// </summary>
    public static class GfxTextInput
    {
        /// <summary>Text colour of the input boxes of the game's windows.</summary>
        public static readonly Color DefaultColor = new(221, 221, 218);

        /// <summary>Box in layout units of a parent that is not scaled, from a box in stage pixels of the file.</summary>
        public static Rectangle ToUnits(Rectangle stage)
        {
            const float scale = GfxMovie.InterfaceScale;
            return new Rectangle(
                (int)System.MathF.Round(stage.X * scale),
                (int)System.MathF.Round(stage.Y * scale),
                (int)System.MathF.Round(stage.Width * scale),
                (int)System.MathF.Round(stage.Height * scale));
        }

        /// <param name="input">The field; its parent is laid out in plain units (not scaled).</param>
        /// <param name="stageBox">The input box of the art, in stage pixels relative to the window.</param>
        public static void Place(TextFieldControl input, Rectangle stageBox, Color? color = null)
        {
            Rectangle box = ToUnits(stageBox);
            input.X = box.X;
            input.Y = box.Y;
            input.ViewSize = new Point(box.Width, box.Height);
            input.Skin = TextFieldSkin.Flat;
            input.BackgroundColor = Color.Transparent;
            input.BorderThickness = 0;
            input.FontSize = 12f * GfxMovie.InterfaceScale;
            input.TextColor = color ?? DefaultColor;
            input.Interactive = true;
        }
    }
}
