using Client.Main.Content;
using Microsoft.Xna.Framework;
using System;
using System.Threading.Tasks;

namespace Client.Main.Objects.Worlds.Lorencia
{
    /// <summary>
    /// New style: a flower bed with rounded corners (Assets/NewModels/FlowerBedRect6|3.bmd) in place of one of the square grass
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
            Model = await BMDLoader.Instance.Prepare(BMDLoader.NewModelPrefix + (length >= 5 ? "FlowerBedRect6.bmd" : "FlowerBedRect3.bmd"));

            float cx = (Tiles.X + Tiles.Width * 0.5f) * Constants.TERRAIN_SCALE;
            float cy = (Tiles.Y + Tiles.Height * 0.5f) * Constants.TERRAIN_SCALE;
            // The models are one tile = one unit, long side along X: 6.2 x 2.2 and 3.2 x 2.2 tiles, rounded corners.
            Scale = length >= 5 ? length / 6f : length / 3f;
            if (Tiles.Height > Tiles.Width)
                Angle = new Vector3(0f, 0f, MathHelper.PiOver2);
            Position = new Vector3(cx, cy, World.Terrain.RequestTerrainHeight(cx, cy));
            await base.Load();
        }
    }
}
