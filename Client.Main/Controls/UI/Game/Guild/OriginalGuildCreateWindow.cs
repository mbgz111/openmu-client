#nullable enable
using System;
using System.Text;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Models;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Guild
{
    /// <summary>
    /// The game's own guild creation window (Original interface): <c>mcGuildCreate</c> of
    /// <c>Data/Interface/GFx/GuildCreateFrame</c>. Three pages as in the file: the word of the guild master NPC
    /// (<c>mcInfo</c>), the name with the 8 x 8 mark painted in 16 colours (<c>mcGuildMark</c>) and the check of
    /// what is about to be created (<c>mcGuildCheck</c>).
    /// </summary>
    internal sealed class OriginalGuildCreateWindow : UIControl
    {
        private const string MovieName = "GuildCreateFrame";
        private const int StepInfo = 0, StepMark = 1, StepCheck = 2;
        private const int Blocks = GuildInfo.MarkSize * GuildInfo.MarkSize;
        private const int Colours = 16;

        // Stage pixels of the file.
        private static readonly Point StageSize = new(327, 639);
        private static readonly Rectangle NameBox = new(96, 93, 168, 17);
        private static bool? _available;

        private readonly Panel _panel;
        private readonly TextFieldControl _name;
        private readonly byte[] _mark = new byte[Blocks];
        private int _step;
        private byte _colour = 3;
        private bool _waiting;
        private bool _markDirty = true;

        public OriginalGuildCreateWindow()
        {
            AutoViewSize = false;
            Rectangle size = GfxTextInput.ToUnits(new Rectangle(0, 0, StageSize.X, StageSize.Y));
            ControlSize = new Point(size.Width, size.Height);
            ViewSize = ControlSize;
            Interactive = true;
            Visible = false;

            _panel = new Panel(this);
            Controls.Add(_panel);

            _name = TextFieldControl.Create();
            GfxTextInput.Place(_name, NameBox, Color.White);
            _name.ValueChanged += (_, _) => SanitizeName();
            _name.EnterKeyPressed += (_, _) => MuGame.ScheduleOnMainThread(Next);
            _name.Click += (_, _) => _name.OnFocus();
            Controls.Add(_name);
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private static string OwnName => MuGame.Network?.GetCharacterState()?.Name ?? string.Empty;

        // ─────────────────────────────── Opening and closing ───────────────────────────────

        /// <summary>The guild master NPC was spoken to (0x54): its page with the button that starts the creation.</summary>
        public void ShowMasterDialog()
        {
            _waiting = false;
            Open(StepInfo);
        }

        /// <summary>The server lets the player create a guild (0x55): the page with the name and the mark.</summary>
        public void ShowEditor()
        {
            _name.Value = string.Empty;
            Array.Clear(_mark);
            _markDirty = true;
            _waiting = false;
            Open(StepMark);
            FocusName();
        }

        private void Open(int step)
        {
            _step = step;
            _name.Visible = step == StepMark;
            if (!Visible)
            {
                // Where the stage of the file has it: at the right side, below the top bar.
                X = UiScaler.VirtualSize.X - (int)MathF.Round((1024f - 600f) * GfxMovie.InterfaceScale);
                Y = (int)MathF.Round(25f * GfxMovie.InterfaceScale);
            }

            Visible = true;
            BringToFront();
        }

        /// <summary>Closes the window without a word to the server.</summary>
        public void Hide()
        {
            BlurName();
            Visible = false;
        }

        /// <summary>Closes the window and tells the server the player gave up.</summary>
        public void Cancel()
        {
            if (!Visible)
                return;

            int step = _step;
            Hide();
            var service = MuGame.Network?.GetCharacterService();
            if (service == null)
                return;
            if (step == StepInfo)
                _ = service.SendGuildMasterAnswerAsync(false);
            else
                _ = service.SendCancelGuildCreationAsync();
        }

        public void OnCreationResult(bool success)
        {
            _waiting = false;
            if (success)
            {
                Hide();
            }
            else if (Visible)
            {
                // A refused name is typed again on the page of the name.
                Open(StepMark);
                FocusName();
            }
        }

        // ─────────────────────────────── Steps ───────────────────────────────

        private void Accept()
        {
            var service = MuGame.Network?.GetCharacterService();
            if (service == null)
                return;

            // The page of the name opens when the server answers (0x55); a refusal comes as a message.
            _ = GameScene.AcceptGuildMasterDialogAsync(service);
        }

        private void Next()
        {
            if (!Visible || _waiting)
                return;

            if (_step == StepMark)
            {
                string name = _name.Value.Trim();
                if (name.Length < 2)
                {
                    RequestDialog.ShowInfo("The guild name must have 2 to 8 characters.");
                    return;
                }

                if (Array.TrueForAll(_mark, p => p == 0))
                {
                    RequestDialog.ShowInfo("Paint your guild mark first.");
                    return;
                }

                BlurName();
                _markDirty = true;
                Open(StepCheck);
            }
            else if (_step == StepCheck)
            {
                var service = MuGame.Network?.GetCharacterService();
                if (service == null)
                    return;
                _waiting = true;
                _ = service.SendGuildCreateAsync(_name.Value.Trim(), GuildInfo.PackMark(_mark));
            }
        }

        private void Previous()
        {
            if (_step != StepCheck || _waiting)
                return;
            _markDirty = true;
            Open(StepMark);
            FocusName();
        }

        private void Paint(int block, byte colour)
        {
            if (_mark[block] == colour)
                return;
            _mark[block] = colour;
            _markDirty = true;
        }

        // ─────────────────────────────── Name ───────────────────────────────

        private void SanitizeName()
        {
            var filtered = new StringBuilder();
            foreach (char c in _name.Value)
            {
                if (char.IsLetterOrDigit(c) && c < 128)
                    filtered.Append(c);
            }

            string value = filtered.ToString();
            if (value.Length > GuildManager.MaxGuildNameLength)
                value = value[..GuildManager.MaxGuildNameLength];
            if (value != _name.Value)
                _name.Value = value;
        }

        private void FocusName()
        {
            MuGame.ScheduleOnMainThread(() =>
            {
                if (!Visible || _step != StepMark)
                    return;
                Scene?.FocusControlIfInteractive(_name);
                _name.OnFocus();
            });
        }

        private void BlurName()
        {
            _name.Blur();
            if (Scene?.FocusControl == _name)
                Scene.FocusControl = null;
        }

        // ─────────────────────────────── Frame ───────────────────────────────

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (Status != GameControlStatus.Ready || !Visible)
                return;

            KeyboardState keys = MuGame.Instance.Keyboard;
            if (keys.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
            {
                Scene?.ConsumeKeyboardEscape();
                Cancel();
            }
        }

        /// <summary>A click on the window is used by it.</summary>
        public override bool OnClick()
        {
            base.OnClick();
            return true;
        }

        public override void Draw(GameTime gameTime)
        {
            if (Status != GameControlStatus.Ready || !Visible)
                return;
            _panel.Draw(gameTime);
            if (_name.Visible)
                _name.Draw(gameTime);
        }

        private sealed class Panel : GfxWindowControl
        {
            private readonly OriginalGuildCreateWindow _owner;
            private readonly GfxWindowButton _previous, _next;
            private readonly GfxWindowButton[] _colours = new GfxWindowButton[Colours];
            private readonly GfxNode?[] _editorBlocks = new GfxNode?[Blocks];
            private readonly GfxNode?[] _checkBlocks = new GfxNode?[Blocks];

            public Panel(OriginalGuildCreateWindow owner)
                : base(MovieName, "g_mcGuildCreate.mcGuildCreate", StageSize)
            {
                _owner = owner;
                Solo = true;

                SetText("tfTitle.textField", "Create Guild");
                AddButton("btnClose", null, owner.Cancel);
                _previous = AddButton("btnPrev", "Previous", owner.Previous);
                _next = AddButton("btnNext", "Next", owner.Next);

                SetText("mcInfo.taInfoMent.textField", "Would you like to become a Guild Master?");
                AddButton("mcInfo.btnConfirm", "Create Guild", owner.Accept);

                // The exchange of flags is not on the server yet.
                AddButton("mcInfo.btnFlagTrade", "Flag Exchange", null).Enabled = false;

                SetText("mcGuildMark.tfGuildName.textField", "Name");
                SetText("mcGuildMark.tfGuildMark.textField", "Guild Mark");
                SetText("mcGuildMark.tfGuildMarkColor.textField", "Mark Color");
                for (int i = 0; i < Colours; i++)
                {
                    byte colour = (byte)i;
                    _colours[i] = AddButton("mcGuildMark.btnColor" + (i + 1), null, () => owner._colour = colour);
                }

                SetText("mcGuildCheck.tfCheckGuildName.textField", "Guild Name");
            }

            protected override void OnLoaded()
            {
                for (int i = 0; i < Blocks; i++)
                {
                    _editorBlocks[i] = Resolve("mcGuildMark.mcGuildMarkDraw.mcBlock" + (i + 1));
                    _checkBlocks[i] = Resolve("mcGuildCheck.mcCheckGuildMark.mcBlock" + (i + 1));
                }
            }

            public override void Update(GameTime gameTime)
            {
                int step = _owner._step;
                _previous.Visible = step == StepCheck;
                _next.Visible = step != StepInfo;
                _next.Caption = step == StepCheck ? "OK" : "Next";
                _previous.Enabled = _next.Enabled = !_owner._waiting;
                for (int i = 0; i < Colours; i++)
                    _colours[i].Selected = _owner._colour == i;

                base.Update(gameTime);
                if (!Visible || Window == null || step != StepMark || _owner._waiting)
                    return;

                // The mark is painted with the left button held down; the right button rubs a block out.
                var mouse = MuGame.Instance.UiMouseState;
                bool left = mouse.LeftButton == ButtonState.Pressed;
                bool right = mouse.RightButton == ButtonState.Pressed;
                if (!left && !right)
                    return;

                Point pointer = PointerForHitTest(mouse.Position);
                for (int i = 0; i < Blocks; i++)
                {
                    if (_editorBlocks[i] is not { } block)
                        continue;
                    Rectangle bounds = GfxMovie.BoundsOf(block, StageTransform);
                    bounds.Inflate(2, 2);
                    if (!bounds.Contains(pointer))
                        continue;
                    _owner.Paint(i, left ? _owner._colour : (byte)0);
                    break;
                }
            }

            protected override void OnBeforeDraw()
            {
                if (Window == null)
                    return;

                int step = _owner._step;
                Show("mcInfo", step == StepInfo);
                Show("mcGuildMark", step == StepMark);
                Show("mcGuildCheck", step == StepCheck);

                if (_owner._markDirty)
                {
                    _owner._markDirty = false;
                    for (int i = 0; i < Blocks; i++)
                    {
                        int frame = _owner._mark[i] & 0x0F;
                        _editorBlocks[i]?.GotoFrame(frame);
                        _checkBlocks[i]?.GotoFrame(frame);
                    }
                }

                if (step == StepCheck)
                {
                    Set("mcGuildCheck.tfCheckGuildNameValue.textField", _owner._name.Value.Trim());
                    Set("mcGuildCheck.tfCheckGuildMaster.textField", "Master: " + OwnName);
                }
            }

            private void Show(string path, bool visible)
            {
                if (Resolve(path) is { } node)
                    node.Visible = visible;
            }

            private void Set(string path, string? text)
            {
                if (Resolve(path) is { } node)
                    node.Text = text;
            }
        }
    }
}
