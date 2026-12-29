using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using OniBridge.UI;

namespace OniBridge.Queries
{
    /// <summary>Nástroje list_zones (oblasti od hráče), list_rooms (uzavřené místnosti) a room_types (jejich podmínky ve hře).</summary>
    internal static class RoomsQuery
    {
        /// <summary>list_zones: oblasti na aktivním asteroidu a co v nich stojí.</summary>
        public static object Zones(JObject args)
        {
            ColonyGuard.Require();
            int world = ClusterManager.Instance.activeWorldId;
            var buildings = Components.BuildingCompletes.Items
                .Where(b => !b.Def.IsTilePiece && !b.Def.isUtility && PlacementRules.IsCellVisible(b.GetCell(), world)).ToList();
            return new
            {
                zones = ZoneOverlay.Current.Zones.Where(z => z.WorldId == world).Select(z =>
                {
                    var area = new Region { X = z.X, Y = z.Y, W = z.W, H = z.H };
                    return new
                    {
                        name = z.Name, x = z.X, y = z.Y, w = z.W, h = z.H,
                        buildings = buildings.Where(b => b.PlacementCells.Any(c => area.Contains(Grid.CellColumn(c), Grid.CellRow(c))))
                            .GroupBy(b => b.Def.PrefabID).ToDictionary(g => g.Key, g => g.Count()),
                    };
                }).ToList(),
            };
        }

        /// <summary>list_rooms: místnosti, jejich druh a co chybí k dalším druhům. Otevřené a příliš velké prostory hra za místnost nemá.</summary>
        /// <param name="args">region {x, y, w, h} nepovinné.</param>
        public static object Rooms(JObject args)
        {
            ColonyGuard.Require();
            int world = ClusterManager.Instance.activeWorldId;
            var region = args["region"] is JObject r ? Region.Parse(r) : (Region?)null;
            var neutral = Db.Get().RoomTypes.Neutral;
            var rooms = Game.Instance.roomProber.rooms.Where(room => room.cavity?.cells != null
                && room.cavity.cells.Any(c => PlacementRules.IsCellVisible(c, world)
                    && (region == null || region.Value.Contains(Grid.CellColumn(c), Grid.CellRow(c))))
                && (room.roomType != neutral || room.buildings.Count > 0));
            return new
            {
                rooms = rooms.Select(room => new
                {
                    type = room.roomType.Id,
                    name = Names.Clean(room.roomType.Name),
                    size = room.cavity.NumCells,
                    x = room.cavity.minX,
                    y = room.cavity.minY,
                    w = room.cavity.maxX - room.cavity.minX + 1,
                    h = room.cavity.maxY - room.cavity.minY + 1,
                    buildings = room.buildings.Where(b => b != null).GroupBy(b => b.PrefabTag.Name).ToDictionary(g => g.Key, g => g.Count()),
                    almost = Almost(room),
                }).ToList(),
            };
        }

        /// <summary>Druhy, pro které má místnost hlavní budovu, ale něco dalšího nesplňuje.</summary>
        private static Dictionary<string, List<string>> Almost(Room room) => Db.Get().RoomTypes.resources
            .Where(t => t.primary_constraint != null && t.additional_constraints != null
                && t.isSatisfactory(room) == RoomType.RoomIdentificationResult.primary_satisfied)
            .ToDictionary(t => t.Id, t => t.additional_constraints.Where(c => !c.isSatisfied(room)).Select(c => Names.Clean(c.name)).ToList());

        /// <summary>room_types: podmínky a přínos všech druhů místností přímo ze hry.</summary>
        public static object Types(JObject args)
        {
            ColonyGuard.Require();
            return new
            {
                max_room_size = TuningData<RoomProber.Tuning>.Get().maxRoomSize,
                types = Db.Get().RoomTypes.resources.Where(t => t.primary_constraint != null).Select(t => new
                {
                    id = t.Id,
                    name = Names.Clean(t.Name),
                    effect = Names.Clean(t.effect),
                    requires = new[] { t.primary_constraint }.Concat(t.additional_constraints ?? new RoomConstraints.Constraint[0])
                        .Select(c => Names.Clean(c.name)).ToList(),
                }).ToList(),
            };
        }
    }
}
