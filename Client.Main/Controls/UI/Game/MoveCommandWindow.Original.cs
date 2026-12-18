#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Client.Main.Controls.UI.Gfx;
using Client.Main.Core.Client;
using Client.Main.Controls.UI.Ornate;
using Client.Main.Models;
using Microsoft.Xna.Framework;

namespace Client.Main.Controls.UI.Game
{
    /// <summary>
    /// The game's own Move window: <c>mcMoveCommand</c> of <c>Data/Interface/GFx/MoveCommand</c>. The rows of the
    /// map list and of the favourites are instances of the file's row symbol, filled from the warp list.
    /// </summary>
    public partial class MoveCommandWindow
    {
        private const string OriginalMovieName = "MoveCommand";
        private static readonly Point OriginalStageSize = new(378, 556);
        private const int OriginalRows = 14;
        private const int OriginalFavoriteRows = 5;

        private static bool? _originalAvailable;

        private OriginalWindow? _original;
        private bool _originalSortByName;
        private readonly HashSet<int> _originalFavorites = new();

        private static bool IsOriginal =>
            UiThemeManager.CurrentId == UiThemeId.Original && (_originalAvailable ??= GfxMovie.Exists(OriginalMovieName));

        /// <summary>The themes that draw the window themselves, without the labels and scrollbar of the classic one.</summary>
        private static bool IsImmediate => IsModern || IsOriginal;

        private void EnsureOriginalWindow()
        {
            if (_original != null)
                return;
            _original = new OriginalWindow(this);
            Controls.Add(_original);
        }

        private void SortOriginal()
        {
            _currentlyDisplayableMaps = (_originalSortByName
                ? _currentlyDisplayableMaps.OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase)
                : _currentlyDisplayableMaps.OrderBy(m => m.RequiredLevel).ThenBy(m => m.Index)).ToList();
        }

        private void ToggleOriginalSort()
        {
            _originalSortByName = !_originalSortByName;
            SortOriginal();
            _currentScrollOffset = 0;
        }

        private void UpdateOriginal(CharacterState? state)
        {
            for (int i = 0; i < _currentlyDisplayableMaps.Count; i++)
            {
                MoveCommandInfo map = _currentlyDisplayableMaps[i];
                map.CanMove = CanPlayerMoveTo(map, state);
                _currentlyDisplayableMaps[i] = map;
            }
        }

        private void WarpOriginal(MoveCommandInfo map)
        {
            if (!map.CanMove)
                return;
            MapWarpRequested?.Invoke(map.Index, map.DisplayName);
            Visible = false;
        }

        private sealed class OriginalWindow : GfxWindowControl
        {
            // Stage pixels of the file: the list boxes and the row symbol (295 x 16.5).
            private const float RowX = 27f, RowsY = 114f, FavoritesY = 387f, RowHeight = 16.5f;
            private const float ThumbTop = 12f, ThumbTravel = 138f;

            private static readonly Color Unreachable = new(200, 70, 60);
            private static readonly Color Reachable = new(214, 214, 214);
            private static readonly Color Highlight = new(255, 192, 0);

            private readonly MoveCommandWindow _owner;
            private readonly GfxWindowButton[] _rows = new GfxWindowButton[OriginalRows];
            private readonly GfxWindowButton[] _checks = new GfxWindowButton[OriginalRows];
            private readonly GfxWindowButton[] _favorites = new GfxWindowButton[OriginalFavoriteRows];
            private readonly GfxWindowButton[] _favoriteChecks = new GfxWindowButton[OriginalFavoriteRows];
            private readonly GfxWindowButton _sort;
            private readonly List<MoveCommandInfo> _favoriteMaps = new();

            public OriginalWindow(MoveCommandWindow owner)
                : base(OriginalMovieName, "g_mcMoveCommand.mcMoveCommand", OriginalStageSize)
            {
                _owner = owner;

                SetText("tfTitle.textField", "Move");
                SetText("tfStrife.textField", "Battle");
                SetText("tfMapName.textField", "Map");
                SetText("tfLimitLv.textField", "Level");
                SetText("tfReqZen.textField", "Zen");
                SetText("tfFavorite.textField", "Favorite");
                SetText("tfFavorTitle.textField", "Favorites");

                for (int i = 0; i < OriginalRows; i++)
                {
                    int row = i;
                    _rows[i] = AddButton("row" + i, null, () => ClickRow(row));
                }

                for (int i = 0; i < OriginalFavoriteRows; i++)
                {
                    int row = i;
                    _favorites[i] = AddButton("favorite" + i, null, () => ClickFavorite(row));
                }

                // The check boxes come after the rows they sit on, so the pointer finds them first.
                for (int i = 0; i < OriginalRows; i++)
                {
                    int row = i;
                    _checks[i] = AddButton($"row{i}.btnCheck", null, () => ToggleFavorite(MapAt(row)));
                }

                for (int i = 0; i < OriginalFavoriteRows; i++)
                {
                    int row = i;
                    _favoriteChecks[i] = AddButton($"favorite{i}.btnCheck", null, () => ToggleFavorite(FavoriteAt(row)));
                }

                _sort = AddButton("dmSortOrder", "By Level", owner.ToggleOriginalSort);
                AddButton("sbMapCommand.upArrow", null, () => owner.ScrollOrnate(-1));
                AddButton("sbMapCommand.downArrow", null, () => owner.ScrollOrnate(1));
                AddButton("btnClose", "Close", owner.ToggleVisibility);
                // The map view of the whole continent is not in the client yet.
                AddButton("btnShowMap", "Map", null).Enabled = false;
            }

