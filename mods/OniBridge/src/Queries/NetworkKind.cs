namespace OniBridge.Queries
{
    /// <summary>Druh rozvodu: vrstva, ve které leží jeho trubky nebo dráty, a správce sítí ve hře.</summary>
    internal sealed class NetworkKind
    {
        public readonly string Id;
        public readonly ObjectLayer Layer;
        public readonly IUtilityNetworkMgr Manager;

        private NetworkKind(string id, ObjectLayer layer, IUtilityNetworkMgr manager)
        {
            Id = id;
            Layer = layer;
            Manager = manager;
        }

        /// <summary>Najde druh podle ID, null = neznámý. Správci patří načtené kolonii, proto se neukládají.</summary>
        public static NetworkKind Find(string id)
        {
            var game = Game.Instance;
            switch (id)
            {
                case "power": return new NetworkKind(id, ObjectLayer.Wire, game.electricalConduitSystem);
                case "liquid": return new NetworkKind(id, ObjectLayer.LiquidConduit, game.liquidConduitSystem);
                case "gas": return new NetworkKind(id, ObjectLayer.GasConduit, game.gasConduitSystem);
                case "solid": return new NetworkKind(id, ObjectLayer.SolidConduit, game.solidConduitSystem);
                case "logic": return new NetworkKind(id, ObjectLayer.LogicWire, game.logicCircuitSystem);
                default: return null;
            }
        }

        /// <summary>Síť hotové trubky nebo drátu na políčku, null = nic tu není.</summary>
        public UtilityNetwork At(int cell)
        {
            var go = Grid.Objects[cell, (int)Layer];
            return go == null || go.GetComponent<BuildingComplete>() == null ? null : Manager.GetNetworkForCell(cell);
        }
    }
}
