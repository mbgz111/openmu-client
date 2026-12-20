using Client.Main.Content;
using Microsoft.Xna.Framework;
using System;
using System.Threading.Tasks;

namespace Client.Main.Objects.Worlds.Lorencia
{
    /// <summary>
    /// New style: a rounded flower bed (Assets/NewModels/FlowerBedRound|Oval.bmd) in place of one of the square grass
    /// beds of Lorencia's town (TerrainControl.FlowerBeds).
    /// </summary>
    public class FlowerBedObject : ModelObject
    {
        /// <summary>Tiles covered by the bed: first corner, width, height.</summary>
        public Rectangle Tiles { get; set; }

        public FlowerBedObject()
        {
            LightEnabled = true;
        }

        public override async Task Load()
        {
            int length = Math.Max(Tiles.Width, Tiles.Height);
            bool oval = length >= 3;
            Model = await BMDLoader.Instance.Prepare(BMDLoader.NewModelPrefix + (oval ? "FlowerBedOval.bmd" : "FlowerBedRound.bmd"));

            float cx = (Tiles.X + Tiles.Width * 0.5f) * Constants.TERRAIN_SCALE;
            float cy = (Tiles.Y + Tiles.Height * 0.5f) * Constants.TERRAIN_SCALE;
            // The models are one tile = one unit (round 2 x 2, oval 6 x 2, long side along X).
            Scale = oval ? length / 6f * 1.05f : Math.Max(Tiles.Width, Tiles.Height) / 2f * 1.05f;
            if (oval && Tiles.Height > Tiles.Width)
                Angle = new Vector3(0f, 0f, MathHelper.PiOver2);
            Position = new Vector3(cx, cy, World.Terrain.RequestTerrainHeight(cx, cy));
            await base.Load();
        }
    }
}