            protected override void OnLoaded()
            {
                if (Window == null || Movie == null)
                    return;
                for (int i = 0; i < OriginalRows; i++)
                    Movie.Attach(Window, "MapListItemRenderer", "row" + i, RowX, RowsY + RowHeight * i);
                for (int i = 0; i < OriginalFavoriteRows; i++)
                    Movie.Attach(Window, "MapListItemRenderer", "favorite" + i, RowX, FavoritesY + RowHeight * i);
            }

            private MoveCommandInfo? MapAt(int row)
            {
                int index = _owner._currentScrollOffset + row;
                return index >= 0 && index < _owner._currentlyDisplayableMaps.Count ? _owner._currentlyDisplayableMaps[index] : null;
            }

            private MoveCommandInfo? FavoriteAt(int row) => row < _favoriteMaps.Count ? _favoriteMaps[row] : null;

            private void ClickRow(int row)
            {
                if (MapAt(row) is { } map)
                    _owner.WarpOriginal(map);
            }

            private void ClickFavorite(int row)
            {
                if (FavoriteAt(row) is { } map)
                    _owner.WarpOriginal(map);
            }

            private void ToggleFavorite(MoveCommandInfo? map)
            {
                if (map == null)
                    return;
                if (!_owner._originalFavorites.Remove(map.Value.Index))
                    _owner._originalFavorites.Add(map.Value.Index);
            }

            public override void Update(GameTime gameTime)
            {
                _favoriteMaps.Clear();
                foreach (MoveCommandInfo map in _owner._currentlyDisplayableMaps)
                {
                    if (_owner._originalFavorites.Contains(map.Index) && _favoriteMaps.Count < OriginalFavoriteRows)
                        _favoriteMaps.Add(map);
                }

                for (int i = 0; i < OriginalRows; i++)
                    Arrange(_rows[i], _checks[i], MapAt(i));
                for (int i = 0; i < OriginalFavoriteRows; i++)
                    Arrange(_favorites[i], _favoriteChecks[i], FavoriteAt(i));

                _sort.Caption = _owner._originalSortByName ? "By Name" : "By Level";
                base.Update(gameTime);
            }

            private void Arrange(GfxWindowButton row, GfxWindowButton check, MoveCommandInfo? map)
            {
                row.Visible = check.Visible = map != null;
                if (map == null)
                    return;
                row.Enabled = map.Value.CanMove;
                check.Selected = _owner._originalFavorites.Contains(map.Value.Index);
            }

            protected override void OnBeforeDraw()
            {
                var state = _owner._networkManager.GetCharacterState();
                for (int i = 0; i < OriginalRows; i++)
                    Fill(_rows[i], MapAt(i), state);
                for (int i = 0; i < OriginalFavoriteRows; i++)
                    Fill(_favorites[i], FavoriteAt(i), state);

                // The thumb stands where the list is.
                if (Resolve("sbMapCommand") is { } bar)
                {
                    int hidden = Math.Max(0, _owner._currentlyDisplayableMaps.Count - OriginalRows);
                    bar.Visible = hidden > 0;
                    if (hidden > 0 && bar.Find("thumb") is { } thumb)
                        thumb.MoveTo(thumb.X, ThumbTop + ThumbTravel * _owner._currentScrollOffset / hidden);
                }
            }

            private void Fill(GfxWindowButton row, MoveCommandInfo? info, CharacterState? state)
            {
                if (row.Node is not { } node || info is not { } map)
                    return;

                int level = _owner.EffectiveRequiredLevel(map, state);
                bool levelOk = state != null && state.Level >= level && state.MasterLevel >= map.RequiredMasterLevel;
                bool zenOk = state != null && state.InventoryZen >= map.RequiredZen;
                Color name = !map.CanMove ? Unreachable : row.Hovered ? Highlight : Reachable;

                Set(node, "textField1", map.IsStrifeMap ? "Battle" : null, Unreachable);
                Set(node, "textField2", FormatMapName(map), name);
                Set(node, "textField3", FormatRequiredLevel(map, level), levelOk ? name : Unreachable);
                Set(node, "textField4", map.RequiredZen == 0 ? "-" : OrnateItemUi.FormatZenShort(map.RequiredZen), zenOk ? name : Unreachable);
            }

            private static void Set(GfxNode row, string field, string? text, Color color)
            {
                if (row.Find(field) is not { } node)
                    return;
                node.Text = text;
                node.TextColor = color;
            }
        }
    }
}
