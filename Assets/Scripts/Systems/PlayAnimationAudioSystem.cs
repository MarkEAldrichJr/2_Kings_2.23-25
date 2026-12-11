using System;
using Authoring;
using Component;
using Component.NPCs;
using Mono;
using Systems.Animations;
using Unity.Entities;

namespace Systems
{
    /// <summary>
    /// Runs between the system that flags animation changes and the one that consumes the flag.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(AnimationStateDiscoverySystem))]
    [UpdateBefore(typeof(AnimationSystem))]
    public partial struct PlayAnimationAudioSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            HandleBearSounds(ref state);
            HandleChildSounds(ref state);
            HandleElishaSounds(ref state);
        }

        private void HandleBearSounds(ref SystemState state)
        {
            foreach (var (audioRef, animationState) in SystemAPI
                         .Query<RefRO<AudioRefComponent>, RefRO<AnimationStateComp>>()
                         .WithAll<BearTag>())
            {
                if (!animationState.ValueRO.HasChangedThisFrame) continue;

                var soundClipEnum = animationState.ValueRO.Value switch
                {
                    AnimationStateEnum.Idle => SoundClipEnum.Idle,
                    AnimationStateEnum.Walk => SoundClipEnum.Walk,
                    AnimationStateEnum.Run => SoundClipEnum.Run,
                    AnimationStateEnum.Jump => SoundClipEnum.Jump,
                    AnimationStateEnum.Attack => SoundClipEnum.Attack,
                    AnimationStateEnum.Slam => SoundClipEnum.Attack,
                    AnimationStateEnum.Devour => SoundClipEnum.Attack,
                    AnimationStateEnum.Spit => SoundClipEnum.Attack,
                    AnimationStateEnum.Prone => SoundClipEnum.Idle,
                    AnimationStateEnum.Fear => SoundClipEnum.Idle,
                    _ => throw new ArgumentOutOfRangeException()
                };

                audioRef.ValueRO.AudioControllerGo.Value.SetAudioState(soundClipEnum);
            }
        }

        /// <summary>
        /// Children follow what they are doing, not their animation: chasing and fleeing share the
        /// run animation, so going by the animation, a child chasing Elisha never screamed when it
        /// turned to flee. Only one that had been mocking him did.
        /// </summary>
        private void HandleChildSounds(ref SystemState state)
        {
            foreach (var (audioRef, sound, entity) in SystemAPI
                         .Query<RefRO<AudioRefComponent>, RefRW<ChildSoundState>>()
                         .WithAll<ChildTag>()
                         .WithEntityAccess())
            {
                //A knocked down child is a ragdoll: keep quiet until it gets up.
                if (SystemAPI.IsComponentEnabled<KnockedDown>(entity)) continue;

                var soundClipType = SoundClipEnum.Run;
                if (SystemAPI.IsComponentEnabled<AttackFlag>(entity))
                    soundClipType = SoundClipEnum.Attack;
                else if (SystemAPI.IsComponentEnabled<FleeFlag>(entity))
                    soundClipType = SoundClipEnum.Fear;
                else if (SystemAPI.IsComponentEnabled<MoveToTargetFlag>(entity))
                    soundClipType = SoundClipEnum.Run;
                else if (SystemAPI.IsComponentEnabled<SneakFlag>(entity))
                    soundClipType = SoundClipEnum.Walk;

                if (sound.ValueRO.HasPlayed && sound.ValueRO.Last == soundClipType) continue;
                sound.ValueRW.HasPlayed = true;
                sound.ValueRW.Last = soundClipType;
                audioRef.ValueRO.AudioControllerGo.Value.SetAudioState(soundClipType);
            }
        }

        private void HandleElishaSounds(ref SystemState state)
        {
            foreach (var (audioRef, animState) in SystemAPI
                         .Query<RefRO<AudioRefComponent>, RefRO<AnimationStateComp>>()
                         .WithAll<ElishaFaith>())
            {
                if (!animState.ValueRO.HasChangedThisFrame) continue;
                var soundClip = animState.ValueRO.Value switch
                {
                    AnimationStateEnum.Idle => SoundClipEnum.Idle,
                    AnimationStateEnum.Walk => SoundClipEnum.Walk,
                    AnimationStateEnum.Fear => SoundClipEnum.Fear,
                    _ => throw new ArgumentOutOfRangeException()
                };
                audioRef.ValueRO.AudioControllerGo.Value.SetAudioState(soundClip);
            }
        }
    }

    /// <summary>The last sound a child's behavior asked for, so each change plays once.</summary>
    public struct ChildSoundState : IComponentData
    {
        public SoundClipEnum Last;
        public bool HasPlayed;
    }
}