using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using Wiz;
using Wiz.CombatEffects;
using Wiz.Enemies;
using Wiz.Tooltips;
using Wiz.UI;
using Wiz.UserData;
using Wiz.WorldMap;
using Wiz.WorldMap.Data;
using WrathAccess.UI.Graph;

namespace AccessMod
{
    /// <summary>The map of an act, row by row with the way ahead upwards, as it is drawn.</summary>
    internal sealed class MapScreen : Screen
    {
        private readonly GameSession _session;
        public readonly WorldMapHandler Map;
        private string _stood;
        private bool _looked;

        public MapScreen(GameSession session)
        {
            _session = session;
            Map = session.map;
        }

        public override object Key => Map;
        public override string Name => "Map";
        private static string S(string key, params object[] args) => Plugin.Strings.Get(key, args);

        public override IEnumerable<string> Heading()
        {
            if (Map.State.ActNumber > 0) yield return S("map.act", Map.State.ActNumber);
        }

        private bool Seen(GameplayTile tile) => tile.tileEntry != null && Map.fogHandler.IsTileVisible(tile);
        private bool Here(GameplayTile tile) => tile.coordinates == Map.State.wizardCoords;
        private bool Done(GameplayTile tile) => Map.State.GetTileCondition(tile.coordinates) != TileCondition.Default;

        /// <summary>The tile the wizard stands on is dealt with, and the way ahead is open. The first tile of an act has nothing on it. The game
        /// counts a move as soon as it is chosen, before the walk and what waits at its end.</summary>
        private bool Settled => Map.MapData == null || Map.State.wizardCoords == Map.MapData.GetStartCoords()
            || Map.State.GetTileCondition(Map.State.wizardCoords) != TileCondition.Default;

        private bool _away;     // gone from the map into what waits on a tile

        /// <summary>Between two windows of an event, and until the tile is marked as done, there is nothing to read here. A window slid aside to
        /// look at the map is another matter.</summary>
        public override bool Ready => !_away || Settled || Menus.I.GetTopPopup() != null;

        public override void Left() => _away = !Settled;

        private static float X(GameplayTile tile) => tile.coordinates.ToWorldPosition().x;

        public override void Build(GraphBuilder b)
        {
            if (Map.setup == null || Map.grid?.HexGrid == null || Map.MapData == null) return;
            var rows = Map.MapData.gameplayTiles.GroupBy(t => t.layer).OrderByDescending(g => g.Key).Select(g => g.OrderBy(X).ToList()).ToList();

            RunPanels.Build(b, _session, false);
            b.JoinStops("run", "map");
            b.BeginStop("map").PushContext(S("region.map"), positions: false);
            foreach (var row in rows)
            {
                b.StartRow();
                foreach (var tile in row) b.AddItem(ControlId.ForObject(tile), Tile(tile));
                b.EndRow();
            }
            b.PopContext();
            // Up and down go to the tile nearest above or below, so a column is kept as well as the staggered rows allow. Whether a line
            // joins the two is in the tile's own text, and only once the game draws that line.
            for (int i = 1; i < rows.Count; i++)
            {
                foreach (var tile in rows[i - 1]) b.Connect(ControlId.ForObject(tile), GraphDir.Down, ControlId.ForObject(Nearest(rows[i], tile)));
                foreach (var tile in rows[i]) b.Connect(ControlId.ForObject(tile), GraphDir.Up, ControlId.ForObject(Nearest(rows[i - 1], tile)));
            }

            bool settled = Settled;
            var next = (settled ? Map.MapData.gameplayTiles.Where(t => Map.wizard.IsValidMove(t.coordinates)).OrderBy(X).FirstOrDefault() : null)
                ?? Map.MapData.gameplayTiles.FirstOrDefault(Here);
            if (next != null) b.SetStart(ControlId.ForObject(next));

            // Once the tile moved to is done, the place on the map is the new way ahead.
            var stands = Map.State.ActNumber + " " + Map.State.wizardCoords + " " + Map.State.movesTaken;
            if (settled && stands != _stood && next != null)
            {
                if (_looked) Host.FocusSoon(ControlId.ForObject(next));
                _stood = stands;
            }
            _looked = true;
        }

        private static GameplayTile Nearest(List<GameplayTile> row, GameplayTile to) => row.OrderBy(t => System.Math.Abs(X(t) - X(to))).First();

        private Item Tile(GameplayTile tile) => new Item(() => Seen(tile) ? NameOf(tile) : S("map.hidden"))
            .Live(() => Here(tile) ? S("map.here") : Done(tile) ? S("map.done") : Settled && Map.wizard.IsValidMove(tile.coordinates) ? S("map.reachable") : Far(tile))
            .With(() => _marks.Contains(tile) ? S("map.marked") : null)
            .With(() => Fixed(tile))
            .With(() => LeadsTo(tile))
            .With(() => Marks(tile))
            .With(() => _jumped == tile ? Ahead(tile) : null)
            .Then(() => Text(tile).FirstOrDefault()?.Body)
            .Details(() => Text(tile).Skip(1))
            .Press(() => Go(tile));

