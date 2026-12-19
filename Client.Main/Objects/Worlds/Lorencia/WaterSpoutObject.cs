using Client.Main.Content;
using Client.Main.Objects.Effects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Threading.Tasks;

namespace Client.Main.Objects.Worlds.Lorencia
{
    public class WaterSpoutObject : ModelObject
    {
        private readonly LorenciaFountainSmokeEffect _smokeEffect;
        private bool _scrollWater = true;

        public WaterSpoutObject()
        {
            LightEnabled = true;
            Light = Vector3.Zero;
            BlendMesh = 3;
            TextureCoordinateOffsetMeshIndex = BlendMesh;
            BlendMeshLight = 1f;
            BlendMeshState = BlendState.Additive;

            _smokeEffect = new LorenciaFountainSmokeEffect(this);
            Children.Add(_smokeEffect);
        }

        public override async Task Load()
        {
            // The plaza fountain is the first of the new stylised models (Assets/NewModels).
            Model = Constants.NEW_MODELS && Constants.REMASTERED_TEXTURES
                ? await BMDLoader.Instance.Prepare(BMDLoader.NewModelPrefix + "Fountain.bmd")
                : null;
            if (Model != null)
            {
                // Mesh 1 is the water layer (tools/glb2bmd.py --water): added on top and scrolled, so the water runs.
                BlendMesh = Model.Meshes.Length > 1 ? 1 : -1;
                TextureCoordinateOffsetMeshIndex = BlendMesh;
                _scrollWater = BlendMesh >= 0;
                BlendMeshLight = 0.9f;
                Light = Vector3.One;
            }

            Model ??= await BMDLoader.Instance.Prepare("Object1/Waterspout01.bmd");
            await base.Load();
        }

        public override void Update(GameTime gameTime)
        {
            TextureCoordinateOffset = _scrollWater
                ? new Vector2(0f, -(float)((long)gameTime.TotalGameTime.TotalMilliseconds % 1000L) * 0.001f)
                : Vector2.Zero;

            base.Update(gameTime);
        }
    }
}
