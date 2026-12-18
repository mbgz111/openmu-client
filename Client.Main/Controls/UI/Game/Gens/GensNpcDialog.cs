#nullable enable
using System.Collections.Generic;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using MUnique.OpenMU.Network.Packets.ClientToServer;

namespace Client.Main.Controls.UI.Game.Gens
{
    /// <summary>
    /// Conversation with a gens steward (Duprian or Vanert) for the Original interface, where the gens window
    /// only shows information: joining, leaving and the reward are choices of the game's own NPC dialog.
    /// </summary>
    public sealed class GensNpcDialog : NpcDialogWindowBase
    {
        private static GensNpcDialog? _instance;

        private GensManager? _gens;
        private GensType _npcGens = GensType.Undefined;

        private GensNpcDialog() : base(90, 4)
        {
            AddButton(0, 0, 1, () => "Join " + Name(_npcGens), () => _gens is { IsMember: false }, Join);
            AddButton(1, 0, 1, () => "Leave the gens", () => _gens is { IsMember: true }, Leave);
            AddButton(2, 0, 1, () => "Claim the reward", () => _gens is { IsMember: true }, Reward);
            AddCloseButton(3, 0, 1);
        }

        public static GensNpcDialog Instance => _instance ??= new GensNpcDialog();

        protected override string Title => Name(_npcGens);

        public override IReadOnlyList<string> BodyLines => _gens is { IsMember: true } gens
            ? [GameText(3091, "Gens") + ": " + Name(gens.Gens), FormatNumber(2994, "Contribution: %lu", gens.Contribution)]
            : [GameText(3094, "You have not joined a gens.")];

        /// <summary>Opens the conversation with the steward of the given gens.</summary>
        public void Open(GensManager gens, GensType npcGens)
        {
            _gens = gens;
            _npcGens = npcGens;
            StatusText = null;
            Show();
        }

        internal static string GameText(int key, string fallback)
        {
            string text = GlobalText.Get(key);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }

        /// <summary>A text of the game with one number in it (%d, %u or %lu).</summary>
        internal static string FormatNumber(int key, string fallback, uint value)
        {
            string text = GameText(key, fallback);
            foreach (string mark in new[] { "%lu", "%u", "%d" })
            {
                int at = text.IndexOf(mark, System.StringComparison.Ordinal);
                if (at >= 0)
                    return text[..at] + value + text[(at + mark.Length)..];
            }

            return text;
        }

        internal static string Name(GensType gens) => gens switch
        {
            GensType.Duprian => GameText(3092, "Duprian"),
            GensType.Vanert => GameText(3093, "Vanert"),
            _ => GameText(3091, "Gens"),
        };

        private void Join()
        {
            if (_npcGens != GensType.Undefined)
                _ = MuGame.Network?.GetCharacterService()?.SendGensJoinRequestAsync(_npcGens);
        }

        private void Leave() => RequestDialog.Show("Do you really want to leave the gens?",
            onAccept: () => _ = MuGame.Network?.GetCharacterService()?.SendGensLeaveRequestAsync());

        private void Reward()
        {
            if (_gens is { IsMember: true } gens)
                _ = MuGame.Network?.GetCharacterService()?.SendGensRewardRequestAsync(gens.Gens);
        }
    }
}
