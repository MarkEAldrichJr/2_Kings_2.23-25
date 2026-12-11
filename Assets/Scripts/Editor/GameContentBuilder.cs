using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Authoring;
using Mono;
using Mono.UI;
using Systems.General;
using TMPro;
using Unity.Physics.Authoring;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = System.Random;

namespace EditorTools
{
    /// <summary>
    /// Generates the placeholder content the game needs: barrier, city gate and particle prefabs,
    /// the bear's extra animation states, and the menu and victory scenes. Everything is built
    /// from primitives so real art can replace it prefab by prefab. Safe to run again.
    /// </summary>
    public static class GameContentBuilder
    {
        private const string MaterialsFolder = "Assets/Art/Materials/Generated";
        private const string AudioFolder = "Assets/Art/Audio/Generated";
        private const string EffectsFolder = "Assets/Prefabs/Effects";
        private const string ObstaclesFolder = "Assets/Prefabs/Obstacles";
        private const string EnvironmentFolder = "Assets/Prefabs/Environment";
        private const string ScenesFolder = "Assets/Scenes";

        private const string TestObstaclePath = ObstaclesFolder + "/Test Obstacle.prefab";
        private const string GatePath = EnvironmentFolder + "/City Gate.prefab";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string BearAnimatorPath = "Assets/Imported/Blink/Art/Animals/Stylized/Bear/Bear_Prefabs/BearAnimator.controller";
        private const string BearAnimationsFolder = "Assets/Imported/Blink/Art/Animals/Stylized/Bear/Bear_Animations/";
        private const string MainScenePath = ScenesFolder + "/MainGameScene.unity";
        private const string SubScenePath = ScenesFolder + "/SampleScene/EntitiesSubScene.unity";
        private const string MenuScenePath = ScenesFolder + "/MainMenu.unity";
        private const string VictoryScenePath = ScenesFolder + "/VictoryScene.unity";
        private const string GameOverScenePath = ScenesFolder + "/GameOverScene.unity";

        private static readonly StringBuilder Log = new();

        [MenuItem("Tools/2 Kings/Build Generated Content")]
        public static void BuildAllFromMenu() => Debug.Log(BuildAll());

        public static string BuildAll()
        {
            Log.Clear();
            AssetDatabase.Refresh();

            BuildEffects();
            BuildBarriers();
            BuildCityGate();
            BuildBearAnimator();
            BuildMenuScene();
            BuildVictoryScene();
            SetUpBuildSettings();
            Log.Append(UIBuilder.BuildAll());

            AssetDatabase.SaveAssets();
            return Log.ToString();
        }

        #region Materials

        private static Material GetMaterial(string name, Color color, float smoothness = 0.1f)
        {
            EnsureFolder(MaterialsFolder);
            var path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GetParticleMaterial(string name, bool isSoft)
        {
            EnsureFolder(MaterialsFolder);
            var path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", Color.white);
            if (isSoft)
            {
                //Alpha blended billboard with Unity's built-in soft particle texture.
                material.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = (int)RenderQueue.Transparent;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        #endregion

        #region Effects

        private struct EffectSpec
        {
            public Color DustColor;
            public int DustCount;
            public float DustSize;
            public float DustSpeed;
            public float DustLifetime;
            public Color ChunkColorA;
            public Color ChunkColorB;
            public int ChunkCount;
            public Vector3 ChunkSize;
            public float ChunkSpeed;
            public float Radius;
        }

        private static readonly Color WoodLight = new(0.62f, 0.44f, 0.25f);
        private static readonly Color WoodDark = new(0.36f, 0.24f, 0.13f);
        private static readonly Color CobbleLight = new(0.58f, 0.55f, 0.5f);
        private static readonly Color CobbleDark = new(0.38f, 0.36f, 0.33f);
        private static readonly Color StoneLight = new(0.42f, 0.43f, 0.46f);
        private static readonly Color StoneDark = new(0.23f, 0.24f, 0.27f);
        private static readonly Color Dirt = new(0.45f, 0.36f, 0.25f);
        private static readonly Color Sand = new(0.8f, 0.72f, 0.55f);

        private static Dictionary<GameEffectType, EffectSpec> GetEffectSpecs()
        {
            return new Dictionary<GameEffectType, EffectSpec>
            {
                [GameEffectType.WoodHit] = new()
                {
                    DustColor = new Color(0.75f, 0.62f, 0.45f, 0.5f), DustCount = 6, DustSize = 0.7f, DustSpeed = 1.2f, DustLifetime = 0.6f,
                    ChunkColorA = WoodLight, ChunkColorB = WoodDark, ChunkCount = 8, ChunkSize = new Vector3(0.06f, 0.06f, 0.35f), ChunkSpeed = 5f, Radius = 0.4f
                },
                [GameEffectType.WoodBreak] = new()
                {
                    DustColor = new Color(0.75f, 0.62f, 0.45f, 0.6f), DustCount = 16, DustSize = 1.6f, DustSpeed = 2.5f, DustLifetime = 1.1f,
                    ChunkColorA = WoodLight, ChunkColorB = WoodDark, ChunkCount = 36, ChunkSize = new Vector3(0.1f, 0.1f, 0.7f), ChunkSpeed = 8f, Radius = 1.5f
                },
                [GameEffectType.CobblestoneHit] = new()
                {
                    DustColor = new Color(0.7f, 0.68f, 0.64f, 0.5f), DustCount = 8, DustSize = 0.8f, DustSpeed = 1.2f, DustLifetime = 0.7f,
                    ChunkColorA = CobbleLight, ChunkColorB = CobbleDark, ChunkCount = 6, ChunkSize = Vector3.one * 0.14f, ChunkSpeed = 4.5f, Radius = 0.4f
                },
                [GameEffectType.CobblestoneBreak] = new()
                {
                    DustColor = new Color(0.7f, 0.68f, 0.64f, 0.65f), DustCount = 20, DustSize = 2f, DustSpeed = 2.5f, DustLifetime = 1.4f,
                    ChunkColorA = CobbleLight, ChunkColorB = CobbleDark, ChunkCount = 32, ChunkSize = Vector3.one * 0.3f, ChunkSpeed = 7f, Radius = 1.5f
                },
                [GameEffectType.StoneHit] = new()
                {
                    DustColor = new Color(0.55f, 0.56f, 0.6f, 0.5f), DustCount = 8, DustSize = 0.8f, DustSpeed = 1f, DustLifetime = 0.8f,
                    ChunkColorA = StoneLight, ChunkColorB = StoneDark, ChunkCount = 5, ChunkSize = Vector3.one * 0.12f, ChunkSpeed = 6f, Radius = 0.3f
                },
                [GameEffectType.StoneBreak] = new()
                {
                    DustColor = new Color(0.55f, 0.56f, 0.6f, 0.7f), DustCount = 28, DustSize = 2.6f, DustSpeed = 3f, DustLifetime = 1.8f,
                    ChunkColorA = StoneLight, ChunkColorB = StoneDark, ChunkCount = 38, ChunkSize = Vector3.one * 0.45f, ChunkSpeed = 7.5f, Radius = 1.6f
                },
                [GameEffectType.SlamImpact] = new()
                {
                    DustColor = new Color(0.7f, 0.6f, 0.45f, 0.6f), DustCount = 30, DustSize = 2.2f, DustSpeed = 6f, DustLifetime = 0.9f,
                    ChunkColorA = Dirt, ChunkColorB = new Color(0.3f, 0.42f, 0.2f), ChunkCount = 20, ChunkSize = Vector3.one * 0.18f, ChunkSpeed = 7f, Radius = 1.2f
                },
                [GameEffectType.Devour] = new()
                {
                    DustColor = new Color(1f, 0.95f, 0.75f, 0.7f), DustCount = 8, DustSize = 0.6f, DustSpeed = 2f, DustLifetime = 0.4f, Radius = 0.3f
                },
                [GameEffectType.Swallow] = new()
                {
                    DustColor = new Color(0.9f, 0.9f, 0.9f, 0.5f), DustCount = 5, DustSize = 0.5f, DustSpeed = 1f, DustLifetime = 0.5f, Radius = 0.2f
                },
                [GameEffectType.Spit] = new()
                {
                    DustColor = new Color(1f, 1f, 1f, 0.6f), DustCount = 10, DustSize = 0.7f, DustSpeed = 3f, DustLifetime = 0.4f, Radius = 0.3f
                },
                [GameEffectType.ProjectileImpact] = new()
                {
                    DustColor = new Color(0.85f, 0.78f, 0.65f, 0.6f), DustCount = 12, DustSize = 1.2f, DustSpeed = 3f, DustLifetime = 0.7f,
                    ChunkColorA = Dirt, ChunkColorB = Dirt * 0.7f, ChunkCount = 8, ChunkSize = Vector3.one * 0.12f, ChunkSpeed = 5f, Radius = 0.5f
                },
                [GameEffectType.GateAppear] = new()
                {
                    DustColor = new Color(0.85f, 0.78f, 0.62f, 0.7f), DustCount = 70, DustSize = 5f, DustSpeed = 5f, DustLifetime = 2.6f,
                    ChunkColorA = Sand, ChunkColorB = Sand * 0.7f, ChunkCount = 40, ChunkSize = Vector3.one * 0.4f, ChunkSpeed = 10f, Radius = 7f
                }
            };
        }

        private static string GetEffectPath(GameEffectType type) => $"{EffectsFolder}/{type} Effect.prefab";

        private static string GetClipName(GameEffectType type)
        {
            return type switch
            {
                GameEffectType.WoodHit => "wood_hit",
                GameEffectType.WoodBreak => "wood_break",
                GameEffectType.CobblestoneHit => "cobblestone_hit",
                GameEffectType.CobblestoneBreak => "cobblestone_break",
                GameEffectType.StoneHit => "stone_hit",
                GameEffectType.StoneBreak => "stone_break",
                GameEffectType.SlamImpact => "slam_impact",
                GameEffectType.Devour => "devour",
                GameEffectType.Swallow => "swallow",
                GameEffectType.Spit => "spit",
                GameEffectType.ProjectileImpact => "projectile_impact",
                GameEffectType.GateAppear => "gate_appear",
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }

        private static void BuildEffects()
        {
            EnsureFolder(EffectsFolder);
            var dustMaterial = GetParticleMaterial("Particle Dust", true);
            var chunkMaterial = GetParticleMaterial("Particle Chunk", false);

            foreach (var (type, spec) in GetEffectSpecs())
            {
                var root = new GameObject($"{type} Effect");
                BuildDust(root, spec, dustMaterial);
                if (spec.ChunkCount > 0)
                {
                    var chunks = new GameObject("Chunks");
                    chunks.transform.SetParent(root.transform, false);
                    BuildChunks(chunks, spec, chunkMaterial);
                }

                PrefabUtility.SaveAsPrefabAsset(root, GetEffectPath(type));
                UnityEngine.Object.DestroyImmediate(root);
            }

            Log.AppendLine($"Effects: built {GetEffectSpecs().Count} particle prefabs in {EffectsFolder}");
        }

        private static void BuildDust(GameObject target, EffectSpec spec, Material material)
        {
            var particles = target.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(spec.DustLifetime * 0.6f, spec.DustLifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spec.DustSpeed * 0.3f, spec.DustSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(spec.DustSize * 0.6f, spec.DustSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = spec.DustColor;
            main.gravityModifier = -0.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, spec.DustCount * 4);

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.DustCount) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Max(0.05f, spec.Radius);
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = fade;

            var sizeOverLifetime = particles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.7f));

            target.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        }

        private static void BuildChunks(GameObject target, EffectSpec spec, Material material)
        {
            var particles = target.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(spec.ChunkSpeed * 0.4f, spec.ChunkSpeed);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(spec.ChunkSize.x * 0.5f, spec.ChunkSize.x);
            main.startSizeY = new ParticleSystem.MinMaxCurve(spec.ChunkSize.y * 0.5f, spec.ChunkSize.y);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(spec.ChunkSize.z * 0.5f, spec.ChunkSize.z);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(spec.ChunkColorA, spec.ChunkColorB);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(16, spec.ChunkCount * 4);

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.ChunkCount) });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Max(0.05f, spec.Radius * 0.6f);
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var rotation = particles.rotationOverLifetime;
            rotation.enabled = true;
            rotation.separateAxes = true;
            rotation.x = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rotation.y = new ParticleSystem.MinMaxCurve(-6f, 6f);
            rotation.z = new ParticleSystem.MinMaxCurve(-6f, 6f);

