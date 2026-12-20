using Client.Data;
using Client.Main.Content;
using System.Threading.Tasks;

namespace Client.Main.Objects.Worlds.Lorencia
{
    public class HouseEtcObject : ModelObject
    {
        // Opaque meshes may be instanced; transparent sections remain on the regular per-object pass.
        protected override bool AllowMapObjectInstancing => true;
        public HouseEtcObject()
        {
            LightEnabled = true;
        }

        public override async Task Load()
        {
            var idx = (Type - (ushort)ModelType.HouseEtc01 + 1).ToString().PadLeft(2, '0');
            Model = await BMDLoader.Instance.Prepare($"Object1/HouseEtc{idx}.bmd");
            await base.Load();

            // New style: the four square pillars around the plaza fountain (HouseEtc01, tiles 139-142,126-129)
            // spoil the round fountain, so they are left out.
            if (Constants.NEW_MODELS && World is Client.Main.Worlds.LorenciaWorld && Type == (ushort)ModelType.HouseEtc01 &&
                Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(Position.X, Position.Y),
                    new Microsoft.Xna.Framework.Vector2(141.5f * Constants.TERRAIN_SCALE, 128.5f * Constants.TERRAIN_SCALE)) < 4f * Constants.TERRAIN_SCALE)
            {
                Hidden = true;
            }
        }

    }
}
