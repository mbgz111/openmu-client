#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Controllers;
using Client.Main.Core.Client;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game.Party
{
    /// <summary>
    /// The game's own party list (Original interface): <c>g_mcPartyFrame</c> of <c>Data/Interface/GFx/PartyFrame</c>,
    /// five member slots on the right edge of the screen with name, life bar, the crown of the leader and the
    /// button that leaves the party (or, for the leader, sends a member away); the button of the top bar folds the list.
    /// </summary>
    internal sealed class OriginalPartyFrame : GfxWindowControl
    {
        private const string MovieName = "PartyFrame";
        private const string SlotPath = "mcPartySideMenu.mcPartyMember";
        private const int Slots = 5;

        // Stage pixels of the file: the frame stands 150 from the right edge and 57 from the top of the 1024 stage;
        // the slots start at 17 and follow each other every 60.
        private const int StageWidth = 150, StageRight = 150, StageTop = 57;
        private const int SlotTop = 17, SlotPitch = 60, SlotHeight = 42;
        private const double RefreshSeconds = 0.25, RequestSeconds = 5.0;

        private static bool? _available;

        private readonly GfxWindowButton[] _leave = new GfxWindowButton[Slots];
        private readonly GfxWindowButton _minimize;
        private bool _minimized;
        private List<PartyMemberInfo> _members = new();
        private double _sinceRefresh = RefreshSeconds, _sinceRequest;

        public OriginalPartyFrame()
            : base(MovieName, "g_mcPartyFrame", new Point(StageWidth, SlotTop + Slots * SlotPitch))
        {
            Visible = false;

            // The menu of the leader (move to a member, hand the party over) lies over the list until it is asked for.
            Hide("mcPartyCommand");
            _minimize = AddButton("mcPartySideMenu.btnMinimize", null, () => _minimized = !_minimized);
            for (int i = 0; i < Slots; i++)
            {
                int slot = i;
                _leave[i] = AddButton(SlotPath + (i + 1) + ".btnLeave", null, () => Leave(slot));
            }
        }

        /// <summary>True when the Original interface is on and the game data has the party list.</summary>
        public static bool Usable =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_available ??= GfxMovie.Exists(MovieName));

        private static bool IsMe(PartyMemberInfo member)
        {
            CharacterState? state = MuGame.Network?.GetCharacterState();
            if (state == null)
                return false;
            if (!string.IsNullOrEmpty(member.Name) && !string.IsNullOrEmpty(state.Name))
                return string.Equals(member.Name, state.Name, StringComparison.OrdinalIgnoreCase);
            return member.Id != 0 && member.Id == state.Id;
        }

        private void Leave(int slot)
        {
            if (slot < _members.Count)
                _ = MuGame.Network?.GetCharacterService()?.SendPartyKickRequestAsync(_members[slot].Index);
        }

        public override void Update(GameTime gameTime)
        {
            double elapsed = gameTime.ElapsedGameTime.TotalSeconds;
            _sinceRefresh += elapsed;
            if (_sinceRefresh >= RefreshSeconds)
            {
                _sinceRefresh = 0;
                _members = Usable
                    ? MuGame.Network?.GetPartyManager()?.GetPartyMembers().Take(Slots).ToList() ?? new List<PartyMemberInfo>()
                    : new List<PartyMemberInfo>();
            }

            int count = _members.Count;
            Visible = count > 1;
            if (Visible)
            {
                // The server sends life and place of the members only on request.
                _sinceRequest += elapsed;
                if (_sinceRequest >= RequestSeconds)
                {
                    _sinceRequest = 0;
                    _ = MuGame.Network?.GetCharacterService()?.RequestPartyListAsync();
                }

                // The control covers the slots in use only, so a click below them reaches the world.
                ControlSize = new Point(StageWidth, _minimized ? SlotTop : SlotTop + (count - 1) * SlotPitch + SlotHeight);
                ViewSize = ControlSize;
                X = UiScaler.VirtualSize.X - (int)MathF.Round(StageRight * GfxMovie.InterfaceScale);
                Y = (int)MathF.Round(StageTop * GfxMovie.InterfaceScale);

                bool leader = count > 0 && IsMe(_members[0]);
                for (int i = 0; i < Slots; i++)
                    _leave[i].Visible = !_minimized && i < count && (leader || IsMe(_members[i]));
                _minimize.Selected = _minimized;
            }

            base.Update(gameTime);
        }

        protected override void OnBeforeDraw()
        {
            for (int i = 0; i < Slots; i++)
            {
                if (Resolve(SlotPath + (i + 1)) is not { } slot)
                    continue;

                slot.Visible = !_minimized && i < _members.Count;
                if (!slot.Visible)
                    continue;

                PartyMemberInfo member = _members[i];
                if (slot.Find("tfName.textField") is { } name)
                    name.Text = member.Name;
                if (slot.Find("tfChannel.textField") is { } channel)
                    channel.Text = null;

                // The bars have one frame for every percent; the server tells no mana of the members.
                slot.Find("pbHPBar")?.GotoFrame((int)MathF.Round(Math.Clamp(member.HealthPercentage, 0f, 1f) * 100f));
                slot.Find("pbMpBar")?.GotoFrame(100);

                // The first member leads the party.
                if (slot.Find("mcCrown") is { } crown)
                    crown.Visible = i == 0;
                if (slot.Find("mcSkill") is { } buffs)
                    buffs.Visible = false;
                if (slot.Find("btnMember.textField") is { } hidden)
                    hidden.Text = null;
            }
        }

        /// <summary>Only the leave buttons use a click; the rest of the list lets it through to the world.</summary>
        public override bool OnClick() => Buttons.Any(button => button.Hovered);
    }
}