            var shrink = particles.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

            var chunkRenderer = target.GetComponent<ParticleSystemRenderer>();
            chunkRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            chunkRenderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            chunkRenderer.sharedMaterial = material;
        }

        #endregion

        #region Barriers

        private static string GetBarrierPath(BarrierMaterial material) => $"{ObstaclesFolder}/Barrier {material}.prefab";

        private static void BuildBarriers()
        {
            BuildBarrier(BarrierMaterial.Wood, 1, BuildWoodPalisade);
            BuildBarrier(BarrierMaterial.Cobblestone, 3, BuildCobblestoneWall);
            BuildBarrier(BarrierMaterial.Stone, 7, BuildStoneBlock);
        }

        /// <summary>
        /// Each barrier starts as a copy of the test obstacle, which already has the physics shape
        /// and NavMesh setup, then gets its own look, hit count and material.
        /// </summary>
        private static void BuildBarrier(BarrierMaterial material, int hits, Action<Transform, Bounds> buildVisual)
        {
            var path = GetBarrierPath(material);
            if (!File.Exists(path)) AssetDatabase.CopyAsset(TestObstaclePath, path);

            var root = PrefabUtility.LoadPrefabContents(path);
            for (var i = root.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            buildVisual(root.transform, GetBarrierBounds(root));
            root.GetComponent<HitsToKillAuthoring>().hitsToDestroy = hits;

            var obstacle = new SerializedObject(root.GetComponent<ObstacleAuthoring>());
            obstacle.FindProperty("material").enumValueIndex = (int)material;
            obstacle.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Log.AppendLine($"Barrier: {path} ({hits} hits)");
        }

        private static Bounds GetBarrierBounds(GameObject barrier)
        {
            var shape = barrier.GetComponent<PhysicsShapeAuthoring>();
            if (shape != null && shape.ShapeType == ShapeType.Box)
            {
                var box = shape.GetBoxProperties();
                return new Bounds(box.Center, box.Size);
            }

            return new Bounds(Vector3.zero, new Vector3(6f, 3f, 1f));
        }

        private static void BuildWoodPalisade(Transform parent, Bounds bounds)
        {
            var random = new Random(11);
            var materials = new[] { GetMaterial("Barrier Wood Light", WoodLight), GetMaterial("Barrier Wood Dark", WoodDark) };
            var postCount = Mathf.Max(3, Mathf.RoundToInt(bounds.size.x / 0.5f));
            var postWidth = bounds.size.x / postCount;

            for (var i = 0; i < postCount; i++)
            {
                var height = bounds.size.y * Range(random, 0.9f, 1.08f);
                var x = bounds.min.x + postWidth * (i + 0.5f);
                AddPrimitive(PrimitiveType.Cylinder, parent, "Post",
                    new Vector3(x, bounds.min.y + height * 0.5f, bounds.center.z),
                    new Vector3(postWidth * 0.95f, height * 0.5f, postWidth * 0.95f),
                    new Vector3(Range(random, -3f, 3f), 0f, Range(random, -3f, 3f)),
                    materials[i % materials.Length]);
            }

            foreach (var heightFraction in new[] { 0.3f, 0.72f })
            {
                AddPrimitive(PrimitiveType.Cube, parent, "Cross Beam",
                    new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * heightFraction, bounds.center.z + postWidth * 0.5f),
                    new Vector3(bounds.size.x * 1.02f, 0.22f, 0.18f), Vector3.zero, materials[1]);
            }
        }

        private static void BuildCobblestoneWall(Transform parent, Bounds bounds)
        {
            var random = new Random(23);
            var materials = new[]
            {
                GetMaterial("Barrier Cobble Light", CobbleLight), GetMaterial("Barrier Cobble Mid", Color.Lerp(CobbleLight, CobbleDark, 0.5f)),
                GetMaterial("Barrier Cobble Dark", CobbleDark)
            };
            var rows = Mathf.Max(2, Mathf.RoundToInt(bounds.size.y / 0.6f));
            var columns = Mathf.Max(3, Mathf.RoundToInt(bounds.size.x / 0.85f));
            var stoneHeight = bounds.size.y / rows;
            var stoneWidth = bounds.size.x / columns;

            for (var row = 0; row < rows; row++)
            {
                //Every other row is offset by half a stone, like real masonry.
                var isOffsetRow = row % 2 == 1;
                var stonesInRow = isOffsetRow ? columns + 1 : columns;

                for (var column = 0; column < stonesInRow; column++)
                {
                    var width = stoneWidth;
                    var x = bounds.min.x + stoneWidth * (column + 0.5f);
                    if (isOffsetRow)
                    {
                        var isEndStone = column == 0 || column == stonesInRow - 1;
                        width = isEndStone ? stoneWidth * 0.5f : stoneWidth;
                        x = column == 0
                            ? bounds.min.x + stoneWidth * 0.25f
                            : column == stonesInRow - 1
                                ? bounds.max.x - stoneWidth * 0.25f
                                : bounds.min.x + stoneWidth * column;
                    }

                    AddPrimitive(PrimitiveType.Cube, parent, "Stone",
                        new Vector3(x, bounds.min.y + stoneHeight * (row + 0.5f), bounds.center.z + Range(random, -0.04f, 0.04f)),
                        new Vector3(width * 0.94f, stoneHeight * 0.92f, bounds.size.z * Range(random, 0.85f, 1.05f)),
                        new Vector3(Range(random, -2f, 2f), Range(random, -3f, 3f), Range(random, -2f, 2f)),
                        materials[random.Next(materials.Length)]);
                }
            }
        }

