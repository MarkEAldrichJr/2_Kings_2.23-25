using Authoring.Elisha;
using Component;
using Component.NPCs;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using ProjectDawn.Navigation;
using Unity.Burst;
using Unity.CharacterController;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Systems.Animations
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(Player.BearAttackSystem))]
    public partial struct AnimationStateDiscoverySystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var playerBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<AnimationStateComp>();
            state.RequireForUpdate(state.GetEntityQuery(playerBuilder));
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            DiscoverPlayerAnimationState(ref state);
            DiscoverElishaAnimationState(ref state);
            DiscoverChildAnimationState(ref state);
        }

        [BurstCompile]
        private void DiscoverPlayerAnimationState(ref SystemState state)
        {
            foreach (var (animationState, characterBody, slam, request) in SystemAPI
                         .Query<RefRW<AnimationStateComp>, RefRO<KinematicCharacterBody>,
                             RefRO<BearSlam>, RefRW<BearAnimationRequest>>())
            {
                var currentState = animationState.ValueRO.Value;
                
                //An attack that started this frame plays its one-shot animation.
                if (request.ValueRO.Pending)
                {
                    request.ValueRW.Pending = false;
                    animationState.ValueRW.Value = request.ValueRO.Value;
                    animationState.ValueRW.HasChangedThisFrame = true;
                    continue;
                }

                //Hold the slam pose until the bear lands.
                if (slam.ValueRO.IsSlamming)
                {
                    animationState.ValueRW.HasChangedThisFrame = false;
                    continue;
                }
                
                var velocity = math.length(characterBody.ValueRO.RelativeVelocity);
                var newState = currentState;
                
                if (!characterBody.ValueRO.IsGrounded)
                    newState = AnimationStateEnum.Jump;
                else if (velocity < animationState.ValueRO.IdleWalkThreshold)
                    newState = AnimationStateEnum.Idle;
                else if (velocity < animationState.ValueRO.WalkRunThreshold)
                    newState = AnimationStateEnum.Walk;
                else
                    newState = AnimationStateEnum.Run;

                //Going from an attack to airborne must not fire the jump trigger, which would cut the attack off.
                var isJumpAfterAttack = newState == AnimationStateEnum.Jump && IsAttackState(currentState);
                
                animationState.ValueRW.Value = newState;
                //|= keeps a change AnimationSystem hasn't pushed yet, e.g. one made before the avatar existed.
                animationState.ValueRW.HasChangedThisFrame |= newState != currentState && !isJumpAfterAttack;
            }
        }

        private static bool IsAttackState(AnimationStateEnum state)
        {
            return state is AnimationStateEnum.Attack or AnimationStateEnum.Slam
                or AnimationStateEnum.Devour or AnimationStateEnum.Spit;
        }
        
        [BurstCompile]
        private void DiscoverElishaAnimationState(ref SystemState state)
        {
            foreach (var (animState, elishaFaith, body) in SystemAPI
                         .Query<RefRW<AnimationStateComp>, RefRO<ElishaFaith>, RefRW<AgentBody>>()
                         .WithAll<NpcTag, FollowTrail>().WithNone<RequirePlayerTag>())
            {
                var currentState = animState.ValueRO.Value;
                
                if (elishaFaith.ValueRO.TimeSinceLastDamage < 1.1)
                {
                    //body.ValueRW.IsStopped = true;
                    animState.ValueRW.Value = AnimationStateEnum.Fear;
                }
                else
                {
                    //body.ValueRW.IsStopped = false;
                    animState.ValueRW.Value = AnimationStateEnum.Walk;
                }

                //|= keeps a change AnimationSystem hasn't pushed yet. Elisha can start walking before
                //his avatar exists (a quick join or Try again), and he used to slide in his idle pose.
                animState.ValueRW.HasChangedThisFrame |= animState.ValueRO.Value != currentState;
            }
        }

        [BurstCompile]
        private void DiscoverChildAnimationState(ref SystemState state)
        {
            foreach (var animState in SystemAPI
                         .Query<RefRW<AnimationStateComp>>()
                         .WithAll<FleeFlag>())
            {
                if (animState.ValueRO.Value == AnimationStateEnum.Run) continue;

                animState.ValueRW.Value = AnimationStateEnum.Run;
                animState.ValueRW.HasChangedThisFrame = true;
            }
            
            foreach (var animState in SystemAPI
                         .Query<RefRW<AnimationStateComp>>()
                         .WithAll<MoveToTargetFlag>())
            {
                if (animState.ValueRO.Value == AnimationStateEnum.Run) continue;

                animState.ValueRW.Value = AnimationStateEnum.Run;
                animState.ValueRW.HasChangedThisFrame = true;
            }
            
            foreach (var animState in SystemAPI
                         .Query<RefRW<AnimationStateComp>>()
                         .WithAll<SneakFlag>())
            {
                if (animState.ValueRO.Value == AnimationStateEnum.Walk) continue;

                animState.ValueRW.Value = AnimationStateEnum.Walk;
                animState.ValueRW.HasChangedThisFrame = true;
            }
            
            foreach (var animState in SystemAPI
                         .Query<RefRW<AnimationStateComp>>()
                         .WithAll<AttackFlag>())
            {
                if (animState.ValueRO.Value == AnimationStateEnum.Attack) continue;

                animState.ValueRW.Value = AnimationStateEnum.Attack;
                animState.ValueRW.HasChangedThisFrame = true;
            }
        }
    }
}