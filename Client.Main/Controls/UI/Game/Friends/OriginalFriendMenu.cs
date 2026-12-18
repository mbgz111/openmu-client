#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Networking.Services;
using Client.Main.Scenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Client.Main.Controls.UI.Game.Friends
{
    /// <summary>
    /// The game's own friend window (Original interface): <c>mcFriend</c> of <c>Data/Interface/GFx/FriendMenu</c>
    /// with its three lists (friends, mailbox, open windows), the rows of the file and the five buttons below.
    /// </summary>
    internal sealed class OriginalFriendMenu : GfxWindowControl
    {
        private const string MovieName = "FriendMenu";
        private const int TabFriends = 0, TabMail = 1, TabWindows = 2;
        private const int Rows = 6;
        private const float RowX = 27f, RowY = 146f, RowPitch = 24f, RowWidth = 456f;
        private const float ListHeight = 150f;
        private const double DoubleClickSeconds = 0.45;

        // Stage pixels of the scroll bar of the file ("MuScrollBar_001").
        private const float ScrollX = 482f, ArrowHeight = 14f, ThumbHeight = 41f, TrackArtHeight = 40f;

        private static readonly Color Online = new(0, 153, 255);
        private static readonly Color Offline = new(128, 128, 128);
        private static readonly Color Seen = new(171, 171, 171);
        private static readonly Color HoverFill = new Color(0, 153, 153) * (102f / 255f);
        private static readonly Color SelectedFill = new Color(0, 153, 204) * (76f / 255f);
        private static bool? _available;

        private readonly FriendManager _friends;
        private readonly GfxWindowButton[] _tabs = new GfxWindowButton[3];
        private readonly GfxWindowButton[] _actions = new GfxWindowButton[5];
        private readonly GfxWindowButton[] _friendRows = new GfxWindowButton[Rows];
        private readonly GfxWindowButton[] _mailRows = new GfxWindowButton[Rows];
        private readonly GfxWindowButton[] _mailChecks = new GfxWindowButton[Rows];
        private readonly GfxWindowButton[] _windowRows = new GfxWindowButton[Rows];
        private readonly GfxWindowButton _refuse, _checkAll, _scrollUp, _scrollDown;
        private readonly HashSet<ushort> _checked = new();

        private IReadOnlyList<FriendEntry> _friendList = Array.Empty<FriendEntry>();
        private IReadOnlyList<LetterEntry> _letters = Array.Empty<LetterEntry>();
        private IReadOnlyList<(string Title, UIControl Window)> _windows = Array.Empty<(string, UIControl)>();
        private int _tab;
        private int _scroll;
        private string? _selectedFriend;
        private ushort? _selectedLetter;
        private UIControl? _selectedWindow;
        private int _lastClickedRow = -1;
        private double _lastClickTime = double.MinValue;
        private double _now;

        public OriginalFriendMenu(FriendManager friends)
            : base(MovieName, "g_mcMyFriend.mcFriend", new Point(532, 373))
        {
            _friends = friends;
            Solo = true;
            Visible = false;
            DragPath = "btnDrag";

            SetText("tfTitle.textField", "Friends");
            AddButton("btnClose", null, Hide);
            _tabs[TabFriends] = AddButton("btnFriendList", "Friend List", () => SelectTab(TabFriends));
            _tabs[TabMail] = AddButton("btnMailBox", "Mailbox", () => SelectTab(TabMail));
            _tabs[TabWindows] = AddButton("btnWindowList", "Window List", () => SelectTab(TabWindows));
            _refuse = AddButton("cbRefuseTalk", "Refuse Chat", ToggleOnline);
            for (int i = 0; i < _actions.Length; i++)
            {
                int index = i;
                _actions[i] = AddButton("btn" + (i + 1), null, () => Act(index));
            }

            SetText("mcFriendTitle.textField1", "Name");
            SetText("mcFriendTitle.textField2", "Server");
            SetText("mcMailTitle.textField1", "Name");
            SetText("mcMailTitle.textField2", "Day");
            SetText("mcMailTitle.textField3", "Title");
            SetText("mcWindowTitle.textField1", "Title");
            _checkAll = AddButton("cbMailList", null, ToggleAllChecks);

            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                _friendRows[i] = AddButton("friend" + i, null, () => ClickRow(row));
                _mailRows[i] = AddButton("mail" + i, null, () => ClickRow(row));
                _windowRows[i] = AddButton("window" + i, null, () => ClickRow(row));
            }

            // After the rows, so the box of a letter wins over its row.
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                _mailChecks[i] = AddButton("mail" + i + ".cbButton", null, () => ToggleCheck(row));
            }

            _scrollUp = AddButton("listScroll.upArrow", null, () => Scroll(-1));
            _scrollDown = AddButton("listScroll.downArrow", null, () => Scroll(1));
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private static CharacterService? Service => MuGame.Network?.GetCharacterService();

        private GameScene? Game => Scene as GameScene;

        private int RowCount => _tab switch
        {
            TabFriends => _friendList.Count,
            TabMail => _letters.Count,
            _ => _windows.Count,
        };

        // ─────────────────────────────── Opening and closing ───────────────────────────────

        public void Show()
        {
            if (!Visible)
            {
                Point screen = UiScaler.VirtualSize;
                X = (screen.X - DisplaySize.X) / 2;
                Y = Math.Max(0, (screen.Y - DisplaySize.Y) / 2 - 40);
            }

            Visible = true;
            BringToFront();
        }

        public void Hide() => Visible = false;

        public void Toggle()
        {
            if (Visible)
                Hide();
            else
                Show();
        }

        public void ShowLetters()
        {
            SelectTab(TabMail);
            Show();
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            _scroll = 0;
            _lastClickedRow = -1;
        }

        private void Scroll(int rows) => _scroll = Math.Clamp(_scroll + rows, 0, Math.Max(0, RowCount - Rows));

        // ─────────────────────────────── Rows ───────────────────────────────

        private FriendEntry? SelectedFriend
        {
            get
            {
                foreach (FriendEntry friend in _friendList)
                {
                    if (friend.Name == _selectedFriend)
                        return friend;
                }

                return null;
            }
        }

        private LetterEntry? SelectedLetter
        {
            get
            {
                foreach (LetterEntry letter in _letters)
                {
                    if (letter.Index == _selectedLetter)
                        return letter;
                }

                return null;
            }
        }

        private void ClickRow(int row)
        {
            int index = _scroll + row;
            if (index >= RowCount)
                return;

            switch (_tab)
            {
                case TabFriends: _selectedFriend = _friendList[index].Name; break;
                case TabMail: _selectedLetter = _letters[index].Index; break;
                default: _selectedWindow = _windows[index].Window; break;
            }

            // A second click on the same row opens it: the chat, the letter, the window.
            bool twice = _lastClickedRow == index && _now - _lastClickTime <= DoubleClickSeconds;
            _lastClickedRow = twice ? -1 : index;
            _lastClickTime = _now;
            if (!twice)
                return;

            switch (_tab)
            {
                case TabFriends:
                    if (SelectedFriend is { IsOnline: true } friend)
                        OpenChat(friend);
                    break;
                case TabMail:
                    if (SelectedLetter is { } letter)
                        Game?.LetterRead?.Open(letter);
                    break;
                default:
                    OpenWindow();
                    break;
            }
        }

        private void ToggleCheck(int row)
        {
            int index = _scroll + row;
            if (index >= _letters.Count)
                return;
            ushort letter = _letters[index].Index;
            if (!_checked.Remove(letter))
                _checked.Add(letter);
        }

        private void ToggleAllChecks()
        {
            bool all = _letters.Count > 0 && _checked.Count >= _letters.Count;
            _checked.Clear();
            if (all)
                return;
            foreach (LetterEntry letter in _letters)
                _checked.Add(letter.Index);
        }

        // ─────────────────────────────── Buttons ───────────────────────────────

        private readonly record struct ActionSpec(string Caption, bool Enabled, Action OnClick);

        private ActionSpec[] Actions()
        {
            switch (_tab)
            {
                case TabFriends:
                {
                    FriendEntry? friend = SelectedFriend;
                    return new ActionSpec[]
                    {
                        new("Add Friend", true, AskFriendName),
                        new("Delete", friend != null, () => ConfirmDelete(friend!)),
                        new("Chat", friend?.IsOnline == true, () => OpenChat(friend!)),
                        new("Write Mail", true, () => Game?.LetterCompose?.ShowFor(friend?.Name ?? string.Empty, string.Empty)),
                    };
                }

                case TabMail:
                {
                    LetterEntry? letter = SelectedLetter;
                    return new ActionSpec[]
                    {
                        new("Read", letter != null, () => Game?.LetterRead?.Open(letter!)),
                        new("Reply", letter != null, () => Game?.LetterCompose?.ShowFor(letter!.Sender, ReplySubject(letter.Subject))),
                        new("Delete", letter != null || _checked.Count > 0, ConfirmDeleteLetters),
                        new("Write", true, () => Game?.LetterCompose?.ShowFor(string.Empty, string.Empty)),
                    };
                }

                default:
                {
                    bool selected = _selectedWindow != null;
                    return new ActionSpec[]
                    {
                        new("Open", selected, OpenWindow),
                        new("Close", selected, () => CloseWindow(_selectedWindow)),
                        new("Close All", _windows.Count > 0, CloseAllWindows),
                    };
                }
            }
        }

        private void Act(int index)
        {
            ActionSpec[] actions = Actions();
            if (index < actions.Length && actions[index].Enabled)
                actions[index].OnClick();
        }

        private static string ReplySubject(string subject)
        {
            string reply = subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? subject : "Re: " + subject;
            return reply.Length > FriendManager.MaxSubjectLength ? reply[..FriendManager.MaxSubjectLength] : reply;
        }

        private void AskFriendName()
            => OriginalInputPopup.Show("Add Friend", "Enter the name of the character.", CleanName, AddFriend);

        private static string CleanName(string typed)
        {
            var name = new StringBuilder();
            foreach (char c in typed)
            {
                if (!char.IsWhiteSpace(c) && !char.IsControl(c) && name.Length < FriendManager.MaxNameLength)
                    name.Append(c);
            }

            return name.ToString();
        }

        private void AddFriend(string name)
        {
            if (_friends.IsFriend(name))
            {
                RequestDialog.ShowInfo($"{name} is already on your friend list.");
                return;
            }

            if (Service is { } service)
                _ = service.SendFriendAddRequestAsync(name);
        }

        private void ToggleOnline()
        {
            if (Service is not { } service)
                return;
            bool online = !_friends.IsOnline;
            _ = service.SendSetFriendOnlineStateAsync(online);
            _friends.SetOwnOnlineState(online);
        }

        private static void OpenChat(FriendEntry friend)
        {
            if (Service is { } service)
                _ = service.SendChatRoomCreateRequestAsync(friend.Name);
        }

        private static void ConfirmDelete(FriendEntry friend)
            => RequestDialog.Show($"Remove {friend.Name} from your friend list?",
                onAccept: () => { if (Service is { } service) _ = service.SendFriendDeleteAsync(friend.Name); });

        private void ConfirmDeleteLetters()
        {
            // The ticked letters, or the selected one when none is ticked.
            var doomed = new List<ushort>(_checked);
            if (doomed.Count == 0 && SelectedLetter is { } selected)
                doomed.Add(selected.Index);
            if (doomed.Count == 0)
                return;

            string question = doomed.Count == 1 && SelectedLetter is { } only && only.Index == doomed[0]
                ? $"Delete the letter \"{only.Subject}\" from {only.Sender}?"
                : doomed.Count == 1 ? "Delete the ticked letter?" : $"Delete the {doomed.Count} ticked letters?";
            RequestDialog.Show(question, onAccept: () =>
            {
                if (Service is not { } service)
                    return;
                foreach (ushort index in doomed)
                    _ = service.SendLetterDeleteRequestAsync(index);
                _checked.Clear();
            });
        }

        private void OpenWindow()
        {
            if (_selectedWindow is not { } window)
                return;
            window.Visible = true;
            window.BringToFront();
        }

        private void CloseWindow(UIControl? window)
        {
            if (window != null)
                Game?.CloseMessengerWindow(window);
            if (ReferenceEquals(window, _selectedWindow))
                _selectedWindow = null;
        }

        private void CloseAllWindows()
        {
            foreach ((string _, UIControl window) in new List<(string, UIControl)>(_windows))
                Game?.CloseMessengerWindow(window);
            _selectedWindow = null;
        }

        // ─────────────────────────────── Frame ───────────────────────────────

        protected override void OnLoaded()
        {
            if (Window == null || Movie == null)
                return;

            // The check box of the file is squeezed to a third of its width, the scripts of the file undo that.
            if (Resolve("cbRefuseTalk") is { } refuse)
                refuse.SetScale(1f, 1f);

            for (int i = 0; i < Rows; i++)
            {
                float y = RowY + RowPitch * i;
                Movie.Attach(Window, "dataGridItem_Server", "friend" + i, RowX, y);
                Movie.Attach(Window, "dataGridItem_Mail_renewal", "mail" + i, RowX, y);
                Movie.Attach(Window, "dataGridItem_Title", "window" + i, RowX, y);
            }

            if (Movie.Attach(Window, "MuScrollBar_001", "listScroll", ScrollX, RowY) is { } bar)
            {
                bar.Find("downArrow")?.MoveTo(0f, ListHeight - ArrowHeight);
                if (bar.Find("track") is { } track)
                    track.SetScale(1f, (ListHeight - 2f * ArrowHeight + 6f) / TrackArtHeight);
            }

            // The bands of the row under the mouse and of the selected row, below the rows.
            foreach (string title in new[] { "mcFriendTitle", "mcMailTitle", "mcWindowTitle" })
            {
                if (Resolve(title) is { } node)
                    node.Painter = PaintBands;
            }
        }

        private void PaintBands(GfxDrawContext context, GfxNode node, GfxMatrix world, float alpha)
        {
            GfxWindowButton[] rows = _tab switch { TabFriends => _friendRows, TabMail => _mailRows, _ => _windowRows };
            float top = RowY - node.Y;
            for (int i = 0; i < Rows; i++)
            {
                if (!rows[i].Visible)
                    continue;
                bool hovered = rows[i].Hovered || (_tab == TabMail && _mailChecks[i].Hovered);
                if (!hovered && !rows[i].Selected)
                    continue;
                float y = top + RowPitch * i;
                context.FillBox(world, new GfxRect(0f, y + 2f, RowWidth, y + RowPitch), (hovered ? HoverFill : SelectedFill) * alpha);
            }
        }

        public override void Update(GameTime gameTime)
        {
            _now = gameTime.TotalGameTime.TotalSeconds;
            if (Visible)
            {
                if (!Usable)
                {
                    Hide();
                    return;
                }

                Refresh();
                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                {
                    Scene?.ConsumeKeyboardEscape();
                    Hide();
                }
            }

            base.Update(gameTime);
        }

        private void Refresh()
        {
            _friendList = _friends.GetFriends();
            _letters = _friends.GetLetters();
            _windows = Game?.GetMessengerWindows() ?? Array.Empty<(string, UIControl)>();
            _checked.RemoveWhere(index => !HasLetter(index));
            if (_selectedWindow != null && !HasWindow(_selectedWindow))
                _selectedWindow = null;
            _scroll = Math.Clamp(_scroll, 0, Math.Max(0, RowCount - Rows));

            for (int i = 0; i < _tabs.Length; i++)
                _tabs[i].Selected = i == _tab;
            _refuse.Selected = !_friends.IsOnline;
            _checkAll.Visible = _tab == TabMail;
            _checkAll.Selected = _letters.Count > 0 && _checked.Count >= _letters.Count;

            ActionSpec[] actions = Actions();
            for (int i = 0; i < _actions.Length; i++)
            {
                _actions[i].Visible = i < actions.Length;
                if (i >= actions.Length)
                    continue;
                _actions[i].Caption = actions[i].Caption;
                _actions[i].Enabled = actions[i].Enabled;
            }

            for (int i = 0; i < Rows; i++)
            {
                int index = _scroll + i;
                _friendRows[i].Visible = _tab == TabFriends && index < _friendList.Count;
                _friendRows[i].Selected = _friendRows[i].Visible && _friendList[index].Name == _selectedFriend;
                _mailRows[i].Visible = _mailChecks[i].Visible = _tab == TabMail && index < _letters.Count;
                _mailRows[i].Selected = _mailRows[i].Visible && _letters[index].Index == _selectedLetter;
                _mailChecks[i].Selected = _mailRows[i].Visible && _checked.Contains(_letters[index].Index);
                _windowRows[i].Visible = _tab == TabWindows && index < _windows.Count;
                _windowRows[i].Selected = _windowRows[i].Visible && ReferenceEquals(_windows[index].Window, _selectedWindow);
            }

            _scrollUp.Enabled = _scroll > 0;
            _scrollDown.Enabled = _scroll < RowCount - Rows;
        }

        private bool HasLetter(ushort index)
        {
            foreach (LetterEntry letter in _letters)
            {
                if (letter.Index == index)
                    return true;
            }

            return false;
        }

        private bool HasWindow(UIControl window)
        {
            foreach ((string _, UIControl open) in _windows)
            {
                if (ReferenceEquals(open, window))
                    return true;
            }

            return false;
        }

        public override bool ProcessMouseScroll(int scrollDelta)
        {
            if (!Visible)
                return false;
            Scroll(-Math.Sign(scrollDelta));
            return true;
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;

            Show("mcFriendTitle", _tab == TabFriends);
            Show("slFriendList", _tab == TabFriends);
            Show("mcMailTitle", _tab == TabMail);
            Show("slMailBox", _tab == TabMail);
            Show("mcWindowTitle", _tab == TabWindows);
            Show("slWindowList", _tab == TabWindows);

            for (int i = 0; i < Rows; i++)
            {
                int index = _scroll + i;
                if (_tab == TabFriends && index < _friendList.Count)
                {
                    FriendEntry friend = _friendList[index];
                    Color colour = friend.IsOnline ? Online : Offline;
                    Set("friend" + i + ".textField1", friend.Name, colour);
                    Set("friend" + i + ".textField2", friend.IsOnline ? "Server " + (friend.ServerId + 1) : "Offline", colour);
                }
                else if (_tab == TabMail && index < _letters.Count)
                {
                    LetterEntry letter = _letters[index];
                    Color colour = letter.IsRead ? Seen : Online;
                    Set("mail" + i + ".textField1", letter.Sender, colour);
                    Set("mail" + i + ".textField2", Day(letter.Timestamp), colour);
                    Set("mail" + i + ".textField3", letter.Subject, colour);

                    // The envelope of the row: closed until the letter is read.
                    Resolve("mail" + i + ".cbButton.mcMail")?.GotoFrame(letter.IsRead ? 1 : 0);
                }
                else if (_tab == TabWindows && index < _windows.Count)
                {
                    Set("window" + i + ".textField1", _windows[index].Title, Online);
                }
            }

            if (Resolve("listScroll") is { } bar)
            {
                int total = RowCount;
                bar.Visible = total > Rows;
                if (bar.Visible && bar.Find("thumb") is { } thumb)
                {
                    float travel = ListHeight - 2f * ArrowHeight - ThumbHeight;
                    thumb.MoveTo(thumb.X, ArrowHeight + travel * _scroll / Math.Max(1, total - Rows));
                }
            }
        }

        /// <summary>The day of a letter, without the time of day the server sends along.</summary>
        private static string Day(string timestamp)
        {
            int space = timestamp.IndexOf(' ');
            return space > 0 ? timestamp[..space] : timestamp;
        }

        private void Show(string path, bool visible)
        {
            if (Resolve(path) is { } node)
                node.Visible = visible;
        }

        private void Set(string path, string? text, Color colour)
        {
            if (Resolve(path) is not { } node)
                return;
            node.Text = text;
            node.TextColor = colour;
        }
    }
}