        private string NameOf(GameplayTile tile) => Glows(tile) ? S("map.glowing", tile.tileEntry.NameLoc.Get()) : tile.tileEntry.NameLoc.Get();

        /// <summary>A tile on the way to the fourth act is drawn with a glow until it is done: an event always, anything else only once the
        /// player has True Sight. The same test as in the game's MapGridHandler, where beatAct4 is what it calls True Sight.</summary>
        private bool Glows(GameplayTile tile) => tile.hasTrueEndingContent && Seen(tile) && !Done(tile)
            && (tile.tileEntry.tileFlag == TileFlag.RandomEvent || User.Profile.profileData.progress.beatAct4);

        /// <summary>What hovering over the tile would show. The game shows it only for tiles that are out of the fog and not yet done.</summary>
        private List<Passage> Text(GameplayTile tile) =>
            Seen(tile) && !Done(tile) ? Texts.Tooltips(MapTooltipHelper.Create(tile)).ToList() : new List<Passage>();

        /// <summary>A tile that sells or gives one certain thing names it in its tooltip.</summary>
        private string Fixed(GameplayTile tile) => tile.fixedItem == null ? null : Text(tile).Skip(1).FirstOrDefault()?.Title;

        /// <summary>A line on the map is drawn as far as the tile at its end can be seen.</summary>
        private string LeadsTo(GameplayTile tile)
        {
            if (Done(tile) && !Here(tile)) return null;
            var ends = tile.children.Where(Seen).OrderBy(X).Select(Numbered).ToList();
            return ends.Count == 0 ? null : S("map.leads-to", string.Join(", ", ends));
        }

        /// <summary>With its place in its row, as it is said on landing there, so two of a kind can be told apart.</summary>
        private string Numbered(GameplayTile tile)
        {
            var row = Row(tile.layer);
            return row.Count < 2 ? NameOf(tile) : S("map.numbered", NameOf(tile), row.IndexOf(tile) + 1);
        }

        private List<GameplayTile> Row(int layer) => Map.MapData.gameplayTiles.Where(t => t.layer == layer).OrderBy(X).ToList();

        // ---- planning a way ----

        private static bool OnMap() => Host.Active && Host.Screen is MapScreen;
        private static MapScreen Now => (MapScreen)Host.Screen;

        public static void Register()
        {
            Commands.Register("RouteSummary", "key:R", () => Now.Summary(), OnMap);
            Commands.Register("PreviousPoint", "key:LeftBracket", () => Now.Point(-1), OnMap);
            Commands.Register("NextPoint", "key:RightBracket", () => Now.Point(1), OnMap);
            Commands.Register("PointsMode", "key:Backslash", () => Now.SwitchPoints(), OnMap);
            Commands.Register("MarkTile", "key:Slash", () => Now.Mark(), OnMap);
        }

        private readonly HashSet<GameplayTile> _marks = new HashSet<GameplayTile>();
        private GameplayTile _jumped;
        private bool _allPoints;

        private GameplayTile Stand => Map.MapData.gameplayTiles.FirstOrDefault(Here);
        private static GameplayTile Focused => Host.Node?.Id.Reference as GameplayTile;

        /// <summary>The map as it can be seen now. An effect that lets the wizard leave the lines opens the whole next row.</summary>
        private Routes Look(out Dictionary<GameplayTile, Spot> spots)
        {
            bool jumps = Map.wizard?.wizard != null && Effects.HasOwned<CanJumpToTiles>(Map.wizard.wizard);
            var made = Map.MapData.gameplayTiles.ToDictionary(t => t, t => new Spot { Id = t, Row = t.layer, Seen = Seen(t), Kind = Kind(t) });
            foreach (var one in made)
                one.Value.Next.AddRange((jumps ? made.Keys.Where(t => t.layer == one.Key.layer + 1) : one.Key.children).Select(t => made[t]));
            spots = made;
            return new Routes(made.Values);
        }

        private static bool Ends(GameplayTile tile) => tile.tileEntry.tileFlag == TileFlag.ActExit || tile.tileEntry.IsCombatOfType(EnemyType.Boss);

        /// <summary>Every way ends with the boss and the way out, so those two aren't counted.</summary>
        private static string Kind(GameplayTile tile) => tile.tileEntry == null || Ends(tile) ? null : tile.tileEntry.NameLoc.Get();

        /// <summary>What is neither a plain battle nor an event.</summary>
        private static bool IsPoint(GameplayTile tile) =>
            !tile.tileEntry.IsCombatOfType(EnemyType.Normal) && tile.tileEntry.tileFlag != TileFlag.RandomEvent;

        /// <summary>For a tile that is not the next step: whether a way leads there, where the map shows it.</summary>
        private string Far(GameplayTile tile)
        {
            var stand = Stand;
            if (stand == null || !Seen(tile)) return null;
            var reach = Look(out var spots).Between(spots[stand], spots[tile]);
            return reach == Reach.No ? S("map.out-of-reach") : reach == Reach.Unknown ? S("map.in-fog") : null;
        }

        private string Ahead(GameplayTile tile)
        {
            int rows = tile.layer - (Stand?.layer ?? 0);
            return rows == 1 ? S("map.row-ahead") : S("map.rows-ahead", rows);
        }

