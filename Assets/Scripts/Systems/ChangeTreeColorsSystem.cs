using Component;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace Systems
{
    /// <summary>
    /// Gives every tree its own leaf color, somewhere between green and yellow, and its own trunk
    /// color, somewhere between brown and grey. Runs once, when the trees have loaded.
    ///
    /// The tree materials use greyscale textures, so the tint decides the color outright
    /// instead of fighting the texture's own olive and orange.
    /// </summary>
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial struct ChangeTreeColorsSystem : ISystem
    {
        //The tree mesh has two parts, each baked into its own child entity.
        private const int BarkSubMesh = 0;
        private const int LeafSubMesh = 1;

        //Average brightness (linear) of the greyscale tree textures. Dividing by it makes a
        //tree's average color come out as the color asked for.
        private const float TextureBrightness = 0.35f;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<Simulate, TreeTag>();

            state.RequireForUpdate(state.GetEntityQuery(builder));
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var random = new Random(12345);

            //Colors as you would pick them in a color picker (sRGB).
            var leafGreen = ToTint(new float3(0.17f, 0.33f, 0.12f));
            var leafYellow = ToTint(new float3(0.55f, 0.50f, 0.15f));
            //The bark keeps the forest pack's own textured material, so these multiply its brown texture
            //directly, as they did before the trees moved to greyscale textures.
            var barkBrown = new float4(0.36f, 0.26f, 0.18f, 1f);
            var barkGrey = new float4(0.45f, 0.45f, 0.42f, 1f);

            var ecb = new EntityCommandBuffer(Allocator.Temp);

            foreach (var childBuffer in SystemAPI
                         .Query<DynamicBuffer<Child>>()
                         .WithAll<Simulate, TreeTag>())
            {
                var leafColor = math.lerp(leafGreen, leafYellow, random.NextFloat());
                var barkColor = math.lerp(barkBrown, barkGrey, random.NextFloat());

                //The children come in no fixed order, so each one is identified by its part of the mesh.
                for (var i = 0; i < childBuffer.Length; i++)
                {
                    var part = childBuffer[i].Value;
                    if (!SystemAPI.HasComponent<MaterialMeshInfo>(part)) continue;

                    var subMesh = SystemAPI.GetComponent<MaterialMeshInfo>(part).SubMesh;
                    if (subMesh != LeafSubMesh && subMesh != BarkSubMesh) continue;

                    ecb.AddComponent(part, new URPMaterialPropertyBaseColor
                    {
                        Value = subMesh == LeafSubMesh ? leafColor : barkColor
                    });
                }
            }
            ecb.Playback(state.EntityManager);
            state.Enabled = false;
        }

        /// <summary>
        /// Converts an sRGB color into the linear tint that produces it on the greyscale textures.
        /// </summary>
        private static float4 ToTint(float3 srgbColor)
        {
            var linear = math.pow(srgbColor, 2.2f);
            return new float4(linear / TextureBrightness, 1f);
        }
    }
}
