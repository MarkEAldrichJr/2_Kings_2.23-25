using System;
using System.Collections.Generic;
using Systems.General;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Mono
{
    /// <summary>
    /// Plays the particles and sound for gameplay events raised by the ECS side
    /// (barrier hits and breaks, slams, devouring, the gate appearing).
    /// </summary>
    public class GameEffects : MonoBehaviour
    {
        [Serializable]
        public class Effect
        {
            public GameEffectType type;
            public ParticleSystem particles;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
        }

        public static GameEffects Instance { get; private set; }

        [SerializeField] private Effect[] effects;
        [Tooltip("How many of the same effect can play at once before the oldest is reused.")]
        [SerializeField] private int copiesPerEffect = 3;
        [SerializeField] private int audioSourceCount = 12;
        [Tooltip("0 = heard equally everywhere, 1 = fully positional.")]
        [Range(0f, 1f)]
        [SerializeField] private float spatialBlend = 0.5f;

        private class RuntimeEffect
        {
            public Effect Source;
            public ParticleSystem[] Copies;
            public int NextCopy;
        }

        private readonly Dictionary<GameEffectType, RuntimeEffect> _runtimeEffects = new();
        private AudioSource[] _audioSources;
        private int _nextAudioSource;

        private void Awake()
        {
            Instance = this;

            foreach (var effect in effects)
            {
                var runtime = new RuntimeEffect { Source = effect, Copies = Array.Empty<ParticleSystem>() };
                if (effect.particles)
                {
                    runtime.Copies = new ParticleSystem[Mathf.Max(1, copiesPerEffect)];
                    for (var i = 0; i < runtime.Copies.Length; i++)
                        runtime.Copies[i] = Instantiate(effect.particles, transform);
                }
                _runtimeEffects[effect.type] = runtime;
            }

            _audioSources = new AudioSource[Mathf.Max(1, audioSourceCount)];
            for (var i = 0; i < _audioSources.Length; i++)
            {
                var sourceObject = new GameObject($"Effect Audio {i}");
                sourceObject.transform.SetParent(transform);

                var source = sourceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = spatialBlend;
                source.maxDistance = 80f;
                _audioSources[i] = source;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Play(GameEffectType type, Vector3 position)
        {
            if (!_runtimeEffects.TryGetValue(type, out var effect)) return;

            if (GameSettings.ParticlesEnabled && effect.Copies.Length > 0)
            {
                var particles = effect.Copies[effect.NextCopy];
                effect.NextCopy = (effect.NextCopy + 1) % effect.Copies.Length;

                particles.transform.position = position;
                particles.Play(true);
            }

            var clips = effect.Source.clips;
            if (clips == null || clips.Length == 0) return;

            var source = _audioSources[_nextAudioSource];
            _nextAudioSource = (_nextAudioSource + 1) % _audioSources.Length;

            source.transform.position = position;
            source.clip = clips[Random.Range(0, clips.Length)];
            source.volume = effect.Source.volume;
            source.pitch = Random.Range(0.92f, 1.08f);
            source.Play();
        }
    }
}