        private static void BuildStoneBlock(Transform parent, Bounds bounds)
        {
            var body = GetMaterial("Barrier Stone Dark", StoneDark, 0.25f);
            var trim = GetMaterial("Barrier Stone Light", StoneLight, 0.25f);
            var depth = bounds.size.z * 1.6f;

            AddPrimitive(PrimitiveType.Cube, parent, "Monolith",
                new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.42f, bounds.center.z),
                new Vector3(bounds.size.x, bounds.size.y * 0.84f, depth), Vector3.zero, body);
            AddPrimitive(PrimitiveType.Cube, parent, "Cap",
                new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.92f, bounds.center.z),
                new Vector3(bounds.size.x * 1.05f, bounds.size.y * 0.16f, depth * 1.15f), Vector3.zero, trim);
            AddPrimitive(PrimitiveType.Cube, parent, "Base",
                new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.06f, bounds.center.z),
                new Vector3(bounds.size.x * 1.05f, bounds.size.y * 0.12f, depth * 1.2f), Vector3.zero, trim);

            foreach (var side in new[] { -1f, 1f })
            {
                AddPrimitive(PrimitiveType.Cube, parent, "Buttress",
                    new Vector3(bounds.center.x + side * bounds.size.x * 0.5f, bounds.min.y + bounds.size.y * 0.5f, bounds.center.z),
                    new Vector3(bounds.size.x * 0.12f, bounds.size.y, depth * 1.3f), Vector3.zero, trim);
            }
        }

        #endregion

        #region City gate

        private static void BuildCityGate()
        {
            EnsureFolder(EnvironmentFolder);
            var stone = GetMaterial("Gate Stone", Sand, 0.15f);
            var stoneDark = GetMaterial("Gate Stone Dark", Sand * 0.75f, 0.15f);
            var wood = GetMaterial("Gate Wood", WoodDark, 0.2f);
            var banner = GetMaterial("Gate Banner", new Color(0.65f, 0.12f, 0.1f), 0.05f);

            var root = new GameObject("City Gate");
            var parent = root.transform;

            //The gate faces +Z, toward Elisha as he arrives. Everything is sunk a little to hide slopes.
            foreach (var side in new[] { -1f, 1f })
            {
                AddPrimitive(PrimitiveType.Cube, parent, "Tower", new Vector3(side * 6f, 4.5f, 0f), new Vector3(4f, 13f, 4f), Vector3.zero, stone);
                AddPrimitive(PrimitiveType.Cube, parent, "Tower Top", new Vector3(side * 6f, 11.25f, 0f), new Vector3(4.6f, 0.6f, 4.6f), Vector3.zero, stoneDark);
                AddPrimitive(PrimitiveType.Cube, parent, "Wall", new Vector3(side * 14f, 2.5f, 0f), new Vector3(12f, 9f, 2f), Vector3.zero, stone);
                AddPrimitive(PrimitiveType.Cube, parent, "Wall Top", new Vector3(side * 14f, 7.2f, 0f), new Vector3(12f, 0.5f, 2.5f), Vector3.zero, stoneDark);

                foreach (var corner in new[] { new Vector2(-1.6f, -1.6f), new Vector2(1.6f, -1.6f), new Vector2(-1.6f, 1.6f), new Vector2(1.6f, 1.6f) })
                {
                    AddPrimitive(PrimitiveType.Cube, parent, "Battlement",
                        new Vector3(side * 6f + corner.x, 12.1f, corner.y), new Vector3(1.1f, 1.2f, 1.1f), Vector3.zero, stone);
                }

                //Doors stand open, swung away from Elisha.
                var hinge = new Vector3(side * 4f, 3.5f, 0f);
                var doorRotation = Quaternion.Euler(0f, -side * 75f, 0f);
                var doorCenter = hinge + doorRotation * new Vector3(-side * 1.8f, 0f, 0f);
                AddPrimitive(PrimitiveType.Cube, parent, "Door", doorCenter, new Vector3(3.6f, 7.5f, 0.3f), doorRotation.eulerAngles, wood);
            }

            AddPrimitive(PrimitiveType.Cube, parent, "Lintel", new Vector3(0f, 8.75f, 0f), new Vector3(8f, 3f, 3f), Vector3.zero, stone);
            AddPrimitive(PrimitiveType.Cube, parent, "Lintel Trim", new Vector3(0f, 10.4f, 0f), new Vector3(8.4f, 0.4f, 3.4f), Vector3.zero, stoneDark);
            AddPrimitive(PrimitiveType.Cube, parent, "Banner", new Vector3(0f, 8.4f, 1.56f), new Vector3(2.6f, 3f, 0.08f), Vector3.zero, banner);
            AddPrimitive(PrimitiveType.Cube, parent, "Threshold", new Vector3(0f, 0f, 0f), new Vector3(8f, 0.3f, 5f), Vector3.zero, stoneDark);

            PrefabUtility.SaveAsPrefabAsset(root, GatePath);
            UnityEngine.Object.DestroyImmediate(root);
            Log.AppendLine($"Gate: {GatePath}");
        }

        #endregion

        #region Bear animator

        /// <summary>
        /// Adds the Slam, Devour and Spit states to the bear's animator, wired like the existing attack.
        /// </summary>
        private static void BuildBearAnimator()
        {
            var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(BearAnimatorPath);
            var stateMachine = controller.layers[0].stateMachine;
            var attack = stateMachine.states.First(s => s.state.name == "Attack1").state;
            var attackTrigger = stateMachine.anyStateTransitions.First(t => t.destinationState == attack);

            var added = 0;
            added += AddActionState(controller, stateMachine, attack, attackTrigger, "Slam", "Bear_Attack5", 1.5f);
            added += AddActionState(controller, stateMachine, attack, attackTrigger, "Devour", "Bear_Attack3", 1.2f);
            added += AddActionState(controller, stateMachine, attack, attackTrigger, "Spit", "Bear_Buff", 1.6f);

            EditorUtility.SetDirty(controller);
            Log.AppendLine($"Bear animator: added {added} states");
        }

        private static int AddActionState(UnityEditor.Animations.AnimatorController controller, AnimatorStateMachine stateMachine,
            AnimatorState template, AnimatorStateTransition templateTrigger, string name, string clipName, float speed)
        {
            if (stateMachine.states.Any(s => s.state.name == name)) return 0;

            var clip = AssetDatabase.LoadAllAssetsAtPath($"{BearAnimationsFolder}{clipName}.fbx")
                .OfType<AnimationClip>().First(c => c.name == clipName);

            if (controller.parameters.All(p => p.name != name))
                controller.AddParameter(name, AnimatorControllerParameterType.Trigger);

            var state = stateMachine.AddState(name);
            state.motion = clip;
            state.speed = speed;

            foreach (var exit in template.transitions)
            {
                var transition = state.AddTransition(exit.destinationState);
                transition.hasExitTime = exit.hasExitTime;
                transition.exitTime = exit.exitTime;
                transition.hasFixedDuration = exit.hasFixedDuration;
                transition.duration = exit.duration;
                foreach (var condition in exit.conditions)
                    transition.AddCondition(condition.mode, condition.threshold, condition.parameter);
            }

            var trigger = stateMachine.AddAnyStateTransition(state);
            trigger.hasExitTime = false;
            trigger.hasFixedDuration = templateTrigger.hasFixedDuration;
            trigger.duration = templateTrigger.duration;
            trigger.canTransitionToSelf = templateTrigger.canTransitionToSelf;
            trigger.AddCondition(AnimatorConditionMode.If, 0f, name);
            return 1;
        }

        #endregion

        #region Scene wiring

        /// <summary>
        /// Adds the effects player and graphics options to the open game scene.
        /// </summary>
        public static string SetUpMainScene()
        {
            Log.Clear();
            var scene = GetOpenScene(MainScenePath);

            var effectsObject = FindOrCreateRoot(scene, "Game Effects");
            var effects = GetOrAdd<GameEffects>(effectsObject);
            var serialized = new SerializedObject(effects);
            var list = serialized.FindProperty("effects");
            var types = (GameEffectType[])Enum.GetValues(typeof(GameEffectType));
            list.arraySize = types.Length;

            for (var i = 0; i < types.Length; i++)
            {
                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("type").enumValueIndex = (int)types[i];
                entry.FindPropertyRelative("particles").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<ParticleSystem>(GetEffectPath(types[i]));
                entry.FindPropertyRelative("volume").floatValue = 0.9f;

                var clips = entry.FindPropertyRelative("clips");
                clips.arraySize = 1;
                clips.GetArrayElementAtIndex(0).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/{GetClipName(types[i])}.wav");
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var graphicsObject = FindOrCreateRoot(scene, "Graphics Settings");
            var graphics = new SerializedObject(GetOrAdd<GraphicsSettingsApplier>(graphicsObject));
            var lights = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
                .Where(l => l.type == LightType.Directional).ToArray();
            var lightList = graphics.FindProperty("shadowLights");
            lightList.arraySize = lights.Length;
            for (var i = 0; i < lights.Length; i++)
                lightList.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
            graphics.FindProperty("postProcessingVolume").objectReferenceValue = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Volume>(true)).FirstOrDefault();
            graphics.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Log.AppendLine($"Main scene: Game Effects ({types.Length} effects) and Graphics Settings ({lights.Length} lights) set up");
            return Log.ToString();
        }

        /// <summary>
        /// Points the subscene at the gate prefab and lines Elisha's trail with barriers.
        /// </summary>
        public static string SetUpSubScene()
        {
            Log.Clear();
            var scene = GetOpenScene(SubScenePath);
            var roots = scene.GetRootGameObjects();

            var prefabStorage = roots.SelectMany(r => r.GetComponentsInChildren<PrefabAuthoring>(true)).First();
            prefabStorage.cityGatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
            EditorUtility.SetDirty(prefabStorage);

            //Old test obstacles and barriers from an earlier run are replaced.
            foreach (var old in roots.Where(r => r.GetComponent<ObstacleAuthoring>() != null).ToList())
                UnityEngine.Object.DestroyImmediate(old);

            var trail = GetTrail(scene.GetRootGameObjects());
            var placements = new (int Segment, BarrierMaterial Material)[]
            {
                (0, BarrierMaterial.Wood), (5, BarrierMaterial.Wood), (10, BarrierMaterial.Cobblestone),
                (15, BarrierMaterial.Wood), (20, BarrierMaterial.Stone), (27, BarrierMaterial.Cobblestone),
                (32, BarrierMaterial.Wood), (37, BarrierMaterial.Cobblestone), (42, BarrierMaterial.Wood),
                (46, BarrierMaterial.Stone)
            };

            var placed = 0;
            foreach (var (segment, material) in placements)
            {
                if (segment + 1 >= trail.Count) continue;

                var from = trail[segment].position;
                var to = trail[segment + 1].position;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GetBarrierPath(material));
                var bounds = GetBarrierBounds(prefab);
                var position = Vector3.Lerp(from, to, 0.5f);
                position.y = GetGroundHeight(position) - bounds.min.y;

                var along = to - from;
                along.y = 0f;

                var barrier = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                barrier.name = $"Barrier {material} ({segment})";
                barrier.transform.SetPositionAndRotation(position, Quaternion.LookRotation(along.normalized, Vector3.up));
                placed++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Log.AppendLine($"Subscene: gate prefab assigned, {placed} barriers placed along a {trail.Count}-point trail");
            return Log.ToString();
        }

        private static List<Transform> GetTrail(GameObject[] roots)
        {
            var elisha = roots.SelectMany(r => r.GetComponentsInChildren<Authoring.Elisha.FollowTrailAuthoring>(true)).First();
            var current = new SerializedObject(elisha).FindProperty("firstPoint").objectReferenceValue as GameObject;
            var trail = new List<Transform>();

            while (current != null && !trail.Contains(current.transform))
            {
                trail.Add(current.transform);
                var point = current.GetComponent<WalkingPointAuthoring>();
                current = point ? point.NextPoint : null;
            }

            return trail;
        }

        private static float GetGroundHeight(Vector3 position)
        {
            foreach (var terrain in Terrain.activeTerrains)
            {
                var origin = terrain.transform.position;
                var size = terrain.terrainData.size;
                if (position.x < origin.x || position.x > origin.x + size.x) continue;
                if (position.z < origin.z || position.z > origin.z + size.z) continue;
                return terrain.SampleHeight(position) + origin.y;
            }

            return position.y;
        }

        private static void SetUpBuildSettings()
        {
            EditorBuildSettings.scenes = new[] { MenuScenePath, MainScenePath, GameOverScenePath, VictoryScenePath }
                .Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            Log.AppendLine("Build settings: MainMenu, MainGameScene, GameOverScene, VictoryScene");
        }

        #endregion

        #region Menu and victory scenes

        private const string BearModelPath = "Assets/Imported/Blink/Art/Animals/Stylized/Bear/Bear_Prefabs/Bear_4.prefab";
        private const string PlayerBearPath = "Assets/Prefabs/Player/Bear.prefab";
        private const string HaloMaterialPath = "Assets/Art/Materials/Halo Gold.mat";
        private const string MenuBearName = "Menu Bear";
        //The game's own post-processing, so the halo and eyes glow on the menu as they do in play.
        private const string MenuVolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";
        //The menu camera sits about level with the bear's head and sees the halo edge-on. Tipping
        //the halo's top toward the camera shows it as a ring, as the game's higher camera does.
        private const float MenuHaloTiltDegrees = 25f;
        private static readonly Vector3 MenuBearPosition = new(3.0f, -1.8f, 5.6f);
        private const float MenuBearScale = 1.4f;
        private const string FontsFolder = "Assets/Art/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/";

        //The menu and victory screens use the shared UI style.
        private static UITheme Theme => _theme ? _theme : _theme = UIBuilder.LoadTheme();
        private static UITheme _theme;
        private static Color Gold => Theme.gold;
        private static Scene _previousActiveScene;

        private const string VerseText =
            "<sup>23</sup> He went up from there to Bethel, and while he was going up on the way, some small boys " +
            "came out of the city and jeered at him, saying, \u201CGo up, you baldhead! Go up, you baldhead!\u201D " +
            "<sup>24</sup> And he turned around, and when he saw them, he cursed them in the name of the L<smallcaps>ord</smallcaps>. " +
            "And two she-bears came out of the woods and mauled forty-two of the boys. " +
            "<sup>25</sup> From there he went on to Mount Carmel, and from there he returned to Samaria.\n" +
            "<align=right><size=75%><i>2 Kings 2:23\u201325, English Standard Version</i></size></align>";

        private const string Tagline = "Two she-bears. Forty-two boys. One very bald prophet.";

        private const string HowToPlay =
            "Elisha walks the road to Bethel on his own. Children pour out of the woods to mock him, and " +
            "every jeer drains his <b>faith</b>. You are the she-bears: keep the children off him and smash " +
            "the barriers in his way. Get him to Bethel before his faith runs out!";

        private const string ControlsTable =
            "<b><color=#F9CC40>Action<pos=30%>Gamepad<pos=62%>Keyboard and mouse</color></b>\n" +
            "Move<pos=30%>Left stick<pos=62%>WASD / Arrows\n" +
            "Look<pos=30%>Right stick<pos=62%>Mouse\n" +
            "Attack<pos=30%>RT<pos=62%>Left click\n" +
            "Jump<pos=30%>A<pos=62%>Space\n" +
            "Slam<pos=30%>Attack in the air<pos=62%>Attack in the air\n" +
            "Devour<pos=30%>X<pos=62%>E / Right click\n" +
            "Fire child<pos=30%>Devour again within 5 s<pos=62%>Devour again within 5 s\n" +
            "Pause<pos=30%>Start<pos=62%>Esc\n" +
            "Join<pos=30%>Any button<pos=62%>Any key";

        private static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var canvas = CreateSceneBasics(scene, new Color(0.09f, 0.06f, 0.04f));
            AddMenuBear(scene.GetRootGameObjects().Select(r => r.GetComponent<Camera>()).First(c => c != null));

            //The logo: the reference in Bangers, with a tagline under it.
            var title = CreateText(canvas, "Title", "2 KINGS 2:23\u201325", 160f, TextAlignmentOptions.Left);
            UseTitleFont(title, Gold);
            SetAnchors(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(110f, -40f), new Vector2(1300f, 190f));
            var tagline = CreateText(canvas, "Tagline", Tagline, 42f, TextAlignmentOptions.Left);
            tagline.color = Theme.text;
            SetAnchors(tagline.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(118f, -220f), new Vector2(1300f, 60f));

            var mainPanel = CreatePanel(canvas, "Main Panel", new Vector2(440f, 480f), new Vector2(-620f, -40f));
            var play = CreateButton(mainPanel, "Play Button", "Play");
            var controls = CreateButton(mainPanel, "Controls Button", "Controls");
            var options = CreateButton(mainPanel, "Options Button", "Options");
            var quit = CreateButton(mainPanel, "Quit Button", "Quit");

            //The same translation as the join screen in the game scene, with the reference under the verse.
            var verse = CreateText(canvas, "Verse", VerseText, 30f, TextAlignmentOptions.TopLeft);
            verse.color = Theme.text;
            verse.lineSpacing = 6f;
            verse.textWrappingMode = TextWrappingModes.Normal;
            SetAnchors(verse.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(620f, -310f), new Vector2(640f, 600f));

            //Controls and how to play.
            var controlsPanel = CreatePanel(canvas, "Controls Panel", new Vector2(1180f, 760f), new Vector2(-300f, -125f));
            var controlsHeading = CreateText(controlsPanel, "Heading", "HOW TO PLAY", 60f, TextAlignmentOptions.Center);
            UseTitleFont(controlsHeading, Gold);
            controlsHeading.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
            var howTo = CreateText(controlsPanel, "How To Play", HowToPlay, 28f, TextAlignmentOptions.TopLeft);
            howTo.color = Theme.text;
            howTo.textWrappingMode = TextWrappingModes.Normal;
            howTo.gameObject.AddComponent<LayoutElement>().preferredHeight = 150f;
            var table = CreateText(controlsPanel, "Controls Table", ControlsTable, 28f, TextAlignmentOptions.TopLeft);
            table.color = Theme.text;
            table.lineSpacing = 8f;
            table.gameObject.AddComponent<LayoutElement>().preferredHeight = 350f;
            var controlsBack = CreateButton(controlsPanel, "Back Button", "Back");

            //Options in two columns.
            var optionsPanel = CreatePanel(canvas, "Options Panel", new Vector2(1240f, 760f), new Vector2(-300f, -125f));
            var heading = CreateText(optionsPanel, "Heading", "OPTIONS", 60f, TextAlignmentOptions.Center);
            UseTitleFont(heading, Gold);
            heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;
            var columns = CreateColumns(optionsPanel, out var left, out var right);
            columns.gameObject.AddComponent<LayoutElement>().preferredHeight = 500f;

            CreateColumnHeading(left, "SOUND AND CAMERA");
            var masterVolume = CreateSliderRow(left, "Master volume");
            var musicVolume = CreateSliderRow(left, "Music volume");
            var lookSensitivity = CreateSliderRow(left, "Look sensitivity");
            var invertLookY = CreateToggleRow(left, "Invert look Y");
            invertLookY.isOn = false;

            CreateColumnHeading(right, "DISPLAY AND EFFECTS");
            var fullscreen = CreateToggleRow(right, "Fullscreen");
            var vSync = CreateToggleRow(right, "V-Sync");
            var shadows = CreateToggleRow(right, "Shadows");
            var postProcessing = CreateToggleRow(right, "Post-processing");
            var motionBlur = CreateToggleRow(right, "Motion blur");
            var ragdolls = CreateToggleRow(right, "Ragdolls");
            var particles = CreateToggleRow(right, "Particle effects");
            var back = CreateButton(optionsPanel, "Back Button", "Back");

            var menu = new SerializedObject(canvas.gameObject.AddComponent<MainMenu>());
            menu.FindProperty("verseText").objectReferenceValue = verse.gameObject;
            menu.FindProperty("mainPanel").objectReferenceValue = mainPanel.gameObject;
            menu.FindProperty("playButton").objectReferenceValue = play;
            menu.FindProperty("controlsButton").objectReferenceValue = controls;
            menu.FindProperty("optionsButton").objectReferenceValue = options;
            menu.FindProperty("quitButton").objectReferenceValue = quit;
            menu.FindProperty("controlsPanel").objectReferenceValue = controlsPanel.gameObject;
            menu.FindProperty("controlsBackButton").objectReferenceValue = controlsBack;
            menu.FindProperty("optionsPanel").objectReferenceValue = optionsPanel.gameObject;
            menu.FindProperty("masterVolumeSlider").objectReferenceValue = masterVolume;
            menu.FindProperty("musicVolumeSlider").objectReferenceValue = musicVolume;
            menu.FindProperty("lookSensitivitySlider").objectReferenceValue = lookSensitivity;
            menu.FindProperty("invertLookYToggle").objectReferenceValue = invertLookY;
            menu.FindProperty("fullscreenToggle").objectReferenceValue = fullscreen;
            menu.FindProperty("vSyncToggle").objectReferenceValue = vSync;
            menu.FindProperty("shadowsToggle").objectReferenceValue = shadows;
            menu.FindProperty("postProcessingToggle").objectReferenceValue = postProcessing;
            menu.FindProperty("motionBlurToggle").objectReferenceValue = motionBlur;
            menu.FindProperty("ragdollsToggle").objectReferenceValue = ragdolls;
            menu.FindProperty("particlesToggle").objectReferenceValue = particles;
            menu.FindProperty("backButton").objectReferenceValue = back;
            menu.ApplyModifiedPropertiesWithoutUndo();

            scene.GetRootGameObjects().Select(r => r.GetComponent<EventSystem>()).First(e => e != null)
                .firstSelectedGameObject = play.gameObject;

            SaveAndClose(scene, MenuScenePath);
            Log.AppendLine($"Menu scene: {MenuScenePath}");
        }

        /// <summary>
        /// A she-bear standing to the right of the menu, idling, lit from the front.
        /// </summary>
        /// <summary>
        /// The bear on the menu: key light, the bear itself with its halo, and the post-processing
        /// that makes the halo and eyes glow. GraphicsSettingsApplier lets the options switch the
        /// post-processing, motion blur and shadows here too.
        /// </summary>
        private static void AddMenuBear(Camera camera)
        {
            var lightObject = new GameObject("Key Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.92f, 0.8f);
            light.intensity = 1.6f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(28f, 200f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.34f, 0.28f);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BearModelPath);
            if (model == null)
            {
                Log.AppendLine($"Menu scene: no bear model at {BearModelPath}");
                return;
            }

            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MenuVolumeProfilePath);

            var graphics = new SerializedObject(new GameObject("Graphics Settings").AddComponent<GraphicsSettingsApplier>());
            var shadowLights = graphics.FindProperty("shadowLights");
            shadowLights.arraySize = 1;
            shadowLights.GetArrayElementAtIndex(0).objectReferenceValue = light;
            graphics.FindProperty("postProcessingVolume").objectReferenceValue = volume;
            graphics.ApplyModifiedPropertiesWithoutUndo();

            var bear = (GameObject)PrefabUtility.InstantiatePrefab(model);
            bear.name = MenuBearName;
            bear.transform.SetPositionAndRotation(MenuBearPosition, Quaternion.Euler(0f, 215f, 0f));
            bear.transform.localScale = Vector3.one * MenuBearScale;
            var animator = bear.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BearAnimatorPath);
                animator.applyRootMotion = false;
            }

            CopyHaloToMenuBear(bear, camera);
        }

        /// <summary>
        /// Gives the menu bear the same halo as the bear in the game: a copy of the halo object on
        /// the player bear's head bone, placed on the same bone with the same local transform.
        /// Run on its own (with the menu scene open) to add or refresh the halo without rebuilding the menu.
        /// </summary>
        public static string CopyHaloToMenuBear(GameObject menuBear = null, Camera camera = null)
        {
            if (menuBear == null) menuBear = GameObject.Find(MenuBearName);
            if (menuBear == null) return "No menu bear in the open scenes";
            if (camera == null) camera = Camera.main;

            var playerBear = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerBearPath);
            var haloMaterial = AssetDatabase.LoadAssetAtPath<Material>(HaloMaterialPath);
            var halo = playerBear.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(r => r.sharedMaterials.Contains(haloMaterial));
            if (halo == null) return $"No renderer using {HaloMaterialPath} on {PlayerBearPath}";

            var boneName = halo.transform.parent.name;
            var bone = menuBear.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == boneName);
            if (bone == null) return $"The menu bear has no {boneName} bone";

            var old = bone.Find("Halo");
            if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);

            var copy = UnityEngine.Object.Instantiate(halo.gameObject, bone, false);
            copy.name = "Halo";
            copy.layer = bone.gameObject.layer;
            if (camera != null) TiltTowardCamera(copy.transform, camera.transform.position);

            //A soft warm light from the halo onto the bear's face.
            var haloLight = new GameObject("Halo Light").AddComponent<Light>();
            haloLight.transform.SetParent(copy.transform, false);
            haloLight.transform.localPosition = new Vector3(0f, 0f, -21.97f);
            haloLight.type = LightType.Point;
            haloLight.color = new Color(1f, 0.99f, 0.544f);
            haloLight.intensity = 1f;
            haloLight.range = 10f;
            haloLight.shadows = LightShadows.None;
            return $"Halo copied onto {menuBear.name}/{boneName}";
        }

        /// <summary>
        /// Tips the halo's top toward the camera, turning about its own middle.
        /// </summary>
        private static void TiltTowardCamera(Transform halo, Vector3 cameraPosition)
        {
            var renderer = halo.GetComponent<Renderer>();
            var center = renderer ? renderer.bounds.center : halo.position;
            var toCamera = cameraPosition - center;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude < 0.0001f) return;

            var tippedUp = Vector3.RotateTowards(Vector3.up, toCamera.normalized, MenuHaloTiltDegrees * Mathf.Deg2Rad, 0f);
            var tilt = Quaternion.FromToRotation(Vector3.up, tippedUp);
            halo.SetPositionAndRotation(center + tilt * (halo.position - center), tilt * halo.rotation);
        }

        private static void BuildVictoryScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var canvas = CreateSceneBasics(scene, new Color(0.13f, 0.08f, 0.05f));

            var title = CreateText(canvas, "Title", "ELISHA REACHED BETHEL!", 120f, TextAlignmentOptions.Center);
            UseTitleFont(title, Gold);
            SetAnchors(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1800f, 150f));

            var subtitle = CreateText(canvas, "Subtitle", "The bears' work is done. Here is how they did.", 40f, TextAlignmentOptions.Center);
            subtitle.color = Theme.text;
            SetAnchors(subtitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -185f), new Vector2(1700f, 60f));

            //The cards sit in a row; ScoreTallyUI copies the template once per player.
            var cards = CreateUIObject("Cards", canvas);
            SetAnchors((RectTransform)cards.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(1800f, 580f));
            var row = cards.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 40f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = false;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var template = CreateVictoryCard(cards.transform);

            var total = CreateText(canvas, "Total Text", string.Empty, 72f, TextAlignmentOptions.Center);
            UseTitleFont(total, Theme.text);
            SetAnchors(total.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(1400f, 90f));

            var timer = CreateText(canvas, "Timer Text", string.Empty, 48f, TextAlignmentOptions.Center);
            UseTitleFont(timer, Gold);
            SetAnchors(timer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(300f, 70f));
            var prompt = CreateText(canvas, "Prompt Text",
                $"{Theme.Highlight("A / Space")}  Play again          {Theme.Highlight("B / Esc")}  Main menu", 52f, TextAlignmentOptions.Center);
            UseTitleFont(prompt, Theme.text);
            SetAnchors(prompt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 70f));

            var tallyUI = new SerializedObject(canvas.gameObject.AddComponent<ScoreTallyUI>());
            tallyUI.FindProperty("cardTemplate").objectReferenceValue = template;
            tallyUI.FindProperty("totalText").objectReferenceValue = total;
            tallyUI.ApplyModifiedPropertiesWithoutUndo();

            var restart = new SerializedObject(canvas.gameObject.AddComponent<RestartGame>());
            restart.FindProperty("timerText").objectReferenceValue = timer;
            restart.FindProperty("promptText").objectReferenceValue = prompt;
            restart.FindProperty("timer").floatValue = 8f;
            restart.FindProperty("sceneToLoad").stringValue = "MainMenu";
            restart.ApplyModifiedPropertiesWithoutUndo();

            SaveAndClose(scene, VictoryScenePath);
            Log.AppendLine($"Victory scene: {VictoryScenePath}");
        }

        /// <summary>
        /// A card: a header in the player's color, the score, what they did, and a slot for the award stamp.
        /// </summary>
        private static VictoryCard CreateVictoryCard(Transform parent)
        {
            var cardObject = CreateUIObject("Card Template", parent);
            ((RectTransform)cardObject.transform).sizeDelta = new Vector2(400f, 560f);
            var background = cardObject.AddComponent<Image>();
            StyleRounded(background, Theme.panel);
            AddShadow(cardObject);
            var card = cardObject.AddComponent<VictoryCard>();

            var header = CreateUIObject("Header", cardObject.transform).AddComponent<Image>();
            StyleRounded(header, Theme.GetPlayerColor(0));
            SetAnchors(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(400f, 84f));
            card.header = header;
            card.playerLabel = CreateText(header.transform, "Player Label", "PLAYER 1", 54f, TextAlignmentOptions.Center);
            UseTitleFont(card.playerLabel, Theme.panel);
            Stretch(card.playerLabel.rectTransform);

            card.scoreText = CreateText(cardObject.transform, "Score", "0", 96f, TextAlignmentOptions.Center);
            UseTitleFont(card.scoreText, Theme.text);
            SetAnchors(card.scoreText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(380f, 110f));

            card.statsText = CreateText(cardObject.transform, "Stats", string.Empty, 28f, TextAlignmentOptions.Top);
            card.statsText.color = Theme.text;
            card.statsText.lineSpacing = 6f;
            SetAnchors(card.statsText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(380f, 170f));

            var award = CreateUIObject("Award", cardObject.transform).AddComponent<Image>();
            StyleRounded(award, Theme.gold);
            AddShadow(award.gameObject);
            SetAnchors(award.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(360f, 140f));
            card.award = award.rectTransform;
            card.awardTitle = CreateText(award.transform, "Title", "TOP BEAR", 46f, TextAlignmentOptions.Center);
            UseTitleFont(card.awardTitle, Theme.panel);
            //Long award names shrink to one line instead of running into the line under them.
            card.awardTitle.textWrappingMode = TextWrappingModes.NoWrap;
            card.awardTitle.enableAutoSizing = true;
            card.awardTitle.fontSizeMin = 26f;
            card.awardTitle.fontSizeMax = 46f;
            SetAnchors(card.awardTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(340f, 60f));
            card.awardLine = CreateText(award.transform, "Line", string.Empty, 22f, TextAlignmentOptions.Top);
            card.awardLine.color = Theme.panel;
            card.awardLine.textWrappingMode = TextWrappingModes.Normal;
            SetAnchors(card.awardLine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(330f, 60f));

            cardObject.SetActive(false);
            return card;
        }

        private static void UseTitleFont(TMP_Text text, Color color)
        {
            text.font = Theme.titleFont;
            text.color = color;
            var shadow = AssetDatabase.LoadAssetAtPath<Material>(FontsFolder + "Bangers SDF - Drop Shadow.mat");
            if (shadow != null) text.fontSharedMaterial = shadow;
        }

        private static void StyleRounded(Image image, Color color)
        {
            image.sprite = Theme.panelSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
        }

        private static void AddShadow(GameObject target)
        {
            var shadow = target.AddComponent<Shadow>();
            shadow.effectColor = Theme.shadow;
            shadow.effectDistance = new Vector2(5f, -5f);
        }

        /// <summary>
        /// Two side-by-side columns for option rows.
        /// </summary>
        private static Transform CreateColumns(Transform parent, out Transform left, out Transform right)
        {
            var columns = CreateUIObject("Columns", parent);
            var row = columns.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 50f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            left = CreateColumn(columns.transform, "Left Column");
            right = CreateColumn(columns.transform, "Right Column");
            return columns.transform;
        }

        private static Transform CreateColumn(Transform parent, string name)
        {
            var column = CreateUIObject(name, parent);
            var layout = column.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return column.transform;
        }

        private static void CreateColumnHeading(Transform column, string text)
        {
            var heading = CreateText(column, "Heading", text, 34f, TextAlignmentOptions.MidlineLeft);
            UseTitleFont(heading, Theme.mutedText);
            heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
        }

        /// <summary>
        /// Camera, event system and a 1920x1080 reference canvas. Returns the canvas transform.
        /// </summary>
        private static Transform CreateSceneBasics(Scene scene, Color backgroundColor)
        {
            //New objects land in the active scene, so the new scene is active until SaveAndClose.
            _previousActiveScene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(scene);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = backgroundColor;
            cameraObject.AddComponent<AudioListener>();

            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            eventSystem.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var canvasObject = new GameObject("Canvas", typeof(RectTransform));
            canvasObject.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvasObject.transform;
        }

        private static void SaveAndClose(Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path);
            if (_previousActiveScene.IsValid()) SceneManager.SetActiveScene(_previousActiveScene);
            EditorSceneManager.CloseScene(scene, true);
        }

        private static Transform CreatePanel(Transform parent, string name, Vector2 size, Vector2 position)
        {
            var panel = CreateUIObject(name, parent);
            //Edged in gold, and a touch lighter than the HUD panels: the menu's background is nearly
            //black once post-processing darkens it, and the plain panel colour vanished into it.
            //Kept dark enough that the brown buttons still stand out from it.
            var fill = Color.Lerp(Theme.panel, Theme.brown, 0.12f);
            //Opaque: the outline draws gold copies of the panel behind it, which tint a see-through fill.
            fill.a = 1f;
            StyleRounded(panel.AddComponent<Image>(), fill);
            var edge = panel.AddComponent<Outline>();
            var edgeColor = Theme.gold;
            edgeColor.a = 0.55f;
            edge.effectColor = edgeColor;
            edge.effectDistance = new Vector2(2f, -2f);
            AddShadow(panel);
            SetAnchors((RectTransform)panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(40, 40, 30, 30);
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            return panel.transform;
        }

        private static Button CreateButton(Transform parent, string name, string label)
        {
            var buttonObject = CreateUIObject(name, parent);
            StyleRounded(buttonObject.AddComponent<Image>(), Color.white);
            buttonObject.AddComponent<LayoutElement>().preferredHeight = 90f;

            var button = buttonObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Theme.brown;
            colors.highlightedColor = Color.Lerp(Theme.brown, Gold, 0.35f);
            colors.selectedColor = Gold;
            colors.pressedColor = Theme.goldDark;
            button.colors = colors;

            var text = CreateText(buttonObject.transform, "Label", label.ToUpperInvariant(), 54f, TextAlignmentOptions.Center);
            UseTitleFont(text, Theme.text);
            Stretch(text.rectTransform);
            return button;
        }

        private static Slider CreateSliderRow(Transform parent, string label)
        {
            var row = CreateRow(parent, label);
            var sliderObject = DefaultControls.CreateSlider(GetUIResources());
            sliderObject.transform.SetParent(row, false);
            SetLayerRecursively(sliderObject, row.gameObject.layer);

            var element = sliderObject.AddComponent<LayoutElement>();
            element.preferredWidth = 240f;
            element.preferredHeight = 40f;

            var slider = sliderObject.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.fillRect.GetComponent<Image>().color = Gold;
            return slider;
        }

        private static Toggle CreateToggleRow(Transform parent, string label)
        {
            var row = CreateRow(parent, label);
            var toggleObject = DefaultControls.CreateToggle(GetUIResources());
            toggleObject.transform.SetParent(row, false);
            SetLayerRecursively(toggleObject, row.gameObject.layer);

            //The stock toggle comes with a legacy Text label. The row already has a TextMesh Pro one.
            var legacyLabel = toggleObject.GetComponentInChildren<Text>();
            if (legacyLabel != null) UnityEngine.Object.DestroyImmediate(legacyLabel.gameObject);

            var element = toggleObject.AddComponent<LayoutElement>();
            element.preferredWidth = 240f;
            element.preferredHeight = 44f;

            var toggle = toggleObject.GetComponent<Toggle>();
            var box = (RectTransform)toggle.targetGraphic.transform;
            box.sizeDelta = new Vector2(44f, 44f);
            box.anchoredPosition = new Vector2(22f, -22f);
            ((RectTransform)toggle.graphic.transform).sizeDelta = new Vector2(44f, 44f);
            toggle.graphic.color = new Color(0.2f, 0.12f, 0.05f);
            toggle.isOn = true;
            return toggle;
        }

        private static Transform CreateRow(Transform parent, string label)
        {
            var row = CreateUIObject($"{label} Row", parent);
            row.AddComponent<LayoutElement>().preferredHeight = 56f;

            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            var text = CreateText(row.transform, "Label", label, 32f, TextAlignmentOptions.MidlineLeft);
            var element = text.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 300f;
            element.preferredHeight = 50f;
            return row.transform;
        }

        private static DefaultControls.Resources GetUIResources()
        {
            return new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd")
            };
        }

        #endregion

        #region Trees

        private const string TexturesFolder = "Assets/Art/Textures/Generated";
        private const string ForestFolder = "Assets/Imported/Fantasy Forest Environment Free Sample";
        private const string TreePrefabPath = "Assets/Prefabs/Trees/tree_1 Variant.prefab";

        //Matches TextureBrightness in ChangeTreeColorsSystem.
        private const float TreeTextureBrightness = 0.35f;

        /// <summary>
        /// Moves the trees onto materials with greyscale textures, so ChangeTreeColorsSystem's tints
        /// decide their color. The textures themselves are generated outside Unity.
        /// </summary>
        public static string SetUpTrees()
        {
            Log.Clear();
            AssetDatabase.Refresh();

            //The base colors are only what the Editor shows; at runtime every tree gets its own tint.
            var bark = BuildTreeMaterial("Tree Bark", "bark01_bottom", "bark01_bottom.tga", "Tree Bark Grey.png",
                new Color(0.4f, 0.35f, 0.3f));
            var leaves = BuildTreeMaterial("Tree Leaves", "tree_branches", "tree_branches.png", "Tree Leaves Grey.png",
                new Color(0.45f, 0.58f, 0.15f));

            var prefabRoot = PrefabUtility.LoadPrefabContents(TreePrefabPath);
            SwapTreeMaterials(prefabRoot.GetComponentsInChildren<MeshRenderer>(true), bark, leaves);
            PrefabUtility.SaveAsPrefabAsset(prefabRoot, TreePrefabPath);
            PrefabUtility.UnloadPrefabContents(prefabRoot);

            var scene = GetOpenScene(SubScenePath);
            var swapped = SwapTreeMaterials(
                scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)), bark, leaves);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            AssetDatabase.SaveAssets();
            Log.AppendLine($"Trees: {swapped} tree renderers in the subscene now use Tree Bark and Tree Leaves");
            return Log.ToString();
        }

        private static Material BuildTreeMaterial(string name, string sourceMaterial, string sourceTexture,
            string greyTexture, Color editorColor)
        {
            EnsureFolder(MaterialsFolder);
            var greyPath = $"{TexturesFolder}/{greyTexture}";
            CopyTextureImportSettings($"{ForestFolder}/Textures/{sourceTexture}", greyPath);

            var path = $"{MaterialsFolder}/{name}.mat";
            if (!File.Exists(path)) AssetDatabase.CopyAsset($"{ForestFolder}/Materials/{sourceMaterial}.mat", path);

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(greyPath);
            material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);

            var tint = (editorColor.linear / TreeTextureBrightness).gamma;
            tint.a = 1f;
            material.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CopyTextureImportSettings(string sourcePath, string targetPath)
        {
            var source = (TextureImporter)AssetImporter.GetAtPath(sourcePath);
            var target = (TextureImporter)AssetImporter.GetAtPath(targetPath);

            target.sRGBTexture = true;
            target.alphaSource = source.alphaSource;
            target.alphaIsTransparency = source.alphaIsTransparency;
            target.mipmapEnabled = source.mipmapEnabled;
            target.mipMapsPreserveCoverage = source.mipMapsPreserveCoverage;
            target.alphaTestReferenceValue = source.alphaTestReferenceValue;
            target.wrapMode = source.wrapMode;
            target.filterMode = source.filterMode;
            target.anisoLevel = source.anisoLevel;
            target.maxTextureSize = source.maxTextureSize;
            target.textureCompression = source.textureCompression;
            target.SaveAndReimport();
        }

        private static int SwapTreeMaterials(IEnumerable<MeshRenderer> renderers, Material bark, Material leaves)
        {
            var swapped = 0;
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                var hasChanged = false;

                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;

                    var replacement = materials[i].name switch
                    {
                        "bark01_bottom" => bark,
                        "tree_branches" => leaves,
                        _ => null
                    };
                    if (replacement == null) continue;

                    materials[i] = replacement;
                    hasChanged = true;
                }

                if (!hasChanged) continue;

                renderer.sharedMaterials = materials;
                EditorUtility.SetDirty(renderer);
                swapped++;
            }

            return swapped;
        }

        #endregion

        #region Fast child streamer

        private const string FastChildAvatarPath = "Assets/Prefabs/NPCs/Child Animators/Child Animator Fast Variant.prefab";
        private const string StreamerName = "Speed Streamer";

        /// <summary>
        /// A short, faint trail from the Fast child's back, so it reads differently from the Base
        /// child at a glance. It only shows while the child is moving.
        /// </summary>
        public static string SetUpFastChildStreamer()
        {
            Log.Clear();
            var root = PrefabUtility.LoadPrefabContents(FastChildAvatarPath);
            var chest = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Starter_Chest");

            foreach (var old in chest.Cast<Transform>().Where(t => t.name == StreamerName).ToList())
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            var streamer = new GameObject(StreamerName) { layer = chest.gameObject.layer };
            streamer.transform.SetParent(chest, false);
            //Between the shoulder blades, in the avatar's own space (+Z forward).
            streamer.transform.position = root.transform.TransformPoint(new Vector3(0f, 1.3f, -0.2f));

            var trail = streamer.AddComponent<TrailRenderer>();
            trail.sharedMaterial = GetStreamerMaterial();
            trail.time = 0.18f;
            trail.minVertexDistance = 0.08f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.18f), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(0.85f, 0.95f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(0f, 1f) }
            };
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCapVertices = 2;

            PrefabUtility.SaveAsPrefabAsset(root, FastChildAvatarPath);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Log.AppendLine("Fast child: speed streamer added under Starter_Chest");
            return Log.ToString();
        }

        /// <summary>
        /// Unlit and alpha blended, tinted by the trail's vertex colors.
        /// </summary>
        private static Material GetStreamerMaterial()
        {
            EnsureFolder(MaterialsFolder);
            var path = $"{MaterialsFolder}/Speed Streamer.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetColor("_BaseColor", Color.white);
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        #endregion

        #region Large child spikes

        private const string MeshesFolder = "Assets/Art/Meshes/Generated";
        private const string LargeChildAvatarPath = "Assets/Prefabs/NPCs/Child Animators/Child Animator Large Variant.prefab";
        private const string SpikeName = "Spike";

        /// <summary>
        /// Adds small black spikes to the Large child's avatar, the same way the Tanky child's metal
        /// plates are added: plain objects parented under the armor pieces.
        /// </summary>
        public static string SetUpLargeChildSpikes()
        {
            Log.Clear();
            var mesh = GetSpikeMesh();
            var material = GetMaterial("Spike Black", new Color(0.012f, 0.012f, 0.012f), 0f);
            
            //Matte: with highlights and sky reflections the spikes read as dark blue instead of black.
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");

            var root = PrefabUtility.LoadPrefabContents(LargeChildAvatarPath);
            var parent = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Starter_Chest");

            foreach (var old in parent.Cast<Transform>().Where(t => t.name.StartsWith(SpikeName)).ToList())
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            //Positions and directions are in the avatar's own space: +Z is forward, the torso
            //runs from about 0.75 to 1.55 high and is about 0.43 wide and deep.
            var spikes = new (Vector3 Position, Vector3 Direction, float Length)[]
            {
                //down the spine
                (new Vector3(0f, 1.42f, -0.16f), new Vector3(0f, 0.5f, -1f), 0.26f),
                (new Vector3(0f, 1.22f, -0.19f), new Vector3(0f, 0.15f, -1f), 0.28f),
                (new Vector3(0f, 1.02f, -0.18f), new Vector3(0f, -0.1f, -1f), 0.24f),
                //either side of the spine
                (new Vector3(-0.13f, 1.32f, -0.16f), new Vector3(-0.5f, 0.3f, -1f), 0.22f),
                (new Vector3(0.13f, 1.32f, -0.16f), new Vector3(0.5f, 0.3f, -1f), 0.22f),
                //shoulders
                (new Vector3(-0.27f, 1.56f, 0f), new Vector3(-0.45f, 1f, 0f), 0.22f),
                (new Vector3(0.27f, 1.56f, 0f), new Vector3(0.45f, 1f, 0f), 0.22f),
                (new Vector3(-0.33f, 1.46f, -0.03f), new Vector3(-1f, 0.25f, -0.25f), 0.2f),
                (new Vector3(0.33f, 1.46f, -0.03f), new Vector3(1f, 0.25f, -0.25f), 0.2f)
            };

            const float spikeWidth = 0.09f;
            var toParent = parent.worldToLocalMatrix * root.transform.localToWorldMatrix;
            var rotationToParent = Quaternion.Inverse(parent.rotation) * root.transform.rotation;

            for (var i = 0; i < spikes.Length; i++)
            {
                var spike = new GameObject($"{SpikeName} ({i + 1})") { layer = parent.gameObject.layer };
                spike.AddComponent<MeshFilter>().sharedMesh = mesh;
                spike.AddComponent<MeshRenderer>().sharedMaterial = material;

                spike.transform.SetParent(parent, false);
                spike.transform.localPosition = toParent.MultiplyPoint3x4(spikes[i].Position);
                spike.transform.localRotation = rotationToParent *
                                                Quaternion.FromToRotation(Vector3.up, spikes[i].Direction.normalized);
                spike.transform.localScale = new Vector3(spikeWidth, spikes[i].Length, spikeWidth);
            }

            PrefabUtility.SaveAsPrefabAsset(root, LargeChildAvatarPath);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Log.AppendLine($"Large child: {spikes.Length} spikes added under Starter_Chest");
            return Log.ToString();
        }

        /// <summary>
        /// A six-sided cone, one unit tall and one unit across, with its base at the origin.
        /// </summary>
        private static Mesh GetSpikeMesh()
        {
            EnsureFolder(MeshesFolder);
            var path = $"{MeshesFolder}/Spike.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;

            const int sides = 6;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var tip = Vector3.up;

            for (var i = 0; i < sides; i++)
            {
                var a = GetConeBasePoint(i, sides);
                var b = GetConeBasePoint(i + 1, sides);

                //Each face has its own vertices so the cone is flat shaded.
                vertices.AddRange(new[] { tip, b, a });
                triangles.AddRange(new[] { vertices.Count - 3, vertices.Count - 2, vertices.Count - 1 });

                vertices.AddRange(new[] { Vector3.zero, a, b });
                triangles.AddRange(new[] { vertices.Count - 3, vertices.Count - 2, vertices.Count - 1 });
            }

            mesh = new Mesh { name = "Spike" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Vector3 GetConeBasePoint(int index, int sides)
        {
            var angle = index * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
        }

        #endregion

        #region Helpers

        private static GameObject AddPrimitive(PrimitiveType type, Transform parent, string name, Vector3 position,
            Vector3 scale, Vector3 rotation, Material material)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;

            //Barriers use the physics shape on their root, and the gate has no collision.
            UnityEngine.Object.DestroyImmediate(primitive.GetComponent<Collider>());

            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localRotation = Quaternion.Euler(rotation);
            primitive.transform.localScale = scale;
            primitive.GetComponent<MeshRenderer>().sharedMaterial = material;
            return primitive;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var uiObject = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            uiObject.transform.SetParent(parent, false);
            return uiObject;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, string text, float size,
            TextAlignmentOptions alignment)
        {
            var label = CreateUIObject(name, parent).AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.font = Theme.bodyFont;
            label.color = Theme.text;
            label.raycastTarget = false;
            return label;
        }

        private static TextMeshProUGUI FindOrCreateText(Transform parent, string name, string text, float size,
            TextAlignmentOptions alignment)
        {
            var existing = parent.Find(name);
            return existing != null
                ? existing.GetComponent<TextMeshProUGUI>()
                : CreateText(parent, name, text, size, alignment);
        }

        private static void SetAnchors(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float margin = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * margin;
            rect.offsetMax = Vector2.one * -margin;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }

        private static Scene GetOpenScene(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            return scene.IsValid() && scene.isLoaded
                ? scene
                : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        private static GameObject FindOrCreateRoot(Scene scene, string name)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
            if (existing != null) return existing;

            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
        }

        private static T GetOrAdd<T>(GameObject target) where T : UnityEngine.Component
        {
            return target.TryGetComponent<T>(out var existing) ? existing : target.AddComponent<T>();
        }

        private static float Range(Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        #endregion
    }
}
