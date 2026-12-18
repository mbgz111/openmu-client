#nullable enable
using System.Threading.Tasks;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Map
{
    /// <summary>
    /// The game's own top menu (<c>Data/Interface/GFx/TopMenu</c>): the plate with the server, the map name and the
    /// position, and next to it the buttons of the MU Helper.
    /// </summary>
    public sealed partial class CurrentLocationControl
    {
        private const string OriginalMovieName = "TopMenu";
        private const float OriginalScale = GfxMovie.InterfaceScale;

        // Size of the menu on its stage: the plate (230x36) and the helper buttons next to it, which hang a little lower.
        private const float OriginalStageWidth = 385f;
        private const float OriginalStageHeight = 41f;

        // record, settings, start/stop, automatic hunt
        private const int HelperRecord = 0, HelperOption = 1, HelperStart = 2, HelperAutomatic = 3;
        private static readonly string[] HelperButtonNames = { "_btMacroRecord", "_btMacroOption", "_btMacroStart", "_btAutomaticMacroStart" };

        private static bool? _originalAvailable;

        private GfxMovie? _originalMovie;
        private Task<GfxMovie?>? _originalLoad;
        private GfxNode? _originalMenu, _originalStop, _originalGauge, _originalServer;
        private readonly GfxNode?[] _helperButtons = new GfxNode?[HelperButtonNames.Length];
        private readonly Rectangle[] _helperRects = new Rectangle[HelperButtonNames.Length];
        private GfxMatrix _originalTransform = GfxMatrix.Identity;
        private bool _layoutOriginal;

        /// <summary>True while the menu drawn is the game's own.</summary>
        private bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && _originalMenu != null;

        private void EnsureOriginalMovie()
        {
            if (_originalMovie != null || UiThemeManager.CurrentId != UiThemeId.Original)
                return;
            if (!(_originalAvailable ??= GfxMovie.Exists(OriginalMovieName)))
                return;

            _originalLoad ??= GfxMovie.LoadAsync(OriginalMovieName);
            if (!_originalLoad.IsCompletedSuccessfully || _originalLoad.Result == null)
                return;

            GfxMovie movie = _originalLoad.Result;
            _originalMovie = movie;
            GfxNode? menu = movie.Root.FindDeep("_txtMapName")?.Parent;
            if (menu == null)
                return;

            // The help line, the channel list and the meters of the server load only appear on demand;
            // the event rows of the helper belong to event maps.
            foreach (string hidden in new[]
                     {
                         "_helpText", "_SServerMenu", "_FreeChannelList.list", "_FreeChannelList.GreenBtn",
                         "_subMenu._btEmptyButton", "_subMenu._btAutomaticMacroStop", "_subMenu._EventMapText",
                         "_subMenu._btEventMapMacroStop", "_subMenu._btEventMapMacroStart",
                     })
            {
                if (menu.Find(hidden) is { } node)
                    node.Visible = false;
            }

            for (int i = 0; i < HelperButtonNames.Length; i++)
                _helperButtons[i] = menu.Find("_subMenu." + HelperButtonNames[i]);
            _originalStop = menu.Find("_subMenu._btMacroStop");
            _originalGauge = menu.Find("_subMenu._MacroGauge");
            _originalServer = menu.Find("_FreeChannelList.RedBtn");

            // Recording a route and the automatic hunt of later seasons are not in the server yet.
            _helperButtons[HelperRecord]?.GotoLabel("disabled");
            _helperButtons[HelperAutomatic]?.GotoLabel("disabled");

            _originalMenu = menu;
        }

        private void RefreshOriginalLayout()
        {
            X = 0;
            Y = 0;
            ControlSize = new Point(
                (int)System.MathF.Ceiling(OriginalStageWidth * OriginalScale),
                (int)System.MathF.Ceiling(OriginalStageHeight * OriginalScale));
            ViewSize = ControlSize;
        }

        private void UpdateOriginal()
        {
            Point origin = DisplayRectangle.Location;
            _originalTransform = new GfxMatrix(OriginalScale, 0f, 0f, OriginalScale, origin.X, origin.Y);

            var mouse = MuGame.Instance.UiMouseState;
            Point pointer = PointerForHitTest(mouse.Position);
            bool pressed = mouse.LeftButton == ButtonState.Pressed;
            bool running = MuHelperState.IsRunning;

            if (_helperButtons[HelperStart] is { } start)
                start.Visible = !running;
            if (_originalStop != null)
                _originalStop.Visible = running;
            if (_originalGauge != null)
                _originalGauge.Visible = running;

            for (int i = 0; i < _helperButtons.Length; i++)
            {
                GfxNode? button = i == HelperStart && running ? _originalStop : _helperButtons[i];
                if (button == null)
                {
                    _helperRects[i] = Rectangle.Empty;
                    continue;
                }

                _helperRects[i] = GfxMovie.BoundsOf(button, _originalTransform);
                if (i == HelperRecord || i == HelperAutomatic)
                    continue;
                bool over = _helperRects[i].Contains(pointer);
                button.GotoLabel(over ? (pressed ? "down" : "over") : "up");
            }
        }

        private bool OnOriginalClick()
        {
            Point pointer = MuGame.Instance.UiMouseState.Position;
            if (_helperRects[HelperOption].Contains(pointer))
            {
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                (MuGame.Instance.ActiveScene as GameScene)?.MuHelper?.Window.Toggle();
                return true;
            }

            if (_helperRects[HelperStart].Contains(pointer))
            {
                SoundController.Instance.PlayBuffer("Sound/iButtonClick.wav");
                // The server answers with the new state; the button follows it.
                _ = MuGame.Network?.GetCharacterService()?.SendMuHelperStatusChangeAsync(MuHelperState.IsRunning);
                return true;
            }

            // The plate itself takes the click so that it does not fall through to the world.
            return _originalMenu != null && pointer.Y <= DisplayRectangle.Y + 36f * OriginalScale;
        }

        private void DrawOriginal(SpriteBatch spriteBatch)
        {
            GfxMovie? movie = _originalMovie;
            GfxNode? menu = _originalMenu;
            if (movie == null || menu == null)
                return;

            if (menu.Find("_txtMapName") is { } mapName)
                mapName.Text = _mapName;
            if (menu.Find("_txtPosition") is { } position)
                position.Text = $"{_characterState.PositionX},{_characterState.PositionY}";

            // A button that changes its frame gets a new caption field, so the caption is set on every draw.
            if (_originalServer?.Find("Title.textField") is { } server)
            {
                server.Text = MuGame.Network?.SelectedServerName ?? string.Empty;
                server.TextColor = Color.White;
            }

            movie.Draw(spriteBatch, _originalTransform, Alpha);
        }
    }
}
