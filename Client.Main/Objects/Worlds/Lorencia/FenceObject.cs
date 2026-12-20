using Client.Data;
using Client.Main.Content;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Threading.Tasks;

namespace Client.Main.Objects.Worlds.Lorencia
{
    public class FenceObject : ModelObject
    {
        public FenceObject()
        {
            LightEnabled = true;
        }

        public override async Task Load()
        {
            var idx = (Type - (ushort)ModelType.Fence01 + 1).ToString().PadLeft(2, '0');
            Model = await BMDLoader.Instance.Prepare($"Object1/Fence{idx}.bmd");
            await base.Load();

            // New style: the square kerb around the plaza fountain (tiles 139-143,126-130) is left out.
            if (Constants.NEW_MODELS && World is Client.Main.Worlds.LorenciaWorld &&
                Microsoft.Xna.Framework.Vector2.Distance(new Microsoft.Xna.Framework.Vector2(Position.X, Position.Y),
                    new Microsoft.Xna.Framework.Vector2(141.5f * Constants.TERRAIN_SCALE, 128.5f * Constants.TERRAIN_SCALE)) < 3.2f * Constants.TERRAIN_SCALE)
            {
                Hidden = true;
            }

            // The frames of the square grass beds go with them (FlowerBedObject takes their place).
            if (!Hidden && World is Client.Main.Worlds.LorenciaWorld)
            {
                int tx = (int)(Position.X / Constants.TERRAIN_SCALE), ty = (int)(Position.Y / Constants.TERRAIN_SCALE);
                foreach (var bed in World.Terrain.FlowerBeds)
                {
                    if (tx >= bed.X - 1 && tx <= bed.Right && ty >= bed.Y - 1 && ty <= bed.Bottom)
                    {
                        Hidden = true;
                        break;
                    }
                }
            }
        }

        public override void Draw(GameTime gameTime)
        {
            base.Draw(gameTime);
        }
    }
}
