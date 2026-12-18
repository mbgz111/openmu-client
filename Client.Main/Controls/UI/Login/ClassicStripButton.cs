using Client.Main.Controls.UI.Gfx;
using Client.Main.Graphics;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Login
{
    /// <summary>
    /// A button of the game's login screens whose texture stacks its states from top to bottom: normal, pointer
    /// over, pressed and, when the texture has a fourth row, switched off (<c>b_connect</c>, <c>b_delete</c>...).
    /// Drawn at the same scale as the windows of the game data.
    /// </summary>
    public sealed class ClassicStripButton : SpriteControl
    {
        private readonly int _states;

        /// <param name="texturePath">Texture in the game data ("Interface/b_connect.tga").</param>
        /// <param name="states">Rows in the texture: 3 (no switched-off row) or 4.</param>
        public ClassicStripButton(string texturePath, int tileWidth, int tileHeight, int states)
        {
            _states = states;
            Interactive = true;
            TileWidth = tileWidth;
            TileHeight = tileHeight;
            BlendState = Blendings.Alpha;
            TexturePath = texturePath;
            ViewSize = new Point(
                (int)System.MathF.Round(tileWidth * GfxMovie.InterfaceScale),
                (int)System.MathF.Round(tileHeight * GfxMovie.InterfaceScale));
        }

        public bool Enabled { get; set; } = true;

        public override void Update(GameTime gameTime)
        {
            Interactive = Enabled;
            base.Update(gameTime);

            if (!Enabled)
            {
                TileY = _states > 3 ? 3 : 0;
                Alpha = _states > 3 ? 1f : 0.5f;
                return;
            }

            Alpha = 1f;
            TileY = IsMouseOver ? (IsMousePressed ? 2 : 1) : 0;
        }
    }
}