        private void Summary()
        {
            var from = Focused ?? Stand;
            if (from == null) return;
            if (!Seen(from))
            {
                Speech.Notice("map.hidden");
                return;
            }
            var routes = Look(out var spots);
            var sort = new Dictionary<string, int>();
            foreach (var tile in Map.MapData.gameplayTiles.Where(t => Kind(t) != null))
                sort[Kind(tile)] = tile.tileEntry.IsCombatOfType(EnemyType.Elite) ? -1000 : IsPoint(tile) ? tile.tileEntry.summarySortValue : 1000;
            var parts = routes.Count(spots[from], !Done(from) && !Here(from)).OrderBy(r => sort[r.Kind]).ThenBy(r => r.Kind)
                .Select(r => r.Min == r.Max ? S("map.count", r.Kind, r.Min) : S("map.range", r.Kind, r.Min, r.Max)).ToList();
            if (routes.FogAhead(spots[from])) parts.Add(S("map.then-fog"));
            if (parts.Count == 0) Speech.Notice("map.nothing-ahead");
            else Reply(Composer.Join(", ", parts));
        }

        private static void Reply(string text) =>
            Speech.Raise(() => new TextShown { Category = Category.Review, Text = text, AnswersKeyPress = true });

        private void Point(int sign)
        {
            var stand = Stand;
            if (stand == null) return;
            var routes = Look(out var spots);
            var points = Map.MapData.gameplayTiles.Where(t => t.layer > stand.layer && Seen(t) && (IsPoint(t) || Glows(t))
                && (_allPoints || routes.Between(spots[stand], spots[t]) == Reach.Yes)).OrderBy(t => t.layer).ThenBy(X).ToList();
            var at = Focused ?? stand;
            int Side(GameplayTile t) => t.layer != at.layer ? t.layer.CompareTo(at.layer) : X(t).CompareTo(X(at));
            var next = sign > 0 ? points.FirstOrDefault(t => Side(t) > 0) : points.LastOrDefault(t => Side(t) < 0);
            if (next == null)
            {
                Speech.Notice("map.no-more");
                return;
            }
            _jumped = next;
            Host.Read(ControlId.ForObject(next));
        }

        private void SwitchPoints()
        {
            _allPoints = !_allPoints;
            Speech.Notice(_allPoints ? "map.points-all" : "map.points-reachable");
        }

        private void Mark()
        {
            var tile = Focused;
            if (tile == null || !Seen(tile) || Stand == null || tile.layer <= Stand.layer)
            {
                Speech.Notice("map.cannot-mark");
                return;
            }
            if (_marks.Remove(tile))
            {
                Speech.Notice("map.unmarked");
                return;
            }
            _marks.Add(tile);
            Speech.Notice("map.marked");
        }

        /// <summary>Which marks a tile leads to, and which only another tile of its row does. Nothing about marks whose lines are in the fog.</summary>
        private string Marks(GameplayTile tile)
        {
            _marks.RemoveWhere(m => !Map.MapData.gameplayTiles.Contains(m));
            var stand = Stand;
            if (_marks.Count == 0 || stand == null || tile.layer <= stand.layer) return null;
            var routes = Look(out var spots);
            bool Open(GameplayTile t) => routes.Between(spots[stand], spots[t]) == Reach.Yes;
            if (!Open(tile)) return null;
            var row = Row(tile.layer).Where(t => t != tile && Open(t)).ToList();
            var ahead = _marks.Where(m => m.layer > tile.layer).OrderBy(m => m.layer).ThenBy(X).ToList();
            bool Leads(GameplayTile from, GameplayTile to) => routes.Between(spots[from], spots[to]) == Reach.Yes;
            string Names(List<GameplayTile> marks) => string.Join(", ", marks.Select(m =>
                _marks.Count(o => o.tileEntry == m.tileEntry) > 1 ? NameOf(m) + " " + Ahead(m) : NameOf(m)));
            var toward = ahead.Where(m => Leads(tile, m)).ToList();
            var away = ahead.Where(m => !Leads(tile, m) && row.Any(t => Leads(t, m))).ToList();
            return Composer.Join(", ", new[]
            {
                toward.Count == 0 ? null : S("map.toward", Names(toward)),
                away.Count == 0 ? null : S("map.away", Names(away)),
            });
        }

        private void Go(GameplayTile tile)
        {
            if (!Map.mapControls.AllowInput)
            {
                Speech.Notice("busy");
                return;
            }
            Plugin.Log.LogInfo("[act] map tile " + tile.coordinates);
            Map.mapControls.OnClickedHex(tile);
        }

        public override bool Back() => RunPanels.BringBackWindow();

        public override void Moved(GraphNode from, GraphNode to)
        {
            if (_jumped != null && to?.Id.Reference != _jumped) _jumped = null;
            if (from == null || !(to?.Id.Reference is GameplayTile tile) || !Map.mapControls.AllowSoftInput) return;
            var hex = Map.grid.HexGrid.GetHex(tile.coordinates);
            if (hex != null) Map.setup.camMover.SetTargetPosition(hex.transform.position);
        }
    }
}
