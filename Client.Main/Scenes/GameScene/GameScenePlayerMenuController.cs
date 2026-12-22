using System;
using Client.Main.Controllers;
using Client.Main.Controls;
using Client.Main.Controls.UI;
using Client.Main.Controls.UI.Game;
using Client.Main.Models;
using Client.Main.Objects.Player;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Scenes
{
    internal sealed class GameScenePlayerMenuController
    {
        private const double PlayerMenuHintCooldownSeconds = 0.3;

        private readonly GameScene _scene;
        private readonly Action<string> _whisperRequested;
        private readonly Action<ushort, string> _duelRequested;

        private PlayerContextMenu _playerContextMenu;
        private LabelControl _playerMenuHint;
        private double _playerMenuHoverTime;
        private ushort? _playerMenuHoverId;
        private double _playerMenuHintCooldown;
        private float _playerMenuHintAlpha;
        private ushort? _followId;
        private double _followTimer;

        public GameScenePlayerMenuController(GameScene scene, Action<string> whisperRequested, Action<ushort, string> duelRequested)
        {
            _scene = scene ?? throw new ArgumentNullException(nameof(scene));
            _whisperRequested = whisperRequested;
            _duelRequested = duelRequested;
        }

        public void Initialize()
        {
            if (_playerMenuHint != null)
                return;

            _playerMenuHint = new LabelControl
            {
                Text = "ALT + RMB: player menu",
                FontSize = 11f,
                Padding = new Margin { Left = 6, Right = 6, Top = 4, Bottom = 4 },
                BackgroundColor = new Color(0, 0, 0, 180),
                TextColor = Color.White,
                HasShadow = true,
                Visible = false,
                Interactive = false
            };
            _scene.Controls.Add(_playerMenuHint);
            _playerMenuHint.BringToFront();
        }

        // With the game's interface the menu on a player is the game's own (QuickCommand); only the client's hint
        // label about it has no place there.
        private static bool OriginalInterface =>
            Client.Main.Controls.UI.UiThemeManager.CurrentId == Client.Main.Controls.UI.UiThemeId.Original;

        public bool IsMenuVisible => _playerContextMenu?.Visible == true;

        public void HideMenu()
        {
            if (_playerContextMenu?.Visible == true)
            {
                _playerContextMenu.Visible = false;
                _playerMenuHintCooldown = PlayerMenuHintCooldownSeconds;
            }
        }

        public void ResetOnWorldUnavailable()
        {
            if (_playerContextMenu?.Visible == true)
            {
                _playerContextMenu.Visible = false;
            }
            if (_playerMenuHint?.Visible == true)
            {
                _playerMenuHint.Visible = false;
            }
            _playerMenuHoverTime = 0;
            _playerMenuHoverId = null;
            _playerMenuHintCooldown = 0;
            _playerMenuHintAlpha = 0;
        }

        public void Update(GameTime gameTime, KeyboardState keyboardState, MouseState uiMouse, MouseState prevUiMouse)
        {
            bool contextMenuOpened = false;

            if (!_scene.IsMouseInputConsumedThisFrame &&
                _scene.MouseHoverObject is PlayerObject hoveredPlayer &&
                hoveredPlayer != _scene.Hero)
            {
                bool altPressed = keyboardState.IsKeyDown(Keys.LeftAlt) || keyboardState.IsKeyDown(Keys.RightAlt);
                bool rightClickReleased = prevUiMouse.RightButton == ButtonState.Pressed &&
                                          uiMouse.RightButton == ButtonState.Released;

                if (altPressed && rightClickReleased)
                {
                    ShowPlayerContextMenu(hoveredPlayer, uiMouse.Position);
                    _scene.SetMouseInputConsumed();
                    contextMenuOpened = true;
                }
            }

            if (_playerContextMenu?.Visible == true && !contextMenuOpened)
            {
                bool clickReleasedOutside =
                    ((prevUiMouse.LeftButton == ButtonState.Pressed && uiMouse.LeftButton == ButtonState.Released) ||
                     (prevUiMouse.RightButton == ButtonState.Pressed && uiMouse.RightButton == ButtonState.Released))
                    && !_playerContextMenu.IsMouseOver;

                bool targetMissing = !IsPlayerAvailable(_playerContextMenu.TargetPlayerId);

                if (clickReleasedOutside || targetMissing)
                {
                    _playerContextMenu.Visible = false;
                    _playerMenuHintCooldown = PlayerMenuHintCooldownSeconds;
                }
            }

            UpdateFollow(gameTime, uiMouse, prevUiMouse);
            UpdatePlayerMenuHint(gameTime, keyboardState, _scene.MouseHoverObject as PlayerObject, uiMouse.Position);
        }

        private void EnsureMenu()
        {
            if (_playerContextMenu != null)
                return;
            _playerContextMenu = new PlayerContextMenu();
            _scene.Controls.Add(_playerContextMenu);
            _playerContextMenu.WhisperRequested += _whisperRequested;
            _playerContextMenu.DuelRequested += _duelRequested;
        }

        /// <summary>
        /// Carries out the command picked in the command window of the game on a player (right click on the
        /// player while the window is open). The words the game writes for a guild request go to the chat.
        /// </summary>
        public void RunCommand(PlayerCommand command, PlayerObject target)
        {
            if (command == PlayerCommand.None || target == null || target == _scene.Hero)
                return;

            if (command == PlayerCommand.Follow)
            {
                _followId = target.NetworkId;
                _followTimer = 0;
                return;
            }

            EnsureMenu();
            _playerContextMenu.Run(command, target.NetworkId, target.Name);
            _playerContextMenu.Visible = false;

            int words = command switch
            {
                PlayerCommand.Alliance => 1358,
                PlayerCommand.HostilityOn => 1359,
                PlayerCommand.HostilityOff => 1360,
                _ => 0,
            };
            if (words != 0 && Client.Main.Core.Utilities.GlobalText.Get(words) is { Length: > 0 } line)
                _scene.ChatLog?.AddMessage("System", line.Replace("%s", target.Name), MessageType.System);
        }

        /// <summary>Walks after the followed player about once a second; a click on the ground ends it.</summary>
        private void UpdateFollow(GameTime gameTime, MouseState uiMouse, MouseState prevUiMouse)
        {
            if (_followId == null)
                return;

            bool leftClicked = prevUiMouse.LeftButton == ButtonState.Released && uiMouse.LeftButton == ButtonState.Pressed;
            if (_scene.Hero == null || _scene.World is not WalkableWorldControl world ||
                !world.WalkerObjectsById.TryGetValue(_followId.Value, out var walker) || walker is not PlayerObject followed ||
                (leftClicked && !_scene.IsMouseInputConsumedThisFrame && _scene.MouseHoverControl == _scene.World))
            {
                _followId = null;
                return;
            }

            _followTimer -= gameTime.ElapsedGameTime.TotalSeconds;
            if (_followTimer > 0)
                return;
            _followTimer = 1.0;
            if (Vector2.Distance(_scene.Hero.Location, followed.Location) > 2f)
                _scene.Hero.MoveTo(followed.Location);
        }

        private void ShowPlayerContextMenu(PlayerObject targetPlayer, Point mousePos)
        {
            EnsureMenu();

            _playerContextMenu.SetTarget(targetPlayer.NetworkId, targetPlayer.Name);
            _playerContextMenu.SetDuelButtonEnabled(true);
            _playerContextMenu.ShowAt(mousePos.X, mousePos.Y);
            _playerContextMenu.BringToFront();
            _playerMenuHintCooldown = PlayerMenuHintCooldownSeconds;
            _playerMenuHintAlpha = 0;
            if (_playerMenuHint != null)
            {
                _playerMenuHint.Visible = false;
            }
        }

        private void UpdatePlayerMenuHint(GameTime gameTime, KeyboardState keyboardState, PlayerObject hoveredPlayer, Point mousePos)
        {
            const double hintDelaySeconds = 0.35;
            double dt = gameTime.ElapsedGameTime.TotalSeconds;

            if (_playerMenuHintCooldown > 0)
            {
                _playerMenuHintCooldown = Math.Max(0, _playerMenuHintCooldown - dt);
            }

            bool ctrlDown = keyboardState.IsKeyDown(Keys.LeftControl) || keyboardState.IsKeyDown(Keys.RightControl);
            bool menuOpen = _playerContextMenu?.Visible == true;
            bool playerValid = hoveredPlayer != null && hoveredPlayer != _scene.Hero && hoveredPlayer.World == _scene.World;
            bool shouldShow = playerValid && !ctrlDown && !menuOpen && _playerMenuHintCooldown <= 0 && !OriginalInterface;

            if (!playerValid)
            {
                _playerMenuHoverId = null;
                _playerMenuHoverTime = 0;
            }

            if (shouldShow && hoveredPlayer != null && _playerMenuHoverId == hoveredPlayer.NetworkId)
            {
                _playerMenuHoverTime += gameTime.ElapsedGameTime.TotalSeconds;
            }
            else if (hoveredPlayer != null)
            {
                _playerMenuHoverId = hoveredPlayer.NetworkId;
                _playerMenuHoverTime = 0;
            }

            bool pastDelay = _playerMenuHoverTime >= hintDelaySeconds;
            float targetAlpha = (shouldShow && pastDelay) ? 1f : 0f;
            _playerMenuHintAlpha = MathHelper.Lerp(_playerMenuHintAlpha, targetAlpha, (float)Math.Min(1, dt * 8));

            if (_playerMenuHint == null)
            {
                return;
            }

            _playerMenuHint.Alpha = _playerMenuHintAlpha;

            if (_playerMenuHintAlpha < 0.01f)
            {
                _playerMenuHint.Visible = false;
                return;
            }

            var hintPosition = new Point(mousePos.X + 14, mousePos.Y + 18);
            int hintWidth = _playerMenuHint.ControlSize.X + _playerMenuHint.Padding.Left + _playerMenuHint.Padding.Right;
            int hintHeight = _playerMenuHint.ControlSize.Y + _playerMenuHint.Padding.Top + _playerMenuHint.Padding.Bottom;
            _playerMenuHint.ViewSize = new Point(hintWidth, hintHeight);

            int maxX = UiScaler.VirtualSize.X - hintWidth - 4;
            int maxY = UiScaler.VirtualSize.Y - hintHeight - 4;
            _playerMenuHint.X = Math.Clamp(hintPosition.X, 4, Math.Max(4, maxX));
            _playerMenuHint.Y = Math.Clamp(hintPosition.Y, 4, Math.Max(4, maxY));
            _playerMenuHint.Visible = true;
            _playerMenuHint.BringToFront();
        }

        private bool IsPlayerAvailable(ushort playerId)
        {
            if (playerId == 0 || _scene.World is not WalkableWorldControl walkableWorld)
                return false;

            if (walkableWorld.WalkerObjectsById.TryGetValue(playerId, out var walker) && walker is PlayerObject po)
            {
                return po.World == _scene.World;
            }

            return false;
        }
    }
}
