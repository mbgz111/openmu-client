#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Data.GFX;
using Client.Main.Controllers;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Controls.UI.Game.Guild
{
    /// <summary>
    /// The game's own guild window (Original interface): <c>mcGuildInfo</c> of
    /// <c>Data/Interface/GFx/GuildInfoFrame</c> with its four tabs: guild (mark, score, members, rival, notice),
    /// members (list with position and server), union and rival guilds. The rows of the lists are the row symbols
    /// of the file; what the server cannot do yet is shown disabled.
    /// </summary>
    internal sealed class OriginalGuildInfoWindow : GfxWindowControl
    {
        private const string MovieName = "GuildInfoFrame";
        private const int TabInfo = 0, TabMember = 1, TabUnion = 2, TabRival = 3;

        // Stage pixels of the file: the member list starts at (38, 225), the guild lists at (43, 229).
        private const int MemberRows = 10, GuildRows = 8;
        private const float MemberRowX = 38f, MemberRowY = 226f, MemberRowPitch = 19f;
        private const float GuildRowX = 43f, GuildRowY = 230f, GuildRowPitch = 24f;

        private static bool? _available;

        private readonly GuildManager _guilds;
        private readonly CharacterState _state;
        private readonly GfxWindowButton[] _tabs = new GfxWindowButton[4];
        private readonly GfxWindowButton[] _memberRows = new GfxWindowButton[MemberRows];
        private readonly GfxWindowButton[] _unionRows = new GfxWindowButton[GuildRows];
        private readonly GfxWindowButton _leave, _kick, _removeUnion, _appoint, _release;
        private IReadOnlyList<GuildMemberInfo> _members = Array.Empty<GuildMemberInfo>();
        private int _tab;
        private int _scroll;
        private string? _selectedMember;
        private string? _selectedUnion;

        public OriginalGuildInfoWindow(GuildManager guilds, CharacterState state)
            : base(MovieName, "g_mcGuildInfo.mcGuildInfo", new Point(327, 639))
        {
            _guilds = guilds;
            _state = state;
            Visible = false;
            DragPath = "btnDrag";

            SetText("tfTitle.textField", "Guild");
            SetText("btnDrag.textField", null);
            AddButton("btnClose", null, Hide);
            _tabs[TabInfo] = AddButton("btnToggleInfo", "Guild", () => SelectTab(TabInfo));
            _tabs[TabMember] = AddButton("btnToggleMember", "Member", () => SelectTab(TabMember));
            _tabs[TabUnion] = AddButton("btnToggleUnion", "Union", () => SelectTab(TabUnion));
            _tabs[TabRival] = AddButton("btnToggleRival", "Rival", () => SelectTab(TabRival));

            // Guild tab.
            SetText("mcInfo.tfGuildPoint.textField", "Score");
            SetText("mcInfo.tfGuildMemberNum.textField", "Members");
            SetText("mcInfo.tfRivalGuild.textField", "Rival");
            SetText("mcInfo.tfNotice.textField", "Notice");
            Hide("mcInfo.sbGuildNotice");
            _leave = AddButton("mcInfo.btnDisband", "Leave", ConfirmLeave);

            // Member tab.
            SetText("mcMember.tfMemberName.textField", "Name");
            SetText("mcMember.tfMemberPosition.textField", "Position");
            SetText("mcMember.tfMemberServer.textField", "Server");
            SetText("mcMember.slMember.textField", null);
            AddButton("mcMember.sbMember.upArrow", null, () => Scroll(-1));
            AddButton("mcMember.sbMember.downArrow", null, () => Scroll(1));
            _appoint = AddButton("mcMember.btnPosition", Words(1307, "Position"), OpenPosition);
            _release = AddButton("mcMember.btnClear", Words(1309, "Release"), ConfirmRelease);
            _kick = AddButton("mcMember.btnFire", "Kick", ConfirmKick);
            for (int i = 0; i < MemberRows; i++)
            {
                int row = i;
                _memberRows[i] = AddButton("mcMember.member" + i, null, () => _selectedMember = MemberAt(row)?.Name);
            }

            // Union tab.
            SetText("mcUnion.tfUnionName.textField", "Guild");
            SetText("mcUnion.tfUnionMemNum.textField", "Members");
            SetText("mcUnion.slUnion.textField", null);
            SetText("mcUnionNone.taUnionMent.textField", "Your guild is not in a union.");
            _removeUnion = AddButton("mcUnion.btnUnionDisbandGuild", "Remove", ConfirmRemoveUnion);
            AddButton("mcUnion.btnUnionDisbandUnion", "Disband", null).Enabled = false;
            for (int i = 0; i < GuildRows; i++)
            {
                int row = i;
                _unionRows[i] = AddButton("mcUnion.union" + i, null, () => _selectedUnion = UnionAt(row)?.Name);
            }

            // Rival tab: hostility is asked from the other guild's master in the world, not from this list.
            SetText("mcRival.tfRivalName.textField", "Guild");
            SetText("mcRival.tfRivalMemNum.textField", "Members");
            SetText("mcRival.slRival.textField", null);
            AddButton("mcRival.btnRivalAdd", "Add", null).Enabled = false;
            AddButton("mcRival.btnRivalDelete", "Delete", null).Enabled = false;

            _guilds.GuildInfoChanged += OnGuildChanged;
        }

        /// <summary>True when the Original interface is on and the game data has the window.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private string OwnName => _state.Name ?? string.Empty;

        public override void Dispose()
        {
            _guilds.GuildInfoChanged -= OnGuildChanged;
            base.Dispose();
        }

        private void OnGuildChanged()
        {
            MuGame.ScheduleOnMainThread(() =>
            {
                if (Visible && _guilds.HasGuild)
                    RequestData();
            });
        }

        public void Show()
        {
            _scroll = 0;
            _selectedMember = null;
            _selectedUnion = null;

            // Where the stage of the file has it: on the right, below the top bar.
            Align = ControlAlign.None;
            X = UiScaler.VirtualSize.X - (int)MathF.Round((1024f - 600f) * GfxMovie.InterfaceScale);
            Y = (int)MathF.Round(25f * GfxMovie.InterfaceScale);
            Visible = true;
            BringToFront();
            RequestData();
            if (_tab == TabUnion)
                RequestAllianceList();
        }

        public void Hide()
        {
            Visible = false;
            OriginalGuildPositionWindow.CloseIfOpen();
        }

        public void Toggle()
        {
            if (Visible)
                Hide();
            else
                Show();
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            _scroll = 0;
            if (tab == TabUnion)
                RequestAllianceList();
        }

        private void RequestData()
        {
            if (!_guilds.HasGuild || MuGame.Network?.GetCharacterService() is not { } service)
                return;
            _ = service.SendGuildListRequestAsync();
            if (_guilds.ShouldRequestGuild(_guilds.OwnGuildId))
                _ = service.SendGuildInfoRequestAsync(_guilds.OwnGuildId);
        }

        private void RequestAllianceList()
        {
            if (_guilds.HasGuild)
                _ = MuGame.Network?.GetCharacterService()?.SendAllianceListRequestAsync();
        }

        private GuildMemberInfo? MemberAt(int row)
        {
            int index = _scroll + row;
            return index >= 0 && index < _members.Count ? _members[index] : null;
        }

        private AllianceGuildInfo? UnionAt(int row) =>
            row >= 0 && row < _guilds.AllianceGuilds.Count ? _guilds.AllianceGuilds[row] : null;

        private GuildMemberInfo? SelectedMember() => _members.FirstOrDefault(member => member.Name == _selectedMember);

        private void Scroll(int rows) => _scroll = Math.Clamp(_scroll + rows, 0, Math.Max(0, _members.Count - MemberRows));

        private void ConfirmLeave()
        {
            string guild = _guilds.OwnGuild?.Name ?? "the guild";
            RequestDialog.Show(_guilds.IsGuildMaster
                    ? $"Do you really want to disband {guild}? All members will be removed."
                    : $"Do you really want to leave {guild}?",
                onAccept: () => SendKick(OwnName));
        }

        private void ConfirmKick()
        {
            if (SelectedMember() is { } member)
                RequestDialog.Show($"Remove {member.Name} from the guild?", onAccept: () => SendKick(member.Name));
        }

        private static string Words(int key, string fallback) =>
            Client.Main.Core.Utilities.GlobalText.Get(key) is { Length: > 0 } text ? text : fallback;

        /// <summary>The position window of the game for the selected member (guild master only).</summary>
        private void OpenPosition()
        {
            if (!_guilds.IsGuildMaster || SelectedMember() is not { } member || member.Role == GuildMemberRole.GuildMaster)
                return;
            if (!OriginalGuildPositionWindow.TryShow(Scene as Client.Main.Scenes.BaseScene, member.Name, member.Role, SendRole))
                RequestDialog.Show($"Appoint {member.Name} as battle master?", onAccept: () => SendRole(member.Name, GuildMemberRole.BattleMaster));
        }

        /// <summary>Takes the position of the selected member away after the question of the game (texts 1367, 1369).</summary>
        private void ConfirmRelease()
        {
            if (!_guilds.IsGuildMaster || SelectedMember() is not { } member || !HasPosition(member))
                return;
            string name = member.Name;
            RequestDialog.Show(Words(1367, "Character '%s'").Replace("%s", name) + "\n" + Words(1369, "Would you like to release?"),
                onAccept: () => SendRole(name, GuildMemberRole.NormalMember));
        }

        private static bool HasPosition(GuildMemberInfo member) =>
            member.Role == GuildMemberRole.BattleMaster || member.Role == OriginalGuildPositionWindow.AssistantMaster;

        /// <summary>The server sends no answer to the change, so the member list is read again a moment later.</summary>
        private static void SendRole(string name, GuildMemberRole role)
        {
            if (name.Length == 0 || MuGame.Network?.GetCharacterService() is not { } service)
                return;
            _ = service.SendGuildRoleAssignAsync(name, role);
            _ = System.Threading.Tasks.Task.Delay(700).ContinueWith(_ => service.SendGuildListRequestAsync());
        }

        private static void SendKick(string name)
        {
            if (name.Length > 0)
                _ = MuGame.Network?.GetCharacterService()?.SendGuildKickPlayerAsync(name, string.Empty);
        }

        private void ConfirmRemoveUnion()
        {
            if (GuildInfoWindow.GetRemovableAllianceGuild(_guilds, _selectedUnion) is not { } guild)
                return;
            string text = guild == _guilds.OwnGuild?.Name ? "Do you really want to leave the alliance?" : $"Remove {guild} from the alliance?";
            RequestDialog.Show(text, onAccept: () => _ = MuGame.Network?.GetCharacterService()?.SendRemoveAllianceGuildAsync(guild));
        }

        protected override void OnLoaded()
        {
            if (Window == null || Movie == null)
                return;

            if (Resolve("mcMember") is { } members)
            {
                for (int i = 0; i < MemberRows; i++)
                    Movie.Attach(members, "MemberListItemRenderer", "member" + i, MemberRowX, MemberRowY + MemberRowPitch * i);
            }

            foreach ((string group, string name) in new[] { ("mcUnion", "union"), ("mcRival", "rival") })
            {
                if (Resolve(group) is not { } list)
                    continue;
                for (int i = 0; i < GuildRows; i++)
                    Movie.Attach(list, "GuildListItemRenderer", name + i, GuildRowX, GuildRowY + GuildRowPitch * i);
            }
        }

        public override void Update(GameTime gameTime)
        {
            if (Visible)
            {
                if (!Usable)
                {
                    Hide();
                    return;
                }

                _members = _guilds.HasGuild ? _guilds.GetMembers() : Array.Empty<GuildMemberInfo>();
                _scroll = Math.Clamp(_scroll, 0, Math.Max(0, _members.Count - MemberRows));
                bool master = _guilds.IsGuildMaster;

                for (int i = 0; i < _tabs.Length; i++)
                    _tabs[i].Selected = i == _tab;

                _leave.Caption = master ? "Disband" : "Leave";
                _leave.Enabled = _guilds.HasGuild;
                GuildMemberInfo? chosen = SelectedMember();
                _kick.Enabled = master && chosen != null && chosen.Role != GuildMemberRole.GuildMaster;
                _appoint.Enabled = _kick.Enabled;
                _release.Enabled = master && chosen != null && HasPosition(chosen);
                _removeUnion.Caption = _selectedUnion != null && _selectedUnion == _guilds.OwnGuild?.Name ? "Leave" : "Remove";
                _removeUnion.Enabled = GuildInfoWindow.GetRemovableAllianceGuild(_guilds, _selectedUnion) != null;

                for (int i = 0; i < MemberRows; i++)
                {
                    GuildMemberInfo? member = MemberAt(i);
                    _memberRows[i].Visible = member != null;
                    _memberRows[i].Selected = member != null && member.Name == _selectedMember;
                }

                for (int i = 0; i < GuildRows; i++)
                {
                    AllianceGuildInfo? guild = UnionAt(i);
                    _unionRows[i].Visible = guild != null;
                    _unionRows[i].Selected = guild != null && guild.Name == _selectedUnion;
                }

                if (MuGame.Instance.Keyboard.IsKeyDown(Keys.Escape) && MuGame.Instance.PrevKeyboard.IsKeyUp(Keys.Escape))
                    Hide();
            }

            base.Update(gameTime);
        }

        public override bool ProcessMouseScroll(int scrollDelta)
        {
            if (!Visible || _tab != TabMember)
                return false;
            Scroll(-Math.Sign(scrollDelta));
            return true;
        }

        protected override void OnBeforeDraw()
        {
            if (Window == null)
                return;

            GuildInfo? guild = _guilds.OwnGuild;
            bool union = _guilds.AllianceGuilds.Count > 0;
            Show("mcInfo", _tab == TabInfo);
            Show("mcMember", _tab == TabMember);
            Show("mcUnion", _tab == TabUnion && union);
            Show("mcUnionNone", _tab == TabUnion && !union);
            Show("mcRival", _tab == TabRival);

            string? master = _members.FirstOrDefault(member => member.Role == GuildMemberRole.GuildMaster)?.Name;
            Text("taGuildInfo.textField", !_guilds.HasGuild ? "You are not in a guild."
                : master != null ? "Guild Master: " + master : guild?.Name);

            switch (_tab)
            {
                case TabInfo:
                    DrawMark(Resolve("mcInfo.mcGuildMark"), guild?.Mark);
                    Text("mcInfo.tfGuildName.textField", guild?.Name);
                    Text("mcInfo.tfGuildPointValue.textField", _guilds.HasGuild ? _guilds.TotalScore.ToString() : null);
                    Text("mcInfo.tfGuildMemberNumValue.textField", _guilds.HasGuild ? _members.Count.ToString() : null);
                    Text("mcInfo.tfRivalGuildValue.textField", _guilds.RivalGuildName);
                    Text("mcInfo.taGuildNotice.textField", null);
                    break;

                case TabMember:
                    for (int i = 0; i < MemberRows; i++)
                    {
                        if (MemberAt(i) is not { } member || _memberRows[i].Node is not { } row)
                            continue;
                        if (row.Find("textField1") is { } name)
                            name.Text = member.Name;
                        if (row.Find("textField2") is { } position)
                            position.Text = OriginalGuildPositionWindow.PositionName(member.Role);
                        if (row.Find("textField3") is { } server)
                            server.Text = member.IsOnline ? (member.ServerId + 1).ToString() : "-";
                    }

                    break;

                case TabUnion:
                    for (int i = 0; i < GuildRows; i++)
                    {
                        if (UnionAt(i) is { } ally && _unionRows[i].Node is { } row)
                            FillGuildRow(row, ally.Name, ally.MemberCount.ToString(), ally.Mark);
                    }

                    break;

                case TabRival:
                    for (int i = 0; i < GuildRows; i++)
                    {
                        if (Resolve("mcRival.rival" + i) is not { } row)
                            continue;
                        row.Visible = i == 0 && _guilds.RivalGuildName.Length > 0;
                        if (row.Visible)
                            FillGuildRow(row, _guilds.RivalGuildName, null, null);
                    }

                    break;
            }
        }

        private static void FillGuildRow(GfxNode row, string name, string? members, byte[]? mark)
        {
            if (row.Find("textField1") is { } first)
                first.Text = name;
            if (row.Find("textField2") is { } second)
                second.Text = members;
            DrawMark(row.Find("mcGuildMark"), mark);
        }

        /// <summary>The 8x8 blocks of a guild mark: each block has one frame for every colour of the palette.</summary>
        private static void DrawMark(GfxNode? mark, byte[]? colours)
        {
            if (mark == null)
                return;
            mark.Visible = colours != null;
            if (colours == null)
                return;
            for (int i = 0; i < GuildInfo.MarkSize * GuildInfo.MarkSize && i < colours.Length; i++)
                mark.Find("mcBlock" + (i + 1))?.GotoFrame(colours[i] & 0x0F);
        }

        private void Text(string path, string? text)
        {
            if (Resolve(path) is { } node)
                node.Text = text;
        }

        private void Show(string path, bool visible)
        {
            if (Resolve(path) is { } node)
                node.Visible = visible;
        }
    }
}
